"""STORE-03A. No real database inputs, remote destinations or schedules."""
from contextlib import closing, ExitStack
import hashlib
import json
import sqlite3
from pathlib import Path
import unittest
from unittest.mock import patch

from l12_recovery_window import RetryLater, scalar, synthetic_pair


class Window(unittest.TestCase):
    def setUp(self):
        self.stack = ExitStack()
        self.addCleanup(self.stack.close)
        self.drill = self.stack.enter_context(synthetic_pair())
        self.p, self.m = self.drill.writers
        self.readers = self.drill.readers
        self.output = self.drill.verified

    def advance(self):
        self.m.execute("INSERT INTO ranked_settlement_outbox VALUES('pending')")
        self.m.execute("INSERT INTO matches VALUES(2)")
        self.p.execute("UPDATE platform_state SET storage_revision=2")
        self.m.execute("UPDATE ranked_settlement_outbox SET status='applied'")

    def versions(self, targets):
        return (scalar(targets[0], "SELECT storage_revision FROM platform_state"),
                scalar(targets[1], "SELECT MAX(id) FROM matches"))

    def check_files(self, report):
        self.assertEqual(report, json.loads((self.output / "drill.json").read_text(encoding="utf-8")))
        self.assertEqual({"platform.db", "matches.db", "drill.json"}, {p.name for p in self.output.iterdir()})
        with ExitStack() as stack:
            restored = []
            for name in ("platform.db", "matches.db"):
                path = self.output / name
                info = report["files"][name]
                self.assertEqual(info["bytes"], path.stat().st_size)
                self.assertEqual(info["sha256"], hashlib.sha256(path.read_bytes()).hexdigest())
                restored.append(stack.enter_context(closing(sqlite3.connect(
                    path.as_uri() + "?mode=ro&immutable=1", uri=True))))
            self.assertEqual((report["revision"], report["revision"]), self.versions(restored))

    def tearDown(self):
        self.assertFalse(any(c.in_transaction for c in self.readers))

    def test_independent_copies_can_both_be_valid_but_disagree(self):
        targets = [self.stack.enter_context(closing(sqlite3.connect(":memory:"))) for _ in range(2)]
        self.readers[0].backup(targets[0])
        self.advance()
        self.readers[1].backup(targets[1])
        for c in targets:
            self.assertEqual("ok", scalar(c, "PRAGMA integrity_check"))
        self.assertEqual((1, 2), self.versions(targets))

    def test_interleaved_commit_rejected_then_retry_sees_both(self):
        with self.assertRaisesRegex(RetryLater, "platform changed"):
            self.drill.copy(between=self.advance)
        self.assertFalse(self.output.exists())
        result = self.drill.copy()
        self.assertEqual(2, result["revision"])
        self.check_files(result)

    def test_write_between_transfers_does_not_mix_generations(self):
        result = self.drill.copy(after_first=self.advance)
        self.assertEqual(1, result["revision"])
        self.check_files(result)
        self.assertEqual(2, scalar(self.p, "SELECT storage_revision FROM platform_state"))
        self.assertTrue(all(size > 0 for size in result["walGrowthBytes"]))

    def test_pending_outboxes_must_wait(self):
        for table in ("ranked_settlement_outbox", "tournament_result_outbox"):
            self.m.execute(f"INSERT INTO {table} VALUES ('pending')")
            with self.subTest(table=table), self.assertRaisesRegex(RetryLater, "pending"):
                self.drill.copy()
            self.assertFalse(self.output.exists())
            self.m.execute(f"DELETE FROM {table}")

    def test_budget_yields_and_pins_release(self):
        checks = iter([False, False, True])
        with self.assertRaisesRegex(RetryLater, "budget"):
            self.drill.copy(yield_now=lambda: next(checks))
        self.assertFalse(self.output.exists())
        for c in (self.p, self.m):
            self.assertEqual(0, scalar(c, "PRAGMA wal_checkpoint(TRUNCATE)"))

    def test_writer_progress_can_pin_wal_until_readers_yield(self):
        writers = (self.p, self.m)
        logs = self.drill.logs
        for db in writers:
            db.execute("PRAGMA wal_autocheckpoint=4")
            self.assertEqual(0, scalar(db, "PRAGMA wal_checkpoint(TRUNCATE)"))
        with self.drill.same_window():
            for _ in range(64):
                for db in writers:
                    db.execute("UPDATE padding SET body=randomblob(16384)")
                if sum(f.stat().st_size for f in logs) >= 256 * 1024:
                    break
            else:
                self.fail("expected pinned WAL to grow")
            for db in writers:
                _, frames, flushed = db.execute("PRAGMA wal_checkpoint(PASSIVE)").fetchone()
                self.assertGreater(frames, flushed)
        for db in writers:
            self.assertEqual(0, scalar(db, "PRAGMA wal_checkpoint(TRUNCATE)"))
        self.assertEqual([0, 0], [f.stat().st_size for f in logs])

    def test_wrong_observer_rejected(self):
        p, m, _ = self.readers
        with patch.object(self.drill, "readers", (p, m, m)), self.assertRaisesRegex(RetryLater, "invalid"):
            self.drill.copy()
        self.assertFalse(self.output.exists())

    def test_wal_exhaustion_after_first_file_yields_and_allows_checkpoint(self):
        with self.assertRaisesRegex(RetryLater, "WAL growth"):
            self.drill.copy(wal_limit=1, after_first=self.advance)
        self.assertFalse(self.output.exists())
        for writer in (self.p, self.m):
            self.assertEqual(0, scalar(writer, "PRAGMA wal_checkpoint(TRUNCATE)"))
        self.check_files(self.drill.copy())

    def test_writes_rejected_even_if_query_only_is_temporarily_off(self):
        for reader in self.readers:
            reader.execute("PRAGMA query_only=OFF")
            with self.assertRaisesRegex(sqlite3.OperationalError, "readonly"):
                reader.execute("UPDATE padding SET body=NULL")
            with self.assertRaisesRegex(RetryLater, "invalid readers"):
                self.drill.copy()
            reader.execute("PRAGMA query_only=ON")
        self.assertFalse(self.output.exists())

    def test_time_and_disk_budgets_before_and_during_copy(self):
        with patch("l12_recovery_window.time.perf_counter", return_value=0) as clock:
            with self.assertRaisesRegex(RetryLater, "reader budget"):
                self.drill.copy(seconds=2, after_first=lambda: setattr(clock, "return_value", 2))
        with self.assertRaisesRegex(RetryLater, "disk reserve"):
            self.drill.copy(reserve=1 << 62)
        with patch("l12_recovery_window.shutil.disk_usage") as usage:
            usage.return_value.free = (16 << 20) + 4096
            with self.assertRaisesRegex(RetryLater, "disk reserve"):
                self.drill.copy(wal_limit=0)
            usage.return_value.free = 1 << 30
            with self.assertRaisesRegex(RetryLater, "disk reserve"):
                self.drill.copy(after_first=lambda: setattr(usage.return_value, "free", 0))
        self.assertFalse(self.output.exists())

    def test_inconsistent_application_revisions_block_publication(self):
        self.m.execute("INSERT INTO matches VALUES(2)")
        with self.assertRaisesRegex(RetryLater, "invalid synthetic pair"):
            self.drill.copy()
        self.assertFalse(self.output.exists())

    def test_corrupt_destination_rejected_and_staging_not_reused(self):
        def truncate():
            path, = self.drill.folder.glob("partial-*/platform.db")
            path.write_bytes(b"corrupt")

        with self.assertRaises(sqlite3.DatabaseError):
            self.drill.copy(after_first=truncate)
        self.assertFalse(self.output.exists())
        self.check_files(self.drill.copy())
        with self.assertRaisesRegex(RetryLater, "already completed"):
            self.drill.copy()

    def test_foreign_key_failure_blocks_pair(self):
        self.m.executescript("""
            PRAGMA foreign_keys=OFF;
            CREATE TABLE children(match_id INTEGER REFERENCES matches(id));
            INSERT INTO children VALUES (99);
        """)
        with self.assertRaisesRegex(RetryLater, "invalid synthetic pair"):
            self.drill.copy()
        self.assertFalse(self.output.exists())

    def test_unexpected_staging_sidecar_not_published(self):
        def add_sidecar():
            stage, = self.drill.folder.glob("partial-*")
            (stage / "platform.db-wal").touch(exist_ok=False)

        with self.assertRaisesRegex(RetryLater, "staging contents"):
            self.drill.copy(after_first=add_sidecar)
        self.assertFalse(self.output.exists())

    def test_wal_growth_budget_does_not_offset_peer_truncation(self):
        def grow_and_shrink():
            # Exercise the accounting without mutating a live SQLite sidecar.
            self.drill.logs = self.shrunk, self.grown

        self.shrunk = self.drill.folder / "empty"
        self.shrunk.touch()
        self.grown = self.drill.folder / "larger"
        self.grown.write_bytes(bytes(self.drill.logs[1].stat().st_size + 4096))
        with self.assertRaisesRegex(RetryLater, "WAL growth"):
            self.drill.copy(wal_limit=4095, after_first=grow_and_shrink)
        self.assertFalse(self.output.exists())

    def test_invalid_limits_fail_closed(self):
        for options in (dict(seconds=float("nan")), dict(seconds=0), dict(wal_limit=-1),
                        dict(wal_limit=True), dict(reserve=0.5)):
            with self.subTest(options=options), self.assertRaises(ValueError):
                self.drill.copy(**options)
        self.assertFalse(self.output.exists())

    def test_external_input_not_supported(self):
        with self.assertRaises(TypeError):
            self.drill.copy(source=Path("external.db"))
        self.assertFalse(self.output.exists())


if __name__ == "__main__":
    unittest.main()
