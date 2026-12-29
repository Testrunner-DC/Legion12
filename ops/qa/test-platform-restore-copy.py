"""Run with a private work root. Only synthetic SQLite databases are used."""
from contextlib import closing
import hashlib
import importlib.util
import os
from pathlib import Path
import sqlite3
import subprocess
import sys
import tarfile
import tempfile
import time
import unittest
from unittest.mock import patch

import platform_restore_copy as migration

from platform_restore_copy import AUDIO_GUARD, AUDIO_TABLE, inspect_layout, prepare_copy

ROOT = Path(__file__).resolve().parents[2]
spec = importlib.util.spec_from_file_location("proof", ROOT / "ops/server/verify-l12-runtime-backup.py")
proof = importlib.util.module_from_spec(spec)
spec.loader.exec_module(proof)


def interrupt_copy(source, directory, target, stage):
    """Exit this test child without unwinding SQLite or TemporaryDirectory."""
    import platform_restore_copy as migration
    rewrite, link = migration._rewrite_staged_layout, os.link
    connect = sqlite3.connect

    def interrupted_rewrite(db, original, version, facts, progress):
        blocks = 0

        def on_block():
            nonlocal blocks
            progress()
            blocks += 1
            if stage == "stream" and blocks == 2:
                os._exit(73)  # At least one chunk written, transaction still open.

        rewrite(db, original, version, facts, on_block)

    class InterruptedConnection(sqlite3.Connection):
        def commit(self):
            super().commit()
            if stage == "committed":
                os._exit(73)

    def publish(candidate, result):
        link(candidate, result)
        if stage == "published":
            os._exit(73)

    migration._rewrite_staged_layout = interrupted_rewrite
    sqlite3.connect = lambda *args, **kwargs: connect(*args, factory=InterruptedConnection, **kwargs)
    os.link = publish
    prepare_copy(Path(source), Path(directory), target=int(target), deadline=time.monotonic() + 15)
    raise AssertionError("Missing interruption at " + stage)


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

    def test_split_archive_wal_reverse_and_verify_stopped_copy(self):
        # Exercise a real archive boundary. Only synthetic files in the private
        # test tree are packaged; never extract under member-provided paths.
        self.copy("archive-source", 16)
        source = self.root / "archive-source"
        with closing(sqlite3.connect(source / "matches.db")) as matches:
            columns = ",".join(name + " TEXT" for name in sorted(proof.SCHEMA_ANCHORS["matches.db"]))
            matches.execute(f"CREATE TABLE matches({columns})")

        def pack(directory, name, omit_wal=False):
            archive = self.root / (name + ".tar.gz")
            with tarfile.open(archive, "x:gz") as stream:
                for filename in proof.PERSISTENT_NAMES:
                    if omit_wal and filename == "platform.db-wal":
                        continue
                    file = directory / filename
                    if file.exists():
                        stream.add(file, arcname=filename, recursive=False)
            return archive, proof.backup_digest(archive, time.monotonic())[1]

        def recover(archive, sha, expected, name):
            # The immutable expected facts come from the quiescent fixture,
            # not from the possibly stale archive's own contents.
            start = time.monotonic()
            if proof.backup_digest(archive, start)[1] != sha:
                raise ValueError("ARCHIVE_CHANGED")
            if proof.canonical_facts(proof.snapshot_facts(archive, start)) != expected:
                raise ValueError("ARCHIVE_INCOMPLETE")
            restored = self.root / name
            restored.mkdir()
            with tarfile.open(archive, "r:gz") as stream:
                for filename in expected:
                    with stream.extractfile(filename) as data:
                        (restored / filename).write_bytes(data.read())
            if proof.canonical_facts(proof.persistent_facts(restored, start)) != expected:
                raise ValueError("RESTORED_BYTES_CHANGED")
            return restored

        stale = pack(source, "stale")
        with closing(sqlite3.connect(source / "platform.db", isolation_level=None)) as writer:
            writer.executescript("""
                PRAGMA journal_mode=WAL;
                PRAGMA wal_autocheckpoint=0;
                BEGIN IMMEDIATE;
                INSERT INTO audit_entries VALUES(2,18);
            """)
            body = '{"demo":"仅存在于分表的新写入"}'
            writer.execute("UPDATE platform_body SET snapshot_json=?", (body,))
            writer.execute("UPDATE platform_state SET storage_revision=43,snapshot_sha256=?",
                           (hashlib.sha256(body.encode()).hexdigest(),))
            writer.commit()
            expected = proof.canonical_facts(proof.persistent_facts(source, time.monotonic()))
            self.assertIn("platform.db-wal", expected)
            latest = pack(source, "latest")
            missing = pack(source, "missing", omit_wal=True)
            # Even a byte-identical archive is unsafe when the WAL committed
            # a new body without the matching checksum in the header.
            writer.execute("UPDATE platform_body SET snapshot_json=snapshot_json || ' '")
            damaged = pack(source, "damaged")
            with self.assertRaisesRegex(proof.ProofError, "SCHEMA_CONTRACT_REJECTED") as rejected:
                proof.verify(source, *damaged, test_only=True, platform_schema=16)
            self.assertEqual(rejected.exception.stage, "sqlite_platform")

        for label, pair, error in [("old", stale, "INCOMPLETE"), ("partial", missing, "INCOMPLETE"),
                                   ("tampered", (latest[0], stale[1]), "CHANGED")]:
            with self.subTest(label=label), self.assertRaisesRegex(ValueError, error):
                recover(*pair, expected, label)
            self.assertFalse((self.root / label).exists())
        staged = recover(*latest, expected, "restored")
        # The legacy verifier must still reject a split deployment.
        with self.assertRaisesRegex(proof.ProofError, "SCHEMA_CONTRACT_REJECTED"):
            proof.verify(staged, *latest, test_only=True)
        receipt = proof.verify(staged, *latest, test_only=True, platform_schema=16)
        self.assertEqual(receipt["platformSchemaVersion"], 16)
        self.assertTrue(receipt["verified"] and receipt["platformBodyDigestVerified"])
        self.assertTrue(receipt["latestDatabaseAndWalEqualBackup"])
        for pair in (stale, missing):
            with self.assertRaisesRegex(proof.ProofError, "SNAPSHOT_NOT_LATEST"):
                proof.verify(staged, *pair, test_only=True, platform_schema=16)
        self.assertEqual(proof.canonical_facts(proof.persistent_facts(staged, time.monotonic())), expected)
        self.assertEqual(self.copy("rollback", 15, staged / "platform.db")["from"], 16)
        back = self.root / "rollback"
        (back / "matches.db").write_bytes((staged / "matches.db").read_bytes())
        with closing(sqlite3.connect((back / "platform.db").as_uri() + "?mode=ro", uri=True)) as db:
            self.assertEqual(db.execute("SELECT storage_revision,snapshot_json FROM platform_state").fetchall(),
                             [(43, body)])
            self.assertEqual(db.execute("SELECT seq FROM audit_entries ORDER BY id").fetchall(), [(17,), (18,)])
        rollback = pack(back, "rollback-proof")
        receipt = proof.verify(back, *rollback, test_only=True)
        self.assertTrue(receipt["verified"] and receipt["latestDatabaseAndWalEqualBackup"])
        self.assertEqual(receipt["persistentFactMutations"], 0)

        with self.assertRaisesRegex(proof.ProofError, "SCHEMA_CONTRACT_REJECTED"):
            proof.verify(back, *rollback, test_only=True, platform_schema=16)

    def test_split_proof_checks_full_text_digest_and_layout_including_wal(self):
        self.copy("split", 16)
        directory = self.root / "split"

        with closing(sqlite3.connect(directory / "platform.db", isolation_level=None)) as db:
            db.executescript("PRAGMA journal_mode=WAL; PRAGMA wal_autocheckpoint=0;")
            data = '{"demo":"测试"}' + ' ' * (1024 * 1024 + 1)
            db.execute("UPDATE platform_body SET snapshot_json=?", (data,))
            db.execute("UPDATE platform_state SET snapshot_sha256=?", (hashlib.sha256(data.encode()).hexdigest(),))
            proof.sqlite_contract(directory, "platform.db", "platform_state", time.monotonic(), platform_schema=16)
            self.assertGreater(Path(str(directory / "platform.db") + "-wal").stat().st_size, 0)

        rebuild_body = ("ALTER TABLE platform_body RENAME TO original; "
                        "CREATE TABLE platform_body(singleton_id INTEGER PRIMARY KEY,snapshot_json TEXT NOT NULL); "
                        "INSERT INTO platform_body SELECT * FROM original; ")
        for statement in (
            rebuild_body + "UPDATE platform_body SET singleton_id=2",
            rebuild_body + "INSERT INTO platform_body VALUES(2,'{}')",
            "UPDATE platform_body SET snapshot_json=snapshot_json || ' '",
            "UPDATE platform_body SET snapshot_json=CAST(snapshot_json AS BLOB)",
            "UPDATE platform_state SET snapshot_sha256='invalid'",
            "UPDATE platform_state SET storage_revision='unknown'",
            "DELETE FROM platform_state",
            "DELETE FROM platform_body",
            "DROP TABLE platform_body",
            "UPDATE storage_meta SET value='15'",
            "DELETE FROM storage_meta",
            "UPDATE platform_state SET schema_version=15",
            "ALTER TABLE platform_state ADD COLUMN snapshot_json TEXT",
            "ALTER TABLE platform_body ADD COLUMN extension TEXT",
            "ALTER TABLE platform_body ADD COLUMN hidden TEXT AS (1) VIRTUAL",
        ):
            with self.subTest(statement=statement), tempfile.TemporaryDirectory(dir=self.root) as case:
                target = Path(case) / "platform.db"
                target.write_bytes((directory / "platform.db").read_bytes())
                with closing(sqlite3.connect(target)) as db:
                    db.executescript(statement)
                    with self.assertRaisesRegex(proof.ProofError, "SCHEMA_CONTRACT_REJECTED"):
                        proof.sqlite_contract(target.parent, "platform.db", "platform_state",
                                              time.monotonic(), platform_schema=16)

    def test_process_exit_preserves_source_and_only_publishes_complete_copies(self):
        # Keep an uncheckpointed source in both directions. The v16 source
        # includes a newer write that must survive rollback to v15.
        self.db.execute(AUDIO_TABLE)
        self.db.execute(AUDIO_GUARD)
        self.copy("initial", 16)
        split = self.root / "initial/platform.db"
        writer = sqlite3.connect(split, isolation_level=None)
        self.addCleanup(writer.close)
        writer.executescript("""
            PRAGMA journal_mode=WAL;
            PRAGMA wal_autocheckpoint=0;
            BEGIN IMMEDIATE;
            INSERT INTO audit_entries VALUES(2,18);
        """)
        body = '{"demo":"迁移后写入"}' + ' ' * 262144
        writer.execute("UPDATE platform_body SET snapshot_json=?", (body,))
        writer.execute("UPDATE platform_state SET storage_revision=43,snapshot_sha256=?",
                       (hashlib.sha256(body.encode()).hexdigest(),))
        writer.commit()
        for source, target, revision in [(self.source, 16, 42), (split, 15, 43)]:
            wal = Path(str(source) + "-wal")
            with closing(sqlite3.connect(source.as_uri() + "?mode=ro", uri=True)) as prior:
                prior.execute("BEGIN")
                _, expected = inspect_layout(prior, time.monotonic() + 20)
            original = [p.read_bytes() for p in (source, wal)]
            self.assertTrue(original[1])
            for stage in ("stream", "committed", "published"):
                with self.subTest(target=target, stage=stage):
                    name = f"interrupted-{target}-{stage}"
                    folder = self.root / name
                    child = subprocess.run(
                        [sys.executable, "-B", "-c",
                         "import runpy,sys; runpy.run_path(sys.argv[1])['interrupt_copy'](*sys.argv[2:])",
                         str(Path(__file__).resolve()), str(source), str(folder), str(target), stage],
                        cwd=Path(__file__).resolve().parent, timeout=20, capture_output=True)
                    self.assertEqual(child.returncode, 73, child.stderr)
                    self.assertEqual(original, [p.read_bytes() for p in (source, wal)])
                    published = folder / "platform.db"
                    self.assertEqual(published.exists(), stage == "published")
                    self.deadline = time.monotonic() + 20
                    with self.assertRaises(FileExistsError):
                        self.copy(name, target, source)
                    # An interrupted candidate is never used as the retry source.
                    retry = name + "-retry"
                    self.copy(retry, target, source)
                    paths = [self.root / retry / "platform.db"]
                    if stage == "published":
                        paths.append(published)
                    for path in paths:
                        with closing(sqlite3.connect(path.as_uri() + "?mode=ro", uri=True)) as check:
                            check.execute("BEGIN")
                            version, facts = inspect_layout(check, self.deadline)
                            self.assertEqual(facts, expected)
                            self.assertEqual(check.execute(
                                "SELECT sql FROM sqlite_schema WHERE name='prevent_stale_audio_fold'"
                            ).fetchone(), (AUDIO_GUARD,))
                            self.assertEqual((version, facts[:2]), (target, (revision, 39)))
                            self.assertEqual(check.execute("PRAGMA integrity_check").fetchall(), [("ok",)])
                            self.assertEqual(check.execute("SELECT seq FROM audit_entries ORDER BY id").fetchall(),
                                             [(17,)] if target == 16 else [(17,), (18,)])
                    self.assertEqual(original, [p.read_bytes() for p in (source, wal)])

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

    def test_folded_audio_guard_survives_both_conversions_and_still_blocks_stale_writes(self):
        self.db.execute(AUDIO_TABLE)
        self.db.execute(AUDIO_GUARD)
        self.copy("split", 16)
        self.copy("back", 15, self.root / "split/platform.db")
        for name in ("split", "back"):
            with closing(sqlite3.connect(self.root / name / "platform.db")) as db:
                db.execute("INSERT INTO storage_meta VALUES('audio_v1_revision','43')")
                with self.assertRaisesRegex(sqlite3.IntegrityError, "unfolded account audio rows"):
                    db.execute("UPDATE platform_state SET storage_revision=43")
                db.rollback()
                db.execute("UPDATE platform_state SET storage_revision=43")
                db.rollback()

    def test_pending_incomplete_or_altered_audio_guard_is_never_accepted(self):
        self.db.execute(AUDIO_TABLE)
        self.db.execute(AUDIO_GUARD)
        for i, (change, undo) in enumerate([
            ("INSERT INTO storage_meta VALUES('audio_v1_revision','43')",
             "DELETE FROM storage_meta WHERE key='audio_v1_revision'"),
            ("INSERT INTO storage_meta VALUES('audio_v1_count','1')",
             "DELETE FROM storage_meta WHERE key='audio_v1_count'"),
            ("INSERT INTO account_audio_changes VALUES('synthetic',43,'{}','hash')",
             "DELETE FROM account_audio_changes"),
            ("DROP TRIGGER prevent_stale_audio_fold", AUDIO_GUARD),
            ("DROP TABLE account_audio_changes", AUDIO_TABLE),
            ("CREATE INDEX alternate ON platform_state(storage_revision)", "DROP INDEX alternate"),
        ]):
            with self.subTest(change=change):
                self.db.execute(change)
                try:
                    with self.assertRaisesRegex(ValueError, "PLATFORM_(AUDIO_PENDING|LAYOUT_MISMATCH)"):
                        self.copy("invalid" + str(i), 16)
                    self.assertFalse((self.root / ("invalid" + str(i)) / "platform.db").exists())
                finally:
                    self.db.execute(undo)
        self.db.execute("DROP TRIGGER prevent_stale_audio_fold")
        self.db.execute(AUDIO_GUARD.replace("audio_v1_revision", "audio_v1_other"))
        with self.assertRaisesRegex(ValueError, "PLATFORM_LAYOUT_MISMATCH"):
            self.copy("altered", 16)

    def test_concurrent_wal_commit_prevents_publishing_a_stale_copy_in_both_directions(self):
        self.copy("guard-seed", 16)
        split = self.root / "guard-seed/platform.db"
        writer = sqlite3.connect(split, isolation_level=None)
        self.addCleanup(writer.close)
        writer.execute("PRAGMA journal_mode=WAL")
        writer.execute("PRAGMA wal_autocheckpoint=0")
        rewrite = migration._rewrite_staged_layout
        for source, db, target in [(self.source, self.db, 16), (split, writer, 15)]:
            with self.subTest(target=target):
                def concurrent_write(*args):
                    rewrite(*args)
                    # A write outside the core row leaves its revision and digest unchanged.
                    db.execute("INSERT INTO audit_entries VALUES(2,18)")

                name = f"changed-{target}"
                with patch.object(migration, "_rewrite_staged_layout", concurrent_write):
                    with self.assertRaisesRegex(ValueError, "PLATFORM_SOURCE_CHANGED"):
                        self.copy(name, target, source)
                self.assertEqual(list((self.root / name).iterdir()), [])
                self.assertEqual(db.execute("SELECT seq FROM audit_entries WHERE id=2").fetchone(), (18,))
                retry = name + "-retry"
                self.copy(retry, target, source)
                with closing(sqlite3.connect(self.root / retry / "platform.db")) as restored:
                    self.assertEqual(restored.execute("SELECT seq FROM audit_entries ORDER BY id").fetchall(),
                                     [(17,), (18,)])

    def test_rolled_back_wal_change_does_not_invalidate_an_unchanged_source(self):
        rewrite = migration._rewrite_staged_layout

        def rolled_back(*args):
            rewrite(*args)
            self.db.execute("BEGIN")
            self.db.execute("INSERT INTO audit_entries VALUES(2,18)")
            self.db.execute("ROLLBACK")

        with patch.object(migration, "_rewrite_staged_layout", rolled_back):
            self.assertTrue(self.copy("unchanged", 16)["verified"])
        with closing(sqlite3.connect(self.root / "unchanged/platform.db")) as restored:
            self.assertEqual(restored.execute("SELECT seq FROM audit_entries").fetchall(), [(17,)])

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
