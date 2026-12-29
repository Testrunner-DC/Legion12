"""Offline ranked cross-check for a verified, stopped, WAL-free restore pair.

Consumes a separate extraction receipt with expected bytes and digests. Never
opens an operational path. Reports counts only, not payloads, IDs or keys.
An exception or any review item is not permission to repair or retire data.
"""
import argparse
from collections import Counter, defaultdict
from contextlib import closing
import hashlib
import json
from pathlib import Path
import re
import sqlite3
import stat
import time

CACHE = Path("D:/GPT/Legion12/cache/primary")
EVIDENCE = Path("D:/GPT/Legion12/artifacts")
NAMES = {"matches.db", "platform.db"}


class CheckFailed(ValueError):
    """Only fixed reason codes are safe to print."""


def require(value, code):
    if not value:
        raise CheckFailed(code)


def identity(value):
    require(isinstance(value, str) and value.strip() and value.isascii(), "unknown identity")
    return value.lower()


def unique(pairs):
    result = {}
    for key, value in pairs:
        require(key not in result, "duplicate field")
        result[key] = value
    return result


def reconcile(state, outbox):
    """The subset checked here is identity, season and paired win/draw outcome."""
    settled, held, audits = defaultdict(list), defaultdict(list), defaultdict(list)
    for row in state["RankedIntegrityAudits"]:
        audits[identity(row["MatchId"])].append(row)
    for row in state["RankedSettlements"]:
        settled[identity(row["MatchId"])].append(row)
    for row in state.get("RankedHeldRewards", []):
        held[identity(row["MatchId"])].append(row)
    seen = set()
    counts = Counter()
    for match, raw, digest, status, recorded, season, a, b, recorded_winner in outbox:
        key = identity(match)
        require(key not in seen, "ambiguous match identity")
        seen.add(key)
        if hashlib.sha256(raw.encode("utf-8")).hexdigest() != digest:
            counts["invalidDigest"] += 1
            continue
        entry = json.loads(raw, object_pairs_hook=unique)
        first, second = identity(entry["FirstAccountId"]), identity(entry["SecondAccountId"])
        version, winner = entry["Version"], entry["Winner"]
        require(type(version) is int and version in (1, 2), "unsupported envelope")
        require(winner is None or (type(winner) is int and winner in (0, 1)), "invalid winner")
        if (not recorded or identity(recorded) != key or identity(entry["MatchId"]) != key
                or first == second or type(recorded_winner) is not type(winner) or recorded_winner != winner):
            counts["invalidMatch"] += 1
            continue
        if version == 2 and (not season or identity(entry["SeasonId"]) != identity(season)):
            counts["seasonMismatch"] += 1
            continue
        if not a or not b or (identity(a), identity(b)) != (first, second):
            counts["seatMismatch"] += 1
            continue
        if status != "applied":
            counts[status if status in ("pending", "quarantined", "waived") else "otherStatus"] += 1
            continue
        rows = settled.get(key, [])
        hold = held.get(key, [])
        audit = audits.get(key, [])
        kind = identity(entry["ConclusionKind"])
        if (len(audit) != 1 or audit[0]["FirstAccountId"] != entry["FirstAccountId"]
                or audit[0]["SecondAccountId"] != entry["SecondAccountId"]
                or type(audit[0]["Winner"]) is not type(winner) or audit[0]["Winner"] != winner
                or identity(audit[0]["ConclusionKind"]) != kind):
            counts["auditMismatch"] += 1
            continue
        if not season:
            counts["missingRecordedSeason"] += 1
            continue
        if not audit[0].get("SeasonId") or identity(audit[0]["SeasonId"]) != identity(season):
            counts["auditSeasonMismatch"] += 1
            continue
        # Match the engine's IsRankedDrawConclusion, not just a null winner.
        if winner is None and kind not in ("agreed-draw", "rule-draw"):
            counts["invalidWithRewards" if rows or hold else "invalidAudited"] += 1
            continue
        if not rows and len(hold) == 1:
            h = hold[0]
            same = (identity(h["FirstAccountId"]), identity(h["SecondAccountId"])) == (first, second)
            same = same and identity(h["SeasonId"]) == identity(season) and winner is not None
            same = same and type(h["Winner"]) is int and h["Winner"] == winner
            counts["heldOnly" if same else "heldMismatch"] += 1
            continue
        if len(rows) != 2:
            counts["appliedWithoutPair"] += 1
            continue
        # Never supply the active season for old rows. Compare the paired
        # identities and results, but leave missing season evidence unresolved.
        missing = [not row.get("SeasonId") for row in rows]
        if any(missing) != all(missing) or (not any(missing) and any(
                identity(row["SeasonId"]) != identity(season) for row in rows)):
            counts["seasonMismatch"] += 1
            continue
        expected = {account: "draw" if winner is None else "win" if winner == seat else "loss"
                    for seat, account in enumerate((first, second))}
        actual = {identity(row["AccountId"]): row["Outcome"] for row in rows}
        wrong_draw = winner is None and any(row["Delta"] != 0 or row["Before"] != row["After"] for row in rows)
        if (wrong_draw or actual != expected or any(row["Won"] is not (row["Outcome"] == "win") for row in rows)
                or {row["AccountId"] for row in rows} != {entry["FirstAccountId"], entry["SecondAccountId"]}):
            counts["resultMismatch"] += 1
        elif hold:
            counts["pairAndHold"] += 1
        elif any(missing):
            counts["unboundSeasonPairs"] += 1
        else:
            counts["matchedPairs"] += 1
    missing = len((settled.keys() | held.keys()) - seen)
    issues = len(seen) - counts["matchedPairs"] - counts["invalidAudited"] + missing
    return dict(outbox=len(seen), settlementRows=sum(map(len, settled.values())),
                platformOnly=missing, categories=dict(counts), review=issues,
                status="review" if issues or not seen else "compared")


def plain(path, folder=False):
    st = path.lstat()
    require(not path.is_symlink() and not (getattr(st, "st_file_attributes", 0) & 1024), "link")
    require(stat.S_ISDIR(st.st_mode) if folder else stat.S_ISREG(st.st_mode) and st.st_nlink == 1, "file type")
    return st


def inside(path, parent):
    require(path.is_absolute() and path.is_relative_to(parent) and ".." not in path.parts, "unexpected location")
    for part in reversed(path.parents):
        plain(part, True)


def review(root, receipt, *, platform_schema=15):
    require(type(platform_schema) is int and platform_schema in (15, 16), "unsupported schema")
    inside(root, CACHE)
    inside(receipt, EVIDENCE)
    plain(root, True)
    require(plain(receipt).st_size <= 8192, "receipt size")
    manifest = json.loads(receipt.read_text(encoding="utf-8-sig"), object_pairs_hook=unique)
    require(re.fullmatch("[0-9a-f]{64}", manifest["source"]), "source digest")
    files = manifest["databases"]
    require(set(files) == NAMES == {p.name for p in root.iterdir()}, "expected isolated pair without WAL")
    stamps = {}
    for name, (size, digest) in files.items():
        path = root/name
        st = plain(path)
        require(type(size) is int and st.st_size == size and 0 < size <= 16*2**30, "size")
        with path.open("rb") as f:
            require(hashlib.file_digest(f, "sha256").hexdigest() == digest, "file digest")
        stamps[path] = (st.st_ino, st.st_mtime_ns, st.st_size)

    deadline = time.monotonic() + 300
    def db(name):
        conn = sqlite3.connect((root/name).as_uri() + "?mode=ro&immutable=1", uri=True)
        conn.set_progress_handler(lambda: int(time.monotonic() > deadline), 50000)
        conn.execute("pragma query_only=on")
        conn.execute("pragma trusted_schema=off")
        conn.execute("pragma temp_store=memory")
        return conn

    with closing(db("platform.db")) as p:
        schema, rev, business, digest = p.execute("""
            select schema_version,storage_revision,business_version,snapshot_sha256
            from platform_state where singleton_id=1""").fetchone()
        require(type(schema) is int and schema == platform_schema, "unsupported schema")
        require(p.execute("SELECT value FROM storage_meta WHERE key='schema_version' LIMIT 2").fetchall()
                == [(str(schema),)], "schema marker")
        split = schema == 16
        tables = p.execute("SELECT type FROM sqlite_schema WHERE lower(name)='platform_body'").fetchall()
        require(tables == ([("table",)] if split else []), "body layout")
        header = {column[1].lower() for column in p.execute("PRAGMA table_xinfo(platform_state)")}
        require(("snapshot_json" in header) != split, "header layout")
        if split:
            require(p.execute("SELECT rowid,singleton_id,typeof(snapshot_json) FROM platform_body LIMIT 2")
                    .fetchall() == [(1, 1, "text")], "body row")
        table = "platform_body" if split else "platform_state"
        with p.blobopen(table, "snapshot_json", 1, readonly=True) as blob:
            require(0 < len(blob) <= 512*2**20, "body limit")
            body = blob.read()
        require(hashlib.sha256(body).hexdigest() == digest, "body digest")
        state = json.loads(body, object_pairs_hook=unique)
        del body
        require(all(type(value) is int for value in (rev, business, state["Version"],
                    state.get("BusinessVersion", rev))) and state["Version"] == rev
                and state.get("BusinessVersion", rev) == business, "watermark")
    with closing(db("matches.db")) as m:
        result = reconcile(state, m.execute("""
            select o.match_id,o.payload_json,o.payload_hash,o.status,
                   m.match_id,m.season_id,m.account_0,m.account_1,m.winner
            from ranked_settlement_outbox o left join matches m on o.match_id=m.match_id"""))
    require({p.name for p in root.iterdir()} == NAMES, "pair changed")
    for path, old in stamps.items():
        st = plain(path)
        require(old == (st.st_ino, st.st_mtime_ns, st.st_size), "input changed")
    return result


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("restore", type=Path)
    parser.add_argument("receipt", type=Path)
    parser.add_argument("--platform-schema", type=int, choices=(15, 16), default=15)
    args = parser.parse_args()
    try:
        report = review(args.restore, args.receipt, platform_schema=args.platform_schema)
    except CheckFailed as err:
        raise SystemExit(f"Offline reconciliation incomplete ({err})") from None
    except Exception as err:
        raise SystemExit(f"Offline reconciliation incomplete ({type(err).__name__})") from None
    print(json.dumps(report, indent=2))
    if report["status"] != "compared":
        raise SystemExit(2)
