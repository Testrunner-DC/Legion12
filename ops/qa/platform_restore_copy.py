"""Offline rehearsal of platform layout changes, on a separate copy only.

Supply a staged database and a new directory underneath the caller's guarded
work root. Never substitutes for the stopped-runtime archive proof or opens
the supplied database for writing. This is not an application schema switch.
"""
from contextlib import closing
import hashlib
import os
from pathlib import Path
import sqlite3
import tempfile
import time

HEADER = ("singleton_id", "schema_version", "storage_revision", "business_version")
TAIL = ("snapshot_sha256", "updated_utc")
BODY = ("singleton_id", "snapshot_json")


# Exact definitions persisted by WriteAudioRow. Never replay SQL read from a copy.
AUDIO_TABLE = '''CREATE TABLE account_audio_changes(
    account_id TEXT PRIMARY KEY, revision INTEGER NOT NULL,
    payload TEXT NOT NULL, checksum TEXT NOT NULL
) WITHOUT ROWID'''
AUDIO_GUARD = '''CREATE TRIGGER prevent_stale_audio_fold BEFORE UPDATE ON platform_state
WHEN EXISTS(SELECT 1 FROM storage_meta WHERE key='audio_v1_revision')
BEGIN SELECT RAISE(ABORT,'unfolded account audio rows'); END'''


def require(condition, reason):
    if not condition:
        raise ValueError(reason)


def _has_guard(db):
    return db.execute("SELECT 1 FROM sqlite_schema WHERE type='trigger' "
                      "AND name='prevent_stale_audio_fold'").fetchone() is not None


def _check_folded_audio(db):
    """The normal save folds pending changes but deliberately retains its guard."""
    require(not db.execute("SELECT 1 FROM storage_meta WHERE key IN "
                           "('audio_v1_revision','audio_v1_count') LIMIT 1").fetchone(),
            "PLATFORM_AUDIO_PENDING")
    objects = db.execute("SELECT type, sql FROM sqlite_schema WHERE "
                         "lower(name) IN ('account_audio_changes','prevent_stale_audio_fold') OR "
                         "(type IN ('trigger','index') AND lower(tbl_name) IN "
                         "('platform_state','platform_body','account_audio_changes')) OR "
                         "(type='trigger' AND lower(tbl_name)='storage_meta') ORDER BY type").fetchall()
    if not objects:
        return
    objects = [(kind, (sql or "").replace("\r\n", "\n")) for kind, sql in objects]
    require(objects == [("table", AUDIO_TABLE), ("trigger", AUDIO_GUARD)], "PLATFORM_LAYOUT_MISMATCH")
    require(not db.execute("SELECT 1 FROM account_audio_changes LIMIT 1").fetchone(),
            "PLATFORM_AUDIO_PENDING")


def inspect_layout(db, deadline):
    """Check one transaction. Hash physical UTF-8 bytes without a second JSON string."""
    def check(value):
        require(value, "PLATFORM_LAYOUT_MISMATCH")

    def columns(table):
        return tuple(row[1] for row in db.execute(f"PRAGMA table_xinfo({table})"))

    check(db.execute("PRAGMA encoding").fetchone() == ("UTF-8",))
    names = dict(db.execute("SELECT lower(name), type FROM sqlite_schema "
                            "WHERE lower(name) IN ('platform_state','platform_body','storage_meta')"))
    check(names.get("platform_state") == names.get("storage_meta") == "table")
    check(columns("storage_meta") == ("key", "value"))
    _check_folded_audio(db)
    check(set(HEADER + TAIL).issubset(columns("platform_state")))
    rows = db.execute("SELECT singleton_id,schema_version,storage_revision,business_version,"
                      "snapshot_sha256,updated_utc FROM platform_state LIMIT 2").fetchall()
    check(len(rows) == 1)
    sid, version, revision, business, checksum, updated = rows[0]
    check(sid == 1 and type(version) is int and version in (15, 16))
    check(type(revision) is int and type(business) is int and isinstance(updated, str))
    check(db.execute("SELECT value FROM storage_meta WHERE key='schema_version' LIMIT 2").fetchall()
          == [(str(version),)])
    if version == 15:
        check(columns("platform_state") == HEADER + ("snapshot_json",) + TAIL)
        check("platform_body" not in names)
        table = "platform_state"
    else:
        check(columns("platform_state") == HEADER + TAIL)
        check(names.get("platform_body") == "table" and columns("platform_body") == BODY)
        table = "platform_body"
    check(db.execute(f"SELECT rowid,singleton_id,typeof(snapshot_json) FROM {table} LIMIT 2").fetchall()
          == [(1, 1, "text")])
    require(hasattr(db, "blobopen"), "PYTHON_SQLITE_BLOB_REQUIRED")
    digest = hashlib.sha256()
    with db.blobopen(table, "snapshot_json", 1, readonly=True) as blob:
        size = len(blob)
        check(size > 0)
        while block := blob.read(128 * 1024):
            require(time.monotonic() < deadline, "PLATFORM_COPY_TIMEOUT")
            digest.update(block)
    require(digest.hexdigest() == checksum, "PLATFORM_DIGEST_MISMATCH")
    return version, (revision, business, checksum, updated, size)


def _rewrite_staged_layout(db, original, target, facts, progress):
    """Only called for the private backup, with its checked source pinned for reading."""
    revision, business, checksum, updated, size = facts
    source_table = "platform_state" if target == 16 else "platform_body"
    output_table = "platform_body" if target == 16 else "platform_state"
    # Free the old pages *inside the candidate transaction* before reserving
    # space. Keep the original read transaction separate. No VACUUM or changes
    # to rowids in unrelated tables, including tables without explicit keys.
    with original.blobopen(source_table, "snapshot_json", 1, readonly=True) as source:
        require(len(source) == size, "PLATFORM_COPY_LENGTH")
        db.execute("DROP TABLE platform_state")
        if target == 15:
            db.execute("DROP TABLE platform_body")
        body_column = "snapshot_json TEXT NOT NULL," if target == 15 else ""
        db.execute(f"""CREATE TABLE platform_state(
            singleton_id INTEGER PRIMARY KEY CHECK(singleton_id=1), schema_version INTEGER NOT NULL,
            storage_revision INTEGER NOT NULL, business_version INTEGER NOT NULL,
            {body_column} snapshot_sha256 TEXT NOT NULL, updated_utc TEXT NOT NULL)""")
        if target == 16:
            db.execute("""CREATE TABLE platform_body(singleton_id INTEGER PRIMARY KEY CHECK(singleton_id=1),
                       snapshot_json TEXT NOT NULL)""")
            db.execute("INSERT INTO platform_body VALUES(1,CAST(zeroblob(?) AS TEXT))", (size,))
            db.execute("INSERT INTO platform_state VALUES(1,16,?,?,?,?)", (revision, business, checksum, updated))
        else:
            db.execute("INSERT INTO platform_state VALUES(1,15,?,?,CAST(zeroblob(?) AS TEXT),?,?)",
                       (revision, business, size, checksum, updated))
        with db.blobopen(output_table, "snapshot_json", 1) as body:
            require(len(body) == size, "PLATFORM_COPY_LENGTH")
            while block := source.read(128 * 1024):
                progress()
                body.write(block)
            require(body.tell() == size, "PLATFORM_COPY_LENGTH")
    db.execute("UPDATE storage_meta SET value=? WHERE key='schema_version'", (str(target),))


def prepare_copy(source, directory, *, target, deadline):
    """Only publish platform.db in a fresh private staging directory after verification."""
    source, directory = Path(source), Path(directory)
    require(source.is_absolute() and source.is_file() and not source.is_symlink(), "STAGED_SOURCE_REQUIRED")
    require(directory.is_absolute() and target in (15, 16) and type(target) is int, "BAD_PLATFORM_TARGET")
    require(time.monotonic() < deadline, "PLATFORM_COPY_TIMEOUT")
    directory.mkdir(mode=0o700)
    with tempfile.TemporaryDirectory(dir=directory) as scratch:
        candidate = Path(scratch) / "pending.db"
        identity = source.stat()
        with closing(sqlite3.connect(source.as_uri() + "?mode=ro", uri=True, timeout=1)) as original:
            original.execute("PRAGMA query_only=ON")
            # Read both versions on the same connection, outside the pinned
            # snapshot. Changes to other domains need not advance the core row.
            version = original.execute("PRAGMA data_version").fetchone()
            require(version is not None, "PLATFORM_DATA_VERSION_REQUIRED")
            original.execute("BEGIN")
            evidence = _stage(original, candidate, target, deadline)
            original.rollback()
            require(original.execute("PRAGMA data_version").fetchone() == version
                    and not source.is_symlink() and os.path.samestat(identity, source.stat()),
                    "PLATFORM_SOURCE_CHANGED")
            require(time.monotonic() < deadline, "PLATFORM_COPY_TIMEOUT")
            # The source must still be an isolated, quiescent copy. This
            # check cannot fence a live writer after the final observation.
            os.link(candidate, directory / "platform.db")
            return evidence


def _stage(original, candidate, target, deadline):
    def progress(*_):
        require(time.monotonic() < deadline, "PLATFORM_COPY_TIMEOUT")

    with closing(sqlite3.connect(candidate, isolation_level=None, timeout=1)) as db:
        original.backup(db, pages=512, progress=progress, sleep=0.02)
        before = candidate.stat().st_size
        initial_free = (db.execute("PRAGMA freelist_count").fetchone()[0]
                        * db.execute("PRAGMA page_size").fetchone()[0])
        db.set_progress_handler(lambda: int(time.monotonic() >= deadline), 1000)
        db.execute("PRAGMA trusted_schema=OFF")
        # Avoid implicit DELETE cascades when rebuilding a table. Validate
        # references explicitly before and after the transaction instead.
        db.execute("PRAGMA foreign_keys=OFF")
        require(db.execute("PRAGMA journal_mode=DELETE").fetchone() == ("delete",), "COPY_JOURNAL_BUSY")
        db.execute("BEGIN IMMEDIATE")
        prior, facts = inspect_layout(db, deadline)
        guarded = _has_guard(db)
        if prior != target:
            require(db.execute("PRAGMA integrity_check(1)").fetchall() == [("ok",)], "SOURCE_INTEGRITY_FAILED")
            require(db.execute("PRAGMA foreign_key_check").fetchone() is None, "SOURCE_FK_FAILED")
            _rewrite_staged_layout(db, original, target, facts, progress)
            # DROP TABLE removes its trigger. Restore it in the same transaction.
            if guarded:
                db.execute(AUDIO_GUARD)
        require(db.execute("PRAGMA integrity_check(1)").fetchall() == [("ok",)], "COPY_INTEGRITY_FAILED")
        require(db.execute("PRAGMA foreign_key_check").fetchone() is None, "COPY_FK_FAILED")
        # Logical DB pages plus the journal seen just before commit. This is
        # a sample, not a bound on filesystem usage during conversion.
        pages = db.execute("PRAGMA page_count").fetchone()[0]
        page_size = db.execute("PRAGMA page_size").fetchone()[0]
        free_pages = db.execute("PRAGMA freelist_count").fetchone()[0]
        journal = candidate.with_name(candidate.name + "-journal")
        journal_bytes = journal.stat().st_size if journal.exists() else 0
        db.commit()
    with closing(sqlite3.connect(candidate.as_uri() + "?mode=ro", uri=True, timeout=1)) as check:
        check.set_progress_handler(lambda: int(time.monotonic() >= deadline), 1000)
        check.execute("BEGIN")
        require(inspect_layout(check, deadline) == (target, facts), "REOPENED_STATE_MISMATCH")
        require(_has_guard(check) == guarded, "PLATFORM_AUDIO_GUARD_MISMATCH")
    return {"from": prior, "to": target, "bytes": facts[-1], "verified": True,
            "initialDatabaseBytes": before, "initialFreePageBytes": initial_free,
            "databaseBytes": pages * page_size,
            "freePageBytes": free_pages * page_size, "precommitJournalBytes": journal_bytes}
