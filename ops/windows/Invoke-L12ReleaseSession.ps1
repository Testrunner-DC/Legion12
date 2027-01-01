#requires -Version 7.4
<#
  Plan is local only. Preflight is read-only (capacity + push state) and is run before
  maintenance opens. Prepare runs the full verifier and remote dry-run on a committed
  local candidate; it does not require the candidate to be pushed first.
  Publish requires the candidate to be on origin/main, a retained bound candidate and
  explicit production authorization. Resume verifies the result of the previous attempt
  without ever cutting over again.
#>
[CmdletBinding()]
param(
    [ValidateSet('Plan','Preflight','Prepare','Publish','Resume')][string]$Phase='Plan',
    [Parameter(Mandatory)][ValidatePattern('^[a-f0-9]{40}$')][string]$Base,
    [string]$ArtifactRoot='D:/GPT/Legion12/artifacts/deploy',
    [string]$OutputRoot='D:/GPT/Legion12/artifacts/release-sessions',
    [ValidateSet('default','fast','parallel')][string]$SnapshotCodec='default',
    [switch]$ParallelQualification,
    [switch]$RequireFull,
    [switch]$RefreshCandidate,
    # 兼容的服务器端短时清理开关。例行全量转存由独立冷存助手在维护前和开服后执行。
    # 它把 -PruneRuntimeBackups 透传给 Publish 的部署；回退/未授权批次绝不启用。
    [switch]$PruneRuntimeBackups,
    # Legacy deficit-only fallback, independent of routine full cold storage sweeps.
    [ValidateRange(0,2)][int]$ReclaimGroups=0,
    [scriptblock]$BeforeWatchdogFinish,
    # The operator must explicitly assign this exact, already active config version
    # to the release. Never infer ownership from an enabled maintenance switch.
    [ValidateRange(0,9223372036854775807)][long]$AdoptImmediateVersion=0,
    [switch]$HoldForAcceptance,
    [switch]$ProductionAuthorized
)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$lease=$null
$repo=(Resolve-Path "$PSScriptRoot/../..").Path
function Get-ReleaseScope([string[]]$Files){
    $app=@($Files|Where-Object { $_ -cnotmatch '^(docs/|release-ledger/entries/|TwelveLegions(\.Platform)?\.Tests/|[^/]+\.md$)' })
    if (!$app.Count) {
        if ($Files -cmatch '^release-ledger/entries/') { return 'notes-review' }
        return 'no-deploy'
    }
    if (!@($app|Where-Object {$_ -cnotmatch '^opcgpro-vue/src/.*\.(css|scss|png|svg|webp|jpg|woff2)$'}).Count) { return 'static-review' }
    if (!@($app|Where-Object {$_ -cnotmatch '^opcgpro-vue/'}).Count) { return 'frontend-review' }
    if (!@($app|Where-Object {$_ -cnotmatch '^(scripts/|ops/|\.github/)'}).Count) { return 'tool-review' }
    if ($app -cmatch '(Storage|Migration|Journal|Recorder|Database|Sqlite|\.sql$)') { return 'persistence' }
    if (!@($app|Where-Object {$_ -cnotmatch '^服务端WebSocket/'}).Count) { return 'backend' }
    return 'mixed'
}
function Save-ReleaseEvent([string]$Name,$Facts) {
    $event=[ordered]@{at=[DateTimeOffset]::UtcNow.ToString('o');commit=$head;base=$Base;phase=$Phase;event=$Name;facts=$Facts}
    $event|ConvertTo-Json -Depth 6 -Compress|Add-Content -LiteralPath "$dir/events.jsonl" -Encoding utf8
    Write-Host "[L12] $Name"
}
function Get-CurrentReleaseState([string]$Commit) {
    $s=& "$PSScriptRoot/End-L12ImmediateMaintenance.ps1" -ReleaseAction Read -ExpectedCommit $Commit
    if ($LASTEXITCODE -ne 0 -or $null -eq $s -or $s.commit -cne $Commit) {throw '发布状态回读失败'}
    Save-ReleaseEvent 'state' $s
    return $s
}
function Complete-ReleaseHold([string]$Commit,[long]$Version,[string]$Reason) {
    $guard=@{}
    if ($BeforeWatchdogFinish) { $guard.BeforeWatchdogFinish=$BeforeWatchdogFinish }
    $opened=& "$PSScriptRoot/End-L12ImmediateMaintenance.ps1" @guard -ReleaseAction Finish -ExpectedCommit $Commit -ExpectedConfigVersion $Version -Reason $Reason
    if ($LASTEXITCODE -or $null -eq $opened -or $opened.commit -cne $Commit -or $opened.version -ne ($Version+1) -or
        $opened.immediate -or $opened.scheduled -or $opened.blocked -or $opened.health -cne 'ok') {
        throw '未取得匹配的开服回执，核实当前状态后再继续'
    }
    Save-ReleaseEvent 'state' $opened
    return $opened
}
function Assert-ManualHold($State,[long]$Version) {
    if (!$State.immediate -or $State.scheduled -or !$State.blocked -or $State.health -cne 'maintenance' -or
        $State.version -ne $Version -or $State.games -ne 0) {
        throw '手动维护版本、准入或活动状态不匹配'
    }
}
function Assert-ReleaseAcceptance($Owner,$State,[string]$Path) {
    Assert-ManualHold $State $Owner.version
    if ($Owner.base -cne $Base -or $Owner.commit -cne $head -or
        $Owner.acceptanceId -isnot [string] -or $Owner.acceptanceId -cnotmatch '^[a-f0-9]{32}$' -or
        !$State.maintenanceStartedAt -or !$Owner.maintenanceStartedAt -or
        ([datetimeoffset]$State.maintenanceStartedAt).UtcTicks -ne ([datetimeoffset]$Owner.maintenanceStartedAt).UtcTicks) {
        throw '业务验收维护归属不匹配'
    }
    $file=Get-Item -LiteralPath $Path -ErrorAction Stop
    if ($file.PSIsContainer -or ($file.Attributes -band [IO.FileAttributes]::ReparsePoint) -or $file.Length -gt 65536) {
        throw '业务验收回执无效'
    }
    $bytes=[IO.File]::ReadAllBytes($file.FullName)
    $proof=[Text.Encoding]::UTF8.GetString($bytes).TrimStart([char]0xfeff) | ConvertFrom-Json -NoEnumerate
    if ($proof -isnot [pscustomobject] -or $proof.passed -isnot [bool] -or !$proof.passed -or
        $proof.version -isnot [long] -or $proof.version -ne $Owner.version -or
        !$proof.maintenanceStartedAt -or
        ([datetimeoffset]$proof.maintenanceStartedAt).UtcTicks -ne ([datetimeoffset]$Owner.maintenanceStartedAt).UtcTicks -or
        $proof.checks -isnot [array] -or !$proof.checks.Count) {throw '业务验收未通过或维护版本不符'}
    foreach ($key in 'base','commit','manifest','acceptanceId') {
        if ($proof.$key -isnot [string] -or $proof.$key -cne $Owner.$key) {throw '业务验收不属于本次发布'}
    }
    foreach ($check in $proof.checks) {
        if ($check.name -isnot [string] -or [string]::IsNullOrWhiteSpace($check.name) -or
            $check.passed -isnot [bool] -or !$check.passed) {throw '业务验收分项未通过'}
    }
    [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($bytes))
}
function Read-ReleaseCapacity([string]$Stage,$Manifest) {
    # Before building only a lower bound is known. Before maintenance use the
    # existing SHA check and its same connection for a fresh /opt measurement.
    . "$PSScriptRoot/L12DeployTarget.ps1"
    $sshOptions=@(Resolve-L12SshOptions -RepositoryRoot $repo -RemoteServer 'root@legion-12.com')
    $prefix=''
    $cardHash='-'
    $releaseBytes=$cardBytes=0L
    if ($Stage -eq 'before-hold') {
        $cardHash=[string]$Manifest.cardAssetsHash
        if ($cardHash -cnotmatch '\A[0-9a-f]{64}\z' -or $ticket.archive -cnotmatch '\A[0-9a-f]{64}\z') {
            throw '发布摘要格式错误'
        }
        $releaseBytes=(Get-Item -LiteralPath $Manifest.releaseArchive).Length
        $cardBytes=(Get-Item -LiteralPath $Manifest.cardAssetsArchive).Length
        if ($releaseBytes -le 0 -or $cardBytes -le 0) {throw '候选文件为空'}
        $package="/opt/legion12-deployment/incoming/l12-release-$head.tar.gz"
        $prefix="test -f '$package' && test ! -L '$package' && echo '$($ticket.archive)  $package' | sha256sum --check --status - && "
    } elseif ($Stage -ne 'before-build') {throw '未知容量检查阶段'}
    $probe=Get-Content -LiteralPath "$PSScriptRoot/../server/l12-release-capacity.py" -Raw -Encoding utf8
    $command="${prefix}timeout 60 python3 -I -B - $Stage $head $cardHash"
    $raw=@($probe | ssh @sshOptions -T 'root@legion-12.com' $command)
    if ($LASTEXITCODE -ne 0 -or $raw.Count -ne 1) {throw '服务器候选摘要或只读探测异常'}
    $m=$raw[0] | ConvertFrom-Json -AsHashtable
    if ($m -isnot [System.Collections.IDictionary] -or $m.schema -isnot [long] -or $m.schema -ne 1 -or
        $m.stage -isnot [string] -or $m.stage -cne $Stage -or $m.commit -isnot [string] -or $m.commit -cne $head -or
        $m.cardHash -isnot [string] -or $m.cardHash -cne $cardHash -or
        $m.runtimePresent -isnot [bool] -or $m.cardCached -isnot [bool]) {throw '容量回执与请求不匹配'}
    foreach($field in 'largestBytes','archiveCount','archiveBytes','sidecarSets','pinnedMarkers','partialFiles','freeBytes','stagedCardBytes'){
        if ($m[$field] -isnot [long] -or $m[$field] -lt 0) {throw '容量回执数值错误'}
    }
    if ($m.largestBytes -gt $m.archiveBytes -or $m.sidecarSets -gt $m.archiveCount -or
        $m.pinnedMarkers -gt $m.archiveCount -or (!$m.archiveCount -and $m.archiveBytes) -or
        ($m.cardCached -and $m.stagedCardBytes) -or ($Stage -eq 'before-build' -and ($m.cardCached -or $m.stagedCardBytes))) {
        throw '容量回执不一致'
    }
    # Match prepare_storage_paths. The release is already in df. Native checks
    # still require its size as headroom, even when no release upload is needed.
    $snapshot=if ($m.runtimePresent) { [long]($m.largestBytes + [Math]::Floor([decimal]$m.largestBytes/5)) } else {0L}
    $upload=if ($m.cardCached) {0L} else {$cardBytes}
    $growth=[Math]::Max(0L,($upload - $m.stagedCardBytes))
    $required=[long](10GB + 256MB + $snapshot + [Math]::Max($upload,($releaseBytes+$growth)))
    $deficit=[Math]::Max(0L,($required-$m.freeBytes))
    return [ordered]@{
        stage=$Stage;freeBytes=$m.freeBytes;requiredBytes=$required;deficitBytes=$deficit
        snapshotAllowanceBytes=$snapshot;largestBytes=$m.largestBytes;runtimePresent=$m.runtimePresent
        archiveCount=$m.archiveCount;archiveBytes=$m.archiveBytes;sidecarSets=$m.sidecarSets
        pinnedMarkers=$m.pinnedMarkers;partialFiles=$m.partialFiles
        releaseHeadroomBytes=$releaseBytes;cardUploadBytes=$upload;cardGrowthBytes=$growth
    }
}
function Assert-ReleaseCapacity([string]$Stage,$Manifest=$null) {
    try {
        $measurement=Read-ReleaseCapacity $Stage $Manifest
    } catch {
        Save-ReleaseEvent 'capacity-unavailable' @{stage=$Stage}
        throw
    }
    Save-ReleaseEvent 'system-capacity' $measurement
    $label=if ($Stage -eq 'before-build') {'构建前'} else {'维护归属确认前'}
    Write-Host ("[L12] {0}系统盘可用 {1:N2} GiB，最低预留 {2:N2} GiB，含快照预算 {3:N2} GiB。" -f
        $label,($measurement.freeBytes/1GB),($measurement.requiredBytes/1GB),($measurement.snapshotAllowanceBytes/1GB))
    if ($ReclaimGroups -gt 0 -and $measurement.deficitBytes -gt 0 -and $Stage -eq 'before-build') {
        # 维护窗口前按规则补齐容量：每次只把已完整校验的旧快照转存冷存并退役，最多两份，随后重读现场。
        $reclaim=Join-Path $PSScriptRoot 'Invoke-L12RuntimeBackupColdCopy.ps1'
        if (Test-Path -LiteralPath $reclaim -PathType Leaf) {
            for ($attempt=0; $attempt -lt $ReclaimGroups -and $measurement.deficitBytes -gt 0; $attempt++) {
                Save-ReleaseEvent 'capacity-reclaim-start' @{deficitBytes=$measurement.deficitBytes;attempt=$attempt}
                & $reclaim -Mode Reclaim -MaxGroups 1 -Apply | Out-Host
                if (!$? -or $LASTEXITCODE) { throw '退役助手执行异常，禁止继续清理' }
                $priorFree=$measurement.freeBytes
                $measurement=Read-ReleaseCapacity $Stage $Manifest
                Save-ReleaseEvent 'system-capacity' $measurement
                if ($measurement.freeBytes -le $priorFree) {break}
            }
        }
    }
    if ($measurement.deficitBytes -gt 0) {
        $label=if ($Stage -eq 'before-build') {'构建前'} else {'维护归属确认前'}
        Write-Host ("[L12] {0}系统盘可用 {1:N2} GiB，最低预留 {2:N2} GiB，含快照预算 {3:N2} GiB。" -f
            $label,($measurement.freeBytes/1GB),($measurement.requiredBytes/1GB),($measurement.snapshotAllowanceBytes/1GB))
        throw "系统盘容量不足，缺少 $($measurement.deficitBytes) 字节。未改变维护。请核对全量冷存转存回执、保护项及容量。"
    }
}
function Assert-LocalCandidate {
    $status=git status --porcelain
    if ($LASTEXITCODE -or $status -or (git rev-parse HEAD) -cne $head){throw '本地候选已改变'}
}
function Test-RemoteCandidate {
    $remote=git ls-remote --exit-code origin refs/heads/main
    if ($LASTEXITCODE -or @($remote).Count -ne 1 -or $remote -isnot [string] -or
        $remote -cnotmatch '\A([0-9a-f]{40})\s+refs/heads/main\z'){throw '无法核实远端主线'}
    return $Matches[1] -ceq $head
}
function Assert-Candidate {
    if (!(Test-RemoteCandidate)){throw '远端主线已改变'}
    Assert-LocalCandidate
}
function Assert-PublicCandidate {
    $page=Invoke-WebRequest -Uri 'https://legion-12.com/index.html' -Headers @{'Cache-Control'='no-cache'} -MaximumRedirection 0 -TimeoutSec 20
    try {
        $index=$page.RawContentStream.ToArray()
        $digest=[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($index)).ToLowerInvariant()
        if ($digest -cne $ticket.indexSha256){throw '公网入口摘要与候选不符'}
        $prior=$env:L12_SMOKE_AUTH_TOKEN
        try {
            $env:L12_SMOKE_AUTH_TOKEN=''
            node ./scripts/ws-smoke.mjs 'wss://legion-12.com/ws' | Out-Host
            if ($LASTEXITCODE){throw '匿名 WebSocket 探针失败'}
        }finally{$env:L12_SMOKE_AUTH_TOKEN=$prior}
        Save-ReleaseEvent 'public-ok' $digest
    }finally{$page.RawContentStream.Dispose()}
}
if (($PruneRuntimeBackups -and $Phase -ne 'Publish') -or ($ReclaimGroups -and $Phase -ne 'Prepare') -or
    ($HoldForAcceptance -and ($Phase -ne 'Publish' -or $AdoptImmediateVersion -le 0)) -or
    ($BeforeWatchdogFinish -and $Phase -ne 'Resume')) {throw '发布选项与阶段不符'}
Push-Location $repo
try {
    $head=git rev-parse HEAD
    if ($LASTEXITCODE -or $head -cnotmatch '^[a-f0-9]{40}$' -or $Base -cnotmatch '^[a-f0-9]{40}$'){throw '版本格式异常'}
    git merge-base --is-ancestor $Base $head
    if ($LASTEXITCODE){throw '发布基线不在候选历史中'}
    $files=@(git -c core.quotepath=false diff --no-renames --name-only "$Base..$head")
    if ($LASTEXITCODE) {throw '无法计算差异'}
    $scope=Get-ReleaseScope $files
    if ($Phase -eq 'Plan') { [pscustomobject]@{base=$Base;head=$head;files=$files.Count;scope=$scope};return }
    if ($Phase -eq 'Preflight') {
        # 只读：不建会话目录、不占锁、不开启或接管维护。定时部署应在开维护前运行本阶段。
        Assert-LocalCandidate
        $published=Test-RemoteCandidate
        $capacity=Read-ReleaseCapacity 'before-build' $null
        [pscustomobject]@{base=$Base;head=$head;files=$files.Count;scope=$scope;published=$published;
            capacity=$capacity;sufficient=($capacity.deficitBytes -eq 0)} | ConvertTo-Json -Depth 6
        if ($capacity.deficitBytes -gt 0) {
            throw "系统盘容量不足，缺少 $($capacity.deficitBytes) 字节；不得开启维护，先完成冷存转存与退役。"
        }
        return
    }
    if (!$ProductionAuthorized) { throw '生产操作要求整批授权' }
    if ($scope -in @('no-deploy','tool-review','notes-review')) {throw '本批无需要切换的应用变更'}
    if (!$RequireFull -and $scope -in @('static-review','frontend-review')) {throw '纯前端请先核对兼容性及静态热修条件'}
    . "$PSScriptRoot/L12GeneratedStorage.ps1"
    $dir=Assert-L12GeneratedPath -Path (Join-Path $OutputRoot "$Base-$head") -Purpose '发布会话'
    $null=[IO.Directory]::CreateDirectory($dir)
    $lease=[IO.File]::Open("$dir/session.lock",'OpenOrCreate','ReadWrite','None')
    $ArtifactRoot=Assert-L12GeneratedPath -Path $ArtifactRoot -Purpose '候选发布包'
    $manifestPath="$ArtifactRoot/$head/l12-release-$head.json"
    $ticketPath="$dir/prepared.json"
    $heldPath="$dir/owned.json"
    $deploy="$PSScriptRoot/deploy-l12-production.ps1"
    $maintenance="$PSScriptRoot/End-L12ImmediateMaintenance.ps1"
    if ($Phase -ne 'Resume') {
        # Prepare 只要求本地已提交候选干净；Publish 仍要求 origin/main 就是该候选。
        if ($Phase -eq 'Prepare') { Assert-LocalCandidate } else { Assert-Candidate }
        $current=Get-CurrentReleaseState $Base
        if ($AdoptImmediateVersion -gt 0) {
            Assert-ManualHold $current $AdoptImmediateVersion
            Save-ReleaseEvent 'assigned-existing-maintenance' $current
        } elseif ($current.immediate){throw '其他维护正在进行'}
        if (Test-Path $heldPath) {
            # Only a recovered, checked old release may start a fresh rehearsal.
            if ($Phase -ne 'Prepare' -or !$RefreshCandidate) {throw '本批已有执行记录，禁止重复切换'}
            $recovery=Get-Content "$dir/recovered.json" -Raw | ConvertFrom-Json
            if ($recovery.base -cne $Base -or $recovery.held -ne (Get-Content $heldPath -Raw|ConvertFrom-Json).version -or
                $recovery.open -ne $current.version) { throw '无法证实旧版本已恢复，须核对现场' }
            $prior="$dir/prior-$([guid]::NewGuid().ToString('N'))"
            $null=New-Item -ItemType Directory -Path $prior
            foreach ($name in @('events.jsonl','recovered.json','live.log','owned.json','prepared.json','index.html','business-acceptance.json')){
                $item=Join-Path $dir $name
                if (Test-Path -LiteralPath $item -PathType Leaf) {
                    $null=Assert-L12GeneratedPath -Path $item -Purpose '保留旧发布回执'
                    Move-Item -LiteralPath $item -Destination (Join-Path $prior $name)
                }
            }
        }
    }
    if ($Phase -eq 'Prepare') {
        if ((Test-Path $ticketPath) -and !$RefreshCandidate) {throw '已有候选，服务器缓存缺失时可指定 RefreshCandidate 重新演练'}
        Assert-ReleaseCapacity 'before-build'
        $root=Split-Path -Parent (Split-Path -Parent $manifestPath)
        & "$PSScriptRoot/verify-l12.ps1" -ProductionBaseCommit $Base -OutputDirectory $root -ParallelQualification:$ParallelQualification | Out-Host
        if ($LASTEXITCODE -or !(Test-Path $manifestPath)){throw '完整发布验证失败'}
        $manifest=Get-Content $manifestPath -Raw | ConvertFrom-Json
        if ($manifest.commit -cne $head -or $manifest.releaseBaseCommit -cne $Base) {throw '版本不匹配'}
        $index="$dir/index.html"
        # Only read the known entry. Do not unpack untrusted archive members to disk.
        & tar -xOf $manifest.releaseArchive './opcgpro-vue/dist/index.html' > $index
        if ($LASTEXITCODE -or !(Get-Item $index).Length) {throw '无法读取入口'}
        Assert-LocalCandidate
        $published=Test-RemoteCandidate
        if ($published) {
            & $deploy -ArtifactManifest $manifestPath -PreparedRelease -SnapshotCodec $SnapshotCodec -DryRun
        } else {
            & $deploy -ArtifactManifest $manifestPath -PreparedRelease -SnapshotCodec $SnapshotCodec -DryRun -LocalCandidate
        }
        if ($LASTEXITCODE){throw '演练失败'}
        if ($AdoptImmediateVersion -gt 0) {
            $check=Get-CurrentReleaseState $Base
            Assert-ManualHold $check $AdoptImmediateVersion
        }
        $ticket=[ordered]@{adoptedVersion=$AdoptImmediateVersion;base=$Base;commit=$head;codec=$SnapshotCodec;scope=$scope;preparedAt=[DateTimeOffset]::UtcNow.ToString('o');
            published=$published;manifest=(Get-FileHash $manifestPath).Hash;archive=$manifest.releaseSha256;indexSha256=(Get-FileHash $index).Hash.ToLowerInvariant()}
        $ticket|ConvertTo-Json|Set-Content $ticketPath -Encoding utf8
        Save-ReleaseEvent 'prepared' $ticket
        return
    }
    $ticket=Get-Content $ticketPath -Raw|ConvertFrom-Json
    if ($ticket.base -cne $Base -or $ticket.commit -cne $head -or $ticket.manifest -cne (Get-FileHash $manifestPath).Hash -or
        $ticket.archive -cnotmatch '^[a-f0-9]{64}$'){throw '候选交付内容已改变'}
    $preparedVersion=if($ticket.PSObject.Properties['adoptedVersion']){[long]$ticket.adoptedVersion}else{0L}
    if ($Phase -eq 'Publish') {
        if ($preparedVersion -ne $AdoptImmediateVersion){throw '原预演和本次授权的维护版本不符'}
        if ($current.games -ne 0){throw '仍有真实对局，保留候选并等待空闲'}
        $manifest=Get-Content $manifestPath -Raw|ConvertFrom-Json
        if ((Get-FileHash $manifest.releaseArchive).Hash -ne $ticket.archive -or (Get-FileHash $manifest.cardAssetsArchive).Hash -ne $manifest.cardAssetsSha256){throw '归档漂移'}
        Assert-ReleaseCapacity 'before-hold' $manifest
        if ($AdoptImmediateVersion -gt 0) {
            $held=[long]$current.version
            Save-ReleaseEvent 'adopted-existing-maintenance' $held
        } else {
            Save-ReleaseEvent 'begin-request' $current
            & $maintenance -ReleaseAction Begin -ExpectedCommit $Base -ExpectedConfigVersion $current.version -Reason '十二军团正式服更新'
            if ($LASTEXITCODE){throw '核对维护回执后再继续，未调用切换'}
            $held=[long]$current.version+1
        }
        # Persist the hold decision BEFORE cutover. A failed probe or process exit
        # must not turn a subsequent Resume into permission to reopen.
        $owner=[ordered]@{version=$held;manifest=$ticket.manifest;base=$Base;commit=$head;
            holdForAcceptance=[bool]$HoldForAcceptance}
        if ($HoldForAcceptance) {
            if (!$current.maintenanceStartedAt) {throw '等待业务验收须核实维护开始时间'}
            $owner.maintenanceStartedAt=$current.maintenanceStartedAt
            $owner.acceptanceId=[guid]::NewGuid().ToString('N')
        }
        $owner|ConvertTo-Json|Set-Content $heldPath -Encoding utf8
    }
    $ownership=Get-Content $heldPath -Raw|ConvertFrom-Json
    if ($ownership.manifest -cne $ticket.manifest) {throw '维护与本次候选不匹配'}
    $held=$ownership.version
    if ($preparedVersion -gt 0 -and $held -ne $preparedVersion) {throw '手动维护归属与预演不一致'}
    try {
        if ($Phase -eq 'Publish') {
            $state=Get-CurrentReleaseState $Base
            if (!$state.immediate -or $state.version -ne $held -or $state.games -ne 0) {throw '活动或维护版本变化'}
            if ($preparedVersion -gt 0) {Assert-ManualHold $state $preparedVersion}
            Save-ReleaseEvent 'cutover' @{version=$held;pruneRuntimeBackups=[bool]$PruneRuntimeBackups}
            # 默认 Publish 不删除快照，开服后独立运行全量转存。
            & $deploy -ArtifactManifest $manifestPath -PreparedRelease -SnapshotCodec $ticket.codec -PruneRuntimeBackups:$PruneRuntimeBackups *>&1 |
                Tee-Object -FilePath "$dir/live.log" | Out-Host
            if ($LASTEXITCODE) {throw '切换返回异常'}
            Save-ReleaseEvent 'switched' $held
        }
        $actual=Get-CurrentReleaseState $head
        if ($actual.immediate -and $actual.version -ne $held) {throw '维护归属已变更'}
        Assert-PublicCandidate
        if ($HoldForAcceptance) {
            Assert-ManualHold $actual $held
            Save-ReleaseEvent 'awaiting-acceptance' @{version=$held;acceptanceId=$ownership.acceptanceId}
            return
        }
        if ($actual.immediate) {
            if ($preparedVersion -gt 0 -and (!$ownership.PSObject.Properties['holdForAcceptance'] -or
                $ownership.holdForAcceptance -isnot [bool])) {throw '缺少原业务验收约定，保留手动维护'}
            if ($preparedVersion -gt 0 -and $ownership.holdForAcceptance) {
                $proofPath=Assert-L12GeneratedPath -Path "$dir/business-acceptance.json" -Purpose '业务验收回执'
                $digest=Assert-ReleaseAcceptance $ownership $actual $proofPath
                Save-ReleaseEvent 'business-accepted' @{sha256=$digest;acceptanceId=$ownership.acceptanceId}
                $priorGuard=$BeforeWatchdogFinish
                $BeforeWatchdogFinish={
                    param($fresh)
                    if ($priorGuard) { & $priorGuard $fresh }
                    if ((Assert-ReleaseAcceptance $ownership $fresh $proofPath) -cne $digest) {
                        throw '业务验收回执已变化'
                    }
                }
            }
            $final=Complete-ReleaseHold $head $held '正式服版本更新完成'
        } else {
            $final=Get-CurrentReleaseState $head
        }
        if ($final.immediate -or $final.scheduled -or $final.blocked -or $final.health -ne 'ok') {throw '未开放'}
        Save-ReleaseEvent 'open' $final
    } catch {
        # Never repeat deploy. Only restore admission on a confirmed healthy previous
        # release after native recovery has finished with no drain owner or fence.
        Save-ReleaseEvent 'interrupted' $held
        # A manual hold is only released after successful public verification.
        # Resume must honor the ticket even when no adoption option is passed.
        if ($preparedVersion -gt 0 -or $BeforeWatchdogFinish) {throw}
        . "$PSScriptRoot/L12DeployTarget.ps1"
        $sshOptions=@(Resolve-L12SshOptions -RepositoryRoot $repo -RemoteServer 'root@legion-12.com')
        ssh @sshOptions 'root@legion-12.com' "flock -n /run/lock/legion12-deploy.lock test ! -e /opt/legion12-deployment/deployment-blocked.txt"
        if ($LASTEXITCODE) {throw '发布仍在执行或存在阻塞，禁止重入'}
        $health=Invoke-RestMethod -Uri 'https://legion-12.com/health' -TimeoutSec 20
        if ($health.serverVersion -ceq $Base) {
            $old=Get-CurrentReleaseState $Base
            if ($old.immediate -and $old.version -eq $held) {
                $reopened=Complete-ReleaseHold $Base $held '更新中止，恢复原版本'
                Save-ReleaseEvent 'recovered' $reopened
                @{base=$Base;held=$held;open=$reopened.version}|ConvertTo-Json|Set-Content "$dir/recovered.json"
            }
        }
        throw
    }
} finally {
    if ($lease){$lease.Dispose()}
    Pop-Location
}
