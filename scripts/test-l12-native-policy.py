"""Portable syntax and actual worker policy checks; never claims NTFS coverage."""
import ast,importlib.util,pathlib,sys,copy
repo=pathlib.Path(__file__).resolve().parent
for relative in ('lib/l12-native-copies.py','lib/l12_native_policy.py','test-l12-native-copies.py',pathlib.Path(__file__).name):
    ast.parse((repo/relative).read_text(encoding='utf-8'),filename=relative)
spec=importlib.util.spec_from_file_location('native_policy',repo/'lib/l12_native_policy.py');m=importlib.util.module_from_spec(spec);spec.loader.exec_module(m)
policy={'schema':1,'rule':'STORE-02H','enabled':True,'minimumAgeHours':24,'maxRoundBytes':21474836480,'includeWindows':False}
m.validate_policy(policy)
count=1
for field,value in [('enabled',False),('minimumAgeHours',168),('maxRoundBytes',21474836481),('includeWindows',True),('schema',True)]:
    try:m.validate_policy({**policy,field:value})
    except ValueError:count+=1
    else:raise AssertionError(field)
m.validate_native_relative(('server','runtimes','linux-x64','native','libe_sqlite3.so'));count+=1
for parts in [('runtimes','win-x64','native','libe_sqlite3.so'),('obj','runtimes','linux-x64','native','libe_sqlite3.so'),('..','runtimes','linux-x64','native','libe_sqlite3.so'),('runtimes','linux-x64','native','first-party.so'),('artifacts','runtimes','osx','native','libSkiaSharp.dylib')]:
    try:m.validate_native_relative(parts)
    except ValueError:count+=1
    else:raise AssertionError(parts)
index={'schema':1,'bytes':10,'files':[{'target':'D:/fixture.bin','master':'D:/master.bin','bytes':10,'targetIdentity':[1,2,10,1,1,1],'sha256':'A'*64}],'masters':{'D:/master.bin':{'bytes':10,'identity':[1,3,10,1,1,1],'sha256':'A'*64}}}
m.validate_index(index);count+=1
for mode in ('negative','bool','underclaim','overcap','duplicate'):
    v=copy.deepcopy(index)
    if mode=='negative':v['files'][0]['bytes']=v['bytes']=-1
    if mode=='bool':v['files'][0]['bytes']=v['bytes']=True
    if mode=='underclaim':v['files'][0]['bytes']=v['bytes']=1
    if mode=='overcap':v['bytes']=21474836481
    if mode=='duplicate':v['files']*=2;v['bytes']=20
    try:m.validate_index(v)
    except ValueError:count+=1
    else:raise AssertionError(mode)
# Original F025 uses Measure-Object's integral JSON float at the top only.
v=copy.deepcopy(index);v['bytes']=10.0;m.validate_index(v);count+=1
v=copy.deepcopy(index);original_size=16355793600
v['bytes']=float(original_size);v['files'][0]['bytes']=original_size
v['files'][0]['targetIdentity'][2]=original_size
v['masters']['D:/master.bin']['bytes']=original_size
v['masters']['D:/master.bin']['identity'][2]=original_size
m.validate_index(v);count+=1
for bad_total in (10.5,float('nan'),float('inf'),-float('inf'),21474836481.0,True,9.0):
    v=copy.deepcopy(index);v['bytes']=bad_total
    try:m.validate_index(v)
    except ValueError:count+=1
    else:raise AssertionError(('invalid total',bad_total))
for field in ('row','master','identity'):
    v=copy.deepcopy(index);v['bytes']=10.0
    if field=='row':v['files'][0]['bytes']=10.0
    if field=='master':v['masters']['D:/master.bin']['bytes']=10.0
    if field=='identity':v['files'][0]['targetIdentity'][2]=10.0
    try:m.validate_index(v)
    except ValueError:count+=1
    else:raise AssertionError(('noninteger file representation',field))
print(f'STORE-02H portable syntax/policy: {count} passed; NTFS behavior not run by this check')
