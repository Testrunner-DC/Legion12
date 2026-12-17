"""Read standard receipts only. No network operations or business-level output."""
from datetime import datetime
import json
import re
import sys
from pathlib import Path


def seconds(left, right):
    if left and right:
        delta = datetime.fromisoformat(right) - datetime.fromisoformat(left)
        if delta.total_seconds() < 0:
            raise ValueError('inverted release timestamps')
        return round(delta.total_seconds(), 2)


def capacity_observation(event):
    facts = event['facts']
    stage = facts['stage']
    if stage not in ('before-build', 'before-hold'):
        raise ValueError('unknown capacity stage')
    if event['event'] == 'capacity-unavailable':
        return dict(at=event['at'], stage=stage, status='unavailable')
    fields = ('freeBytes', 'requiredBytes', 'deficitBytes', 'snapshotAllowanceBytes',
              'releaseHeadroomBytes', 'cardUploadBytes', 'cardGrowthBytes',
              'largestBytes', 'archiveCount', 'archiveBytes', 'sidecarSets',
              'pinnedMarkers', 'partialFiles')
    if any(type(facts.get(k)) is not int or facts[k] < 0 for k in fields):
        raise ValueError('invalid capacity counters')
    gap = max(0, facts['requiredBytes'] - facts['freeBytes'])
    if gap != facts['deficitBytes'] or not facts['requiredBytes']:
        raise ValueError('capacity shortfall mismatch')
    # A local observation is never a substitute for the locked native gate.
    return dict(at=event['at'], stage=stage, status='shortfall' if gap else 'observed',
                **{key: facts[key] for key in fields})


def timeline(events, receipt=None):
    if not events:
        raise ValueError('empty release timeline')
    first = events[0]
    commit, base = first['commit'], first['base']
    if any(r['commit'] != commit or r['base'] != base for r in events):
        raise ValueError('mixed candidate identities')
    by_name = {}
    capacity = None
    for row in events:
        by_name.setdefault(row['event'], row)
        if row['event'] in ('system-capacity', 'capacity-unavailable'):
            # A failed refresh must not leave an earlier passing sample visible.
            capacity = capacity_observation(row)
        if row['event'] in ('open', 'recovered'):
            break  # Repeated Resume checks cannot extend a completed window.
    manual = by_name.get('adopted-existing-maintenance')
    terminal = by_name.get('open') or by_name.get('recovered')
    state = 'incomplete'
    end = None
    if terminal:
        flags = terminal['facts']
        state = terminal['event']
        expected = commit if state == 'open' else base
        if (flags.get('commit') != expected or flags.get('health') != 'ok'
                or any(flags.get(k) is not False for k in ('immediate', 'scheduled', 'blocked'))):
            raise ValueError('unverified terminal state')
        end = terminal['at']
    cutover = by_name.get('cutover', {})
    held = cutover.get('facts', (manual or {}).get('facts'))
    if manual and manual['facts'] != held:
        raise ValueError('manual version mismatch')
    observed = started = None
    source = None
    for row in events:
        if row is terminal:
            break
        if row['event'] != 'state':
            continue
        facts = row['facts']
        if not facts['immediate'] or (held is not None and facts['version'] != held):
            continue
        observed = observed or row['at']
        stamp = facts.get('maintenanceStartedAt')
        if stamp:
            if started and seconds(started, stamp) != 0:
                raise ValueError('conflicting maintenance start')
            started, source = stamp, 'server'
    if receipt is not None:
        # Older manually adopted sessions did not log the operator start.
        hold = receipt['operatorHold']
        if (not manual or hold.get('belongsToThisRun') is not True or hold['observedVersion'] != held
                or receipt['base'] != base or receipt['commit'] != commit or state != 'open'
                or receipt['published'] is not True or receipt['lastRead'] != terminal
                or (started and seconds(started, hold['started']) != 0)):
            raise ValueError('unbound operator receipt')
        started, source = hold['started'], 'operator-receipt'
    seconds(started, observed)
    switched = by_name.get('switched', {})
    if switched and (not cutover or switched['facts'] != held):
        raise ValueError('unbound switch result')
    cut, done = cutover.get('at'), switched.get('at')
    public = by_name.get('public-ok', {}).get('at')
    return dict(outcome=state, maintenanceSource=source, firstHeldObservationAt=observed,
                lastCapacityCheck=capacity,
                heldAt=started, openAt=end, maintenanceSeconds=seconds(started, end),
                observedSeconds=seconds(observed, end), beforeCutoverSeconds=seconds(started, cut),
                cutoverSeconds=seconds(cut, done), cutoverToOpenSeconds=seconds(cut, end),
                switchToPublicSeconds=seconds(done, public), publicToOpenSeconds=seconds(public, end),
                snapshotCodec=by_name.get('prepared', {}).get('facts', {}).get('codec'))


def next_snapshot_budget(log, storage=None):
    """Forecast a fresh release upload, with cached cards. Never grant permission."""
    reports = re.findall(
        r'systemAvailableBytes=(\d+); systemMinimumBytes=(\d+); systemIncomingBytes=(\d+); '
        r'systemReserveBytes=(\d+); systemRequiredBytes=(\d+)', log)
    peaks = re.findall(r'系统盘备份预算 bytes=(\d+) largest=(\d+)', log)
    packed = re.findall(r'快照压缩完成 seconds=\d+ bytes=(\d+)', log)
    if not (reports and peaks and packed and '自动删除开关=0，' in log):
        return None
    free, floor, incoming, reserve, required = map(int, reports[-1])
    previous, largest = map(int, peaks[-1])
    snapshot = int(packed[-1])
    if (required != floor + incoming + reserve or previous != largest + largest // 5
            or not snapshot or not incoming):
        return None  # unsupported budget formula or partial receipt
    peak = max(largest, snapshot)
    budget = peak + peak // 5
    if storage is not None:
        if (not isinstance(storage, dict) or type(storage.get('releaseBytes')) is not int
                or type(storage.get('snapshotBytes')) is not int
                or storage['releaseBytes'] != incoming or storage['snapshotBytes'] != snapshot
                or type(storage.get('serverFreeBytes')) is not int or storage['serverFreeBytes'] < 0):
            return None
        reference, basis = storage['serverFreeBytes'], 'post-release-observation'
    else:
        # Deliberately model only the snapshot write. Do not claim a live free-space reading.
        reference, basis = free - snapshot, 'before-minus-snapshot'
        if reference < 0:
            return None
    # The locked server check still reserves one release archive *after* scp.
    # Start from the pre-upload reference. Do not credit cleanup or charge the
    # same retained archive again at Publish. Additional card growth is unknown.
    before_upload = required + budget
    peak_required = before_upload + incoming
    deficit = max(0, peak_required - reference)
    return dict(estimateOnly=True, basis=basis, assumedUploadBytes=incoming,
                assumesCachedCards=True, beforeUploadRequiredBytes=before_upload,
                releaseHeadroomBytes=incoming, snapshotAllowanceBytes=budget,
                requiredBytes=peak_required,
                referenceFreeBytes=reference, deficitBytes=deficit,
                warning='capacity-shortfall' if deficit else None)


def summary(root):
    start=end=None
    receipt=None
    if root.is_file() and root.name == 'summary.json':
        receipt=json.loads(root.read_text('utf-8-sig'))
        root=Path(receipt['releaseSession'])
        if not root.is_absolute() or root.name != receipt['base']+'-'+receipt['commit']:
            raise ValueError('unbound release directory')
    log=(root/'live.log').read_text('utf-8-sig') if (root/'live.log').is_file() else ''
    proof=backup={}
    old=root/'release-session-summary.json'
    if old.is_file():
        if receipt is not None:
            raise ValueError('expected event journal')
        data=json.loads(old.read_text('utf-8-sig'))
        if data.get('productionOnly') is True:
            commit=data['released']
            start=data['held']['at']
            end=data['open']['at']
            proof=data['proof']
            backup=data['backup']
        elif data.get('kind')=='production':
            commit=data['commit']
            states=data['maintenance']
            start=next(s['at'] for s in states if s['immediate'])
            if states[-1]['health']=='ok' and not states[-1]['immediate']:
                end=states[-1]['at']
            info=root/'deployment-info.txt'
            if info.exists():
                for line in info.read_text('utf-8-sig').splitlines():
                    if line.startswith('停服数据库与快照验证：'):
                        proof=json.loads(line.split('：',1)[1])
        else:
            raise ValueError('not a production receipt')
        timing=dict(heldAt=start,openAt=end,maintenanceSeconds=seconds(start,end),
                    maintenanceSource='legacy-observation')
    else:
        events=[json.loads(line) for line in (root/'events.jsonl').read_text('utf-8-sig').splitlines()]
        timing=timeline(events,receipt)
        commit=events[0]['commit']
    if not re.fullmatch('[a-f0-9]{40}',commit):
        raise ValueError('bad version')
    def number(pattern):
        hits=re.findall(pattern,log)
        return int(hits[-1]) if hits else None
    estimate = None
    if timing.get('outcome') == 'open':
        estimate = next_snapshot_budget(log, receipt.get('storage', {}) if receipt else None)
    return dict(commit=commit,**timing,nextSystemBudget=estimate,
                proofSeconds=round(proof['elapsedMilliseconds']/1000,2) if proof.get('verified')
                else number(r'停服数据库证明完成 seconds=(\d+)'),
                snapshotBytes=backup.get('bytes') or number(r'快照压缩完成 seconds=\d+ bytes=(\d+)'),
                packSeconds=number(r'快照压缩完成 seconds=(\d+)'),
                archiveCheckSeconds=number(r'快照归档与摘要核验完成 seconds=(\d+)'),
                freeBeforeBytes=number(r'systemAvailableBytes=(\d+)'),
                snapshotGroups=number(r'收口统计到 (\d+) 组'))


if __name__=='__main__':
    inputs=[Path(p) for p in sys.argv[1:]]
    if not inputs:
        inputs=sorted(p.parent for p in Path('D:/GPT/Legion12/artifacts/release-sessions').glob('*/events.jsonl'))
    rows=sorted((summary(p) for p in inputs),key=lambda r:r['heldAt'] or r.get('firstHeldObservationAt') or '')
    print(json.dumps(rows, indent=2))
