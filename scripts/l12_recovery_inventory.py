"""Read-only cross-volume inventory and retention simulation. No purge list.

Input rows are observations, never authorization. Verification here means
matching sidecars, not successful recovery. Keep existing local protections.
"""
from collections import defaultdict, Counter
from datetime import datetime, timedelta, timezone
from pathlib import Path
import argparse
import hashlib
import json
import re
import stat

NAME = re.compile(r"runtime-before-[0-9a-f]{12}-(\d{8}T\d{6}Z)\.tar\.gz")
SHA = re.compile("[a-f0-9]{64}")
LOCAL = timezone(timedelta(hours=8))
GIB = 2**30


def stamp(name):
    match = NAME.fullmatch(name)
    if not match:
        raise ValueError("unexpected snapshot name")
    return datetime.strptime(match[1], "%Y%m%dT%H%M%SZ").replace(tzinfo=timezone.utc)


def plain(path, directory=False):
    info = path.lstat()
    if ((getattr(info, "st_file_attributes", 0) & 1024)
            or not (stat.S_ISDIR if directory else stat.S_ISREG)(info.st_mode)
            or not directory and info.st_nlink != 1):
        raise ValueError("link, shared file or unexpected type")
    return info


def metadata(path):
    if plain(path).st_size > 1024**2:
        raise ValueError("oversized metadata")
    return path.read_bytes()


def server_inventory(volumes):
    """Read filenames and proof metadata, never open live databases or large archives."""
    rows = []
    for volume, root in volumes.items():
        for folder in (*reversed(root.parents), root):
            plain(folder, True)
        for path in root.glob("*.tar.gz"):
            stamp(path.name)
            before = plain(path)
            checksum = metadata(path.with_name(path.name+".sha256"))
            digest = checksum[:64].decode("ascii")
            if not SHA.fullmatch(digest):
                raise ValueError("invalid checksum line")
            proof = path.with_name(path.name+".proof.json")
            evidence = metadata(proof) if proof.exists() else None
            meta = json.loads(evidence) if evidence else {}
            after = plain(path)
            if (before.st_dev, before.st_ino, before.st_size, before.st_mtime_ns) != (
                    after.st_dev, after.st_ino, after.st_size, after.st_mtime_ns):
                raise ValueError("archive changed")
            rows.append(dict(volume=volume, name=path.name, bytes=before.st_size, digest=digest,
                             pinned=any((root/(path.name+suffix)).exists() for suffix in (".PINNED", ".pinned")),
                             proofDigest=hashlib.sha256(evidence).hexdigest() if evidence else None,
                             checksumBound=checksum == (digest+"  "+path.name+"\n").encode(),
                             verified=proof_matches(meta, digest)))
    return dict(observed=datetime.now(timezone.utc).isoformat(), rows=rows)


def proof_matches(proof, digest):
    return (type(proof.get("schema")) is int and proof["schema"] == 1 and proof.get("verified") is True
            and proof.get("backupSha256") == digest and proof.get("sqliteQuickCheck") == "ok"
            and proof.get("latestDatabaseAndWalEqualBackup") is True
            and proof.get("schemaAnchorsVerified") is True)


def cold_inventory(root):
    """One directory per group. Unknowns remain explicit and protected."""
    for folder in (*reversed(root.parents), root):
        plain(folder, True)
    rows = []
    unknown = 0
    for group in root.iterdir():
        try:
            plain(group, True)
            names = {p.name for p in group.iterdir()}
            registered = "nas-group.json" in names
            manifest = json.loads(metadata(group/"nas-group.json")) if registered else {}
            pinned = group.name.lower().startswith("pinned-") or (registered and manifest.get("pinned") is not False)
            pinned |= any(n.lower().endswith("pinned") for n in names)
            # Two legacy layouts wrap archives one level beneath a managed group.
            folders = [group]
            if registered:
                for child in group.iterdir():
                    if child.is_dir():
                        plain(child, True)
                        folders.append(child)
            archives = [p for folder in folders for p in folder.iterdir() if NAME.fullmatch(p.name)]
            if not archives:
                unknown += 1
                continue
            for archive in archives:
                name = archive.name
                size = plain(archive).st_size
                checksum = metadata(archive.with_name(name+".sha256"))
                evidence = metadata(archive.with_name(name+".proof.json"))
                proof = json.loads(evidence)
                digest = checksum[:64].decode("ascii")
                if not SHA.fullmatch(digest):
                    raise ValueError("bad checksum")
                rows.append(dict(volume="nas", name=name, digest=digest, bytes=size,
                                 registered=registered,
                                 proofDigest=hashlib.sha256(evidence).hexdigest(),
                                 pinned=pinned or any(p.name.lower().endswith("pinned")
                                                      for p in archive.parent.iterdir()),
                                 checksumBound=checksum == (digest+"  "+name+"\n").encode(),
                                 verified=proof_matches(proof, digest)))
        except (OSError, ValueError, TypeError, AttributeError):
            unknown += 1
    return rows, unknown


def rotation(points, unknown, gaps):
    """Do not let local-only snapshots consume NAS days or vice versa."""
    pools = {"production": set(), "test": set(), "nas": set()}
    days, weeks, months = set(), set(), set()
    actions = []
    for point in points:
        env, digest = point["environment"], point["digest"]
        date = datetime.fromisoformat(point["created"]).astimezone(LOCAL).date()
        observations = point["observations"]
        verified = {o["volume"] for o in observations if o.get("checksumBound") is True
                    and (env == "test" or o.get("verified") is True)}
        local = pools[env]
        if verified - {"nas"} and len(local) < 2:
            local.add(digest)
        if "nas" in verified:
            remote = pools["nas"]
            if len(remote) < 2:
                remote.add(digest)
            for periods, key, cap in ((days, date, 7), (weeks, date.isocalendar()[:2], 4),
                                      (months, (date.year, date.month), 3)):
                if len(periods) < cap and key not in periods:
                    periods.add(key)
                    remote.add(digest)
        for o in observations:
            volume = o["volume"]
            if volume not in verified or o.get("pinned") is not False or "incomplete" in point["reasons"]:
                action = "hold"
            elif volume == "nas":
                action = ("register-review" if o.get("registered") is not True else
                          "retain" if digest in pools["nas"] else "review-obligations")
            elif env == "test":
                action = "retain" if digest in local or gaps else "test-rotation-review"
            elif digest in local:
                action = "retain"
            elif unknown or "nas" not in verified:
                action = "copy-and-verify-first"
            else:
                action = "review-local-locks"
            actions.append(dict(volume=volume, name=o["name"], target=action, bytes=o["bytes"]))
    return dict(keep={k: sorted(v) for k, v in pools.items()}, actions=actions,
                missingLocal={k: max(0, 2-len(v)) for k, v in pools.items()},
                remove=False)


def review(rows, now, gaps=(), unknown=0):
    if now.utcoffset() is None:
        raise ValueError("explicit timezone required")
    points = defaultdict(list)
    names = {}
    logical = Counter()
    for row in rows:
        where = row["volume"]
        if where not in ("opt", "www", "nas", "test"):
            raise ValueError("unexpected volume")
        env = "test" if where == "test" else "production"
        name, digest, size = row["name"], row["digest"], row["bytes"]
        if stamp(name) > now or not SHA.fullmatch(digest) or type(size) is not int or size <= 0:
            raise ValueError("invalid observation")
        if names.setdefault((env, name), digest) != digest:
            raise ValueError("same name with conflicting hashes")
        group = points[env, digest]
        if group and group[0]["bytes"] != size:
            raise ValueError("inconsistent sizes")
        group.append(row)
        logical[where] += size
    slots = defaultdict(set)
    result = []
    remote = []
    for (env, digest), copies in sorted(points.items(),
            key=lambda item: min(stamp(r["name"]) for r in item[1]), reverse=True):
        instant = min(stamp(r["name"]) for r in copies)
        good = [r for r in copies if r.get("checksumBound") is True and
                (env == "test" or r.get("verified") is True)]
        reasons = set()
        if len(good) < len(copies):
            reasons.add("incomplete")
        if any(r.get("pinned") is not False for r in copies):
            reasons.add("pin-or-unknown")
        if any(r["volume"] == "nas" and r.get("registered") is not True for r in copies):
            reasons.add("observe-only")
        if len(copies) == 1:
            reasons.add("single-observed-copy")
        local = instant.astimezone(LOCAL)
        if good:
            buckets = [(env+"-latest", digest, 2)]
            if env == "production":
                buckets += [("day", local.date(), 7), ("week", local.isocalendar()[:2], 4),
                            ("month", (local.year, local.month), 3)]
                if any(r["volume"] == "nas" for r in good):
                    remote.append(instant)
            for key, period, limit in buckets:
                if len(slots[key]) < limit and period not in slots[key]:
                    slots[key].add(period)
                    reasons.add(key)
            for volume in {r["volume"] for r in good}:
                if len(slots[volume]) < 2:
                    slots[volume].add(digest)
                    reasons.add("local-two-"+volume)
        result.append(dict(environment=env, digest=digest, created=instant.isoformat(),
                           observations=copies, reasons=sorted(reasons), protected=True))
    missing = []
    for gap in gaps:
        stamp(gap["name"])
        if not SHA.fullmatch(gap["expected"]):
            raise ValueError("bad historical digest")
        if not any(r["volume"] == "test" and r["name"] == gap["name"]
                   and r["digest"] == gap["expected"] and r.get("checksumBound") is True for r in rows):
            missing.append(gap)
    age = (now - max(remote)).total_seconds()/3600 if remote else None
    used = logical["nas"]
    return dict(schema=1, mode="observation-only", observed=now.isoformat(), removalAuthorized=False,
                rotation=rotation(result, unknown, missing),
                logicalBytes=dict(logical), unknownNasGroups=unknown, missingTestArchives=missing,
                points=result, slotCounts={k: len(v) for k, v in slots.items()},
                nasAgeHours=round(age, 2) if age is not None else None,
                freshness=("unknown" if age is None else "overdue" if age >= 24 else
                           "warning" if age >= 18 else "recent"),
                capacity="review" if used >= 100*GIB else "warning" if used >= 80*GIB else "normal")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--server", action="store_true")
    parser.add_argument("observation", type=Path, nargs="?")
    parser.add_argument("cold", type=Path, nargs="?")
    parser.add_argument("--test-gaps", type=Path)
    args = parser.parse_args()
    if args.server:
        if args.observation or args.cold or args.test_gaps:
            parser.error("server mode uses the three fixed locations only")
        print(json.dumps(server_inventory({
            "opt": Path("/opt/legion12-deployment/runtime-backups"),
            "www": Path("/www/legion12/runtime-backups"),
            "test": Path("/opt/legion12-testrun-deployment/runtime-backups"),
        })))
        raise SystemExit
    if not args.observation or not args.cold:
        parser.error("need the server observation and formal NAS archive directory")
    observation = json.loads(args.observation.read_text(encoding="utf-8-sig"))
    server = observation["rows"]
    gaps = json.loads(args.test_gaps.read_text(encoding="utf-8-sig")) if args.test_gaps else []
    nas, unknown = cold_inventory(args.cold)
    result = review(server + nas, datetime.now(timezone.utc), gaps, unknown)
    result["serverObserved"] = observation.get("observed")
    print(json.dumps(result, indent=2))
