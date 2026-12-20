#requires -Version 7.4
# Read the same bytes for validation and registration. Reject ambiguous JSON and implicit conversions.
function Read-L12WatchdogPlan([string]$Path, [string]$ExpectedHash, [bool]$Recovery) {
    $bytes=[IO.File]::ReadAllBytes($Path)
    $hash=[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($bytes))
    if ($ExpectedHash -and $hash -ine $ExpectedHash) {throw 'L12_WATCHDOG_PLAN_CHANGED'}
    $json=[Text.UTF8Encoding]::new($false,$true).GetString($bytes).TrimStart([char]0xfeff)
    $doc=[Text.Json.JsonDocument]::Parse($json,[Text.Json.JsonDocumentOptions]::new())
    try {
        $fields=@{}
        foreach($field in $doc.RootElement.EnumerateObject()){
            if ($fields.ContainsKey($field.Name)) {throw 'L12_WATCHDOG_DUPLICATE_FIELD'}
            $fields[$field.Name]=$field.Value
        }
        $schema=$fields.schema.GetInt32()
        $base=$fields.base.GetString()
        $target=$fields.target.GetString()
        $version=$fields.maintenanceVersion.GetInt64()
        $recoverAllowed=$fields.recoverAuthorized.GetBoolean()
        $ref=if($fields.ContainsKey('authorizationRef')){$fields.authorizationRef.GetString()}else{''}
        $grace=if($fields.ContainsKey('graceMinutes')){$fields.graceMinutes.GetInt32()}else{20}
        if ($schema -ne 1 -or $version -lt 1 -or $base -cnotmatch '\A[0-9a-f]{40}\z' -or
            $target -cnotmatch '\A[0-9a-f]{40}\z' -or $base -eq $target -or $grace -lt 1 -or $grace -gt 120){
            throw 'L12_WATCHDOG_PLAN_INVALID'
        }
        foreach($name in 'plannedDeployUtc','expiresUtc'){
            if ($fields[$name].GetString() -cnotmatch '(?:Z|[+-]\d{2}:\d{2})\z'){throw 'L12_WATCHDOG_OFFSET_REQUIRED'}
        }
        $due=$fields.plannedDeployUtc.GetDateTimeOffset().AddMinutes($grace)
        $expires=$fields.expiresUtc.GetDateTimeOffset()
        if ($expires -le $due) {throw 'L12_WATCHDOG_PLAN_EXPIRY_ORDER'}
        if ($Recovery -and (!$recoverAllowed -or [string]::IsNullOrWhiteSpace($ref))) {
            throw 'L12_WATCHDOG_RECOVERY_NOT_AUTHORIZED'
        }
        [pscustomobject]@{base=$base;target=$target;maintenanceVersion=$version;due=$due;expires=$expires;hash=$hash}
    } finally {$doc.Dispose()}
}
