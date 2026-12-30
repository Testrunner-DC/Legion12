#requires -Version 7.4
<#
.SYNOPSIS
  正式服 runtime 快照的冷存转存与退役助手（例行处理使用 -Mode Reclaim -AllEligible，执行时追加 -Apply）。
.DESCRIPTION
  Inventory 只读列出 /opt/legion12-deployment/runtime-backups 的分类结果。
  Reclaim 在 -Apply 时：选定「不在最近两组、未 PINNED、未被失败回执引用、三件套齐全」的旧快照，
  scp 下载到 D 盘暂存，本地核对 SHA256 与归档可读性，复制到 NAS 冷存目录并复核 SHA，
  在部署锁内重新验证时间顺序、证据、保护引用与哈希后，写入服务器 <archive>.cold-verified.json 回执，然后只移除服务器上的压缩包本体
  （.sha256、.proof.json 与退役回执保留）。不带 -Apply 时只输出计划，不传输、不写入、不删除。

  服务器端 deploy-l12-release.sh 的部署后收口规则只承认该回执：最近 KeepGroups 组、
  当前快照、PINNED 与失败证据引用的快照留在服务器；其余须有回执才退役。
#>
[CmdletBinding()]
param(
    [ValidateSet('Inventory','Reclaim')][string]$Mode = 'Inventory',
    [string]$Server = 'root@legion-12.com',
    [ValidateRange(2, 20)][int]$KeepGroups = 2,
    [ValidateRange(1, 5)][int]$MaxGroups = 1,
    [string]$ColdRoot = '',
    [string]$StagingRoot = 'D:/GPT/Legion12/artifacts/runtime-backup-retirement',
    [string]$OutputDirectory = 'D:/GPT/Legion12/artifacts/runtime-backup-retirement/receipts',
    [switch]$Apply,
    [switch]$AllEligible
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

if ($AllEligible -and ($Mode -ne 'Reclaim' -or $PSBoundParameters.ContainsKey('MaxGroups'))) {
    throw 'AllEligible 只用于 Reclaim，不能与 MaxGroups 同时使用'
}

$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
. (Join-Path $PSScriptRoot 'L12GeneratedStorage.ps1')
. (Join-Path $PSScriptRoot 'L12DeployTarget.ps1')

$sshOptions = @(Resolve-L12SshOptions -RepositoryRoot $repo -RemoteServer $Server)
$inventoryPy = @'
import base64, datetime, hashlib, json, os, re, stat, sys
from pathlib import Path

root = Path('/opt/legion12-deployment/runtime-backups')
deployment = root.parent
rx = re.compile(r'runtime-before-[0-9a-f]{12}-([0-9]{8}T[0-9]{6}Z)[.]tar[.]gz')

def check(ok):
    if not ok:
        raise ValueError('snapshot protection check failed')

def exists(p):
    try:
        p.lstat()
    except FileNotFoundError:
        return False
    return True

def plain(p):
    s = p.lstat()
    check(stat.S_ISREG(s.st_mode) and s.st_nlink == 1 and p.resolve() == p)
    return s

def read(p):
    check(plain(p).st_size <= 1024 * 1024)
    return p.read_bytes()

def sha(data):
    return hashlib.sha256(data).hexdigest()

def inventory():
    check(root.resolve() == root and root.is_dir())
    archives, refs, stamps = [], set(), set()
    missing = []
    for d in (deployment/'failures', deployment/'reconciled-failures'):
        if not exists(d):
            missing.append(d.name)
            continue
        check(d.is_dir() and d.resolve() == d)
        for f in d.iterdir():
            text = read(f).decode('utf-8-sig')
            check(text.strip() and not f.name.endswith(('.tmp', '.part')))
            refs.update(m.group() for m in rx.finditer(text))
    for p in root.iterdir():
        m = rx.fullmatch(p.name)
        if not m:
            continue
        stamp = m[1]
        datetime.datetime.strptime(stamp, '%Y%m%dT%H%M%SZ')
        check(stamp not in stamps)
        stamps.add(stamp)
        s = plain(p)
        cs, proof = root/(p.name+'.sha256'), root/(p.name+'.proof.json')
        if not exists(cs) or not exists(proof):
            archives.append(dict(name=p.name, stamp=stamp, unsafe=True))
            continue
        checksum, proof_bytes = read(cs), read(proof)
        digest = checksum[:64].decode('ascii')
        data = json.loads(proof_bytes)
        check(re.fullmatch('[0-9a-f]{64}', digest)
              and checksum == (digest+'  '+p.name+'\n').encode('ascii')
              and type(data.get('schema')) is int and data['schema'] == 1
              and data.get('verified') is True and data.get('backupSha256') == digest
              and data.get('sqliteQuickCheck') == 'ok' and data.get('schemaAnchorsVerified') is True
              and data.get('latestDatabaseAndWalEqualBackup') is True and s.st_size > 0)
        archives.append(dict(name=p.name, stamp=stamp, bytes=s.st_size, sha256=digest, hasProof=True,
            identity=f'{s.st_dev}:{s.st_ino}:{s.st_mtime_ns}:{s.st_ctime_ns}',
            proofSha256=sha(proof_bytes), checksumSha256=sha(checksum),
            pinned=any(exists(root/(p.name+ext)) for ext in ('.pinned','.PINNED','.retired.json','.retired.json.part')),
            coldVerified=any(exists(root/(p.name+ext)) for ext in ('.cold-verified.json','.cold-verified.json.part'))))
    return dict(schema=1, root=str(root), missingReferenceDirs=missing,
                globalPinned=exists(root/'PINNED') or exists(deployment/'deployment-blocked.txt'),
                archives=sorted(archives, key=lambda x:x['stamp'], reverse=True), failureRefs=sorted(refs))

def eligible(inv, keep):
    check(not inv['missingReferenceDirs'] and not inv['globalPinned'] and type(keep) is int and 2 <= keep <= 20)
    rows = [x for x in inv['archives'] if not x.get('unsafe')]
    candidates = [x for x in reversed(rows[keep:]) if not x['pinned'] and not x['coldVerified']
                  and x['name'] not in inv['failureRefs']]
    check(candidates)
    return rows[:keep], candidates[0]

def write_receipt(out, value):
    out.seek(0)
    json.dump(value, out)
    out.truncate()
    out.flush()
    os.fsync(out.fileno())

def sync_root():
    if os.name == 'posix':
        fd = os.open(root, os.O_RDONLY | os.O_DIRECTORY | os.O_NOFOLLOW)
        try:
            os.fsync(fd)
        finally:
            os.close(fd)

def retire(request):
    os.umask(0o077)
    inv = inventory()
    kept, item = eligible(inv, request['keep'])
    proof = request['proof']
    check(item == request['item'] and proof['archive'] == item['name']
          and proof['verified'] is True and type(proof['schema']) is int and proof['schema'] == 1
          and all(proof[k] == item[k] for k in ('sha256','bytes','proofSha256','checksumSha256')))
    for entry in kept+[item]:
        with (root/entry['name']).open('rb') as f:
            digest = hashlib.sha256()
            for chunk in iter(lambda: f.read(1024*1024), b''):
                digest.update(chunk)
            check(digest.hexdigest() == entry['sha256'])
    # The deployment lock is held by flock for this entire invocation.
    check(inventory() == inv)
    name = item['name']
    record = dict(schema=1, archive=name, sha256=item['sha256'], status='pending')
    with (root/(name+'.retired.json')).open('x', encoding='utf8') as out:
        write_receipt(out, record)
        with (root/(name+'.cold-verified.json')).open('x', encoding='utf8') as marker:
            write_receipt(marker, proof)
        sync_root()
        # Only the two records just created may differ. A newly pinned or rebound archive stays local.
        item['pinned'] = item['coldVerified'] = True
        check(inventory() == inv and not any(exists(root/(name+suffix)) for suffix in ('.pinned','.PINNED')))
        (root/name).unlink()
        sync_root()
        check(not exists(root/name) and sha(read(root/(name+'.sha256'))) == item['checksumSha256']
              and sha(read(root/(name+'.proof.json'))) == item['proofSha256'])
        record.update(status='removed', removed=name, keptSidecars=True,
                      removedAtUtc=datetime.datetime.now(datetime.timezone.utc).isoformat())
        write_receipt(out, record)
    return record

if len(sys.argv) == 1:
    print(json.dumps(inventory(), separators=(',', ':')))
else:
    check(len(sys.argv) == 2)
    print(json.dumps(retire(json.loads(base64.b64decode(sys.argv[1], validate=True)))))
'@

function Get-Inventory {
    $out = @($inventoryPy | & ssh @sshOptions -T $Server 'timeout 60 python3 -I -B -')
    if ($LASTEXITCODE -ne 0 -or $out.Count -ne 1) { throw '服务器 runtime 快照清单读取失败' }
    $inv = $out[0] | ConvertFrom-Json
    if ($inv.schema -isnot [long] -or $inv.schema -ne 1 -or $inv.missingReferenceDirs -isnot [array] -or $inv.globalPinned -isnot [bool] -or $inv.archives -isnot [array] -or
        $inv.failureRefs -isnot [array]) { throw '服务器快照清单格式异常' }
    return $inv
}

function Get-RetirementCandidates($Inventory) {
    if ($Inventory.globalPinned) { return }
    # The server sorts by UTC timestamp and rejects ties. Never order by commit.
    $ordered = $Inventory.archives |
        Where-Object { -not $_.PSObject.Properties['unsafe'] } |
        Select-Object -Skip $KeepGroups |
        Where-Object { -not $_.pinned -and -not $_.coldVerified -and $_.name -notin $Inventory.failureRefs } |
        Sort-Object stamp
    if ($AllEligible) { return $ordered }
    $ordered | Select-Object -First $MaxGroups
}

$inventory = Get-Inventory
if ($Mode -eq 'Inventory') {
    $inventory | ConvertTo-Json -Depth 6
    return
}
if ($inventory.missingReferenceDirs.Count) { throw '失败或恢复回执目录缺失，无法确认引用状态，保留全部快照' }
$candidates = @(Get-RetirementCandidates $inventory)
$receipt = [ordered]@{ schema = 1; mode = $Mode; apply = [bool]$Apply; atUtc = [DateTimeOffset]::UtcNow.ToString('o')
    server = $Server; keepGroups = $KeepGroups; candidates = @($candidates | ForEach-Object { $_.name }); plans = @(); retired = @() }
foreach ($item in $candidates) {
    if ($item.name -cnotmatch '^runtime-before-[0-9a-f]{12}-[0-9]{8}T[0-9]{6}Z\.tar\.gz$') { throw '候选快照名不符合受管格式' }
    $receipt.plans += [ordered]@{ archive=$item.name; bytes=$item.bytes; sha256=$item.sha256; action='cold-copy-and-retire'; apply=[bool]$Apply }
}
if (-not $Apply -or $candidates.Count -eq 0) {
    $receipt | ConvertTo-Json -Depth 8
    return
}

# The active policy supplies the NAS UNC behind the designated cold store.
$policy = Get-Content 'D:/GPT/Legion12/artifacts/nas-storage/active-policy.json' -Raw -Encoding utf8 | ConvertFrom-Json
if ($policy.status -cne 'active' -or $policy.destinationRoot -isnot [string] -or
    $policy.destinationRoot -notmatch '^\\\\[^\\]+\\[^\\]+' -or $policy.destinationRoot -match '^\\\\[?.]\\|\\\.\.?([\\]|$)') {
    throw '缺少有效的 NAS 冷存策略'
}
$approved = Join-Path $policy.destinationRoot 'formal-server-backups'
if ($ColdRoot -and [IO.Path]::GetFullPath($ColdRoot).TrimEnd('\') -ine [IO.Path]::GetFullPath($approved).TrimEnd('\')) {
    throw '指定目录与当前正式服冷存策略不一致'
}
$ColdRoot = $approved
$staging = Assert-L12GeneratedPath -Path $StagingRoot -Purpose 'runtime 快照冷存暂存'
$receiptDir = Assert-L12GeneratedPath -Path $OutputDirectory -Purpose 'runtime 快照退役回执'
$stamp = [DateTimeOffset]::UtcNow.ToString('yyyyMMddTHHmmssZ') + '-' + [guid]::NewGuid().ToString('N')
$runDir = Assert-L12GeneratedPath -Path (Join-Path $staging $stamp) -Purpose 'runtime 快照冷存批次'
$null = [IO.Directory]::CreateDirectory($runDir)
$null = [IO.Directory]::CreateDirectory($receiptDir)
$receiptPath = Join-Path $receiptDir "runtime-backup-cold-retire-$stamp.json"
$receipt.receiptPath = $receiptPath
$receipt | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $receiptPath -Encoding utf8

function Confirm-SnapshotFile([string]$Path, [string]$Hash) {
    $file = Get-Item -LiteralPath $Path -Force
    if ($file.PSIsContainer -or ($file.Attributes -band [IO.FileAttributes]::ReparsePoint) -or
        (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash -ine $Hash) { throw "快照文件核验失败 $Path" }
}

foreach ($item in $candidates) {
    $name = $item.name
    $localDir = Assert-L12GeneratedPath -Path (Join-Path $runDir ($name -replace '\.tar\.gz$', '')) -Purpose 'runtime 快照下载暂存'
    $null = [IO.Directory]::CreateDirectory($localDir)
    $files = [ordered]@{ $name=$item.sha256; "$name.sha256"=$item.checksumSha256; "$name.proof.json"=$item.proofSha256 }
    foreach ($key in $files.Keys) {
        $target = Join-Path $localDir $key
        & scp @sshOptions "$($Server):/opt/legion12-deployment/runtime-backups/$key" $target
        if ($LASTEXITCODE -ne 0) { throw "下载快照文件失败 $key" }
        Confirm-SnapshotFile $target $files[$key]
    }
    $localArchive = Join-Path $localDir $name
    if ((Get-Item -LiteralPath $localArchive).Length -ne $item.bytes) { throw "下载的归档字节数不一致 $name" }
    & tar -tzf $localArchive > $null 2>&1
    if ($LASTEXITCODE -ne 0) { throw "下载的归档无法读取 $name" }

    $short = $name.Substring('runtime-before-'.Length,12)
    $coldDir = Join-Path $ColdRoot ("{0}-{1}" -f [DateTimeOffset]::UtcNow.ToString('yyyyMMdd'), $short)
    $null = [IO.Directory]::CreateDirectory($coldDir)
    foreach ($folder in @($policy.destinationRoot, $ColdRoot, $coldDir)) {
        if ((Get-Item -LiteralPath $folder -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) { throw '冷存目录存在链接' }
    }
    foreach ($key in $files.Keys) {
        $target = Join-Path $coldDir $key
        if (-not (Test-Path -LiteralPath $target)) { [IO.File]::Copy((Join-Path $localDir $key), $target, $false) }
        Confirm-SnapshotFile $target $files[$key]
    }
    # A successful transfer may become the only copy. Register it, but never
    # treat a transfer receipt as approval to remove the new recovery point.
    $manifestPath = Join-Path $coldDir 'nas-group.json'
    $members = @(foreach ($key in $files.Keys) {
        $member = Get-Item -LiteralPath (Join-Path $coldDir $key) -Force
        [ordered]@{path=$key;bytes=$member.Length;sha256=$files[$key]}
    })
    if (@(Get-ChildItem -LiteralPath $coldDir -Force | Where-Object {
        $_.Name -cnotin @($files.Keys) -and $_.Name -cne 'nas-group.json'
    }).Count) { throw '冷存组有额外项目，保留现场' }
    if (!(Test-Path -LiteralPath $manifestPath)) {
        $manifest = [ordered]@{schema=1;status='verified';layout='legacy-in-place';group=(Split-Path $coldDir -Leaf)
            pinned=$true;cleanupEligible=$false;completedUtc=[DateTimeOffset]::UtcNow.ToString('o')
            fileCount=$members.Count;files=$members}
        $json = $manifest | ConvertTo-Json -Depth 5
        $writer = [IO.File]::Open($manifestPath,[IO.FileMode]::CreateNew,[IO.FileAccess]::Write,[IO.FileShare]::None)
        try { $writer.Write([Text.Encoding]::UTF8.GetBytes($json));$writer.Flush($true) } finally { $writer.Dispose() }
    }
    $entry = Get-Item -LiteralPath $manifestPath -Force
    if ($entry.Attributes -band [IO.FileAttributes]::ReparsePoint -or $entry.Length -gt 16384) { throw '冷存清单类型异常' }
    $bound = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json -AsHashtable
    if ($bound.schema -ne 1 -or $bound.status -cne 'verified' -or $bound.group -cne (Split-Path $coldDir -Leaf) -or
        $bound.pinned -isnot [bool] -or !$bound.pinned -or $bound.cleanupEligible -isnot [bool] -or $bound.cleanupEligible -or
        $bound.files.Count -ne 3 -or $bound.fileCount -ne 3) { throw '冷存组未固定，保留服务器原件' }
    foreach ($m in $members) {
        if (@($bound.files | Where-Object { $_.path -ceq $m.path -and $_.sha256 -ceq $m.sha256 -and $_.bytes -eq $m.bytes }).Count -ne 1) {
            throw '冷存清单与副本不符'
        }
    }
    $proof = [ordered]@{ schema=1; verified=$true; archive=$name; sha256=$item.sha256; bytes=$item.bytes
        proofSha256=$item.proofSha256; checksumSha256=$item.checksumSha256
        coldPath=$coldDir; verifiedAtUtc=[DateTimeOffset]::UtcNow.ToString('o') }
    $coldProofPath = Join-Path $localDir 'cold-verified.json'
    $proof | ConvertTo-Json | Set-Content -LiteralPath $coldProofPath -Encoding utf8

    $request = @{ item=$item; keep=$KeepGroups; proof=$proof } | ConvertTo-Json -Depth 5 -Compress
    $arg = [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($request))
    $out = @($inventoryPy | & ssh @sshOptions -T $Server "flock -n /run/lock/legion12-deploy.lock timeout 300 python3 -I -B - $arg")
    if ($LASTEXITCODE -ne 0 -or $out.Count -ne 1) { throw "锁内退役未确认，保留现场并核对服务器回执 $name" }
    $record = $out[0] | ConvertFrom-Json
    if ($record.schema -isnot [long] -or $record.schema -ne 1 -or $record.status -cne 'removed' -or $record.removed -cne $name -or $record.sha256 -cne $item.sha256 -or
        $record.keptSidecars -isnot [bool] -or !$record.keptSidecars) { throw "退役回执不匹配 $name" }
    $receipt.retired += [ordered]@{ archive=$name; sha256=$item.sha256; bytes=$item.bytes
        coldPath=$coldDir; coldProof=$coldProofPath; retiredAtUtc=$record.removedAtUtc }
    $receipt | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $receiptPath -Encoding utf8
    # The retained evidence and both sidecars stay in place. Only this run's validated scratch archive is redundant.
    if ((Assert-L12GeneratedPath $localArchive) -ceq $localArchive -and (Split-Path $localArchive -Parent) -ceq $localDir) {
        Remove-Item -LiteralPath $localArchive -ErrorAction Stop
    }
    Write-Host "[L12 冷存] 已转存并退役一份旧快照 $name"
}
$receipt | ConvertTo-Json -Depth 8
