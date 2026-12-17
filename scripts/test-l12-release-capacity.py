"""Offline release capacity probe, using only synthetic deployment trees."""
from pathlib import Path
import runpy
import tempfile
import unittest
from unittest.mock import patch

HOME = Path(__file__).resolve().parents[1]
MEASURE = runpy.run_path(str(HOME / 'ops/server/l12-release-capacity.py'))['measure']
COMMIT = 'c' * 40
CARDS = 'd' * 64


class ReleaseCapacity(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root = Path(tmp.name)
        self.opt = self.root / 'opt'
        self.deployment = self.opt / 'legion12-deployment'
        self.backups = self.deployment / 'runtime-backups'
        self.backups.mkdir(parents=True)
        self.runtime = self.opt / 'legion12-runtime'
        self.runtime.mkdir()
        self.card = self.opt / 'legion12-static/card-assets' / CARDS
        self.incoming = self.deployment / 'incoming' / ('l12-card-assets-' + CARDS + '.tar.gz')
        self.incoming.parent.mkdir()

    def hold(self):
        return MEASURE(self.root, 'before-hold', COMMIT, CARDS)

    def test_empty_and_first_install(self):
        self.runtime.rmdir()
        self.backups.rmdir()
        report = MEASURE(self.root, 'before-build', COMMIT, '-')
        self.assertEqual(report['largestBytes'], 0)
        self.assertFalse(report['runtimePresent'])
        self.assertFalse(self.backups.exists())

    def test_peak_includes_unpaired_archive_but_not_partial_files(self):
        def write(name, n):
            (self.backups / name).write_bytes(b'x' * n)
        archive = 'runtime-before-aaaaaaaaaaaa-20261217T010000Z.tar.gz'
        write(archive, 11)
        write(archive + '.sha256', 512)
        write(archive + '.proof.json', 350)
        write(archive + '.pinned', 0)
        write('runtime-before-legacy.tar.gz', 59)
        write(archive + '.partial', 200)
        write('other.tar.gz', 500)
        (self.runtime / 'matches.db').write_bytes(b'not opened')
        before = {p: p.stat().st_mtime_ns for p in self.opt.rglob('*')}
        with patch.object(Path, 'open', side_effect=AssertionError('must not open file content')):
            report = self.hold()
        self.assertEqual((report['archiveCount'], report['archiveBytes'], report['largestBytes']), (2, 70, 59))
        self.assertEqual((report['pinnedMarkers'], report['sidecarSets'], report['partialFiles']), (1, 1, 1))
        self.assertNotIn(archive, str(report))
        self.assertEqual(before, {p: p.stat().st_mtime_ns for p in self.opt.rglob('*')})

    def test_cache_rechecked_and_bound_to_requested_hash(self):
        self.incoming.write_bytes(b'incomplete')
        report = self.hold()
        self.assertFalse(report['cardCached'])
        self.assertEqual(report['stagedCardBytes'], len(b'incomplete'))
        self.card.mkdir(parents=True)
        cached = self.hold()
        self.assertTrue(cached['cardCached'])
        self.assertEqual(cached['stagedCardBytes'], 0)
        self.assertFalse(MEASURE(self.root, 'before-hold', COMMIT, '0' * 64)['cardCached'])

    def test_measurements_are_fresh_and_use_system_disk(self):
        with patch('shutil.disk_usage') as read:
            read.return_value.free = 2**40
            self.assertEqual(self.hold()['freeBytes'], 2**40)
            read.return_value.free = 42
            self.assertEqual(self.hold()['freeBytes'], 42)
            read.assert_called_with(self.root)
            read.side_effect = OSError('unavailable')
            with self.assertRaises(OSError):
                self.hold()

    def test_unexpected_file_types_never_qualify(self):
        (self.backups / 'runtime-before-malformed.tar.gz').mkdir()
        with self.assertRaises(ValueError):
            self.hold()
        (self.backups / 'runtime-before-malformed.tar.gz').rmdir()
        self.card.parent.mkdir(parents=True)
        self.card.touch()
        with self.assertRaises(ValueError):
            self.hold()

    def test_linked_snapshot_root_is_rejected(self):
        self.backups.rmdir()
        # Model both Windows reparse points and POSIX symlinks without
        # requiring permission to create a junction or real symlink.
        info = self.runtime.lstat()
        with patch.object(Path, 'lstat') as lookup:
            lookup.return_value.st_mode = info.st_mode
            lookup.return_value.st_file_attributes = 1024
            with self.assertRaises(ValueError):
                self.hold()
            lookup.return_value.st_mode = 0o120777
            lookup.return_value.st_file_attributes = 0
            with self.assertRaises(ValueError):
                self.hold()

    def test_no_unbound_paths(self):
        for stage, commit, card in [('resume', COMMIT, CARDS), ('before-build', COMMIT, CARDS),
                                     ('before-hold', 'bad', CARDS), ('before-hold', COMMIT, '../x')]:
            with self.assertRaises(ValueError):
                MEASURE(self.root, stage, commit, card)

    def test_budget_contract_matches_native_guard(self):
        native = (HOME / 'ops/server/deploy-l12-release.sh').read_text('utf8')
        for marker in ('system_min_available_bytes=$((10 * 1024 * 1024 * 1024))',
                       'system_upload_reserve_bytes=$((256 * 1024 * 1024))',
                       'allowance=$((peak + peak / 5))',
                       'available >= system_min_available_bytes + incoming_bytes + reserve_bytes + allowance',
                       'prepare_storage_paths "$release_archive_bytes" "$system_upload_reserve_bytes"'):
            self.assertIn(marker, native)


if __name__ == '__main__':
    unittest.main()
