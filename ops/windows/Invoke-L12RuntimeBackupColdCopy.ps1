#requires -Version 7.4
<#
.SYNOPSIS
  正式服 runtime 快照的冷存转存与退役助手（每次调用只处理一份旧快照）。
.DESCRIPTION
  Inventory 只读列出 /opt/legion12-deployment/runtime-backups 的分类结果。
  Reclaim 在 -Apply 时：选定「不在最近两组、未 PINNED、未被失败回执引用、三件套齐全」的旧快照，
  scp 下载到 D 盘暂存，本地核对 SHA256 与归档可读性，复制到 NAS 冷存目录并复核 SHA，
  写入服务器 <archive>.cold-verified.json 回执，然后只移除服务器上的压缩包本体
  （.sha256、.proof.json 与退役回执保留）。不带 -Apply 时只输出计划，不传输、不写入、不删除。

  服务器端 deploy-l12-release.sh 的隐私前收口规则只承认该回执：最近 KeepGroups 组、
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
    [switch]$Apply
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
. (Join-Path $PSScriptRoot 'L12GeneratedStorage.ps1')
. (Join-Path $PSScriptRoot 'L12DeployTarget.ps1')

if ([string]::IsNullOrWhiteSpace($ColdRoot)) {
    $policyPath = 'D:/GPT/Legion12/artifacts/nas-storage/active-policy.json'
    if (!(Test-Path -LiteralPath $policyPath -PathType Leaf)) { throw '缺少活动 NAS 冷存策略，无法确定冷存目录' }
    $policy = Get-Content -LiteralPath $policyPath -Raw -Encoding utf8 | ConvertFrom-Json
    if ($policy.status -cne 'active' -or [string]::IsNullOrWhiteSpace($policy.destinationRoot)) { throw 'NAS 冷存策略未激活' }
    $ColdRoot = (([string]$policy.destinationRoot).TrimEnd('\')) + '\formal-server-backups'
}
if ($ColdRoot -notmatch '^\\\\[^\\]+\\[^\\]+') { throw '冷存根必须是 NAS UNC 路径' }
$staging = Assert-L12GeneratedPath -Path $StagingRoot -Purpose 'runtime 快照冷存暂存'
$receiptDir = Assert-L12GeneratedPath -Path $OutputDirectory -Purpose 'runtime 快照退役回执'
$null = [IO.Directory]::CreateDirectory($staging)
$null = [IO.Directory]::CreateDirectory($receiptDir)
$sshOptions = @(Resolve-L12SshOptions -RepositoryRoot $repo -RemoteServer $Server)

$inventoryPy = @'
import json, os, re, sys
from pathlib import Path
root = Path('/opt/legion12-deployment/runtime-backups')
failure_dirs = [Path('/opt/legion12-deployment/failures'), Path('/opt/legion12-deployment/reconciled-failures')]
rx = re.compile(r'runtime-before-[0-9a-f]{12}-[0-9]{8}T[0-9]{6}Z[.]tar[.]gz')
def regular(p):
    try:
        st = p.lstat()
    except OSError:
        return None
    if (st.st_mode & 0o170000) != 0o100000:
        return None
    return st
archives = []
if root.is_dir() and not root.is_symlink():
    for entry in sorted(root.iterdir(), key=lambda p: p.name, reverse=True):
        if not rx.fullmatch(entry.name):
            continue
        st = regular(entry)
        if st is None:
            archives.append({'name': entry.name, 'unsafe': True})
            continue
        sha = None
        cs = root / (entry.name + '.sha256')
        if regular(cs) is not None:
            try:
                first = cs.read_text('ascii').split('\n', 1)[0]
                parts = first.split('  ')
                if len(parts) == 2 and re.fullmatch('[0-9a-f]{64}', parts[0]) and parts[1] == entry.name:
                    sha = parts[0]
            except (OSError, UnicodeError):
                pass
        archives.append({
            'name': entry.name,
            'bytes': st.st_size,
            'sha256': sha,
            'hasProof': regular(root / (entry.name + '.proof.json')) is not None,
            'coldVerified': regular(root / (entry.name + '.cold-verified.json')) is not None,
            'pinned': os.path.lexists(root / (entry.name + '.pinned')) or os.path.lexists(root / (entry.name + '.PINNED'))
        })
refs = set()
for d in failure_dirs:
    if not d.is_dir() or d.is_symlink():
        continue
    for f in d.iterdir():
        if regular(f) is None:
            continue
        try:
            lines = f.read_text('utf8', 'replace').splitlines()
        except OSError:
            continue
        for line in lines:
            if line.startswith('runtimeBackup='):
                refs.add(Path(line[len('runtimeBackup='):]).name)
print(json.dumps({'schema': 1, 'root': str(root), 'globalPinned': os.path.lexists(root / 'PINNED'),
    'archives': archives, 'failureRefs': sorted(refs)}, separators=(',', ':')))
'@

function Get-Inventory {
    $out = @(($inventoryPy -split "`n") | & ssh @sshOptions $Server 'timeout 60 python3 -I -B -')
    if ($LASTEXITCODE -ne 0 -or $out.Count -lt 1) { throw '服务器 runtime 快照清单读取失败' }
    $inv = ($out -join "`n") | ConvertFrom-Json
    if ($inv.schema -ne 1 -or $null -eq $inv.archives) { throw '服务器快照清单格式异常' }
    return $inv
}

function Get-SnapshotStamp([string]$Name) {
    if ($Name -match '^runtime-before-[0-9a-f]{12}-([0-9]{8}T[0-9]{6}Z)[.]tar[.]gz$') { return $Matches[1] }
    return ''
}
function Get-RetirementCandidates($Inventory) {
    # 只按归档名里的 UTC 时间戳排序；提交号不参与先后判断（与服务器端退役规则一致）。
    $all = @($Inventory.archives | Where-Object { -not ($_.PSObject.Properties['unsafe'] -and $_.unsafe) -and $_.sha256 -and $_.hasProof } |
        Sort-Object @{Expression={ Get-SnapshotStamp ([string]$_.name) }; Descending=$true}, @{Expression={ [string]$_.name }; Descending=$true})
    $keepNames = @($all | Select-Object -First $KeepGroups | ForEach-Object { $_.name })
    $result = @()
    foreach ($item in $all) {
        if ($keepNames -contains $item.name) { continue }
        if ($Inventory.globalPinned -or $item.pinned) { continue }
        if (@($Inventory.failureRefs) -contains $item.name) { continue }
        if ($item.coldVerified) { continue }
        $result += $item
    }
    return @($result | Select-Object -Last $MaxGroups)
}

$inventory = Get-Inventory
if ($Mode -eq 'Inventory') {
    [pscustomobject]@{ root = $inventory.root; globalPinned = $inventory.globalPinned;
        archives = $inventory.archives; failureRefs = $inventory.failureRefs } | ConvertTo-Json -Depth 6
    return
}

$candidates = Get-RetirementCandidates $inventory
if ($candidates.Count -eq 0) {
    Write-Host '[L12 冷存] 没有可退役的旧完整快照（最近两组、PINNED、失败引用与已核对项均保留）。'
    return
}
$stamp = [DateTimeOffset]::UtcNow.ToString('yyyyMMddTHHmmssZ')
$runDir = Assert-L12GeneratedPath -Path (Join-Path $staging $stamp) -Purpose 'runtime 快照冷存批次'
$null = [IO.Directory]::CreateDirectory($runDir)
$receipt = [ordered]@{ schema = 1; mode = $Mode; apply = [bool]$Apply; atUtc = [DateTimeOffset]::UtcNow.ToString('o');
    server = $Server; keepGroups = $KeepGroups; candidates = @($candidates | ForEach-Object { $_.name }); plans = @(); retired = @() }

foreach ($item in $candidates) {
    $name = [string]$item.name
    if ($name -cnotmatch '^runtime-before-[0-9a-f]{12}-[0-9]{8}T[0-9]{6}Z\.tar\.gz$') { throw '候选快照名不符合受管格式' }
    $root = '/opt/legion12-deployment/runtime-backups'
    $remoteArchive = "$root/$name"
    $plan = [ordered]@{ archive = $name; bytes = [long]$item.bytes; sha256 = [string]$item.sha256;
        action = 'cold-copy-and-retire'; apply = [bool]$Apply }
    if (-not $Apply) { $receipt.plans += $plan; continue }

    $localDir = Assert-L12GeneratedPath -Path (Join-Path $runDir ($name -replace '\.tar\.gz$', '')) -Purpose 'runtime 快照下载暂存'
    $null = [IO.Directory]::CreateDirectory($localDir)
    foreach ($suffix in @('', '.sha256', '.proof.json')) {
        & scp @sshOptions "${Server}:$remoteArchive$suffix" (Join-Path $localDir ($name + $suffix))
        if ($LASTEXITCODE -ne 0) { throw "下载快照文件失败：$name$suffix" }
    }
    $localArchive = Join-Path $localDir $name
    $actual = (Get-FileHash -LiteralPath $localArchive -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($actual -cne [string]$item.sha256) { throw "本地下载的归档 SHA256 与服务器 .sha256 不符：$name" }
    if ((Get-Item -LiteralPath $localArchive).Length -ne [long]$item.bytes) { throw "本地下载的归档字节数与服务器不一致：$name" }
    & tar -tzf $localArchive > $null 2>&1
    if ($LASTEXITCODE -ne 0) { throw "下载的归档无法读取：$name" }

    $short = if ($name -match '^runtime-before-([0-9a-f]{12})-') { $Matches[1] } else { 'unknown' }
    $coldDir = Join-Path $ColdRoot ("{0}-{1}" -f [DateTimeOffset]::UtcNow.ToString('yyyyMMdd'), $short)
    $null = New-Item -ItemType Directory -Path $coldDir -Force
    foreach ($suffix in @('', '.sha256', '.proof.json')) {
        $source = Join-Path $localDir ($name + $suffix)
        $target = Join-Path $coldDir ($name + $suffix)
        Copy-Item -LiteralPath $source -Destination $target -Force
        $coldHash = (Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash.ToLowerInvariant()
        $localHash = (Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash.ToLowerInvariant()
        if ($coldHash -cne $localHash) { throw "冷存副本 SHA256 复核不一致：$target" }
    }
    if ((Get-FileHash -LiteralPath (Join-Path $coldDir $name) -Algorithm SHA256).Hash.ToLowerInvariant() -cne [string]$item.sha256) {
        throw "冷存归档 SHA256 与服务器回执不符：$name"
    }

    $coldProof = [ordered]@{ schema = 1; verified = $true; archive = $name; sha256 = [string]$item.sha256;
        bytes = [long]$item.bytes; coldPath = $coldDir; verifiedAtUtc = [DateTimeOffset]::UtcNow.ToString('o') }
    $coldProofPath = Join-Path $localDir 'cold-verified.json'
    $coldProof | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $coldProofPath -Encoding utf8

    $remoteMarker = "$remoteArchive.cold-verified.json"
    & scp @sshOptions $coldProofPath "${Server}:$remoteMarker.part"
    if ($LASTEXITCODE -ne 0) { throw "上传冷存回执失败：$name" }
    & ssh @sshOptions $Server "mv -f -- '$remoteMarker.part' '$remoteMarker' && test -f '$remoteMarker' && test ! -L '$remoteMarker'"
    if ($LASTEXITCODE -ne 0) { throw "安装冷存回执失败：$name" }

    & ssh @sshOptions $Server "rm -f -- '$remoteArchive' && test ! -e '$remoteArchive' && test -f '$remoteArchive.sha256' && test -f '$remoteArchive.proof.json'"
    if ($LASTEXITCODE -ne 0) { throw "移除旧快照归档失败或校验文件缺失：$name" }
    $retiredAt = [DateTimeOffset]::UtcNow.ToString('o')
    $retiredJson = '{"schema":1,"removed":"' + $name + '","sha256":"' + [string]$item.sha256 + '","removedAtUtc":"' + $retiredAt + '","keptSidecars":true}'
    $tempRetired = Join-Path $localDir 'archive-retired.json'
    $retiredJson | Set-Content -LiteralPath $tempRetired -Encoding utf8
    & scp @sshOptions $tempRetired "${Server}:$remoteArchive.retired.json.part"
    if ($LASTEXITCODE -eq 0) {
        & ssh @sshOptions $Server "mv -f -- '$remoteArchive.retired.json.part' '$remoteArchive.retired.json'" | Out-Null
    }

    $receipt.retired += [ordered]@{ archive = $name; sha256 = [string]$item.sha256; bytes = [long]$item.bytes;
        coldPath = $coldDir; coldProof = $coldProofPath; retiredAtUtc = $retiredAt }
    Write-Host "[L12 冷存] 已转存并退役一份旧快照：$name -> $coldDir"
}

$receiptPath = Join-Path $receiptDir ("runtime-backup-cold-retire-$stamp.json")
$receipt | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $receiptPath -Encoding utf8
$receipt.receiptPath = $receiptPath
$receipt | ConvertTo-Json -Depth 8