"""Local event receipts only. Never connect to a server."""
import json
from pathlib import Path
import sys
import tempfile
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'ops' / 'qa'))
from release_trends import next_snapshot_budget, summary, timeline

BASE, HEAD = 'a' * 40, 'b' * 40
START = '2026-12-17T08:00:00+08:00'


def event(name, minute, facts):
    return dict(commit=HEAD, base=BASE, at=f'2026-12-17T00:{minute:02}:00+00:00', event=name, facts=facts)


class SnapshotBudget(unittest.TestCase):
    log = ("systemAvailableBytes=1600; systemMinimumBytes=1000; systemIncomingBytes=80; "
           "systemReserveBytes=20; systemRequiredBytes=1100\n"
           "系统盘备份预算 bytes=360 largest=300\n快照压缩完成 seconds=2 bytes=401\n"
           "自动删除开关=0，配置保留=2 组")

    def test_same_upload_budget_and_observed_free_space(self):
        observed = dict(releaseBytes=80, snapshotBytes=401, serverFreeBytes=1550)
        result = next_snapshot_budget(self.log, observed)
        self.assertEqual((481, 1661, 111), (result['snapshotAllowanceBytes'], result['requiredBytes'], result['deficitBytes']))
        self.assertEqual('post-release-observation', result['basis'])
        self.assertEqual('capacity-shortfall', result['warning'])
        self.assertTrue(result['assumesCachedCards'])
        self.assertEqual(1581, result['beforeUploadRequiredBytes'])
        self.assertEqual(80, result['releaseHeadroomBytes'])
        self.assertIsNone(next_snapshot_budget(self.log, dict(observed, serverFreeBytes=1661))['warning'])
        self.assertEqual(360, next_snapshot_budget(self.log.replace('bytes=401','bytes=200'))['snapshotAllowanceBytes'])

    def test_upload_fits_but_post_upload_reserve_is_short(self):
        for free, gap in [(1581, 80), (1660, 1), (1661, 0), (1690, 0)]:
            with self.subTest(free=free):
                result = next_snapshot_budget(self.log, dict(releaseBytes=80, snapshotBytes=401, serverFreeBytes=free))
                self.assertEqual(gap, result['deficitBytes'])
                self.assertEqual(bool(gap), bool(result['warning']))
                self.assertEqual(1581, result['requiredBytes'] - result['assumedUploadBytes'])

    def test_budget_rejects_unbound_size_types(self):
        for invalid in ([], dict(releaseBytes=80.0, snapshotBytes=401, serverFreeBytes=1550),
                        dict(releaseBytes=80, snapshotBytes=401.0, serverFreeBytes=1550)):
            self.assertIsNone(next_snapshot_budget(self.log, invalid))

    def test_without_readback_is_only_a_scenario(self):
        result = next_snapshot_budget(self.log)
        self.assertTrue(result['estimateOnly'])
        self.assertEqual('before-minus-snapshot',result['basis'])
        self.assertEqual(462,result['deficitBytes'])

    def test_external_disk_changed_policy_or_missing_evidence_not_projected(self):
        for bad in ('系统盘备份预算', '自动删除开关=0', 'systemRequiredBytes=1100', 'bytes=360', '快照压缩完成'):
            self.assertIsNone(next_snapshot_budget(self.log.replace(bad, '?')))
        self.assertIsNone(next_snapshot_budget(self.log, {'serverFreeBytes':0}))


class Trends(unittest.TestCase):
    def setUp(self):
        self.events = [
            event('state', 3, dict(immediate=True, version=9, maintenanceStartedAt=START)),
            event('prepared', 5, dict(codec='default')),
            event('adopted-existing-maintenance', 6, 9),
            event('cutover', 8, 9), event('switched', 18, 9), event('public-ok', 19, 'digest'),
            event('open', 20, dict(immediate=False, scheduled=False, health='ok', blocked=False, commit=HEAD)),
        ]

    def test_start_not_first_observation_and_resume_not_a_second_release(self):
        row = timeline(self.events + [event('open', 50, self.events[-1]['facts'])])
        self.assertEqual((1200, 1020, 480, 600, 720, 60, 60),
                         tuple(row[k] for k in ('maintenanceSeconds', 'observedSeconds', 'beforeCutoverSeconds',
                             'cutoverSeconds', 'cutoverToOpenSeconds', 'switchToPublicSeconds', 'publicToOpenSeconds')))

    def test_observation_only_does_not_invent_start(self):
        self.events[0]['facts'].pop('maintenanceStartedAt')
        row = timeline(self.events)
        self.assertIsNone(row['maintenanceSeconds'])
        self.assertEqual(1020, row['observedSeconds'])

    def test_foreign_hold_and_partial_timeline(self):
        self.events.insert(0, event('state', 1, dict(immediate=True, version=8)))
        row = timeline(self.events[:-3])
        self.assertEqual(self.events[1]['at'], row['firstHeldObservationAt'])
        self.assertEqual('incomplete', row['outcome'])
        self.assertIsNone(row['cutoverSeconds'])
        self.assertIsNone(row['maintenanceSeconds'])

    def test_capacity_uses_last_probe_before_terminal_including_failed_refresh(self):
        facts = dict(stage='before-build', freeBytes=101, requiredBytes=102, deficitBytes=1,
                     snapshotAllowanceBytes=12, releaseHeadroomBytes=0, cardUploadBytes=0,
                     cardGrowthBytes=0, largestBytes=10, archiveCount=1, archiveBytes=10,
                     sidecarSets=1, pinnedMarkers=0, partialFiles=0)
        checks = [event('system-capacity', 1, facts)]
        self.assertEqual('shortfall', timeline(checks)['lastCapacityCheck']['status'])
        checks.append(event('system-capacity', 2, dict(facts, freeBytes=102, deficitBytes=0)))
        missing = event('capacity-unavailable', 21, dict(stage='before-hold'))
        self.assertEqual('observed', timeline(checks + self.events + [missing])['lastCapacityCheck']['status'])
        last = timeline(checks + [missing])['lastCapacityCheck']
        self.assertEqual('unavailable', last['status'])
        self.assertNotIn('freeBytes', last)
        self.assertIsNone(timeline(self.events)['lastCapacityCheck'])
        for patch in (dict(deficitBytes=0), dict(archiveBytes=True), dict(stage='other')):
            with self.assertRaises(ValueError):
                timeline([event('system-capacity', 1, dict(facts, **patch))])

    def test_recovery_separate_from_success(self):
        flags = dict(self.events[-1]['facts'], commit=BASE)
        row = timeline(self.events[:4] + [event('recovered', 12, flags)])
        self.assertEqual('recovered', row['outcome'])
        self.assertIsNone(row['cutoverSeconds'])

    def test_invalid_open_and_mixed_identity_rejected(self):
        for key, value in [('blocked', True), ('commit', BASE), ('scheduled', True)]:
            with self.assertRaises(ValueError):
                timeline(self.events[:-1] + [event('open', 22, dict(self.events[-1]['facts'], **{key:value}))])
        with self.assertRaises(ValueError):
            timeline(self.events + [dict(self.events[0], commit=BASE)])
        with self.assertRaises(ValueError):
            timeline(self.events[:4] + [event('switched', 7, 9)])
        with self.assertRaises(ValueError):
            timeline(self.events[:4] + [event('switched', 12, 8)])

    def test_legacy_operator_receipt_is_bound_to_session_and_version(self):
        self.events[0]['facts'].pop('maintenanceStartedAt')
        with tempfile.TemporaryDirectory() as root:
            session = Path(root)/(BASE+'-'+HEAD)
            session.mkdir()
            (session/'events.jsonl').write_text(chr(10).join(map(json.dumps,self.events)),encoding='utf8')
            receipt = Path(root)/'summary.json'
            record = dict(base=BASE, commit=HEAD, releaseSession=str(session), published=True,
                          lastRead=self.events[-1], operatorHold=dict(belongsToThisRun=True, observedVersion=9, started=START))
            receipt.write_text(json.dumps(record), encoding='utf8')
            self.assertEqual(1200,summary(receipt)['maintenanceSeconds'])
            record['operatorHold']['observedVersion'] = 8
            receipt.write_text(json.dumps(record), encoding='utf8')
            with self.assertRaises(ValueError):
                summary(receipt)


if __name__ == '__main__':
    unittest.main(verbosity=2)
