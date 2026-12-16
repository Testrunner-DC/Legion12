# Each job owns its process, SQLite pools, TEMP, MSBuild outputs and result files.
# Only the parent may promote a successful receipt into stage-cache.json.
function Start-L12SuiteJob {
    param([string]$Root,[string]$Cache,[string]$Evidence,[ValidateSet('platform','rules')]$Stage,
          [string]$Project,[bool]$OmitTrx)
    Start-Job -Name "L12-$Stage" -WorkingDirectory $Root -ArgumentList $Root,$Cache,$Evidence,$Stage,$Project,$OmitTrx -ScriptBlock {
        param($Root,$Cache,$Evidence,$Stage,$Project,$OmitTrx)
        $ErrorActionPreference='Stop'
        Set-Location -LiteralPath $Root
        . ./ops/windows/L12GeneratedStorage.ps1
        . ./scripts/lib/l12-test-storage.ps1
        if (!$env:L12_WORK_CACHE) {throw 'missing shared build environment'}
        $id=[guid]::NewGuid().ToString('N').Substring(0,12)
        $build=Join-Path $Cache "q/$id"
        $tmp=Join-Path $Cache 't/q'
        foreach($path in @($build,$tmp,$Evidence)){
            $null=Assert-L12GeneratedPath -Path $path -Purpose 'isolated release suite'
        }
        if(Test-Path -LiteralPath $build){throw 'build collision'}
        $null=New-Item -ItemType Directory -Path $build
        $argv=@('test',$Project,'--configuration','Release','--artifacts-path',$build,'-p:BuildInParallel=false')
        if(!$OmitTrx){$argv+=@('--logger',"trx;LogFileName=$Stage.trx",'--results-directory',$Evidence)}
        $clock=[Diagnostics.Stopwatch]::StartNew()
        $log=Join-Path $Evidence "$Stage.log"
        $passed=$false
        try {
            Invoke-L12TestRun -Executable dotnet -Arguments ($argv+@('--','xUnit.ParallelizeTestCollections=false')) -Label $Stage -TemporaryBase $tmp -EvidenceBase (Join-Path $Evidence 'test-storage') *> $log
            $passed=$true
            [pscustomobject]@{stage=$Stage;seconds=$clock.Elapsed.TotalSeconds;passed=$true}
        } finally {
            # Leave failed builds for diagnosis. A successful job owns one newly-created directory only.
            if($passed -and (Test-Path -LiteralPath $build) -and (Split-Path $build -Leaf) -eq $id){
                $null=Assert-L12GeneratedPath -Path $build -Purpose 'isolated successful suite'
                @(Get-L12PlainTestTree $build) | Out-Null
                Remove-Item -LiteralPath $build -Recurse -Force
            }
        }
    }
}

function Wait-L12SuiteJobs {
    param($Jobs, $Evidence, $Binding, $CachePath, $Timings)
    $failures = @()
    foreach ($name in $Jobs.Keys) {
        $job = $Jobs[$name]
        $null = Wait-Job -Job $job
        $results = @(Receive-Job -Job $job -ErrorAction Continue)
        $ok = $job.State -eq 'Completed' -and $results.Count -eq 1 -and $results[0].stage -ceq $name -and $results[0].passed -eq $true
        $entry = [pscustomobject]@{passed=$ok;evidenceDirectory=$Evidence}
        if (!$ok -or !(Test-L12StageEvidence -Entry $entry -Label $name)) {
            $failures += $name
            continue
        }
        $ms = [math]::Round(1000 * $results[0].seconds,1)
        $Timings.Add([ordered]@{stage=$name;elapsedMilliseconds=$ms;passed=$true;parallel=$true})
        Save-L12StageCache -Path $CachePath -Binding $Binding -Stage $name -EvidenceDirectory $Evidence
        Write-Host "[L12 验证] 独立阶段 $name 通过，耗时 $ms ms"
    }
    if ($failures.Count) { throw "独立验证未通过 $failures，请检查 $Evidence" }
}
