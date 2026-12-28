"""STORE-03A experiment. Synthetic SQLite files only, no live paths or schedule.

Two independently successful backup() calls can straddle a settlement. Pin the
platform first and keep it unchanged until the match snapshot is pinned. This
establishes one common observation instant, not business-level recoverability.
"""
from contextlib import contextmanager, closing, ExitStack
import sqlite3
import tempfile
import time
import unittest
from pathlib import Path


class RetryLater(Exception):
    pass


def scalar(con, query):
    return con.execute(query).fetchone()[0]


@contextmanager
def same_window(platform, matches, observer, between):
    # PRAGMA data_version is local to a connection. Use one autocommit
    # observer of the same file before and after acquiring both snapshots.
    sources = (platform, matches, observer)
    paths = [Path(c.execute("PRAGMA database_list").fetchone()[2]) for c in sources]
    if (not paths[0].samefile(paths[2]) or paths[0].samefile(paths[1])
            or any(c.in_transaction or scalar(c, "PRAGMA journal_mode") != "wal"
                   or not scalar(c, "PRAGMA query_only") for c in sources)):
        raise RetryLater("invalid readers")
    version = scalar(observer, "PRAGMA data_version")
    try:
        platform.execute("BEGIN")
        rev = scalar(platform, "SELECT storage_revision FROM platform_state WHERE singleton_id=1")
        between()
        matches.execute("BEGIN")
        pending = scalar(matches, """
            SELECT EXISTS(SELECT 1 FROM ranked_settlement_outbox WHERE status='pending')
                OR EXISTS(SELECT 1 FROM tournament_result_outbox WHERE status='pending')""")
        if version != scalar(observer, "PRAGMA data_version"):
            raise RetryLater("platform changed during acquisition")
        if pending:
            raise RetryLater("pending settlement")
        yield rev
    finally:
        for conn in (matches, platform):
            conn.rollback()


def copy_pair(readers, targets, between=lambda: None, after_first=lambda: None, yield_now=lambda: False):
    # Destinations are private disposable memory databases in this experiment.
    # No partial result is a recovery point. A publisher would need verified,
    # fsynced, independently restored files and archive/retention integration.
    deadline = time.monotonic() + 5

    def budget(status=0, remaining=0, total=0):
        if status in (sqlite3.SQLITE_BUSY, sqlite3.SQLITE_LOCKED) or time.monotonic() >= deadline or yield_now():
            raise RetryLater("reader budget")

    budget()
    with same_window(*readers, between) as rev:
        for i, (source, target) in enumerate(zip(readers[:2], targets, strict=True)):
            source.backup(target, pages=8, progress=budget, sleep=0)
            if i == 0:
                after_first()
        budget()
    return rev


class Window(unittest.TestCase):
    def setUp(self):
        stack = ExitStack()
        self.addCleanup(stack.close)
        folder = Path(stack.enter_context(tempfile.TemporaryDirectory())).resolve()
        paths = [folder/name for name in ("platform.db", "matches.db")]

        def open_db(location):
            return stack.enter_context(closing(sqlite3.connect(location, uri=True, isolation_level=None, timeout=0)))

        self.p, self.m = map(open_db, paths)
        for w in (self.p, self.m):
            self.assertEqual("wal", scalar(w, "PRAGMA journal_mode=wal"))
            w.execute("CREATE TABLE padding(body)")
            w.execute("INSERT INTO padding VALUES (zeroblob(131072))")
        self.p.executescript("""
            CREATE TABLE platform_state(singleton_id INTEGER PRIMARY KEY,storage_revision INTEGER NOT NULL);
            INSERT INTO platform_state VALUES(1,1);
        """)
        self.m.executescript("""
            CREATE TABLE matches(id INTEGER PRIMARY KEY);
            INSERT INTO matches VALUES(1);
            CREATE TABLE ranked_settlement_outbox(status TEXT);
            CREATE TABLE tournament_result_outbox(status TEXT);
        """)
        self.readers = tuple(open_db(path.as_uri()+"?mode=ro") for path in (*paths, paths[0]))
        for c in self.readers:
            c.execute("PRAGMA query_only=ON")
        self.targets = (open_db(":memory:"), open_db(":memory:"))

    def advance(self):
        self.m.execute("INSERT INTO ranked_settlement_outbox VALUES('pending')")
        self.m.execute("INSERT INTO matches VALUES(2)")
        self.p.execute("UPDATE platform_state SET storage_revision=2")
        self.m.execute("UPDATE ranked_settlement_outbox SET status='applied'")

    def versions(self):
        return (scalar(self.targets[0], "SELECT storage_revision FROM platform_state"),
                scalar(self.targets[1], "SELECT MAX(id) FROM matches"))

    def tearDown(self):
        self.assertFalse(any(c.in_transaction for c in self.readers))

    def test_independent_copies_can_both_be_valid_but_disagree(self):
        self.readers[0].backup(self.targets[0])
        self.advance()
        self.readers[1].backup(self.targets[1])
        for c in self.targets:
            self.assertEqual("ok", scalar(c, "PRAGMA integrity_check"))
        self.assertEqual((1, 2), self.versions())

    def test_interleaved_commit_rejected_then_retry_sees_both(self):
        with self.assertRaisesRegex(RetryLater, "platform changed"):
            copy_pair(self.readers, self.targets, between=self.advance)
        self.assertEqual(2, copy_pair(self.readers, self.targets))
        self.assertEqual((2, 2), self.versions())

    def test_write_between_transfers_does_not_mix_generations(self):
        self.assertEqual(1, copy_pair(self.readers, self.targets, after_first=self.advance))
        self.assertEqual((1, 1), self.versions())
        self.assertEqual(2, scalar(self.p, "SELECT storage_revision FROM platform_state"))

    def test_pending_outboxes_must_wait(self):
        for table in ("ranked_settlement_outbox", "tournament_result_outbox"):
            self.m.execute(f"INSERT INTO {table} VALUES ('pending')")
            with self.subTest(table=table), self.assertRaisesRegex(RetryLater, "pending"):
                copy_pair(self.readers, self.targets)
            self.m.execute(f"DELETE FROM {table}")

    def test_budget_yields_and_pins_release(self):
        checks = iter([False, False, True])
        with self.assertRaisesRegex(RetryLater, "budget"):
            copy_pair(self.readers, self.targets, yield_now=lambda: next(checks))
        for c in (self.p, self.m):
            self.assertEqual(0, scalar(c, "PRAGMA wal_checkpoint(TRUNCATE)"))

    def test_writer_progress_can_pin_wal_until_readers_yield(self):
        # A successful passive checkpoint can still leave every new frame
        # pinned. Stop at an illustrative byte budget, never wait for a writer.
        writers = (self.p, self.m)
        logs = []
        for db in writers:
            db.execute("PRAGMA wal_autocheckpoint=4")
            self.assertEqual(0, scalar(db, "PRAGMA wal_checkpoint(TRUNCATE)"))
            logs.append(Path(db.execute("PRAGMA database_list").fetchone()[2] + "-wal"))
        with same_window(*self.readers, lambda: None):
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
        with self.assertRaisesRegex(RetryLater, "invalid"):
            copy_pair((p, m, m), self.targets)


if __name__ == "__main__":
    unittest.main()
