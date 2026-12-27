"""Portable STORE-02H policy and target-shape checks; no filesystem effects."""
import math
NATIVE_NAMES=frozenset({"libSkiaSharp.so","libSkiaSharp.dylib","libSkiaSharp.a","libe_sqlite3.so","libe_sqlite3.dylib"})
def validate_policy(value):
    expected={"schema":1,"rule":"STORE-02H","enabled":True,"minimumAgeHours":24,"maxRoundBytes":20*1024**3,"includeWindows":False}
    if any(type(value.get(k)) is not type(v) or value[k]!=v for k,v in expected.items()):
        raise ValueError('inactive STORE-02H policy')
def validate_native_relative(parts):
    denied={"obj","q","artifacts","temp","tmp","t","test-temp","test-evidence","data","nuget","node_modules",".git"}
    if (any(p.lower() in denied or p in {"..",""} for p in parts) or len(parts)<4
        or parts[-4]!="runtimes" or parts[-2]!="native"
        or not parts[-3].startswith(("linux","osx","android","maccatalyst"))
        or parts[-1] not in NATIVE_NAMES):raise ValueError('native RID/target scope')
def validate_index(value):
    files=value.get('files');total=value.get('bytes')
    if (type(value.get('schema')) is not int or value['schema']!=1
        or type(total) not in (int,float) or not 0<=total<=20*1024**3
        or (type(total) is float and (not math.isfinite(total) or not total.is_integer()))
        or not isinstance(files,list) or len(files)>10000):raise ValueError('index budget/schema')
    seen=set();summed=0
    for row in files:
        size=row.get('bytes');master=value['masters'][row['master']]
        identity=row.get('targetIdentity');source=master.get('identity')
        if (type(size) is not int or size<0 or type(master.get('bytes')) is not int
            or master['bytes']!=size or not isinstance(identity,list) or len(identity)!=6
            or not isinstance(source,list) or len(source)!=6
            or any(type(n) is not int or n<0 for n in identity+source)
            or identity[2]!=size or source[2]!=size or identity[5]!=1
            or row['sha256']!=master['sha256']):raise ValueError('index file size/identity binding')
        path=row['target'].replace('/','\\').casefold()
        if path in seen:raise ValueError('duplicate index target')
        seen.add(path);summed+=size
    if summed!=total:raise ValueError('index byte sum')
