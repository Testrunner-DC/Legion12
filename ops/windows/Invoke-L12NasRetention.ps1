[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$PolicyPath,
    [ValidateSet('Plan','Apply')][string]$Mode = 'Plan',
    [string]$ReceiptDirectory = 'D:\GPT\Legion12\artifacts\nas-storage\retention',
    [ValidateRange(2,20)][int]$KeepLatestGroups = 2,
    [ValidateRange(7,3650)][int]$UnpinnedMaxAgeDays = 90
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot 'L12GeneratedStorage.ps1')
$script:ReceiptRoot = Assert-L12GeneratedPath -Path $ReceiptDirectory -Purpose 'NAS retention receipts'
if (-not (Test-Path -LiteralPath $script:ReceiptRoot -PathType Container)) { New-Item -ItemType Directory -Path $script:ReceiptRoot -Force | Out-Null }

function Assert-NasRoot([string]$Path) {
    if ($Path -notmatch '^\\\\[^\\]+\\[^\\]+') { throw 'L12_NAS_RETENTION_DESTINATION_NOT_UNC' }
    if ($Path -match '(^|\\)\.\.($|\\)') { throw 'L12_NAS_RETENTION_TRAVERSAL' }
    $full=[IO.Path]::GetFullPath($Path).TrimEnd('\')
    if($full -ine $Path.TrimEnd('\') -or $full -notmatch '^\\\\[^\\]+\\[^\\]+\\[^\\]+'){throw 'L12_NAS_RETENTION_ROOT'}
    return $full
}

function Write-Receipt($Value,[string]$Name) {
    $path=Join-Path $script:ReceiptRoot $Name
    $partial=$path+'.partial-'+[Guid]::NewGuid().ToString('N')
    $Value|ConvertTo-Json -Depth 16|Set-Content -LiteralPath $partial -Encoding utf8
    Move-Item -LiteralPath $partial -Destination $path -Force
    return $path
}

$policyPath=Assert-L12GeneratedPath -Path $PolicyPath -Purpose 'NAS retention policy'
$policyDigest=(Get-FileHash -LiteralPath $policyPath).Hash
$policy=Get-Content -LiteralPath $policyPath -Raw|ConvertFrom-Json
if($policy.schema -ne 1 -or $policy.status -cne 'active' -or $policy.destinationRoot -isnot [string]){throw 'L12_NAS_RETENTION_POLICY_INVALID'}
$root=Assert-NasRoot $policy.destinationRoot
$keepLatest = if($PSBoundParameters.ContainsKey('KeepLatestGroups')) { $KeepLatestGroups } elseif($policy.keepLatestGroups) { [int]$policy.keepLatestGroups } else { 2 }
$maxAge = if($PSBoundParameters.ContainsKey('UnpinnedMaxAgeDays')) { $UnpinnedMaxAgeDays } elseif($policy.unpinnedMaxAgeDays) { [int]$policy.unpinnedMaxAgeDays } else { 90 }
if($keepLatest -lt 2 -or $keepLatest -gt 20 -or $maxAge -lt 7 -or $maxAge -gt 3650){throw 'L12_NAS_RETENTION_LIMITS'}
# The scheduled job runs in Apply mode. Keep the guardrails even if a policy
# accidentally supplies smaller numbers or drops a mandatory protection.
if($maxAge -lt 90){throw 'L12_NAS_RETENTION_AGE_FLOOR'}
$protectedPrefixes=@('current','latest','proof','failure','failed','pinned','private','unresolved',
    'protected','unique','forensics','rollback','active','lease','receipt','.keep','.pinned')
if($policy.PSObject.Properties['protectedPrefixes']){
    foreach($prefix in $policy.protectedPrefixes){
        if($prefix -isnot [string] -or [string]::IsNullOrWhiteSpace($prefix)){throw 'L12_NAS_RETENTION_PREFIX'}
        $protectedPrefixes+=$prefix
    }
}

function Test-ProtectedName([string]$Name) {
    foreach($part in $Name.Split([char[]]'\/')){
        foreach($prefix in $protectedPrefixes){
            if($part.StartsWith($prefix,[StringComparison]::OrdinalIgnoreCase) -or
               ($part -replace '^(production|test|evidence)-','').StartsWith($prefix,[StringComparison]::OrdinalIgnoreCase)){return $true}
        }
        if($part -match '(?:^|[._-])(?:pinned|private|protected|failed|failure|unresolved|latest|current|rollback|hold|lock|partial)(?:[._-]|$)'){return $true}
    }
    return $false
}

function Get-RetentionClass([string]$Relative) {
    # Never infer eligibility from a generic timestamp, migration, or offload directory.
    switch -Regex ($Relative.Replace('\','/')) {
        '^groups/(production|test|evidence)-[a-z0-9][a-z0-9_.-]*$' { return $Matches[1].ToLowerInvariant() }
        '^formal-server-backups/[^/]+$|^server-backups/formal-(?:runtime-|capacity-relief-)?[0-9]{8}$|^prod-runtime-backups-\d{8}$' {return 'production'}
        '^test-runtime-snapshots-\d{8}$|^server-backups/(?:test-reserve|testrun(?:-budget)?)-\d{8}(?:-return-library)?$' {return 'test'}
        '^app-artifacts-\d{8}$|^groups/probes-\d{8}$' {return 'evidence'}
        default {return 'unknown'}
    }
}

function Assert-PlainGroup([string]$Path) {
    $full=[IO.Path]::GetFullPath($Path)
    if(!$full.StartsWith($root+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'L12_NAS_RETENTION_BOUNDARY'}
    for($cursor=$full;$cursor -ne $root;$cursor=Split-Path -Parent $cursor){
        if(!$cursor -or !$cursor.StartsWith($root+'\',[StringComparison]::OrdinalIgnoreCase) -or ((Get-Item -LiteralPath $cursor -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)){
            throw 'L12_NAS_RETENTION_LINK'
        }
    }
}

function Get-RetentionProof($Group) {
    Assert-PlainGroup $Group.path
    $meta=Join-Path $Group.path 'nas-group.json'
    Assert-PlainGroup $meta
    if((Get-FileHash -LiteralPath $meta).Hash -cne $Group.digest){throw 'L12_NAS_RETENTION_CHANGED'}
    $manifest=Get-Content -LiteralPath $meta -Raw | ConvertFrom-Json -AsHashtable
    $expected=[Collections.Generic.Dictionary[string,object]]::new([StringComparer]::OrdinalIgnoreCase)
    $parents=[Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    foreach($file in $manifest.files){
        if($file.path -isnot [string] -or $file.path -match '[:*?"<>|\x00-\x1f]|(^|[\\/])(\.{1,2}|)([\\/]|$)|[. ]([\\/]|$)' -or
           $file.path -match '(^|[\\/])nas-group\.json$' -or (Test-ProtectedName $file.path) -or
           $file.bytes -isnot [long] -and $file.bytes -isnot [int] -or $file.bytes -lt 0 -or
           $file.sha256 -isnot [string] -or $file.sha256 -cnotmatch '^[0-9a-fA-F]{64}$'){throw 'L12_NAS_RETENTION_UNSAFE_ENTRY'}
        $local=$file.path.Replace('/','\')
        if(!$expected.TryAdd($local,$file)){throw 'L12_NAS_RETENTION_DUPLICATE'}
        for($parent=[IO.Path]::GetDirectoryName($local);$parent;$parent=[IO.Path]::GetDirectoryName($parent)){
            $null=$parents.Add($parent)
        }
    }
    $pending=[Collections.Generic.Stack[string]]::new()
    $pending.Push($Group.path)
    $files=[Collections.Generic.List[string]]::new()
    $directories=[Collections.Generic.List[string]]::new()
    while($pending.Count){
        $dir=$pending.Pop()
        foreach($item in Get-ChildItem -LiteralPath $dir -Force -ErrorAction Stop){
            if($item.Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'L12_NAS_RETENTION_LINK'}
            if($item.FullName -ieq $meta){continue}
            $rel=$item.FullName.Substring($Group.path.Length+1)
            if($item.PSIsContainer){
                if(!$parents.Contains($rel)){throw 'L12_NAS_RETENTION_EXTRA_DIRECTORY'}
                $pending.Push($item.FullName)
                $directories.Add($item.FullName)
                continue
            }
            if(!$expected.ContainsKey($rel)){throw 'L12_NAS_RETENTION_EXTRA_FILE'}
            $proof=$expected[$rel]
            if($item.Length -ne $proof.bytes -or (Get-FileHash -LiteralPath $item.FullName).Hash -ine $proof.sha256){
                throw 'L12_NAS_RETENTION_CONTENT_MISMATCH'
            }
            $files.Add($item.FullName)
            $null=$expected.Remove($rel)
        }
    }
    if($expected.Count -or $files.Count -ne $Group.fileCount -or (Get-FileHash -LiteralPath $meta).Hash -cne $Group.digest){
        throw 'L12_NAS_RETENTION_INCOMPLETE'
    }
    $directories.Reverse()
    return [pscustomobject]@{files=$files;directories=$directories;meta=$meta}
}

$runId=[Guid]::NewGuid().ToString('N')
$lockPath=Join-Path $script:ReceiptRoot 'nas-retention.lock'
$lock=$null
$startedDelete=$false
$result=$null
try{
    $lock=[IO.File]::Open($lockPath,[IO.FileMode]::OpenOrCreate,[IO.FileAccess]::ReadWrite,[IO.FileShare]::None)
    if(!(Test-Path -LiteralPath $root -PathType Container)){
        $r=[ordered]@{schema=1;runId=$runId;status='paused-nas-unavailable';mode=$Mode;destination=$root;createdUtc=[DateTimeOffset]::UtcNow.ToString('o')}
        $p=Write-Receipt $r ('nas-retention-'+$runId+'.paused.json')
        return [pscustomobject]@{status=$r.status;receiptPath=$p;deleted=0}
    }
    if((Get-Item -LiteralPath $root -Force).Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'L12_NAS_RETENTION_LINK'}
    $groupDirs=[Collections.Generic.List[object]]::new()
    foreach($dir in Get-ChildItem -LiteralPath $root -Directory -Force){
        if($dir.Attributes -band [IO.FileAttributes]::ReparsePoint){continue}
        if(Test-Path -LiteralPath (Join-Path $dir.FullName 'nas-group.json') -PathType Leaf){
            $groupDirs.Add($dir)
            continue # Never consider a child of another managed tree for retirement.
        }
        foreach($child in Get-ChildItem -LiteralPath $dir.FullName -Directory -Force){
            if($child.Attributes -band [IO.FileAttributes]::ReparsePoint){continue}
            if($dir.Name -ieq 'groups' -or (Test-Path -LiteralPath (Join-Path $child.FullName 'nas-group.json') -PathType Leaf)){
                $groupDirs.Add($child)
            }
        }
    }
    $now=[DateTimeOffset]::UtcNow
    $cutoff=$now.AddDays(-$maxAge)
    $excluded=[Collections.Generic.List[string]]::new()
    $groups=@(foreach($dir in $groupDirs){
        $name=$dir.FullName.Substring($root.Length+1)
        $meta=Join-Path $dir.FullName 'nas-group.json'
        try{
            Assert-PlainGroup $meta
            $digest=(Get-FileHash -LiteralPath $meta).Hash
            $m=Get-Content -LiteralPath $meta -Raw | ConvertFrom-Json -AsHashtable
            if($m.schema -ne 1 -or $m.status -cne 'verified' -or $m.cleanupEligible -isnot [bool] -or !$m.cleanupEligible -or
               $m.layout -cnotin @('legacy-in-place','grouped') -or $m.group -cne $dir.Name -or $m.pinned -isnot [bool] -or
               $m.files -isnot [array] -or $m.files.Count -lt 1 -or $m.fileCount -isnot [long] -and $m.fileCount -isnot [int] -or $m.fileCount -ne $m.files.Count -or
               $m.completedUtc -isnot [datetime] -and $m.completedUtc -isnot [string]){throw 'invalid'}
            $date=[DateTimeOffset]$m.completedUtc
            if($date -gt $now -or $date.Year -lt 2000 -or $digest -cne (Get-FileHash -LiteralPath $meta).Hash){throw 'date-or-change'}
            $sum=[long]0
            foreach($file in $m.files){
                if($file.bytes -isnot [long] -and $file.bytes -isnot [int] -or $file.bytes -lt 0 -or $file.sha256 -cnotmatch '^[a-fA-F0-9]{64}$'){throw 'invalid-file'}
                $sum+=$file.bytes
            }
            $class=Get-RetentionClass $name
            # Receipt-only, mixed live database and incomplete bundles are never backups.
            $bundles=@()
            $mixed=$false
            if($class -in @('production','test')){
                $bundles=@($m.files|Where-Object {$_.path -match '\.(?:gz|zip|7z|tar|zst)$' -and $_.bytes -gt 0})
                $mixed=!$bundles.Count -or @($m.files|Where-Object {$_.path -notmatch '\.(?:gz|zip|7z|tar|zst|json|sha256)$'}).Count -gt 0 -or
                    @($m.files|Where-Object {$_.path -match '\.sha256$'}).Count -lt $bundles.Count
            }
            $snapshotDate=$null
            if ($name.Replace('\','/') -like 'formal-server-backups/*') {
                if ($bundles.Count -ne 1 -or $bundles[0].path -cnotmatch '(?:^|[/\\])runtime-before-[0-9a-f]{12}-(\d{8}T\d{6}Z)\.tar\.gz$') {
                    $mixed=$true
                } else {
                    $snapshotDate=[DateTimeOffset]::ParseExact($Matches[1],"yyyyMMdd'T'HHmmss'Z'",
                        [Globalization.CultureInfo]::InvariantCulture,[Globalization.DateTimeStyles]::AssumeUniversal).ToOffset([TimeSpan]::FromHours(8))
                    if ($snapshotDate -gt $now) {throw 'future-snapshot'}
                }
            }
            $pointKey=if($bundles.Count){@($bundles.sha256|Sort-Object -Unique) -join ','}else{$digest}
            $reason=if($m.pinned -or (Test-ProtectedName $name)){'protected'}
                elseif($class -eq 'unknown'){'unknown'}
                elseif($mixed){'incomplete-or-mixed'}
                elseif(@(Get-ChildItem -LiteralPath $dir.FullName -Force | Where-Object {Test-ProtectedName $_.Name}).Count){'protected'}
                else{'retained'}
            [pscustomobject]@{name=$name;path=$dir.FullName;class=$class;completedUtc=$date;reason=$reason;snapshotDate=$snapshotDate
                fileCount=$m.files.Count;bytes=$sum;digest=$digest;pointKey=$pointKey;expiresUtc=$date.AddDays($maxAge)}
        }catch{$excluded.Add($name)}
    })
    # Additional keep set for standard production snapshots. Index by creation
    # time, not transfer time. One digest fills at most one period per cadence.
    $tiers=[Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    $days=@{}; $weeks=@{}; $months=@{}
    $snapshots=@($groups | Where-Object { $_.snapshotDate -and $_.reason -eq 'retained' } |
        Group-Object pointKey | ForEach-Object { $_.Group | Sort-Object snapshotDate | Select-Object -First 1 } |
        Sort-Object snapshotDate -Descending)
    foreach ($g in $snapshots) {
        $d=$g.snapshotDate.Date
        $week=$d.AddDays(-(([int]$d.DayOfWeek + 6) % 7))
        $month=$d.ToString('yyyy-MM',[Globalization.CultureInfo]::InvariantCulture)
        if ($days.Count -lt 7 -and !$days.ContainsKey($d)) {$days[$d]=$true; $null=$tiers.Add($g.pointKey)}
        if ($weeks.Count -lt 4 -and !$weeks.ContainsKey($week)) {$weeks[$week]=$true; $null=$tiers.Add($g.pointKey)}
        if ($months.Count -lt 3 -and !$months.ContainsKey($month)) {$months[$month]=$true; $null=$tiers.Add($g.pointKey)}
    }
    $ordered=@($groups|Sort-Object @{Expression='completedUtc';Descending=$true},name)
    $keep=@($ordered|Select-Object -First $keepLatest)
    $latest=[ordered]@{}
    $due=[Collections.Generic.List[object]]::new()
    foreach($class in 'production','test','evidence'){
        # Pinned and exceptional material never displaces a regular recovery point.
        $pool=@($ordered|Where-Object {$_.class -eq $class -and $_.reason -eq 'retained'})
        $newest=@($pool|Select-Object -First $keepLatest)
        $points=[Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
        $recent=@($pool|Where-Object {$points.Add($_.pointKey)}|Select-Object -First $keepLatest)
        $latest[$class]=@($recent|ForEach-Object name)
        foreach($g in $pool){
            if($recent.Count -lt $keepLatest -or $keep -contains $g -or $recent -contains $g -or $newest -contains $g){$g.reason='recent';continue}
            if ($tiers.Contains($g.pointKey)) {$g.reason='calendar';continue}
            if($g.completedUtc -lt $cutoff){$g.reason='due';$due.Add($g)}
        }
    }
    $candidates=[Collections.Generic.List[object]]::new()
    $blocked=$null
    $anchorsByClass=@{}
    # Freeze the initial keep set. Preflight every due group before the first removal.
    foreach($review in @($due|Sort-Object completedUtc,name)){
        try{
            if(!$anchorsByClass.ContainsKey($review.class)){
                $anchors=@($ordered|Where-Object {$latest[$review.class] -contains $_.name})
                if($anchors.Count -lt $keepLatest){throw 'L12_NAS_RETENTION_TOO_FEW_RETAINED'}
                foreach($anchor in $anchors){$null=Get-RetentionProof $anchor}
                $anchorsByClass[$review.class]=$anchors
            }
            $null=Get-RetentionProof $review
            $review.reason='eligible'
            $candidates.Add($review)
        }catch{
            $blocked=$_.Exception.Message
            $review.reason='blocked'
            break
        }
    }
    $result=[ordered]@{schema=1;runId=$runId;status=if($blocked){'blocked-preserved'}elseif($candidates.Count){'candidate-found'}else{'nothing-eligible'}
        mode=$Mode;destination=$root;keepLatestGroups=$keepLatest;unpinnedMaxAgeDays=$maxAge;groupCount=$groups.Count
        protectedByClass=@($ordered|Where-Object reason -eq 'protected'|Select-Object name,class)
        kept=@($keep|ForEach-Object name);latestByClass=$latest;excluded=@($excluded);pendingReview=$due.Count;blocked=$blocked
        manifestBytes=if($groups.Count){[long]($groups|Measure-Object bytes -Sum).Sum}else{0}
        inventory=@($ordered|Select-Object name,class,completedUtc,expiresUtc,reason,fileCount,bytes)
        candidate=if(!$blocked -and $candidates.Count){$candidates[0].name}else{$null}
        candidates=@(if(!$blocked){$candidates|ForEach-Object name});deleted=$false;deletedCount=0;deletedBytes=0;createdUtc=$now.ToString('o')}
    if($Mode -eq 'Apply' -and !$blocked -and $candidates.Count){
        $null=Write-Receipt $result ('nas-retention-'+$runId+'.before.json')
        foreach($candidate in $candidates){
            $sequence=$result.deletedCount+1
            $step=[ordered]@{schema=1;runId=$runId;sequence=$sequence;name=$candidate.name;class=$candidate.class
                status='verified';bytes=$candidate.bytes;fileCount=$candidate.fileCount;manifestSha256=$candidate.digest
                anchors=$latest[$candidate.class];createdUtc=[DateTimeOffset]::UtcNow.ToString('o')}
            $stepName='nas-retention-'+$runId+'-'+$sequence
            $null=Write-Receipt $step ($stepName+'.before.json')
            foreach($anchor in $anchorsByClass[$candidate.class]){$null=Get-RetentionProof $anchor}
            $proof=Get-RetentionProof $candidate
            if((Get-FileHash -LiteralPath $policyPath).Hash -cne $policyDigest){throw 'L12_NAS_RETENTION_POLICY_CHANGED'}
            Assert-PlainGroup $candidate.path
            # No recursive remove. Concurrent unlisted additions survive and prevent directory removal.
            $startedDelete=$true
            foreach($file in $proof.files){
                Assert-PlainGroup $file
                Remove-Item -LiteralPath $file -Force -ErrorAction Stop
            }
            foreach($directory in $proof.directories){
                Assert-PlainGroup $directory
                [IO.Directory]::Delete($directory,$false)
            }
            if(@(Get-ChildItem -LiteralPath $candidate.path -Force).Count -ne 1){throw 'L12_NAS_RETENTION_CONCURRENT_CHANGE'}
            Remove-Item -LiteralPath $proof.meta -Force -ErrorAction Stop
            [IO.Directory]::Delete($candidate.path,$false)
            if(Test-Path -LiteralPath $candidate.path){throw 'L12_NAS_RETENTION_DELETE_FAILED'}
            $result.deletedCount++
            $result.deletedBytes+=$candidate.bytes
            $step.status='deleted'
            $step['completedUtc']=[DateTimeOffset]::UtcNow.ToString('o')
            $null=Write-Receipt $step ($stepName+'.deleted.json')
        }
        $result.status='deleted-verified-groups'
        $result.deleted=$true
    }
    $p=Write-Receipt $result ('nas-retention-'+$runId+'.json')
    if($blocked -and $Mode -eq 'Apply'){throw 'L12_NAS_RETENTION_PROOF_BLOCKED'}
    [pscustomobject]@{status=$result.status;receiptPath=$p;deleted=$result.deletedCount}
}catch{
    $r=[ordered]@{schema=1;runId=$runId;status=if($startedDelete){'failed-inspect-partial'}else{'failed-preserved'}
        mode=$Mode;completedDeletes=if($result){$result.deletedCount}else{0};error=$_.Exception.Message;createdUtc=[DateTimeOffset]::UtcNow.ToString('o')}
    $p=Write-Receipt $r ('nas-retention-'+$runId+'.failure.json')
    throw ('L12_NAS_RETENTION_FAILED receipt='+$p+' error='+$_.Exception.Message)
}finally{if($lock){$lock.Dispose()}}
