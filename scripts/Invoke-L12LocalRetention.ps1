# Run once at local batch close. No scheduled task, deployment, or server mutation.
[CmdletBinding()]
param(
    [ValidateSet('All','Packages','Builds')][string]$Scope='All',
    [string]$ProductionCommit, [string]$TestCommit, [string]$RollbackCommit,
    [string[]]$PendingCommits=@(),
    [switch]$IfDue,
    [switch]$Apply
)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$root='D:\GPT\Legion12'
$repo=[IO.Path]::GetFullPath("$PSScriptRoot\..")
. "$repo\ops\windows\L12GeneratedStorage.ps1"
. "$PSScriptRoot\lib\l12-package-retirement.ps1"
Assert-L12RetentionPath $root $repo
$top=git -C $repo rev-parse --show-toplevel
if ($LASTEXITCODE -or [IO.Path]::GetFullPath($top) -ine $repo) { throw 'Checkout mismatch' }
$head=git -C $repo rev-parse HEAD
if ($LASTEXITCODE -or $head -cnotmatch '^[a-f0-9]{40}$') { throw 'Missing HEAD' }
foreach ($dir in @("$root\artifacts","$root\cache\primary")) {
    $null=Assert-L12GeneratedPath $dir
    Assert-L12RetentionPath $root $dir
}
if ($IfDue -and !(Test-L12RetentionDue $root ([IO.DriveInfo]::new('D')).AvailableFreeSpace)) {
    return [pscustomobject]@{state='not-due';applied=$false}
}
if ($Scope -ne 'Builds' -and !$ProductionCommit -and !$TestCommit -and !$RollbackCommit) {
    $ProductionCommit,$TestCommit,$RollbackCommit=Get-L12AutomaticPins $root
}
$required=@($ProductionCommit,$TestCommit,$RollbackCommit)
if ($Scope -ne 'Builds') {
    foreach ($id in ($required+$PendingCommits)) {
        if ($id -cnotmatch '^[a-f0-9]{40}$') { throw 'Full production, test, rollback and pending commits required' }
    }
    $ancestors=[Collections.Generic.HashSet[string]]::new([string[]]@(git -C $repo rev-list $ProductionCommit))
    if ($LASTEXITCODE -or !$ancestors.Contains($RollbackCommit)) { throw 'Cannot verify production history' }
}
$guard=$null
$log=''
try {
    if ($Apply) {
        $output=Assert-L12GeneratedPath "$root\artifacts\local-retirement"
        $null=New-Item -ItemType Directory -Path $output -Force
        Assert-L12RetentionPath $root $output
        $lockPath=Join-Path $output 'run.lock'
        if (Test-Path -LiteralPath $lockPath) { Assert-L12RetentionPath $root $lockPath }
        $guard=[IO.File]::Open($lockPath,'OpenOrCreate','ReadWrite','None')
        $log=Join-Path $output ("{0:yyyyMMddTHHmmssZ}-{1:N}.jsonl" -f [datetime]::UtcNow,[guid]::NewGuid())
        $null=New-Item -Path $log -ItemType File
        @{state='begin';head=$head;scope=$Scope;pins=$required+$PendingCommits} | ConvertTo-Json -Compress | Add-Content -LiteralPath $log
    }
    $packages=@()
    if ($Scope -ne 'Builds') {
        $packages=@(Invoke-L12PackageRetirement -Root $root -Required $required -Pending ($PendingCommits+@($head)) -Ancestors $ancestors -Log $log -Apply:$Apply)
    }
    $builds=@()
    if ($Scope -ne 'Packages') {
        . "$PSScriptRoot\lib\l12-build-retirement.ps1"
        $builds=@(Invoke-L12BuildRetirement -Root $root -Apply:$Apply)
    }
    $report=[pscustomobject]@{state='complete';scope=$Scope;applied=[bool]$Apply;log=$log;packages=$packages;builds=$builds}
    if ($Apply) { $report | ConvertTo-Json -Depth 8 -Compress | Add-Content -LiteralPath $log }
    $report
} finally {
    if ($guard) { $guard.Dispose() }
}
