"""Collect numeric sizes for the production admin overview, without reading payloads."""
import json
import os
from pathlib import Path
import stat
import sys
import tempfile
import time

ROOTS = {
    "OptReleases": "/opt/legion12-releases",
    "WwwReleases": "/www/legion12/releases",
    "OptBackups": "/opt/legion12-deployment/runtime-backups",
    "WwwBackups": "/www/legion12/runtime-backups",
}
OUTPUT = Path("/run/legion12-storage")


def measure(root, budget=200000, timeout=12):
    """Use descriptor-relative no-follow walks. One failed read invalidates that root."""
    end = time.monotonic() + timeout
    flags = os.O_RDONLY | os.O_DIRECTORY | os.O_NOFOLLOW | os.O_CLOEXEC

    def walk(directory, depth):
        nonlocal budget
        if depth > 32:
            raise ValueError("excessive nesting")
        total = 0
        start = os.fstat(directory)
        with os.scandir(directory) as entries:
            for entry in entries:
                budget -= 1
                if budget < 0 or time.monotonic() >= end:
                    raise TimeoutError()
                info = entry.stat(follow_symlinks=False)
                if stat.S_ISREG(info.st_mode):
                    total += info.st_size
                elif stat.S_ISDIR(info.st_mode):
                    child = os.open(entry.name, flags, dir_fd=directory)
                    try:
                        if not os.path.samestat(info, os.fstat(child)) or info.st_dev != start.st_dev:
                            raise ValueError("changed or mounted child")
                        total += walk(child, depth + 1)
                    finally:
                        os.close(child)
                elif not stat.S_ISLNK(info.st_mode):
                    raise ValueError("unknown file type")
        if os.fstat(directory).st_mtime_ns != start.st_mtime_ns:
            raise ValueError("directory changed")
        return total

    folder = os.open("/", flags)
    try:
        for part in Path(root).parts[1:]:
            following = os.open(part, flags, dir_fd=folder)
            os.close(folder)
            folder = following
        return walk(folder, 0)
    finally:
        os.close(folder)


def snapshot():
    result = {"Schema": 1, "Observed": int(time.time())}
    for key, root in ROOTS.items():
        try:
            result[key] = measure(root)
        except (OSError, ValueError):
            result[key] = None
    return result


def publish(data):
    info = OUTPUT.lstat()
    if not stat.S_ISDIR(info.st_mode) or info.st_uid or info.st_mode & 0o022 or OUTPUT.resolve() != OUTPUT:
        raise ValueError("unsafe counter directory")
    with tempfile.NamedTemporaryFile(dir=OUTPUT, delete=False) as out:
        temp = Path(out.name)
        try:
            out.write(data)
            out.flush()
            os.fchmod(out.fileno(), 0o644)
            os.replace(temp, OUTPUT / "sizes.json")
        finally:
            temp.unlink(missing_ok=True)


if __name__ == "__main__":
    if sys.argv[1:] not in ([], ["--publish"]):
        raise SystemExit("usage: l12_storage_counters.py [--publish]")
    data = json.dumps(snapshot(), separators=(",", ":")).encode("ascii")
    if len(sys.argv) == 1:
        print(data.decode("ascii"))
    else:
        publish(data)
