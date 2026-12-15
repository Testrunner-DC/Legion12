"""Run with a private work root. Only synthetic SQLite databases are used."""
from contextlib import closing
import hashlib
import importlib.util
import os
from pathlib import Path
import sqlite3
import tempfile
import time
import unittest

from platform_restore_copy import prepare_copy

ROOT = Path(__file__).resolve().parents[2]
spec = importlib.util.spec_from_file_location("proof", ROOT / "ops/server/verify-l12-runtime-backup.py")
proof = importlib.util.module_from_spec(spec)
spec.loader.exec_module(proof)


class CopyTest(unittest.TestCase):
    def setUp(self):
        root = Path(os.environ["L12_RESTORE_TEST_ROOT"])
        self.assertTrue(root.is_absolute() and root.is_dir())
        self.temp = tempfile.TemporaryDirectory(dir=root)
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name).resolve()
        self.source = self.root / "platform.db"
        db = sqlite3.connect(self.source, isolation_level=None)
        self.addCleanup(db.close)
        self.db = db
        db.executescript("""
          CREATE TABLE platform_state(singleton_id INTEGER PRIMARY KEY CHECK(singleton_id=1),
              schema_version INTEGER NOT NULL,storage_revision INTEGER NOT NULL,business_version INTEGER NOT NULL,
              snapshot_json TEXT NOT NULL,snapshot_sha256 TEXT NOT NULL,updated_utc TEXT NOT NULL);
          CREATE TABLE storage_meta(key TEXT PRIMARY KEY,value TEXT NOT NULL);
          INSERT INTO storage_meta VALUES('schema_version','15');
          CREATE TABLE audit_entries(id INTEGER PRIMARY KEY,seq INTEGER NOT NULL);
          INSERT INTO audit_entries VALUES(1,17);
          PRAGMA journal_mode=WAL;
          PRAGMA wal_autocheckpoint=0;
        """)
        data = '{"demo":"合成数据"}' + ' ' * 262144
        db.execute("INSERT INTO platform_state VALUES(1,15,42,39,?,?,'updated')",
                   (data, hashlib.sha256(data.encode()).hexdigest()))
        self.deadline = time.monotonic() + 20

    def copy(self, name, target, source=None):
        return prepare_copy(source or self.source, self.root / name, target=target, deadline=self.deadline)

    def test_wal_new_write_reverse_and_legacy_reader(self):
        wal = Path(str(self.source) + "-wal")
        self.assertGreater(wal.stat().st_size, 0)
        before = [f.read_bytes() for f in (self.source, wal)]
        self.assertEqual(self.copy("split", 16)["from"], 15)
        self.assertEqual(before, [f.read_bytes() for f in (self.source, wal)])
        split = self.root / "split/platform.db"
        with self.assertRaisesRegex(proof.ProofError, "SCHEMA_CONTRACT_REJECTED"):
            proof.sqlite_contract(split.parent, "platform.db", "platform_state", time.monotonic())
        changed = '{"demo":"写入后"}'
        with closing(sqlite3.connect(split)) as db, db:
            db.execute("UPDATE platform_body SET snapshot_json=?", (changed,))
            db.execute("UPDATE platform_state SET storage_revision=43,snapshot_sha256=?",
                       (hashlib.sha256(changed.encode()).hexdigest(),))
        self.assertEqual(self.copy("back", 15, split)["from"], 16)
        proof.sqlite_contract(self.root / "back", "platform.db", "platform_state", time.monotonic())
        with closing(sqlite3.connect(self.root / "back/platform.db")) as db:
            self.assertEqual(db.execute("SELECT * FROM audit_entries").fetchall(), [(1, 17)])
            self.assertEqual(db.execute("SELECT schema_version,storage_revision,business_version,snapshot_json "
                                        "FROM platform_state").fetchall(), [(15, 43, 39, changed)])
        self.assertEqual(self.db.execute("SELECT storage_revision FROM platform_state").fetchone(), (42,))

    def test_reuses_pages_both_ways_and_preserves_unrelated_rowids(self):
        self.db.execute("CREATE TABLE notes(value TEXT)")
        self.db.execute("INSERT INTO notes(rowid,value) VALUES (27,'kept')")
        data = '{"history":"' + ("合成" * 500000) + '"}' + " " * 32768
        self.db.execute("UPDATE platform_state SET snapshot_json=?,snapshot_sha256=?",
                        (data, hashlib.sha256(data.encode()).hexdigest()))
        split = self.copy("split", 16)
        back = self.copy("back", 15, self.root / "split/platform.db")
        for evidence in (split, back):
            self.assertEqual(evidence["bytes"], len(data.encode()))
            self.assertLess(evidence["databaseBytes"], evidence["initialDatabaseBytes"] + 128 * 1024)
            # Replacing the original fixture with the larger document already
            # released some pages. Only charge the conversion for new slack.
            self.assertLess(evidence["freePageBytes"] - evidence["initialFreePageBytes"], 128 * 1024)
            self.assertGreater(evidence["precommitJournalBytes"], 0)
        with closing(sqlite3.connect(self.root / "back/platform.db")) as restored:
            self.assertEqual(restored.execute("SELECT rowid,value FROM notes").fetchall(), [(27, "kept")])
            self.assertEqual(restored.execute("SELECT snapshot_json FROM platform_state").fetchone(), (data,))

    def test_audio_overlay_trigger_must_not_be_dropped(self):
        self.db.execute("""CREATE TRIGGER prevent_stale_audio_fold BEFORE UPDATE ON platform_state
            WHEN EXISTS(SELECT 1 FROM storage_meta WHERE key='audio_v1_revision')
            BEGIN SELECT RAISE(ABORT,'unfolded account audio rows'); END""")
        with self.assertRaisesRegex(ValueError, "LAYOUT"):
            self.copy("audio", 16)
        self.assertFalse((self.root / "audio/platform.db").exists())
        self.db.execute("INSERT INTO storage_meta VALUES('audio_v1_revision','43')")
        with self.assertRaisesRegex(sqlite3.IntegrityError, "unfolded account audio rows"):
            self.db.execute("UPDATE platform_state SET storage_revision=43")

    def test_wrong_checksum_and_unchanged_json_semantics(self):
        self.db.execute("UPDATE platform_state SET snapshot_json=snapshot_json || ' '")
        with self.assertRaisesRegex(ValueError, "DIGEST"):
            self.copy("corrupt", 16)
        self.assertEqual(list((self.root / "corrupt").iterdir()), [])

    def test_unknown_mixed_missing_or_corrupt_split(self):
        for i, sql in enumerate([
            "DROP TABLE platform_body", "DELETE FROM platform_body",
            "UPDATE platform_body SET snapshot_json='{}'",
            "UPDATE storage_meta SET value='15'", "UPDATE platform_state SET schema_version=17",
            "ALTER TABLE platform_state ADD COLUMN snapshot_json TEXT",
            "DELETE FROM platform_state", "ALTER TABLE platform_body ADD COLUMN extension TEXT",
            "CREATE INDEX future_index ON platform_state(updated_utc)",
        ]):
            with self.subTest(sql=sql):
                self.copy(str(i), 16)
                path = self.root / str(i) / "platform.db"
                with closing(sqlite3.connect(path)) as db, db:
                    db.execute(sql)
                with self.assertRaises(ValueError):
                    self.copy("bad"+str(i), 15, path)
                self.assertFalse((self.root / ("bad"+str(i)) / "platform.db").exists())

    def test_copy_only_never_overwrites_or_accepts_expired_budget(self):
        self.assertEqual(self.copy("existing", 15)["to"], 15)
        with self.assertRaises(FileExistsError):
            self.copy("existing", 16)
        self.deadline = time.monotonic() - 1
        with self.assertRaisesRegex(ValueError, "TIMEOUT"):
            self.copy("expired", 16)
        self.assertFalse((self.root / "expired").exists())


if __name__ == "__main__":
    unittest.main(verbosity=2)
