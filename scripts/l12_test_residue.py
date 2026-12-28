"""Read-only test residue triage. Writes JSON to stdout, never approves removal.

Repeat --releases for verification-evidence roots with commit/run/test-storage.
Each --batches parent also checks its immediate batch directories for
verification-evidence and release/verification-evidence.
No database, log, TRX or private test payload is opened.
"""
import argparse
from collections import Counter, defaultdict
from datetime import datetime, timezone
import json
from pathlib import Path
import re
import stat
import time

RUN = re.compile(r"test-[a-f0-9]{32}")


def plain(path, directory=True):
    info = path.lstat()
    if (getattr(info, "st_file_attributes", 0) & 1024 or
            not (stat.S_ISDIR if directory else stat.S_ISREG)(info.st_mode)):
        raise ValueError("link or special entry")
    return info


def guard(path):
    if not path.is_absolute() or ".." in path.parts:
        raise ValueError("absolute physical path required")
    for folder in (*reversed(path.parents), path):
        plain(folder)


def size(directory):
    stack = [directory]
    newest = total = data = linked = 0
    while stack:
        folder = stack.pop()
        newest = max(newest, plain(folder).st_mtime)
        for item in folder.iterdir():
            if stat.S_ISDIR(item.lstat().st_mode):
                plain(item)
                stack.append(item)
                continue
            info = plain(item, False)
            newest = max(newest, info.st_mtime)
            total += info.st_size
            if info.st_nlink != 1:
                linked += info.st_size
            if item.name.lower().endswith((".db", ".db-wal", ".db-shm")):
                data += info.st_size
    return dict(logicalBytes=total, databaseBytes=data, linkedBytes=linked), newest


def receipt(folder, entry):
    plain(folder)
    path = folder / "receipt.json"
    info = plain(path, False)
    if info.st_nlink != 1 or info.st_size > 65536:
        raise ValueError("invalid receipt")
    record = json.loads(path.read_text(encoding="utf-8-sig"))
    if (record["schema"] != 1 or record["runId"] != entry.name
            or Path(record["temporaryPath"]) != entry):
        raise ValueError("wrong binding")
    state = record["status"]
    if state not in ("started", "retained", "passed-cleanup-pending", "success"):
        raise ValueError("unknown state")
    stage = record.get("failureStage")
    if stage not in ("process", "proof", "ownership", "cleanup", "finalize", "proof-path"):
        stage = "unspecified"
    if (stage == "unspecified" and state == "retained" and
            type(record.get("exitCode")) is int and record["exitCode"] != 0):
        stage = "nonzero-exit"
    counters = record.get("counters")
    complete = (isinstance(counters, dict)
                and all(type(counters.get(k)) is int
                        for k in ("total", "passed", "executed", "failed", "skipped"))
                and counters["total"] == counters["passed"] == counters["executed"] > 0
                and counters["failed"] == counters["skipped"] == 0)
    zero_exit = type(record.get("exitCode")) is int and record["exitCode"] == 0
    if state in ("success", "passed-cleanup-pending") and not (zero_exit and complete):
        raise ValueError("unproven test completion")
    if (state == "retained" and stage == "unspecified" and zero_exit
            and counters is not None and not complete):
        stage = "incomplete-counters"
    return state, stage, max(info.st_mtime, folder.stat().st_mtime)


def collect_proofs(runs, evidence, releases, batches):
    proofs = defaultdict(dict)
    roots = set()

    def directory(path):
        # Optional discovery must not follow a junction even for an existence check.
        try:
            info = path.lstat()
        except FileNotFoundError:
            return False
        if stat.S_ISLNK(info.st_mode) or getattr(info, "st_file_attributes", 0) & 1024:
            raise ValueError("linked evidence directory")
        return stat.S_ISDIR(info.st_mode)

    def add(folder, source):
        plain(folder)
        for path in folder.iterdir():
            if path.name in runs:
                proofs[path.name].setdefault(path, source)

    def add_release(root):
        if root in roots:
            return
        guard(root)
        roots.add(root)
        for commit in root.iterdir():
            if not re.fullmatch("[a-f0-9]{40}", commit.name):
                continue
            plain(commit)
            for run in commit.iterdir():
                if not directory(run):
                    continue
                folder = run / "test-storage"
                if directory(folder):
                    add(folder, "release")

    add(evidence, "direct")
    # Keep the original single-Path API alongside the repeatable CLI option.
    for root in ((releases,) if isinstance(releases, Path) else releases or ()):
        add_release(root)
    for parent in batches:
        guard(parent)
        for batch in parent.iterdir():
            info = batch.lstat()
            if not stat.S_ISDIR(info.st_mode) or getattr(info, "st_file_attributes", 0) & 1024:
                continue
            for name in ("test-evidence", "test-storage"):
                folder = batch / name
                if directory(folder):
                    add(folder, "batch")
            # Limit discovery to these two layouts. Never recurse into build output.
            for base in (batch, batch / "release"):
                if base != batch and not directory(base):
                    continue
                root = base / "verification-evidence"
                if directory(root):
                    add_release(root)
    return proofs


def inventory(temporary, evidence, releases=None, now=None, batches=()):
    now = time.time() if now is None else now
    guard(temporary)
    guard(evidence)
    runs = {p.name: p for p in temporary.iterdir()}
    proofs = collect_proofs(runs, evidence, releases, batches)
    rows = []
    counts, sizes = Counter(), Counter()
    for name, folder in sorted(runs.items()):
        valid = RUN.fullmatch(name) is not None
        row = dict(runId=name if valid else None, state="unclassified",
                   followup="protect", protected=True)
        try:
            if not valid:
                raise ValueError("unknown run")
            values, modified = size(folder)
            row.update(values)
            count = len(proofs[name])
            if count != 1:
                row["state"] = "missing" if not count else "ambiguous"
                row["followup"] = "trace-owner"
            else:
                proof, source = next(iter(proofs[name].items()))
                state, stage, changed = receipt(proof, folder)
                row.update(state=state, stage=stage, source=source)
                age = (now - max(changed, modified)) / 3600
                row["inactiveHours"] = int(max(age, 0))
                if state == "success":
                    row["followup"] = "investigate-reuse"
                elif age >= 168:
                    row["followup"] = "manual-review"
                elif age >= 24:
                    row["followup"] = "notify-owner"
        except (OSError, ValueError, TypeError, KeyError):
            row.update(state="unsafe", followup="protect")
        rows.append(row)
        counts[row["state"]] += 1
        sizes[row["state"]] += row.get("logicalBytes", 0)
    return dict(observed=datetime.fromtimestamp(now, timezone.utc).isoformat(),
                counts=counts, logicalBytes=sizes, rows=rows, removalAuthorized=False)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("temporary", type=Path)
    parser.add_argument("evidence", type=Path)
    parser.add_argument("--releases", type=Path, action="append", default=[])
    parser.add_argument("--batches", type=Path, action="append", default=[])
    print(json.dumps(inventory(**vars(parser.parse_args())), indent=2))
