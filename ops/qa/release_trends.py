"""Read standard receipts only. No network operations or business-level output."""
from datetime import datetime
import json
import re
import sys
from pathlib import Path


def seconds(left,right):
    if left and right:
        return round((datetime.fromisoformat(right)-datetime.fromisoformat(left)).total_seconds(),2)


def summary(root):
    start=end=None
    log=(root/'live.log').read_text('utf-8-sig') if (root/'live.log').is_file() else ''
    proof=backup={}
    old=root/'release-session-summary.json'
    if old.is_file():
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
    else:
        events=[json.loads(line) for line in (root/'events.jsonl').read_text('utf-8-sig').splitlines()]
        commit=events[0]['commit']
        for row in events:
            if row['commit']!=commit or row['base']!=events[0]['base']:
                raise ValueError('mixed candidate identities')
            if row['event']=='state' and row['facts']['immediate'] and not start:
                start=row['at']
            if row['event'] in ('open','recovered') and not end:
                end=row['at']
    if not re.fullmatch('[a-f0-9]{40}',commit):
        raise ValueError('bad version')
    def number(pattern):
        hits=re.findall(pattern,log)
        return int(hits[-1]) if hits else None
    return dict(commit=commit,heldAt=start,openAt=end,maintenanceSeconds=seconds(start,end),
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
    rows=sorted((summary(p) for p in inputs),key=lambda r:r['heldAt'] or '')
    print(json.dumps(rows, indent=2))
