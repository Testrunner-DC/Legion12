[CmdletBinding()]
param(
    [ValidateSet('Test','Trial','Inventory','PrepareCold')][string]$Mode='Test',
    [string]$SourceDirectory, [string]$PreviewDirectory, [string]$Cutoff,
    [string[]]$ProtectedNames=@(), [string]$SelectedArchive,
    [string]$OutputDirectory='D:/GPT/Legion12/artifacts/release-storage'
)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
. "$PSScriptRoot/L12GeneratedStorage.ps1"
. "$PSScriptRoot/Initialize-L12BuildEnvironment.ps1" | Out-Null
$python=if ($IsWindows) {'python.exe'} else {'python3'}
$program=Join-Path $PSScriptRoot '../qa/l12_snapshot_store.py'
$dir=Assert-L12GeneratedPath -Path $OutputDirectory -Purpose 'offline snapshot trial'
$null=[IO.Directory]::CreateDirectory($dir)
if ($Mode -eq 'Test') {
    & $python -X utf8 -B "$PSScriptRoot/../../scripts/test-l12-snapshot-store.py" $dir
} else {
    $source=Assert-L12GeneratedPath -Path $SourceDirectory -Purpose 'offline copy only'
    if ($Mode -in @('Inventory','PrepareCold')) {
        $policy=Get-Content 'D:/GPT/Legion12/artifacts/nas-storage/active-policy.json' -Raw|ConvertFrom-Json
        if ($policy.status -ne 'active' -or $policy.keepLatestGroups -lt 2){throw '冷存策略未确认'}
        $pins=@(foreach($item in $ProtectedNames){"--protect=$item"})
        $inventory=& $python -X utf8 -B $program inventory $source --keep $policy.keepLatestGroups @pins
        if ($LASTEXITCODE) {throw '只读归档检查失败'}
        if ($Mode -eq 'Inventory') { $inventory; return }
        $eligible=@($inventory | ConvertFrom-Json | Where-Object {
            $_.reason -eq 'copy-review' -and $_.name -ceq $SelectedArchive
        })
        if ($eligible.Count -ne 1) {throw '仅可选定一份完整、非保留且校验通过的快照'}
        $id='runtime-'+[guid]::NewGuid().ToString('N')
        $stage=Assert-L12GeneratedPath -Path "$dir/$id" -Purpose 'NAS cold copy staging'
        $null=New-Item -ItemType Directory -Path $stage
        foreach ($suffix in @('','.sha256','.proof.json')) {
            $leaf=$SelectedArchive+$suffix
            $null=Assert-L12GeneratedPath -Path "$source/$leaf" -Purpose 'verified offline snapshot'
            Copy-Item -LiteralPath "$source/$leaf" -Destination "$stage/$leaf"
        }
        $check=& $python -X utf8 -B $program inventory $stage
        if ($LASTEXITCODE){throw '归档副本校验失败'}
        $staged=@($check | ConvertFrom-Json)
        if ($staged.Count -ne 1 -or $staged[0].reason -cne 'recent' -or
            $staged[0].name -cne $SelectedArchive -or $staged[0].groupSha256 -cne $eligible[0].groupSha256 -or
            $staged[0].groupBytes -ne $eligible[0].groupBytes) {
            throw '暂存三件套与最初核验的选定组不一致，不生成转存计划'
        }
        $plan=[ordered]@{schema=1;status='active';destinationRoot=$policy.destinationRoot;layout='grouped';groupName=$id
            entries=@(@{id=$id;enabled=$true;sourceRoot=$stage;destinationSubdirectory='runtime';retireSourceAfterVerification=$false})}
        $plan|ConvertTo-Json -Depth 4|Set-Content -LiteralPath "$dir/$id.json" -Encoding utf8
        Write-Output "$dir/$id.json"
    } else {
        if (!$PreviewDirectory -or !$Cutoff){throw '需要预复制目录及带时区的截止时间'}
        $base=Assert-L12GeneratedPath -Path $PreviewDirectory -Purpose 'offline preview'
        $dest=Assert-L12GeneratedPath -Path "$dir/trial-$([guid]::NewGuid().ToString('N'))" -Purpose 'isolated restore'
        foreach ($root in @($source,$base)) {
            if ($dest.StartsWith($root.TrimEnd('\')+'\',[StringComparison]::OrdinalIgnoreCase)){throw '输出不得在源目录内'}
        }
        & $python -X utf8 -B $program trial $source --preview $base --output $dest --cutoff $Cutoff
    }
}
if ($LASTEXITCODE -ne 0){throw '快照验证失败，保留现场'}
