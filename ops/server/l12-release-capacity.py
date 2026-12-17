"""Read-only /opt measurements. Run on stdin, with no install, recovery or cleanup."""
import json
import os
from pathlib import Path
import re
import shutil
import stat
import sys


def metadata(path, directory=False):
    try:
        entry = path.lstat()
    except FileNotFoundError:
        return None
    expected = stat.S_ISDIR if directory else stat.S_ISREG
    if not expected(entry.st_mode) or getattr(entry, 'st_file_attributes', 0) & 1024:
        raise ValueError('unexpected capacity input type')
    return entry


def snapshot_counts(directory):
    # No database, tarball or sidecar contents are opened. Even an unpaired
    # archive counts towards the peak, exactly as it does in prepare_storage_paths.
    count = largest = total = 0
    paired = pinned = partial = 0
    if metadata(directory, directory=True):
        for path in directory.iterdir():
            name = path.name
            if not name.startswith('runtime-before-'):
                continue
            if name.endswith('.partial'):
                partial += 1
            if not name.endswith('.tar.gz'):
                continue
            size = metadata(path).st_size
            count += 1
            largest = max(largest, size)
            total += size
            if metadata(directory / (name + '.sha256')) and metadata(directory / (name + '.proof.json')):
                paired += 1
            if os.path.lexists(directory / (name + '.pinned')):
                pinned += 1
    return dict(archiveCount=count, archiveBytes=total,
                largestBytes=largest, sidecarSets=paired,
                pinnedMarkers=pinned, partialFiles=partial)


def measure(root, stage, commit, card_hash):
    if not re.fullmatch('[a-f0-9]{40}', commit) or not (
        (stage == 'before-build' and card_hash == '-') or
        (stage == 'before-hold' and re.fullmatch('[a-f0-9]{64}', card_hash))
    ):
        raise ValueError('unbound capacity request')
    opt = root / 'opt'
    deployment = opt / 'legion12-deployment'
    if metadata(opt, directory=True) is None:
        raise ValueError('missing production root')
    metadata(deployment, directory=True)
    runtime = metadata(opt / 'legion12-runtime', directory=True)
    counts = snapshot_counts(deployment / 'runtime-backups')
    cached = False
    staged = 0
    if stage == 'before-hold':
        static = opt / 'legion12-static'
        metadata(static, directory=True)
        metadata(static / 'card-assets', directory=True)
        cached = metadata(static / 'card-assets' / card_hash, directory=True) is not None
        # The outer command has already checked the retained release SHA.
        incoming = deployment / 'incoming'
        metadata(incoming, directory=True)
        if not cached:
            prior = metadata(incoming / ('l12-card-assets-' + card_hash + '.tar.gz'))
            if prior:
                # A residual file is already included in df. Do not count it
                # again as new growth. Never assume any bytes will be reclaimed.
                staged = min(prior.st_size, prior.st_blocks * 512) if hasattr(prior, 'st_blocks') else prior.st_size
    return dict(schema=1, stage=stage, commit=commit, cardHash=card_hash,
                freeBytes=shutil.disk_usage(root).free, runtimePresent=runtime is not None,
                cardCached=cached, stagedCardBytes=staged, **counts)


if __name__ == '__main__':
    print(json.dumps(measure(Path('/'), *sys.argv[1:]), separators=(',', ':')))
