"""Synthetic dual-WAL backup drill. Accepts no database or destination paths.

The observer proves a common observation instant, not application recovery.
Only this run's temporary directory can contain a verified result. No live
backup, durable recovery point, archive rotation or scheduler is provided.
"""
from contextlib import contextmanager, closing, ExitStack
import hashlib
import json
import math
import os
from pathlib import Path
import shutil
import sqlite3
import stat
import sys
import tempfile
import time


class RetryLater(Exception):
    pass


def scalar(con, query):
    return con.execute(query).fetchone()[0]


def _plain(path, directory=False):
    info = path.lstat()
    plain = stat.S_ISDIR(info.st_mode) if directory else stat.S_ISREG(info.st_mode) and info.st_nlink == 1
    if not plain or getattr(info, "st_file_attributes", 0) & stat.FILE_ATTRIBUTE_REPARSE_POINT:
        raise RetryLater("unsafe drill path")
    return info


def _scratch():
    # Do not let tempfile silently fall back to a system or user directory.
    base = Path(os.environ.get("TMPDIR", ""))
    if not base.is_absolute() or ".." in base.parts:
        raise RetryLater("initialize an isolated temporary directory")
    if os.name == "nt" and not base.is_relative_to(Path("D:/GPT/Legion12/cache/primary")):
        raise RetryLater("outside project cache")
    for part in (*reversed(base.parents), base):
        _plain(part, directory=True)
    return base


@contextmanager
def synthetic_pair():
    with ExitStack() as stack:
        folder = Path(stack.enter_context(tempfile.TemporaryDirectory(
            prefix="l12-window-", dir=_scratch())))

        def connect(uri):
            return stack.enter_context(closing(sqlite3.connect(
                uri, uri=True, isolation_level=None, timeout=0)))

        paths = tuple(folder / name for name in ("platform.db", "matches.db"))
        for path in paths:
            path.touch(exist_ok=False)
        p, m = (connect(path.as_uri() + "?mode=rw") for path in paths)
        for con in (p, m):
            if scalar(con, "PRAGMA journal_mode=wal") != "wal":
                raise RetryLater("WAL required")
            con.execute("CREATE TABLE padding(body)")
            con.execute("INSERT INTO padding VALUES (zeroblob(131072))")
        p.executescript("""
            CREATE TABLE platform_state(singleton_id INTEGER PRIMARY KEY, storage_revision INTEGER NOT NULL);
            INSERT INTO platform_state VALUES(1,1);
        """)
        m.executescript("""
            CREATE TABLE matches(id INTEGER PRIMARY KEY);
            INSERT INTO matches VALUES(1);
            CREATE TABLE ranked_settlement_outbox(status TEXT);
            CREATE TABLE tournament_result_outbox(status TEXT);
        """)
        readers = tuple(connect(path.as_uri() + "?mode=ro") for path in (*paths, paths[0]))
        for reader in readers:
            reader.execute("PRAGMA query_only=ON")
        yield _Drill(folder, paths, (p, m), readers)


class _Drill:
    def __init__(self, folder, paths, writers, readers):
        self.folder, self.paths, self.writers, self.readers = folder, paths, writers, readers
        self.logs = tuple(Path(str(p) + "-wal") for p in paths)
        self.verified = folder / "verified"
        self.sources = paths + self.logs
        self.ids = self._identities()

    def _identities(self):
        if (self.folder.parent != _scratch() or not self.folder.name.startswith("l12-window-")
                or self.paths != (self.folder / "platform.db", self.folder / "matches.db")
                or self.verified != self.folder / "verified"):
            raise RetryLater("outside synthetic drill")
        _plain(self.folder, directory=True)
        return tuple((s.st_dev, s.st_ino) for s in map(_plain, self.sources))

    @contextmanager
    def same_window(self, between=lambda: None):
        platform, matches, observer = self.readers
        # data_version comparisons are meaningful only on the same observer.
        if (len(set(self.readers)) != 3 or self.ids != self._identities()
                or any(c.in_transaction or scalar(c, "PRAGMA journal_mode") != "wal"
                       or not scalar(c, "PRAGMA query_only")
                       or Path(c.execute("PRAGMA database_list").fetchone()[2]) != path
                       for c, path in zip(self.readers, (*self.paths, self.paths[0]), strict=True))):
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

    def copy(self, *, seconds=5, wal_limit=262144, reserve=16 << 20,
             between=lambda: None, after_first=lambda: None, yield_now=lambda: False):
        if (type(seconds) not in (int, float) or not math.isfinite(seconds) or seconds <= 0
                or any(type(n) is not int or n < 0 for n in (wal_limit, reserve))):
            raise ValueError("invalid budget")
        start = time.perf_counter()
        if self.ids != self._identities() or self.verified.exists():
            raise RetryLater("drill already completed or changed")
        initial = tuple(p.stat().st_size for p in self.logs)
        growth = [0, 0]
        minimum = shutil.disk_usage(self.folder).free

        def budget(status=0, remaining=0, total=0, *, required=0):
            nonlocal minimum
            if (status in (sqlite3.SQLITE_BUSY, sqlite3.SQLITE_LOCKED)
                    or time.perf_counter() - start >= seconds or yield_now()):
                raise RetryLater("reader budget")
            for i, log in enumerate(self.logs):
                # A shrinking peer must not hide growth of the other WAL.
                growth[i] = max(growth[i], log.stat().st_size - initial[i])
            if sum(growth) > wal_limit:
                raise RetryLater("WAL growth budget")
            free = shutil.disk_usage(self.folder).free
            minimum = min(minimum, free)
            if free < reserve + required:
                raise RetryLater("disk reserve")

        budget()
        stage = Path(tempfile.mkdtemp(prefix="partial-", dir=self.folder))
        stage_id = _plain(stage, directory=True)
        copies = tuple(stage / path.name for path in self.paths)
        manifest = stage / "drill.json"

        def check_stage(expected):
            if (not os.path.samestat(stage_id, _plain(stage, directory=True))
                    or set(stage.iterdir()) != set(expected)):
                raise RetryLater("unexpected staging contents")

        pin_start = time.perf_counter()
        with self.same_window(between) as rev:
            sizes = [scalar(c, "PRAGMA page_count") * scalar(c, "PRAGMA page_size")
                     for c in self.readers[:2]]
            budget(required=sum(sizes) + wal_limit)
            for i, (source, path) in enumerate(zip(self.readers[:2], copies, strict=True)):
                check_stage(copies[:i])
                path.touch(exist_ok=False)
                with closing(sqlite3.connect(path.as_uri() + "?mode=rw", uri=True, timeout=0)) as dest:
                    source.backup(dest, pages=8, progress=budget, sleep=0)
                if i == 0:
                    after_first()
                budget(required=sum(sizes[i + 1:]))
        pin_seconds = time.perf_counter() - pin_start
        # Release the pins before integrity checks or hashing the copies.
        if self.ids != self._identities():
            raise RetryLater("source changed")
        check_stage(copies)
        records = {}
        for path, query in zip(copies, ("SELECT storage_revision FROM platform_state WHERE singleton_id=1",
                                       "SELECT MAX(id) FROM matches"), strict=True):
            budget()
            info = _plain(path)
            with closing(sqlite3.connect(path.as_uri() + "?mode=ro&immutable=1", uri=True, timeout=0)) as restored:
                if (restored.execute("PRAGMA integrity_check").fetchall() != [("ok",)]
                        or restored.execute("PRAGMA foreign_key_check").fetchone() is not None
                        or scalar(restored, query) != rev):
                    raise RetryLater("invalid synthetic pair")
            with path.open("rb") as handle:
                records[path.name] = {"bytes": info.st_size, "sha256": hashlib.file_digest(handle, "sha256").hexdigest()}
        budget()
        result = dict(synthetic=True, revision=rev, files=records, walGrowthBytes=growth,
                      pinnedMs=round(pin_seconds * 1000, 3), minimumFreeBytes=minimum,
                      verifiedMs=round((time.perf_counter() - start) * 1000, 3))
        with manifest.open("x", encoding="utf-8") as output:
            json.dump(result, output)
        check_stage((*copies, manifest))
        for path in copies:
            _plain(path)
            with path.open("rb") as handle:
                if hashlib.file_digest(handle, "sha256").hexdigest() != records[path.name]["sha256"]:
                    raise RetryLater("copy changed after verification")
        budget()
        stage.rename(self.verified)
        return result


if __name__ == "__main__":
    if len(sys.argv) != 1:
        sys.exit("No external inputs allowed")
    with synthetic_pair() as drill:
        print(json.dumps(drill.copy()))
