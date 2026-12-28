"""Bounded NAS survey for STORE-03D/E. Never promote a historical copy to a recovery point.

Only the active project NAS is accepted by the CLI. No archive contents, environment
inference, ownership changes, expiry or deletion. All reports are local evidence.
"""
import json
import re
import stat
from collections import Counter
from datetime import datetime, timezone
from pathlib import Path

from l12_recovery_inventory import NAME, metadata, plain, proof_matches, stamp

POLICY = Path("D:/GPT/Legion12/artifacts/nas-storage/active-policy.json")
CURRENT = "formal-server-backups"
LAYOUT = re.compile(r"(?:formal-server(?:-backups)?|production-backups|server-backups|"
                    r"(?:prod-runtime-backups|test-runtime-snapshots)-[0-9]{8}|"
                    r"server-offload-[0-9]{8}(?:-runtime-retired)?)")


def active_root():
    policy = json.loads(metadata(POLICY).decode("utf-8-sig"))
    raw = policy.get("destinationRoot")
    if (type(policy.get("schema")) is not int or policy["schema"] != 1 or policy.get("status") != "active"
            or not isinstance(raw, str) or not re.fullmatch(
                r"\\\\[^\\?./:]+\\[^\\/:]+(?:\\[^\\/:]+)*\\Legion12-ColdStorage", raw)
            or any(part in (".", "..") for part in raw.split("\\"))):
        raise ValueError("active project NAS required")
    return Path(raw)


def read_copy(path, names, size):
    stamp(path.name)
    row = {"bytes": size, "name": path.name, "protected": True, "proof": "missing"}
    checksum = path.name + ".sha256"
    if checksum in names:
        raw = metadata(path.with_name(checksum))
        match = re.fullmatch(rb"([0-9a-f]{64})  " + re.escape(path.name.encode("ascii")) + rb"\n", raw)
        if match:
            row["digest"] = match[1].decode("ascii")
    proof = path.name + ".proof.json"
    if proof in names:
        data = json.loads(metadata(path.with_name(proof)))
        if not isinstance(data, dict):
            raise ValueError("invalid proof")
        if data.get("verified") is False:
            row["proof"] = "failed"
            if data.get("failedStage") == "sqlite_matches" and data.get("reasonCode") == "TIME_BUDGET_EXCEEDED":
                row["proof"] = "matches-check-timeout"
        elif "digest" in row and proof_matches(data, row["digest"]):
            row["proof"] = "metadata-match"
        else:
            row["proof"] = "incomplete"
    return row


def survey(root):
    if not root.is_absolute() or ".." in root.parts:
        raise ValueError("absolute NAS path required")
    for parent in (*reversed(root.parents), root):
        plain(parent, True)
    copies = []
    unexamined = []
    dirs = 0

    def visit(folder, depth):
        nonlocal dirs
        plain(folder, True)
        dirs += 1
        if dirs > 256:
            raise ValueError("directory budget exceeded")
        names = set()
        for child in folder.iterdir():
            names.add(child.name)
            if len(names) > 512:
                raise ValueError("group budget exceeded")
        for name in sorted(names):
            path = folder / name
            info = path.lstat()
            if stat.S_ISLNK(info.st_mode) or getattr(info, "st_file_attributes", 0) & 1024:
                raise ValueError("linked NAS entry")
            if stat.S_ISDIR(info.st_mode):
                if depth < 5:
                    visit(path, depth + 1)
                else:
                    unexamined.append(path.relative_to(root).as_posix())
            elif NAME.fullmatch(name):
                before = plain(path)
                row = read_copy(path, names, before.st_size)
                after = plain(path)
                if (before.st_size <= 0 or (before.st_dev, before.st_ino, before.st_size, before.st_mtime_ns)
                        != (after.st_dev, after.st_ino, after.st_size, after.st_mtime_ns)):
                    raise ValueError("empty or changed archive")
                row["folder"] = folder.relative_to(root).as_posix()
                copies.append(row)

    for base in sorted(root.iterdir()):
        if LAYOUT.fullmatch(base.name):
            visit(base, 0)
    if not any(row["folder"].split("/")[0] == CURRENT for row in copies):
        raise ValueError("current archive scope missing")
    # A sidecar match is only a lead for an independent full read. No budget
    # credit and no collapse of multiple copies in the same failure domain.
    matches = Counter((r["name"], r["bytes"], r["digest"]) for r in copies if "digest" in r)
    return dict(schema=1, observed=datetime.now(timezone.utc).isoformat(),
                mode="observe-standard-names-only", removalAuthorized=False,
                logicalBytes=sum(r["bytes"] for r in copies),
                outsideCurrentBytes=sum(r["bytes"] for r in copies if r["folder"].split("/")[0] != CURRENT),
                proofCounts=dict(Counter(r["proof"] for r in copies)),
                unbound=sum("digest" not in r for r in copies),
                repeatedSidecarGroups=sum(n > 1 for n in matches.values()),
                unexamined=unexamined, directories=dirs, copies=copies)


if __name__ == "__main__":
    print(json.dumps(survey(active_root()), indent=2))
