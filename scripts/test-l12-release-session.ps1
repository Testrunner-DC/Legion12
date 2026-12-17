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
$start='1'*40
$target='2'*40
$fixture=@{version=9;maintenance=$false;scheduled=$false;games=0;commit=$start;deploys=0;ends=0;reply='index';files='服务端WebSocket/game.cs';post='';fail=$false;logins=0;logout=0;afterFinish='';postReads=0}
function git {
    $global:LASTEXITCODE=0
    switch -Wildcard ($args -join ' ') {
        'rev-parse HEAD' { $target }
        'ls-remote *' { $target + ' refs/heads/main' }
        'merge-base *' {}
        '* diff *' { $fixture.files }
        'status *' {}
        default {throw "Unexpected Git call $args"}
    }
}
function ssh { $global:LASTEXITCODE=0 }
function node { $global:LASTEXITCODE=0 }
function Invoke-WebRequest {
    param($Uri,$Headers,$MaximumRedirection,$TimeoutSec)
    [pscustomobject]@{RawContentStream=[IO.MemoryStream]::new([Text.Encoding]::UTF8.GetBytes($fixture.reply))}
}
function Get-TestReleaseConfig {
    [pscustomobject]@{version=$fixture.version;immediateMaintenance=[pscustomobject]@{enabled=$fixture.maintenance;startedAt='2026-12-17T08:57:51.2562792+08:00'}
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
function Resolve-L12SshOptions {param($RepositoryRoot,$RemoteServer);return '-offline'}
'@|Set-Content "$tools/L12DeployTarget.ps1"
@'
param($ArtifactManifest,[switch]$PreparedRelease,$SnapshotCodec,[switch]$DryRun)
if (!$PreparedRelease){throw 'missing stage flag'}
if (!$DryRun){
    if (!$fixture.maintenance){throw 'no maintenance'}
    $fixture.deploys++
    if ($fixture.fail){exit 1}
    $fixture.commit=$target
}
exit 0
'@|Set-Content "$tools/deploy-l12-production.ps1"
@'
param($ProductionBaseCommit,$OutputDirectory,[switch]$ParallelQualification)
$folder=Join-Path $OutputDirectory $target
$null=[IO.Directory]::CreateDirectory("$folder/opcgpro-vue/dist")
[IO.File]::WriteAllText("$folder/opcgpro-vue/dist/index.html",'index')
$archive="$folder/test.tar.gz"
tar -czf $archive -C $folder ./opcgpro-vue
if ($LASTEXITCODE){throw 'test archive'}
$sha=(Get-FileHash $archive).Hash.ToLowerInvariant()
@{releaseBaseCommit=$ProductionBaseCommit;commit=$target;releaseArchive=$archive;releaseSha256=$sha;
cardAssetsArchive=$archive;cardAssetsSha256=$sha}|ConvertTo-Json|Set-Content "$folder/l12-release-$target.json"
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
    & $scriptFile @options -Phase Prepare
    $fixture.games=1
    Expect-Rejection {& $scriptFile @options -Phase Publish}
    if ($fixture.maintenance -or $fixture.deploys){throw 'interrupted active game'}
    $fixture.games=0
    $fixture.reply='wrong version'
    Expect-Rejection {& $scriptFile @options -Phase Publish}
    if (!$fixture.maintenance -or $fixture.deploys -ne 1 -or $fixture.ends){throw 'opened before verification'}
    $fixture.reply='index'
    $fixture.version++
    Expect-Rejection {& $scriptFile @options -Phase Resume}
    if ($fixture.ends){throw 'foreign maintenance ended'}
    $fixture.version--
    & $scriptFile @options -Phase Resume
    & $scriptFile @options -Phase Resume
    Expect-Rejection {& $scriptFile @options -Phase Publish}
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
    $priorLogins=$fixture.logins
    $priorReads=$fixture.postReads
    & $scriptFile @options -Phase Publish -AdoptImmediateVersion $manual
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
