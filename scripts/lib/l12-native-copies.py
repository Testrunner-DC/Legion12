"""STORE-02H: Windows handle proofs, durable intents and create-new restore.
The PowerShell controller owns live version/receipt/process protection.
"""
import os,sys,json,time,hashlib,ctypes,msvcrt,argparse,uuid,shutil
from pathlib import Path
from ctypes import wintypes as W
from l12_native_policy import validate_policy,validate_native_relative,validate_index
K=ctypes.WinDLL("kernel32",use_last_error=True)
K.CreateFileW.argtypes=[W.LPCWSTR,W.DWORD,W.DWORD,ctypes.c_void_p,W.DWORD,W.DWORD,W.HANDLE];K.CreateFileW.restype=W.HANDLE
K.CloseHandle.argtypes=[W.HANDLE];K.CloseHandle.restype=W.BOOL
class INFO(ctypes.Structure):
    _fields_=[("attrs",W.DWORD),("creation",W.FILETIME),("access",W.FILETIME),("write",W.FILETIME),("volume",W.DWORD),("sizeHigh",W.DWORD),("sizeLow",W.DWORD),("links",W.DWORD),("indexHigh",W.DWORD),("indexLow",W.DWORD)]
K.GetFileInformationByHandle.argtypes=[W.HANDLE,ctypes.POINTER(INFO)];K.GetFileInformationByHandle.restype=W.BOOL
class DISP(ctypes.Structure):_fields_=[("DeleteFile",ctypes.c_ubyte)]
K.SetFileInformationByHandle.argtypes=[W.HANDLE,ctypes.c_int,ctypes.c_void_p,W.DWORD];K.SetFileInformationByHandle.restype=W.BOOL
INVALID=ctypes.c_void_p(-1).value
CACHE=Path("D:/GPT/Legion12/cache/primary");MASTER=CACHE/"nuget/packages";ART=Path("D:/GPT/Legion12/artifacts")
NAMES={"libSkiaSharp.so","libSkiaSharp.dylib","libSkiaSharp.a","libe_sqlite3.so","libe_sqlite3.dylib"}
STATE=ART/"local-retirement/native-copies"
POLICY=STATE/"active-policy.json"
def fail(s):raise RuntimeError(s)
def sig(p):
    s=p.stat();return [s.st_dev,s.st_ino,s.st_size,s.st_mtime_ns,s.st_ctime_ns,s.st_nlink]
def plain(p):
    if not p.is_absolute() or ".." in p.parts or any(":" in x for x in p.parts[1:]):fail("unsafe path")
    for x in (p,*p.parents):
        if x.exists() and x.stat(follow_symlinks=False).st_file_attributes&1024:fail("linked path")
def openwin(p,access,share,disposition=3,flags=0x200000):
    h=K.CreateFileW(str(p),access,share,None,disposition,flags,None)
    if h==INVALID:raise ctypes.WinError(ctypes.get_last_error())
    return h
class Held:
    def __init__(self,p,delete=False,new=False):
        self.path=p;self.fd=None;self.h=openwin(p,0x80000000|(0x40000000 if new else 0)|(0x10000 if delete else 0),1,1 if new else 3)
        try:
            info=INFO()
            if not K.GetFileInformationByHandle(self.h,ctypes.byref(info)):raise ctypes.WinError(ctypes.get_last_error())
            if info.attrs&0x400 or info.attrs&0x10:fail("nonregular handle")
            self.readonly=bool(info.attrs&1)
            self.created=(((info.creation.dwHighDateTime<<32)|info.creation.dwLowDateTime)-116444736000000000)*100
            self.fd=msvcrt.open_osfhandle(self.h,os.O_BINARY|(os.O_RDWR if new else os.O_RDONLY))
        except:
            K.CloseHandle(self.h);raise
    def identity(self):
        s=os.fstat(self.fd);return [s.st_dev,s.st_ino,s.st_size,s.st_mtime_ns,self.created,s.st_nlink]
    def sha(self):
        os.lseek(self.fd,0,os.SEEK_SET);h=hashlib.sha256()
        while b:=os.read(self.fd,1048576):h.update(b)
        return h.hexdigest().upper()
    def erase(self):
        d=DISP(1)
        if not K.SetFileInformationByHandle(self.h,4,ctypes.byref(d),ctypes.sizeof(d)):raise ctypes.WinError(ctypes.get_last_error())
        self.close()
    def close(self):
        if self.fd is not None:os.close(self.fd);self.fd=None;self.h=None
    def __enter__(self):return self
    def __exit__(self,*unused):self.close()
def check_policy():
    plain(POLICY)
    with Held(POLICY) as h:
        if h.identity()[2]>65536:fail("policy size")
        p=json.loads(os.read(h.fd,65536).decode("utf-8-sig"))
    validate_policy(p)
def native_scope(target,base,source,master_root):
    plain(target);plain(source)
    rel=target.relative_to(base).parts
    validate_native_relative(rel)
    if not source.is_relative_to(master_root) or source.name!=target.name:fail("master scope")
def freeze_preview(config,out):
    plain(config);plain(out.parent)
    if not out.is_relative_to(STATE/"indexes") or out.exists():fail("preview output scope")
    cfg=json.loads(config.read_text(encoding="utf-8-sig"))
    sources={};masters={};files=[];held=[];total=0
    for family in ("skiasharp.nativeassets.win32","skiasharp.nativeassets.linux.nodependencies","skiasharp.nativeassets.macos","sqlitepclraw.lib.e_sqlite3"):
        directory=MASTER/family
        if not directory.exists():continue
        plain(directory)
        for cur,ds,fs in os.walk(directory,followlinks=False):
            ds[:]=[d for d in ds if not (Path(cur)/d).stat(follow_symlinks=False).st_file_attributes&1024]
            for name in fs:
                source=Path(cur)/name
                if name not in NAMES:continue
                plain(source)
                with Held(source) as h:ident=h.identity();sha=h.sha()
                rel=source.relative_to(MASTER).parts
                sources[(name,ident[2],sha)]=str(source)
                masters[str(source)]={"path":str(source),"identity":ident,"sha256":sha,"bytes":ident[2],"package":rel[0],"version":rel[1],"rid":rel[-3]}
    for item in cfg["candidates"]:
        base=Path(item["bin"])
        try:
            plain(base)
            if not base.is_relative_to(CACHE) or base.name!="bin":fail("bin scope")
            found=[];newest=0
            for cur,ds,fs in os.walk(base,followlinks=False):
                for name in [".",*ds,*fs]:
                    target=Path(cur) if name=="." else Path(cur)/name
                    s=target.stat(follow_symlinks=False)
                    if s.st_file_attributes&1024:fail("linked bin entry")
                    newest=max(newest,s.st_mtime,s.st_ctime)
                    if target.is_file() and name in NAMES:found.append(target)
            if newest>=time.time()-86400:fail("recent bin")
            group=[]
            for target in found:
                try:native_scope(target,base,MASTER/target.name,MASTER)
                except (RuntimeError,ValueError):continue
                with Held(target) as h:
                    ident=h.identity()
                    if ident[-1]!=1:fail("hardlinked target")
                    sha=h.sha()
                source=sources.get((target.name,ident[2],sha))
                if source is None:continue
                group.append({"target":str(target),"targetIdentity":ident,"bin":str(base),"buildVersions":item["versions"],"master":source,"sha256":sha,"bytes":ident[2]})
            amount=sum(r["bytes"] for r in group)
            if total+amount>20*1024**3:fail("round budget")
            files.extend(group);total+=amount
        except (OSError,RuntimeError,ValueError) as error:held.append({"bin":str(base),"reason":str(error)})
    used={r["master"] for r in files}
    plan={"schema":1,"kind":"native-copy-retirement-proposal","minimumAgeHours":24,"includeWindows":False,"at":time.time(),"files":files,"masters":{s:masters[s] for s in sorted(used)},"bytes":total,"held":held,"protection":cfg["protection"]}
    with out.open("x",encoding="utf-8") as f:
        json.dump(plan,f,ensure_ascii=False,indent=2);f.flush();os.fsync(f.fileno())
    print(json.dumps({"index":str(out),"sha256":hashlib.sha256(out.read_bytes()).hexdigest().upper(),"files":len(files),"bins":len({r["bin"] for r in files}),"logicalBytes":total,"held":held}))
def main():
    ap=argparse.ArgumentParser();ap.add_argument("--index");ap.add_argument("--sha");ap.add_argument("--bin");ap.add_argument("--log");ap.add_argument("--apply",action="store_true");ap.add_argument("--restore",action="store_true");ap.add_argument("--guard");ap.add_argument("--fixture-root");ap.add_argument("--preview-config");ap.add_argument("--output");ap.add_argument("--interrupt-after-intent",action="store_true")
    a=ap.parse_args()
    if a.preview_config:
        if a.apply or a.restore or a.fixture_root:fail("preview mode")
        return freeze_preview(Path(a.preview_config),Path(a.output))
    if not all((a.index,a.sha,a.bin,a.log,a.guard)):fail("missing worker arguments")
    if a.apply and a.restore:fail("conflicting modes")
    idx=Path(a.index);plain(idx);raw=idx.read_bytes()
    if hashlib.sha256(raw).hexdigest().upper()!=a.sha.upper():fail("index digest mismatch")
    p=json.loads(raw.decode("utf-8-sig"));base=Path(a.bin);plain(base);root=CACHE;masterRoot=MASTER
    validate_index(p)
    if a.fixture_root:
        root=Path(a.fixture_root);plain(root)
        if root.parent!=CACHE/"native-copies-fixtures" or not root.name.startswith("native-fixture-") or len(root.name)!=47:fail("fixture scope")
        masterRoot=root/"nuget/packages"
    elif a.apply:
        check_policy()
        if not idx.is_relative_to(STATE/"indexes"):fail("unregistered index")
    if a.interrupt_after_intent and not a.fixture_root:fail("fixture interruption only")
    if not base.is_relative_to(root) or base.name!="bin" or any(x.casefold() in {"obj","data","nuget","q","release","artifacts","temp","tmp","test-temp","test-evidence","t","node_modules","tools","dependencies",".git"} for x in base.relative_to(root).parts[:-1]):fail("bin scope")
    if len(p["files"])>10000 or sum(f["bytes"] for f in p["files"])!=p["bytes"] or p["bytes"]>20*1024**3:fail("budget")
    rows=[f for f in p["files"] if Path(f["bin"])==base]
    if not rows:fail("empty group")
    guard=json.loads(Path(a.guard).read_text(encoding="utf-8-sig"))
    if guard.get("indexSha256","").upper()!=a.sha.upper() or Path(guard["bin"])!=base or guard.get("blocked") is not False or not 0<=time.time()-guard["at"]<=120:fail("stale or blocked guard")
    if a.restore and "restoreTargets" in guard:
        requested=set(guard["restoreTargets"])
        if not requested or not requested.issubset({r["target"] for r in rows}):fail("restore selection")
        rows=[r for r in rows if r["target"] in requested]
    log=Path(a.log);plain(log.parent)
    if not log.is_relative_to(ART) or log.exists():fail("log scope")
    locks=[];held=[];lease=None;removed=0;total=0;completed=False;deletionStarted=False;fp=None;created=[]
    def event(obj):
        obj["at"]=time.time();fp.write(json.dumps(obj,ensure_ascii=False)+"\n");fp.flush();os.fsync(fp.fileno())
    try:
        # Deny ancestor renames, but allow unrelated writes inside these directories.
        dirs=set()
        for path in [log.parent,base,*[Path(r["target"]).parent for r in rows],*[Path(r["master"]).parent for r in rows]]:
            for d in (path,*path.parents):dirs.add(d)
        for d in sorted(dirs,key=lambda x:len(x.parts)):
            plain(d);h=openwin(d,0x80,3,flags=0x2200000)
            info=INFO()
            if not K.GetFileInformationByHandle(h,ctypes.byref(info)) or info.attrs&0x400 or not info.attrs&0x10:
                K.CloseHandle(h);fail("directory handle")
            locks.append(h)
        for d in (base,*base.parents):
            if d==root:break
            for q in d.iterdir():
                n=q.name.lower().lstrip(".")
                if a.restore and q==base.parent/".l12-native-retirement.lock":continue
                if n in {"git","keep","inuse","in_use","pinned","owner.json"} or n.startswith(("failed","failure","lease","active")) or n.endswith((".lock",".lease",".pid")):fail("protected or leased")
        lock_path=base.parent/".l12-native-retirement.lock"
        if a.restore and lock_path.exists():
            candidate=Held(lock_path,delete=True)
            try:
                prior=json.loads(os.read(candidate.fd,65536))
                if prior.get("kind")!="native-retirement" or prior.get("index","").upper()!=a.sha.upper() or Path(prior["bin"])!=base:fail("foreign interrupted lease")
                lease=candidate
            except BaseException:
                candidate.close();raise
        else:
            lease=Held(lock_path,delete=True,new=True)
            os.write(lease.fd,json.dumps({"kind":"native-retirement","pid":os.getpid(),"index":a.sha,"bin":str(base)}).encode());os.fsync(lease.fd)
        newest=0
        for cur,ds,fs in os.walk(base,followlinks=False):
            for n in [".",*ds,*fs]:
                q=Path(cur) if n=="." else Path(cur)/n;s=q.stat(follow_symlinks=False)
                if s.st_file_attributes&1024:fail("linked bin entry")
                if n.endswith((".db",".db-wal",".db-shm",".sqlite",".sqlite3",".private",".key",".pem")):fail("data in bin")
                newest=max(newest,s.st_mtime,s.st_ctime)
        if not a.restore and newest>=time.time()-86400:fail("recent bin")
        if not a.fixture_root:
            deps=list(base.rglob("*.deps.json"))
            if not deps:fail("unclassified runtime")
            for dep in deps:
                if dep.stat().st_size>2*1024**2:fail("large runtime metadata")
                d=json.loads(dep.read_text(encoding="utf-8-sig"));rt=d.get("runtimeTarget",{}).get("name","")
                if not rt or ("/" in rt and not rt.split("/")[-1].startswith("win-")):fail("non-windows runtime")
            for dll in base.rglob("GrandUMIServer.dll"):
                plain(dll);h=Held(dll);held.append(h)
        masterHandles={}
        pairs=[]
        for r in rows:
            target=Path(r["target"]);source=Path(r["master"]);native_scope(target,base,source,masterRoot)
            m=p["masters"][str(source)]
            if r["sha256"]!=m["sha256"] or r["bytes"]!=m["bytes"]:fail("master binding")
            if str(source) not in masterHandles:
                h=Held(source);held.append(h)
                if h.identity()!=m["identity"] or h.identity()[2]!=r["bytes"] or h.sha()!=m["sha256"]:fail("master identity or SHA changed")
                masterHandles[str(source)]=h
            if a.restore:
                if target.exists():fail("restore refuses existing target")
                t=None
            else:
                t=Held(target,delete=True);held.append(t)
                if t.readonly or t.identity()!=r["targetIdentity"] or t.identity()[2]!=r["bytes"] or t.identity()[-1]!=1 or t.sha()!=r["sha256"]:fail("target identity or SHA changed")
            pairs.append((r,t))
        # Every member is fully validated and locked before any deletion.
        if time.time()-guard["at"]>120:fail("guard expired during validation")
        if a.restore and shutil.disk_usage(base).free<sum(r["bytes"] for r,t in pairs)+256*1024**2:fail("restore capacity plus 256 MiB")
        fp=log.open("x",encoding="utf-8")
        event({"event":"session","index":a.sha,"bin":str(base),"apply":a.apply,"files":len(pairs)})
        for r,t in pairs:
            if a.restore:
                event({"event":"restore-intent","target":r["target"],"master":r["master"],"sha256":r["sha256"],"bytes":r["bytes"]})
                deletionStarted=True
                target=Held(Path(r["target"]),delete=True,new=True);held.append(target);created.append(target)
                source=masterHandles[r["master"]];os.lseek(source.fd,0,os.SEEK_SET)
                while chunk:=os.read(source.fd,1048576):
                    view=memoryview(chunk)
                    while view:view=view[os.write(target.fd,view):]
                os.fsync(target.fd)
                if target.sha()!=r["sha256"] or target.identity()[2]!=r["bytes"]:fail("restored bytes mismatch")
                target.close();created.remove(target);removed+=1;total+=r["bytes"]
                event({"event":"restored","target":r["target"],"bytes":r["bytes"],"sha256":r["sha256"]})
            if a.apply:
                event({"event":"intent","target":r["target"],"master":r["master"],"sha256":r["sha256"],"bytes":r["bytes"],"identity":r["targetIdentity"]})
                deletionStarted=True
                if a.interrupt_after_intent:raise KeyboardInterrupt("synthetic interruption before erase")
                t.erase();removed+=1;total+=r["bytes"]
                if Path(r["target"]).exists():fail("target still visible")
                event({"event":"removed","target":r["target"],"bytes":r["bytes"]})
        event({"event":"complete","removed":0 if a.restore else removed,"restored":removed if a.restore else 0,"logicalBytes":total})
        completed=True
        print(json.dumps({"status":"complete","bin":str(base),"removed":0 if a.restore else removed,"restored":removed if a.restore else 0,"logicalBytes":total,"log":str(log)}))
    finally:
        if fp:fp.close()
        for h in created:
            if h.fd is not None:h.erase()
        for h in reversed(held):h.close()
        if lease:
            if completed or not deletionStarted:lease.erase()
            else:lease.close() # An interrupted partial group stays protected.
        for h in reversed(locks):K.CloseHandle(h)
if __name__=="__main__":
    try:main()
    except Exception as e:
        print(json.dumps({"status":"blocked","error":str(e)}));sys.exit(2)
