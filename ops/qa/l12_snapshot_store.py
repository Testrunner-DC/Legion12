"""Offline experiments. No network, live database, retention deletes or service control."""
import argparse
import hashlib
import json
import os
from contextlib import closing
from datetime import datetime
from pathlib import Path
import re
import sqlite3
import stat
import shutil
import tarfile
import time

DBS = ('platform.db', 'matches.db')
PART = 1024 * 1024


def require(ok, message):
    if not ok:
        raise ValueError(message)


def plain(path):
    info = path.lstat()
    require(stat.S_ISREG(info.st_mode) and not getattr(info, 'st_file_attributes', 0) & 1024,
            'nonregular file or reparse point')
    return path


def files(root):
    entries = {}
    for path in sorted(root.rglob('*')):
        require(not path.is_symlink() and not getattr(path.lstat(), 'st_file_attributes', 0) & 1024,
                'linked path')
        if not path.is_dir():
            entries[path.relative_to(root).as_posix()] = plain(path)
    require(all(name in entries for name in DBS), 'missing database')
    require(not any(n.endswith('-journal') and p.stat().st_size for n,p in entries.items()),
            'rollback journal needs review')
    return entries


def digest(file):
    with plain(file).open('rb') as stream:
        return hashlib.file_digest(stream, 'sha256').hexdigest()


def capture(root, objects, manifest):
    # Pre-copy is never a recovery point. Re-read all bytes, including new WALs,
    # at the offline boundary. Missing and truncated files are represented exactly.
    entries = files(root)
    records = {}
    added = reused = 0
    for name, path in entries.items():
        chunks = []
        sha = hashlib.sha256()
        with path.open('rb') as stream:
            while block := stream.read(PART):
                sha.update(block)
                key = hashlib.sha256(block).hexdigest()
                target = objects / key
                if target.exists():
                    require(digest(target) == key, 'corrupt prior block')
                    reused += len(block)
                else:
                    with target.open('xb') as out:
                        out.write(block)
                    require(digest(target) == key, 'object write failed')
                    added += len(block)
                chunks.append(key)
        records[name] = {'sha': sha.hexdigest(), 'blocks': chunks}
    require({n: digest(p) for n,p in files(root).items()} == {n:r['sha'] for n,r in records.items()},
            'source drift during finalization')
    with manifest.open('x', encoding='utf8') as stream:
        json.dump(records, stream, sort_keys=True)
    return dict(added=added, reused=reused, files=len(entries))


def restore(manifest, objects, dest):
    dest.mkdir()
    for name, record in json.loads(plain(manifest).read_text('utf8')).items():
        path = dest / name
        require(path.resolve().is_relative_to(dest.resolve()) and ':' not in name and
                '..' not in Path(name).parts and not Path(name).is_absolute(), 'unsafe member')
        path.parent.mkdir(parents=True, exist_ok=True)
        sha = hashlib.sha256()
        with path.open('xb') as stream:
            for key in record['blocks']:
                require(re.fullmatch('[0-9a-f]{64}', key), 'bad object name')
                block = plain(objects / key).read_bytes()
                require(hashlib.sha256(block).hexdigest() == key, 'corrupt block')
                stream.write(block)
                sha.update(block)
        require(sha.hexdigest() == record['sha'] == digest(path), 'restore mismatch')


def history_projection(db, output, before):
    # Read-only experiment on the restored copy. Leave all unknown, unresolved
    # and orphaned rows hot. Never consume this projection as an engine journal.
    cutoff = datetime.fromisoformat(before)
    require(cutoff.tzinfo is not None, 'explicit UTC offset required')
    tables = {}
    with closing(sqlite3.connect(db.as_uri() + '?mode=ro', uri=True)) as con:
        con.execute('PRAGMA query_only=ON')
        con.execute('BEGIN')
        cols = {c[1] for c in con.execute('pragma table_info(matches)')}
        require({'match_id','ended_utc','final_hash','error'} <= cols, 'matches schema')
        cold = set()
        for match, ended in con.execute("""SELECT match_id, ended_utc FROM matches
              WHERE ended_utc IS NOT NULL AND length(final_hash)>0 AND coalesce(error,'')=''"""):
            try:
                stamp = datetime.fromisoformat(ended)
            except (TypeError, ValueError):
                continue
            if stamp.tzinfo and stamp < cutoff and match:
                cold.add(match)
        for table, in con.execute("SELECT name FROM sqlite_schema WHERE type='table' ORDER BY name"):
            if not re.fullmatch(r'[a-zA-Z_][a-zA-Z_0-9]*', table):
                continue
            fields = [c[1] for c in con.execute(f'PRAGMA table_info("{table}")')]
            if 'match_id' not in fields:
                continue
            index = fields.index('match_id')
            # Partition complete rows into sidecar SQLite databases, no application triggers.
            tables[table] = [0, 0]
            for slot, out in enumerate(output):
                out.execute(f'CREATE TABLE "{table}" (' + ','.join('"'+f.replace('"','""')+'"' for f in fields)+')')
            sql = f'INSERT INTO "{table}" VALUES (' + ','.join('?' for _ in fields)+')'
            checks = [hashlib.sha256(),hashlib.sha256()]
            for row in con.execute(f'SELECT * FROM "{table}"'):
                slot = int(row[index] in cold)
                output[slot].execute(sql, row)
                tables[table][slot] += 1
                checks[slot].update(repr(row).encode('utf8')+b'\n')
            for slot, out in enumerate(output):
                out.commit()
                reread = hashlib.sha256()
                for row in out.execute(f'SELECT * FROM "{table}"'):
                    reread.update(repr(row).encode('utf8')+b'\n')
                require(reread.digest()==checks[slot].digest(), 'projection drift')
    return dict(coldMatches=len(cold), tablesHotCold=tables)


def trial(base, final, dest, before):
    require(not dest.resolve().is_relative_to(base.resolve()) and not dest.resolve().is_relative_to(final.resolve()),
            'destination inside source')
    needed = sum(p.stat().st_size for p in files(base).values()) + 6 * sum(p.stat().st_size for p in files(final).values())
    require(shutil.disk_usage(dest.parent).free > needed, 'insufficient experiment capacity')
    dest.mkdir()
    objects = dest/'objects'
    objects.mkdir()
    initial = capture(base, objects, dest/'preview.json')
    delta = capture(final, objects, dest/'final.json')
    copy = dest/'restored'
    restore(dest/'final.json', objects, copy)
    committed = {n:digest(p) for n,p in files(final).items()}
    require(committed == {n:digest(p) for n,p in files(copy).items()}, 'restored tree differs')
    for name in DBS:
        with closing(sqlite3.connect((copy/name).as_uri()+'?mode=ro', uri=True)) as con:
            require(con.execute('pragma quick_check(1)').fetchall()==[('ok',)], 'sqlite quick check')
    with closing(sqlite3.connect(dest/'hot.db')) as hot, closing(sqlite3.connect(dest/'cold.db')) as cold:
        partition = history_projection(copy/'matches.db', [hot,cold], before)
    require(committed == {n:digest(p) for n,p in files(final).items()}, 'source changed')
    return dict(precopy=initial,delta=delta,restored=True,projection=partition,
                hotBytes=(dest/'hot.db').stat().st_size,coldBytes=(dest/'cold.db').stat().st_size)


def inventory(root, keep, protected):
    # Offer only complete, verified triples for a separate NAS copy/verify workflow.
    rx = re.compile(r'(runtime-before-[a-f0-9]{12}-[0-9]{8}T[0-9]{6}Z\.tar\.gz)(?:\.sha256|\.proof\.json)?')
    names = {m[1] for path in root.iterdir() if (m:=rx.fullmatch(path.name))}
    rows = []
    valid = 0
    cutoff = None
    for name in sorted(names, key=lambda n: (n[-23:], n), reverse=True):
        row = dict(name=name, reason='incomplete')
        try:
            stamp = name[-23:-7]
            datetime.strptime(stamp, '%Y%m%dT%H%M%SZ')
            archive = plain(root / name)
            checksum = plain(root / (name+'.sha256')).read_bytes()
            document = plain(root / (name+'.proof.json')).read_bytes()
            key = checksum.decode('ascii').split()
            proof = json.loads(document.decode('utf8'))
            require(len(key)==2 and key[1]==name and isinstance(proof,dict) and proof.get('verified') is True
                    and proof.get('schemaAnchorsVerified') is True and type(proof.get('databases')) is int
                    and proof['databases']==2 and proof.get('latestDatabaseAndWalEqualBackup') is True
                    and proof.get('sqliteQuickCheck')=='ok' and type(proof.get('persistentFactMutations')) is int
                    and proof['persistentFactMutations']==0 and proof.get('checkpointOrRepairPerformed') is False
                    and key[0]==proof.get('backupSha256')==digest(archive),'unverified')
            # Bind all three files to the reviewed selection without rereading the archive.
            identity = [key[0], hashlib.sha256(checksum).hexdigest(), hashlib.sha256(document).hexdigest()]
            group_bytes = archive.stat().st_size + len(checksum) + len(document)
            valid += 1
            if valid == max(2, keep):
                cutoff = stamp
            # A second commit in the cutoff second cannot be ordered by its hash.
            reason = 'recent' if cutoff is None or stamp == cutoff else 'copy-review'
            if name in protected or os.path.lexists(root / (name+'.pinned')):
                reason = 'protected'
            row.update(reason=reason, groupBytes=group_bytes,
                       groupSha256=hashlib.sha256(''.join(identity).encode('ascii')).hexdigest())
        except (ValueError, OSError):
            pass
        rows.append(row)
    return rows


def compression(source, dest):
    result = []
    for level in (6,1):
        archive = dest / ('codec-%d.tar.gz' % level)
        start = time.perf_counter()
        with tarfile.open(archive, 'x:gz', compresslevel=level) as out:
            out.add(source,arcname='.')
        elapsed = time.perf_counter()-start
        with tarfile.open(archive,'r:gz') as check:
            rebuilt = {m.name.removeprefix('./'):hashlib.file_digest(check.extractfile(m),'sha256').hexdigest()
                       for m in check if m.isfile()}
        require(rebuilt == {n:digest(p) for n,p in files(source).items()}, 'codec mismatch')
        result.append(dict(level=level,seconds=round(elapsed,4),bytes=archive.stat().st_size))
    return result


if __name__=='__main__':
    ap=argparse.ArgumentParser()
    ap.add_argument('mode',choices=('trial','inventory'))
    ap.add_argument('source',type=Path)
    ap.add_argument('--preview',type=Path)
    ap.add_argument('--output',type=Path)
    ap.add_argument('--cutoff')
    ap.add_argument('--keep',type=int,default=2)
    ap.add_argument('--protect',action='append',default=[])
    args=ap.parse_args()
    if args.mode=='inventory':
        print(json.dumps(inventory(args.source,args.keep,args.protect)))
    else:
        result=trial(args.preview,args.source,args.output,args.cutoff)
        result['compression']=compression(args.source,args.output)
        print(json.dumps(result))
