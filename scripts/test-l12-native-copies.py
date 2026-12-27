"""Small real Win32 fixtures only; invoked by test-l12-native-copies.ps1."""
import argparse,ctypes,hashlib,importlib.util,json,os,subprocess,sys,time,uuid
from pathlib import Path

p=argparse.ArgumentParser();p.add_argument('--worker',required=True);p.add_argument('--root',required=True);p.add_argument('--evidence',required=True);a=p.parse_args()
sys.path.insert(0,str(Path(a.worker).parent))
spec=importlib.util.spec_from_file_location('native_worker',a.worker);m=importlib.util.module_from_spec(spec);spec.loader.exec_module(m)
ROOT=Path(a.root);OUT=Path(a.evidence)
if ROOT!=m.CACHE/'native-copies-fixtures' or not OUT.is_relative_to(m.ART):raise RuntimeError('fixture/evidence scope')
m.plain(ROOT);m.plain(OUT)
m.K.SetFileTime.argtypes=[m.W.HANDLE,ctypes.POINTER(m.W.FILETIME),ctypes.c_void_p,ctypes.POINTER(m.W.FILETIME)];m.K.SetFileTime.restype=m.W.BOOL
results=[]
def age(path):
    h=m.openwin(path,0x100,3,flags=0x2200000)
    ticks=int((time.time()-3*86400+11644473600)*10**7);ft=m.W.FILETIME(ticks&0xffffffff,ticks>>32)
    try:
        if not m.K.SetFileTime(h,ctypes.byref(ft),None,ctypes.byref(ft)):raise ctypes.WinError(ctypes.get_last_error())
    finally:m.K.CloseHandle(h)
class Fixture:
    def __init__(self,name):
        self.root=ROOT/('native-fixture-'+uuid.uuid4().hex)
        self.bin=self.root/'build/bin';self.target=self.bin/'runtimes/linux-x64/native/libe_sqlite3.so'
        self.master=self.root/'nuget/packages/fake/1.0.0/runtimes/linux-x64/native/libe_sqlite3.so'
        self.target.parent.mkdir(parents=True);self.master.parent.mkdir(parents=True)
        self.content=(b'synthetic-native-only-'+name.encode())*300
        self.target.write_bytes(self.content);self.master.write_bytes(self.content)
        self.keep=self.bin/'GrandUMIServer.dll';self.keep.write_bytes(b'first-party-keep')
        self.win=self.bin/'runtimes/win-x64/native/e_sqlite3.dll';self.win.parent.mkdir(parents=True);self.win.write_bytes(b'windows-keep')
        self.obj=self.bin/'obj/untouched.pdb';self.obj.parent.mkdir();self.obj.write_bytes(b'obj-keep')
        self.data=self.root/'untouched.db';self.data.write_bytes(b'not-real-player-data')
    def freeze(self):
        for path in sorted(self.root.rglob('*'),key=lambda q:len(q.parts),reverse=True):age(path)
        sha=hashlib.sha256(self.content).hexdigest().upper()
        self.doc={'schema':1,'files':[{'target':str(self.target),'bin':str(self.bin),'master':str(self.master),'sha256':sha,'bytes':len(self.content),'targetIdentity':m.sig(self.target),'buildVersions':[]}],'masters':{str(self.master):{'path':str(self.master),'identity':m.sig(self.master),'sha256':sha,'bytes':len(self.content)}},'bytes':len(self.content)}
        self.save_index()
    def save_index(self):
        self.index=self.root/'index.json';self.index.write_text(json.dumps(self.doc),encoding='utf-8')
        self.sha=hashlib.sha256(self.index.read_bytes()).hexdigest().upper()
    def run(self,restore=False,sha=None,extra=(),guard_extra=None):
        guard=self.root/('guard-'+uuid.uuid4().hex+'.json')
        g={'indexSha256':self.sha,'bin':str(self.bin),'blocked':False,'at':time.time()}
        g.update(guard_extra or {});guard.write_text(json.dumps(g))
        log=OUT/('case-'+uuid.uuid4().hex+'.jsonl');self.last_log=log
        cmd=[sys.executable,'-B',a.worker,'--index',str(self.index),'--sha',sha or self.sha,'--bin',str(self.bin),'--log',str(log),'--guard',str(guard),'--fixture-root',str(self.root),'--restore' if restore else '--apply',*extra]
        return subprocess.run(cmd,capture_output=True,text=True,encoding='utf-8',timeout=30,creationflags=subprocess.CREATE_NO_WINDOW)
    def preserved(self):
        assert self.keep.read_bytes()==b'first-party-keep'
        assert self.win.read_bytes()==b'windows-keep'
        assert self.obj.read_bytes()==b'obj-keep'
        assert self.data.read_bytes()==b'not-real-player-data'
        assert self.master.read_bytes()==self.content
def case(name,action):
    try:action();results.append({'case':name,'passed':True})
    except BaseException as e:
        results.append({'case':name,'passed':False,'error':repr(e)})
        (OUT/'native-worker-tests.json').write_text(json.dumps({'results':results},indent=2))
        raise
def actual_restore():
    f=Fixture('valid');f.freeze();r=f.run();assert r.returncode==0,r.stdout+r.stderr
    assert not f.target.exists();f.preserved()
    events=[json.loads(line)['event'] for line in f.last_log.read_text().splitlines()]
    assert events==['session','intent','removed','complete']
    r=f.run(restore=True);assert r.returncode==0,r.stdout+r.stderr
    assert f.target.read_bytes()==f.content
    assert 'restored' in [json.loads(line)['event'] for line in f.last_log.read_text().splitlines()]
    r=f.run(restore=True);assert r.returncode!=0 and f.target.read_bytes()==f.content
    f.preserved();assert not (f.bin.parent/'.l12-native-retirement.lock').exists()
case('actual-delete-restore-no-overwrite',actual_restore)
def rejected(name):
    f=Fixture(name)
    if name=='hardlink':os.link(f.target,f.root/'other-link')
    if name=='windows-rid':
        dest=f.bin/'runtimes/win-x64/native/libe_sqlite3.so';f.target.rename(dest);f.target=dest
    if name=='obj-bypass':
        dest=f.bin/'obj/runtimes/linux-x64/native/libe_sqlite3.so';dest.parent.mkdir(parents=True);f.target.rename(dest);f.target=dest
    if name=='path-escape':
        dest=f.root/'outside/runtimes/linux-x64/native/libe_sqlite3.so';dest.parent.mkdir(parents=True);f.target.rename(dest);f.target=dest
    if name=='obj-base':
        (f.root/'build').rename(f.root/'OBJ')
        f.bin=f.root/'OBJ/bin';f.target=f.bin/'runtimes/linux-x64/native/libe_sqlite3.so'
        f.keep=f.bin/'GrandUMIServer.dll';f.obj=f.bin/'obj/untouched.pdb'
    f.freeze()
    if name in {'size-underclaim','negative-bytes','bool-bytes'}:
        f.doc['files'][0]['bytes']={'size-underclaim':1,'negative-bytes':-1,'bool-bytes':True}[name]
        f.doc['bytes']=f.doc['files'][0]['bytes'];f.save_index()
    if name=='target-change':f.target.write_bytes(b'z'*len(f.content));age(f.target)
    if name=='master-change':f.master.write_bytes(b'y'*len(f.content));age(f.master)
    lock=m.Held(f.target) if name=='locked' else None
    if name=='recent':f.target.write_bytes(f.content)
    try:r=f.run(sha='0'*64 if name=='index-change' else None,guard_extra={'at':time.time()-121} if name=='stale-guard' else None)
    finally:
        if lock:lock.close()
    assert r.returncode!=0,(name,r.stdout,r.stderr)
    assert f.target.exists();assert not (f.bin.parent/'.l12-native-retirement.lock').exists()
    assert f.keep.read_bytes()==b'first-party-keep' and f.obj.read_bytes()==b'obj-keep'
for name in ('target-change','master-change','index-change','hardlink','windows-rid','locked','path-escape','obj-bypass','obj-base','recent','stale-guard','size-underclaim','negative-bytes','bool-bytes'):
    case(name,lambda name=name:rejected(name))
def interrupted():
    f=Fixture('interrupted');f.freeze();r=f.run(extra=['--interrupt-after-intent'])
    assert r.returncode!=0 and f.target.exists()
    lease=f.bin.parent/'.l12-native-retirement.lock';assert lease.exists()
    # The issued deletion intent owns the lease even though this fixture stops
    # immediately before erase. Restore may recover only this same-index lease.
    f.target.unlink()
    r=f.run(restore=True);assert r.returncode==0,r.stdout+r.stderr
    assert not lease.exists() and f.target.read_bytes()==f.content;f.preserved()
case('interruption-keeps-lease-and-restores',interrupted)
def foreign_lease():
    f=Fixture('foreign');f.freeze();f.target.unlink()
    lease=f.bin.parent/'.l12-native-retirement.lock';lease.write_text(json.dumps({'kind':'native-retirement','index':'0'*64,'bin':str(f.bin)}))
    r=f.run(restore=True);assert r.returncode!=0 and lease.exists() and not f.target.exists()
case('foreign-interrupted-lease-preserved',foreign_lease)
def fixture_escape():
    f=Fixture('fixture-escape');f.freeze()
    # A replacement --fixture-root still has to be an exact, UUID-named child.
    r=f.run(extra=['--fixture-root',str(f.root.parent)])
    assert r.returncode!=0 and f.target.exists()
case('fixture-root-escape',fixture_escape)
report={'passed':len(results),'scope':'synthetic Win32 handles only; no production Apply policy installed','results':results}
(OUT/'native-worker-tests.json').write_text(json.dumps(report,ensure_ascii=False,indent=2))
print(json.dumps({'passed':len(results),'evidence':str(OUT/'native-worker-tests.json')}))
