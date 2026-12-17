"""Synthetic fixtures only. Use via Invoke-L12ReleaseStorage.ps1 -Mode Test."""
import json
import os
from pathlib import Path
import shutil
import sqlite3
import sys
import tempfile
import unittest
from contextlib import closing

sys.path.insert(0, str(Path(__file__).resolve().parents[1]/'ops'/'qa'))
import l12_snapshot_store as store


class Snapshots(unittest.TestCase):
    def setUp(self):
        self.box = tempfile.TemporaryDirectory(dir=sys.argv[1])
        self.addCleanup(self.box.cleanup)
        self.root = Path(self.box.name).resolve()
        self.first = self.root/'first'
        self.last = self.root/'last'
        self.first.mkdir()
        with closing(sqlite3.connect(self.first/'platform.db')) as db:
            db.execute('CREATE TABLE settings (n INTEGER)')
        with closing(sqlite3.connect(self.first/'matches.db')) as db:
            db.executescript("""
                CREATE TABLE matches(match_id TEXT PRIMARY KEY,ended_utc TEXT,final_hash TEXT,error TEXT);
                CREATE TABLE match_events(match_id TEXT,payload BLOB);
                INSERT INTO matches VALUES ('old','2026-05-01T10:00:00Z','abc',NULL),
                ('new','2026-12-01T10:00:00Z','b',NULL),('active',NULL,NULL,NULL),
                ('invalid','bad timestamp','a',NULL),('error','2025-05-01T10:00:00Z','b','error');
                INSERT INTO match_events VALUES ('old',x'1234'),('active',x'45'),('orphan',x'78');
            """)
        (self.first/'gone').write_bytes(b'old')
        shutil.copytree(self.first,self.last)
        (self.last/'gone').unlink()

    def test_incremental_live_wal_and_partition(self):
        with closing(sqlite3.connect(self.last/'matches.db')) as db:
            db.execute('pragma journal_mode=wal')
            db.execute('insert into match_events values (?,?)',('old',b'from WAL'))
            db.commit()
            self.assertTrue((self.last/'matches.db-wal').stat().st_size)
            receipt=store.trial(self.first,self.last,self.root/'work','2026-11-01T00:00:00Z')
        self.assertEqual(receipt['projection']['tablesHotCold'],{'matches':[4,1],'match_events':[2,2]})
        self.assertFalse((self.root/'work/restored/gone').exists())
        self.assertGreater(receipt['delta']['reused'],0)

    def test_tamper_and_traversal(self):
        obj=self.root/'objects'
        obj.mkdir()
        m=self.root/'final.json'
        store.capture(self.last,obj,m)
        next(obj.iterdir()).write_bytes(b'corruption')
        with self.assertRaises(ValueError):
            store.restore(m,obj,self.root/'target')
        m.write_text('{"../outside":{}}')
        with self.assertRaises(ValueError):
            store.restore(m,obj,self.root/'bad')
        self.assertFalse((self.root/'outside').exists())

    def make_groups(self):
        for i in range(1,7):
            path=self.first/('runtime-before-abcdef123456-2026120%dT120000Z.tar.gz'%i)
            path.write_bytes(b'sample')
            key=store.digest(path)
            Path(str(path)+'.sha256').write_text(key+'  '+path.name)
            proof=dict(verified=True,schemaAnchorsVerified=True,databases=2,sqliteQuickCheck='ok',
                       latestDatabaseAndWalEqualBackup=True,persistentFactMutations=0,
                       checkpointOrRepairPerformed=False,backupSha256=key)
            Path(str(path)+'.proof.json').write_text(json.dumps(proof))
            if i==6:
                path.write_bytes(b'wrong checksum')
            if i==1:
                Path(str(path)+'.pinned').touch()
            if i==2:
                protected=path.name
        return protected

    def test_retention(self):
        protected = self.make_groups()
        self.assertEqual([row['reason'] for row in store.inventory(self.first,2,[protected])],
                         ['incomplete','recent','recent','copy-review','protected','protected'])

    def test_equal_second_at_retention_boundary(self):
        self.make_groups()
        fourth = next(self.first.glob('*20261204*.tar.gz'))
        other = fourth.name.replace('abcdef','bbbbbb')
        for suffix in ('', '.sha256', '.proof.json'):
            raw = Path(str(fourth)+suffix).read_bytes()
            (self.first/(other+suffix)).write_bytes(raw.replace(fourth.name.encode(), other.encode()))
        rows = store.inventory(self.first, 2, [])
        self.assertEqual(['incomplete', 'recent', 'recent', 'recent', 'copy-review'],
                         [r['reason'] for r in rows[:5]])

    def test_staged_group_is_bound_to_both_sidecars(self):
        name = self.make_groups()
        def inspect():
            return next(r for r in store.inventory(self.first, 2, []) if r['name']==name)
        first = inspect()
        self.assertEqual(first['groupBytes'], sum(f.stat().st_size for f in self.first.glob(name+'*')))
        proof = self.first/(name+'.proof.json')
        proof.write_bytes(proof.read_bytes()+b' ')
        second = inspect()
        self.assertEqual(second['reason'], 'copy-review')
        self.assertNotEqual(first['groupSha256'], second['groupSha256'])
        checksum = self.first/(name+'.sha256')
        checksum.write_bytes(checksum.read_bytes().replace(b'  ', b' \t'))
        third = inspect()
        self.assertEqual(third['groupBytes'], second['groupBytes'])
        self.assertNotEqual(second['groupSha256'], third['groupSha256'])
        self.assertEqual(third['reason'], 'copy-review')

    def test_wrong_proof_type_and_invalid_calendar_date_stay_incomplete(self):
        name = self.make_groups()
        proof = self.first/(name+'.proof.json')
        earlier = proof.read_bytes()
        proof.write_text(json.dumps(dict(json.loads(earlier), persistentFactMutations=False)))
        invalid = name.replace('20261202','20261232')
        (self.first/invalid).write_bytes((self.first/name).read_bytes())
        (self.first/(invalid+'.proof.json')).write_bytes(earlier)
        (self.first/(invalid+'.sha256')).write_text(store.digest(self.first/name)+'  '+invalid)
        checks = [r for r in store.inventory(self.first, 2, []) if r['name'] in (name,invalid)]
        self.assertEqual([{'name':n,'reason':'incomplete'} for n in (invalid,name)], checks)

    def test_reuse_and_compression(self):
        common=os.urandom(512*1024)+b'event '*87381+b'xx'
        (self.first/'sample').write_bytes(common*8)
        (self.last/'sample').write_bytes(common*7+b'updated')
        receipt=store.trial(self.first,self.last,self.root/'work','2026-11-01T00:00:00Z')
        self.assertGreaterEqual(receipt['delta']['reused'],7*1024*1024)
        receipt['gzip']=store.compression(self.last,self.root)
        print(json.dumps(receipt))


if __name__=='__main__':
    unittest.main(argv=[sys.argv[0]],verbosity=2)
