#requires -Version 7.4
# Run the actual session and maintenance commands against disposable fake programs.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$OutputRoot)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
. "$PSScriptRoot/../ops/windows/L12GeneratedStorage.ps1"
$root=Assert-L12GeneratedPath -Path (Join-Path $OutputRoot ([guid]::NewGuid().ToString('N'))) -Purpose 'session fixtures'
$tools=Join-Path $root 'ops/windows'
$null=New-Item -ItemType Directory -Path $tools
foreach ($file in 'End-L12ImmediateMaintenance','Invoke-L12ReleaseSession','L12GeneratedStorage'){
    Copy-Item "$PSScriptRoot/../ops/windows/$file.ps1" "$tools/$file.ps1"
}
$null=New-Item -ItemType Directory -Path "$root/ops/server"
Copy-Item "$PSScriptRoot/../ops/server/l12-release-capacity.py" "$root/ops/server/"
$start='1'*40
$target='2'*40
$fixture=@{version=9;maintenance=$false;scheduled=$false;games=0;commit=$start;deploys=0;ends=0;reply='index';files='服务端WebSocket/game.cs';post='';fail=$false;logins=0;logout=0;afterFinish='';postReads=0;remote='';prune=$false}
function git {
    $global:LASTEXITCODE=0
    switch -Wildcard ($args -join ' ') {
        'rev-parse HEAD' { $target }
        'ls-remote *' { $pushed=$target; if ($fixture.remote) { $pushed=$fixture.remote }; $pushed + ' refs/heads/main' }
        'merge-base *' {}
        '* diff *' { $fixture.files }
        'status *' {}
        default {throw "Unexpected Git call $args"}
    }
}
$fixture.probes=0
$fixture.builds=0
$fixture.free=24GB
$fixture.peak=4732946142L
$fixture.cacheHit=$true
$fixture.staged=0L
$fixture.problem=''
function ssh {
    $global:LASTEXITCODE=0
    $command=$args[-1]
    if ($command.StartsWith('flock -n ')) {return}
    if ($args -notcontains '-offline' -or $args -notcontains '-T' -or
        $command -cnotmatch 'timeout 60 python3 -I -B - (before-build|before-hold) ([a-f0-9]{40}) (-|[a-f0-9]{64})$'){
        throw 'unexpected remote invocation'
    }
    $stage=$Matches[1];$commit=$Matches[2];$asset=$Matches[3]
    $source=($input -join '').Trim()
    if ($source -cne (Get-Content "$tools/../server/l12-release-capacity.py" -Raw).Trim() -or $commit -cne $target){
        throw 'probe input or candidate missing'
    }
    $hold=$stage -eq 'before-hold'
    if ($hold) {
        $sha=(Get-FileHash "$root/cache/$target/test.tar.gz").Hash.ToLowerInvariant()
        if (!$command.Contains("echo '$sha  /opt/legion12-deployment/incoming/l12-release-$target.tar.gz' | sha256sum --check --status - && ") -or $asset -cne ('a'*64)){
            throw 'unverified candidate'
        }
    } elseif ($asset -ne '-' -or !$command.StartsWith('timeout ')) {throw 'build should not require an archive'}
    $fixture.probes++
    $report=@{schema=1;stage=$stage;commit=$target;cardHash=$asset;runtimePresent=$true
        freeBytes=$fixture.free;archiveBytes=$fixture.peak;largestBytes=$fixture.peak;archiveCount=1
        sidecarSets=1;pinnedMarkers=0;partialFiles=0;cardCached=($hold -and $fixture.cacheHit)
        stagedCardBytes=if($hold){$fixture.staged}else{0}}
    switch($fixture.problem){
        'exit' {$global:LASTEXITCODE=1;return}
        'drift' {$report.commit=$start}
        'stage' {$report.stage='unknown'}
        'missing' {$report.Remove('freeBytes')}
        'bad-schema' {$report.schema=$true}
        'bad-id' {$report.commit=@($target)}
        'invalid' {$report.freeBytes='24000000000'}
        'negative' {$report.stagedCardBytes=-1}
        'extra' {'banner'}
        'counts' {$report.sidecarSets=2}
    }
    $report|ConvertTo-Json -Compress
}
function node { $global:LASTEXITCODE=0 }
function Invoke-WebRequest {
    param($Uri,$Headers,$MaximumRedirection,$TimeoutSec)
    [pscustomobject]@{RawContentStream=[IO.MemoryStream]::new([Text.Encoding]::UTF8.GetBytes($fixture.reply))}
}
$fixture.started='2026-12-17T08:57:51.2562792+08:00'
function Get-TestReleaseConfig {
    [pscustomobject]@{version=$fixture.version;immediateMaintenance=[pscustomobject]@{enabled=$fixture.maintenance;startedAt=$fixture.started}
        config=[pscustomobject]@{maintenance=[pscustomobject]@{enabled=$fixture.scheduled}}}
}
function Invoke-RestMethod {
    param($Uri,$Headers,$Method,$Body,$ContentType,$TimeoutSec)
    $flag=$fixture.maintenance
    if ($Uri -notlike 'https://legion-12.com/*'){throw 'mock URL'}
    switch -Wildcard ($Uri) {
        '*/api/auth/login' {$fixture.logins++;return @{token=('a'*64)}}
        '*/api/auth/sessions/current' {$fixture.logout++;return}
        '*/operations/config' {
            if ($fixture.post) {
                $fixture.postReads++
                $fixture.post=''
                if ($fixture.afterFinish -eq 'drift') {$fixture.version++}
            }
            return Get-TestReleaseConfig
        }
        '*/runtime/status' {return @{roomCount=0;activeGameCount=$fixture.games}}
        '*/deployment-drain/status' {
            return @{phase='open';activeCommit=$fixture.commit;owner=$null;stopConsumed=$false;
                fenceUnknown=(!$flag -and $fixture.afterFinish -eq 'fence')}
        }
        '*/health' {return @{serverVersion=$fixture.commit;maintenance=$flag;status=$(if($flag){'maintenance'}else{'ok'})}}
        '*/effective-policy' {return @{maintenance=@{active=$flag;immediateActive=$flag;entryBlocked=$flag;enabled=$flag}}}
    }
    $payload=$Body|ConvertFrom-Json
    if ($Method -ne 'Post' -or $payload.expectedVersion -ne $fixture.version -or $Headers['Idempotency-Key'] -ne $payload.idempotencyKey){throw 'bad maintenance request'}
    if ($Uri.EndsWith('/maintenance') -and !$flag -and $payload.expectedDurationHours -eq 1){$fixture.maintenance=$true}
    elseif ($Uri.EndsWith('/maintenance/end') -and $flag){$fixture.maintenance=$false;$fixture.ends++;$fixture.post='finished'}
    else {throw 'unexpected mutation'}
    $fixture.version++
    return @{applied=$true;current=(Get-TestReleaseConfig)}
}
@'
function Resolve-L12SshOptions {
    param($RepositoryRoot,$RemoteServer)
    if ($fixture.problem -eq 'options'){throw 'synthetic host resolution error'}
    return '-offline'
}
'@|Set-Content "$tools/L12DeployTarget.ps1"
@'
param($ArtifactManifest,[switch]$PreparedRelease,$SnapshotCodec,[switch]$DryRun,[switch]$LocalCandidate,[switch]$PruneRuntimeBackups)
if (!$PreparedRelease){throw 'missing stage flag'}
if ($LocalCandidate -and !$DryRun){throw 'local candidate is dry-run only'}
if (!$DryRun){
    if (!$fixture.maintenance){throw 'no maintenance'}
    $fixture.prune=[bool]$PruneRuntimeBackups
    $fixture.deploys++
    if ($fixture.fail){exit 1}
    $fixture.commit=$target
}
exit 0
'@|Set-Content "$tools/deploy-l12-production.ps1"
@'
param($ProductionBaseCommit,$OutputDirectory,[switch]$ParallelQualification)
$fixture.builds++
$folder=Join-Path $OutputDirectory $target
$null=[IO.Directory]::CreateDirectory("$folder/opcgpro-vue/dist")
[IO.File]::WriteAllText("$folder/opcgpro-vue/dist/index.html",'index')
$archive="$folder/test.tar.gz"
tar -czf $archive -C $folder ./opcgpro-vue
if ($LASTEXITCODE){throw 'test archive'}
$sha=(Get-FileHash $archive).Hash.ToLowerInvariant()
@{releaseBaseCommit=$ProductionBaseCommit;commit=$target;releaseArchive=$archive;releaseSha256=$sha;
cardAssetsArchive=$archive;cardAssetsSha256=$sha;cardAssetsHash=('a'*64)}|ConvertTo-Json|Set-Content "$folder/l12-release-$target.json"
exit 0
'@|Set-Content "$tools/verify-l12.ps1"
$scriptFile="$tools/Invoke-L12ReleaseSession.ps1"
$options=@{Base=$start;ArtifactRoot="$root/cache";OutputRoot="$root/receipts";ProductionAuthorized=$true}
function Expect-Rejection([scriptblock]$Call){
    $refused=$false
    try {& $Call} catch {$refused=$true}
    if (!$refused){throw 'unexpected acceptance'}
}
$oldName=$env:L12_DEPLOY_ADMIN_USERNAME
$oldPassword=$env:L12_DEPLOY_ADMIN_PASSWORD
try {
    $env:L12_DEPLOY_ADMIN_USERNAME='synthetic'
    $env:L12_DEPLOY_ADMIN_PASSWORD='fixture'
    foreach ($case in @(
        @('docs/HANDOFF.md','no-deploy'),@('ops/windows/demo.ps1','tool-review'),
        @('opcgpro-vue/src/ui.css','static-review'),@('opcgpro-vue/src/App.vue','frontend-review'),
        @('服务端WebSocket/MatchRecorder.cs','persistence'),@('服务端WebSocket/game.cs','backend')
    )){
        $fixture.files=$case[0]
        if ((& $scriptFile @options -Phase Plan).scope -ne $case[1]){throw "classification $case"}
    }
    $fixture.scheduled=$true
    Expect-Rejection {& $scriptFile @options -Phase Prepare}
    $fixture.scheduled=$false
    # Historical 12-17 values. The build gate must not assume an old release size.
    $floor=10GB+256MB+5679535370L
    if ($fixture.probes -ne 0 -or $fixture.builds -ne 0){throw 'local plan or scheduled hold accessed capacity'}
    $fixture.reclaims=0
    @'
param($Mode,$MaxGroups,[switch]$Apply)
if (!$Apply -or $Mode -ne 'Reclaim' -or $MaxGroups -ne 1){throw 'unexpected reclaim'}
$fixture.reclaims++
$fixture.free+=1
exit 0
'@|Set-Content "$tools/Invoke-L12RuntimeBackupColdCopy.ps1"
    $fixture.free=15123152896L
    $readOnly=@{Base=$start;OutputRoot="$root/readonly"}
    Expect-Rejection {& $scriptFile @readOnly -Phase Preflight}
    if ($fixture.reclaims -or (Test-Path "$root/readonly")) {throw 'preflight wrote state'}
    Expect-Rejection {& $scriptFile @options -Phase Prepare -PruneRuntimeBackups}
    Expect-Rejection {& $scriptFile @options -Phase Publish -ReclaimGroups 1}
    Expect-Rejection {& $scriptFile @options -Phase Prepare -ReclaimGroups 1}
    if ($fixture.reclaims -ne 1 -or $fixture.maintenance){throw 'capacity authorization boundary'}
    $fixture.free=15123152896L
    Expect-Rejection {& $scriptFile @options -Phase Prepare}
    $sessionDir="$root/receipts/$start-$target"
    $result=(Get-Content "$sessionDir/events.jsonl" -Tail 1|ConvertFrom-Json)
    if ($result.event -ne 'system-capacity' -or $result.facts.requiredBytes -ne $floor -or
        $result.facts.deficitBytes -ne 1562236170L -or $fixture.builds -or (Test-Path "$sessionDir/prepared.json")){
        throw 'late or inaccurate capacity shortfall'
    }
    if ($fixture.reclaims -ne 1) {throw 'ordinary Prepare reclaimed without authorization'}
    $fixture.remote='unavailable'
    Expect-Rejection {& $scriptFile @readOnly -Phase Preflight}
    $fixture.remote=''
    'PASS read-only preflight, malformed remote and separate capacity authorization'
    $fixture.free=$floor-1
    Expect-Rejection {& $scriptFile @options -Phase Prepare}
    if ($fixture.builds -or $fixture.maintenance -or $fixture.deploys){throw 'capacity gate was too late'}
    $fixture.free=$floor
    & $scriptFile @options -Phase Prepare
    if ($fixture.builds -ne 1) {throw 'exact minimum rejected'}
    $release=(Get-Item "$root/cache/$target/test.tar.gz").Length
    $fixture.free=$floor+$release-1
    Expect-Rejection {& $scriptFile @options -Phase Publish}
    $result=Get-Content "$sessionDir/events.jsonl" -Tail 1|ConvertFrom-Json
    if ($result.facts.deficitBytes -ne 1 -or $result.facts.cardUploadBytes -or $result.facts.releaseHeadroomBytes -ne $release){
        throw 'retained archive counted twice or missing release headroom'
    }
    $fixture.free=$floor+$release
    $fixture.cacheHit=$false
    Expect-Rejection {& $scriptFile @options -Phase Publish}
    $result=Get-Content "$sessionDir/events.jsonl" -Tail 1|ConvertFrom-Json
    if ($result.facts.deficitBytes -ne $release -or $result.facts.cardUploadBytes -ne $release){throw 'missing card cache not reserved'}
    $fixture.staged=$release-1
    Expect-Rejection {& $scriptFile @options -Phase Publish}
    if ((Get-Content "$sessionDir/events.jsonl" -Tail 1|ConvertFrom-Json).facts.deficitBytes -ne 1){throw 'incoming growth counted twice'}
    $fixture.cacheHit=$true
    $fixture.staged=0
    $fixture.peak++
    Expect-Rejection {& $scriptFile @options -Phase Publish}
    $fixture.peak--
    foreach($problem in 'options','exit','bad-schema','bad-id','missing','invalid','negative','drift','counts','extra','stage'){
        $fixture.problem=$problem
        Expect-Rejection {& $scriptFile @options -Phase Publish}
        if ((Get-Content "$sessionDir/events.jsonl" -Tail 1|ConvertFrom-Json).event -ne 'capacity-unavailable'){
            throw "missing failed probe receipt for $problem"
        }
    }
    $fixture.problem=''
    if ($fixture.maintenance -or $fixture.deploys -or (Test-Path "$sessionDir/owned.json")){throw 'capacity failure changed maintenance'}
    'PASS exact byte thresholds, cache loss, drift, malformed capacity, no early ownership'
    $fixture.games=1
    Expect-Rejection {& $scriptFile @options -Phase Publish}
    if ($fixture.maintenance -or $fixture.deploys){throw 'interrupted active game'}
    $fixture.games=0
    $fixture.reply='wrong version'
    Expect-Rejection {& $scriptFile @options -Phase Publish}
    if (!$fixture.maintenance -or $fixture.deploys -ne 1 -or $fixture.ends){throw 'opened before verification'}
    if ($fixture.prune){throw 'default Publish must not enable snapshot pruning without explicit authorization'}
    $fixture.reply='index'
    $fixture.free=24GB
    $beforeResume=$fixture.probes
    $fixture.version++
    Expect-Rejection {& $scriptFile @options -Phase Resume}
    if ($fixture.ends){throw 'foreign maintenance ended'}
    $fixture.version--
    $fixture.guarded=0
    Expect-Rejection {& $scriptFile @options -Phase Resume -BeforeWatchdogFinish {param($s) $fixture.guarded++;throw 'late lock'}}
    if ($fixture.ends -or $fixture.guarded -ne 1) {throw 'last watchdog check bypassed or fallback opened'}
    & $scriptFile @options -Phase Resume -BeforeWatchdogFinish {param($s) if (!$s.immediate){throw 'no hold'};$fixture.guarded++}
    if ($fixture.guarded -ne 2) {throw 'watchdog bypassed'}
    'PASS Resume guard rejects late lock without fallback and opens only after checks'
    & $scriptFile @options -Phase Resume
    Expect-Rejection {& $scriptFile @options -Phase Publish}
    if ($fixture.probes -ne $beforeResume){throw "resume took new capacity ownership"}
    if ($fixture.maintenance -or $fixture.ends -ne 1 -or $fixture.deploys -ne 1){throw 'duplicate action'}
    $options.OutputRoot="$root/failed"
    $fixture.commit=$start
    $fixture.fail=$true
    & $scriptFile @options -Phase Prepare
    Expect-Rejection {& $scriptFile @options -Phase Publish}
    if ($fixture.maintenance -or $fixture.ends -ne 2 -or $fixture.deploys -ne 2){throw 'previous release not reopened'}
    & $scriptFile @options -Phase Prepare -RefreshCandidate
    if ($fixture.maintenance -or $fixture.deploys -ne 2){throw 'rehearsal must not repeat publish'}
    $options.OutputRoot="$root/manual"
    $fixture.fail=$false
    $manual=$fixture.version
    Expect-Rejection {& $scriptFile @options -Phase Prepare -AdoptImmediateVersion $manual}
    $fixture.maintenance=$true
    $fixture.scheduled=$true
    Expect-Rejection {& $scriptFile @options -Phase Prepare -AdoptImmediateVersion $manual}
    $fixture.scheduled=$false
    Expect-Rejection {& $scriptFile @options -Phase Prepare}
    Expect-Rejection {& $scriptFile @options -Phase Prepare -AdoptImmediateVersion ($manual+1)}
    $fixture.games=1
    Expect-Rejection {& $scriptFile @options -Phase Prepare -AdoptImmediateVersion $manual}
    $fixture.games=0
    & $scriptFile @options -Phase Prepare -AdoptImmediateVersion $manual
    if (!$fixture.maintenance -or $fixture.version -ne $manual -or $fixture.deploys -ne 2){throw 'manual preflight changed state'}
    Expect-Rejection {& $scriptFile @options -Phase Publish}
    $fixture.version++
    Expect-Rejection {& $scriptFile @options -Phase Publish -AdoptImmediateVersion $manual}
    Expect-Rejection {& $scriptFile @options -Phase Publish -AdoptImmediateVersion $fixture.version}
    $fixture.version--
    $fixture.free=0
    Expect-Rejection {& $scriptFile @options -Phase Publish -AdoptImmediateVersion $manual}
    if (!$fixture.maintenance -or $fixture.ends -ne 2 -or $fixture.version -ne $manual -or
        (Test-Path "$root/manual/$start-$target/owned.json")){throw 'capacity failure took manual hold'}
    $fixture.free=24GB
    $priorLogins=$fixture.logins
    $priorReads=$fixture.postReads
    & $scriptFile @options -Phase Publish -AdoptImmediateVersion $manual -PruneRuntimeBackups
    if (!$fixture.prune){throw 'explicit -PruneRuntimeBackups was not forwarded to Publish'}
    if ($fixture.logins-$priorLogins -ne 4 -or $fixture.logout -ne $fixture.logins -or $fixture.postReads-$priorReads -ne 1) {
        throw 'unexpected login count, missing session cleanup or missing final GET'
    }
    $events=Get-Content "$root/manual/$start-$target/events.jsonl" | ConvertFrom-Json -DateKind String
    $adoption=$events | Where-Object event -eq 'assigned-existing-maintenance' | Select-Object -Last 1
    if ($adoption.facts.maintenanceStartedAt -cne '2026-12-17T00:57:51.2562792+00:00'){throw 'start timestamp lost'}
    & $scriptFile @options -Phase Resume
    if ($fixture.maintenance -or $fixture.version -ne $manual+1 -or $fixture.deploys -ne 3 -or $fixture.ends -ne 3){throw 'manual release repeated'}
    $options.OutputRoot="$root/manual-failed"
    $fixture.commit=$start
    $fixture.maintenance=$true
    $fixture.fail=$true
    $manual=$fixture.version
    & $scriptFile @options -Phase Prepare -AdoptImmediateVersion $manual
    Expect-Rejection {& $scriptFile @options -Phase Publish -AdoptImmediateVersion $manual}
    Expect-Rejection {& $scriptFile @options -Phase Resume}
    if (!$fixture.maintenance -or $fixture.version -ne $manual -or $fixture.deploys -ne 4 -or $fixture.ends -ne 3){
        throw 'failure or resume released an operator hold'
    }
    foreach ($problem in 'drift','fence'){
        $fixture.afterFinish=$problem
        $fixture.fail=$false
        $fixture.maintenance=$true
        $fixture.commit=$start
        $manual=$fixture.version
        $options.OutputRoot="$root/post-$problem"
        & $scriptFile @options -Phase Prepare -AdoptImmediateVersion $manual
        $priorEnds=$fixture.ends
        Expect-Rejection {& $scriptFile @options -Phase Publish -AdoptImmediateVersion $manual}
        $events=Get-Content "$root/post-$problem/$start-$target/events.jsonl" | ConvertFrom-Json -DateKind String
        if ($fixture.ends -ne $priorEnds+1 -or $events[-1].event -ne 'interrupted' -or ($events|Where-Object event -eq 'open')){
            throw 'bad final readback accepted or finish repeated'
        }
        $fixture.afterFinish=''
        & $scriptFile @options -Phase Resume
        if ($fixture.ends -ne $priorEnds+1){throw 'finish repeated during read-only recovery'}
    }
    $fixture.commit=$start
    $fixture.maintenance=$true
    $manual=$fixture.version
    $options.OutputRoot="$root/acceptance"
    $priorEnds=$fixture.ends
    $priorDeploys=$fixture.deploys
    Expect-Rejection {& $scriptFile @options -Phase Prepare -HoldForAcceptance -AdoptImmediateVersion $manual}
    & $scriptFile @options -Phase Prepare -AdoptImmediateVersion $manual
    & $scriptFile @options -Phase Publish -AdoptImmediateVersion $manual -HoldForAcceptance
    if (!$fixture.maintenance -or $fixture.ends -ne $priorEnds -or $fixture.deploys -ne $priorDeploys+1){throw 'premature opening'}
    $where="$root/acceptance/$start-$target"
    Expect-Rejection {& $scriptFile @options -Phase Resume}
    Expect-Rejection {& $scriptFile @options -Phase Resume -BeforeWatchdogFinish {throw 'unexpected call'}}
    if (!$fixture.maintenance -or $fixture.ends -ne $priorEnds) {throw 'business hold bypassed'}
    $proof=Get-Content "$where/owned.json" -Raw |ConvertFrom-Json -AsHashtable -DateKind String
    $proof.passed=$true
    $proof.checks=@(@{name='season-activation';passed=$true},@{name='ranked-policy';passed=$true})
    foreach ($bad in @(@{passed='false'},@{passed='true'},@{checks=@()},@{checks=@(@{name='cutover';passed=$false})},
        @{commit=$start},@{acceptanceId=('1'*32)},@{version=0},@{manifest=('0'*64)},@{maintenanceStartedAt='other'})) {
        $invalid=@{} + $proof
        foreach ($key in $bad.Keys){$invalid[$key]=$bad[$key]}
        $invalid|ConvertTo-Json -Depth 6|Set-Content "$where/business-acceptance.json"
        Expect-Rejection {& $scriptFile @options -Phase Resume}
    }
    $proof | ConvertTo-Json -Depth 6 | Set-Content "$where/business-acceptance.json"
    $priorStart=$fixture.started
    $fixture.started='2026-12-17T08:57:52.2562792+08:00'
    Expect-Rejection {& $scriptFile @options -Phase Resume}
    $fixture.started=$priorStart
    if (!$fixture.maintenance -or $fixture.ends -ne $priorEnds) {throw 'invalid acceptance released hold'}
    & $scriptFile @options -Phase Resume
    if ($fixture.maintenance -or $fixture.ends -ne $priorEnds+1 -or $fixture.deploys -ne $priorDeploys+1){throw 'repeated publish'}
    & $scriptFile @options -Phase Resume
    if ($fixture.ends -ne $priorEnds+1 -or $fixture.deploys -ne $priorDeploys+1){throw 'repeat resume'}
    'PASS Hold requires matching business acceptance before Finish'

    # Pre-push Prepare: full local verification and dry-run must not require origin/main to match yet.
    $fixture.afterFinish=''
    $fixture.fail=$false
    $fixture.games=0
    $fixture.scheduled=$false
    $fixture.maintenance=$false
    $fixture.commit=$start
    $fixture.version=9
    $fixture.remote=$start
    $options.OutputRoot="$root/prepush"
    $priorBuilds=$fixture.builds
    $priorDeploys=$fixture.deploys
    $priorEnds=$fixture.ends
    & $scriptFile @options -Phase Prepare
    if ($fixture.builds -ne $priorBuilds+1){throw 'pre-push Prepare did not run local verification'}
    $ticket=Get-Content "$root/prepush/$start-$target/prepared.json" -Raw|ConvertFrom-Json
    if ($ticket.published -isnot [bool] -or $ticket.published){throw 'pre-push ticket marked published'}
    Expect-Rejection {& $scriptFile @options -Phase Publish}
    if ($fixture.maintenance -or $fixture.deploys -ne $priorDeploys -or $fixture.ends -ne $priorEnds){throw 'unpushed candidate reached maintenance or deploy'}
    $fixture.remote=''
    'PASS pre-push Prepare: local verification and dry-run succeed, Publish waits for origin/main'
    'PASS single finish session, post-write config, fence, version, precise start and recovery'
    'PASS explicit manual hold, mismatch, live game, ticket drift, single finish, failure retains manual hold'
    'PASS release session, six scopes, scheduled maintenance, active games, mismatch, owner change, resume, no duplicate, recovery'
} finally {
    $env:L12_DEPLOY_ADMIN_USERNAME=$oldName
    $env:L12_DEPLOY_ADMIN_PASSWORD=$oldPassword
}

# Verify the real stage cache functions without executing the release script body.
. "$PSScriptRoot/../ops/windows/L12ReleaseSuites.ps1"
$gate="$PSScriptRoot/../ops/windows/verify-l12.ps1"
$tree=[Management.Automation.Language.Parser]::ParseFile($gate,[ref]$null,[ref]$null)
foreach ($method in @('Read-L12StageCache','Test-L12StageEvidence','Test-L12StageCacheEntry','Save-L12StageCache')){
    $fn=$tree.Find({param($n) $n -is [Management.Automation.Language.FunctionDefinitionAst] -and $n.Name -eq $method},$true)
    . ([scriptblock]::Create($fn.Extent.Text))
}
$binding=@{commit=$target;productionBaseCommit=$start;cardAssetsHash='assets';playerReleaseNotesSha256='notes';verifierSha256='verifier'}
$cache="$root/stages.json"
$timings=[Collections.Generic.List[object]]::new()
$jobs=@{}
foreach ($name in @('rules','platform')){
    $null=New-Item -ItemType Directory -Path "$root/$name"
    @{label=$name;status='success';exitCode=0}|ConvertTo-Json|Set-Content "$root/$name/receipt.json"
    $jobs[$name]=Start-Job -ArgumentList $name -ScriptBlock {param($stage);[pscustomobject]@{stage=$stage;passed=$true;seconds=1}}
}
try { Wait-L12SuiteJobs $jobs $root $binding $cache $timings }
finally { $jobs.Values | Wait-Job | Remove-Job }
$both=Read-L12StageCache $cache
if ($timings.Count -ne 2 -or !(Test-L12StageCacheEntry $both rules $binding rules) -or
    !(Test-L12StageCacheEntry $both platform $binding platform)){throw 'missing isolated result'}
$binding.playerReleaseNotesSha256='changed'
Save-L12StageCache $cache $binding rules $root
if (Test-L12StageCacheEntry (Read-L12StageCache $cache) platform $binding platform){throw 'stale sibling accepted'}
'PASS isolated gate receipts and invalidation'
