#requires -Version 7.4
# Offline only. Pass the authenticated rules.rulings response in memory.
# Keep the returned draft in memory too. It can contain unrelated private edits.
function New-L12RulingPlan20261221 {
    [CmdletBinding()]
    param([Parameter(Mandatory)]$State)

    if ($State.key -cne 'rules.rulings' -or $null -eq $State.version) { throw '需要当前裁定库及版本号' }
    $manifest = [System.Text.Json.Nodes.JsonNode]::Parse(
        [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../docs/l12/RULE-RULINGS-20261221.json')))
    $draft = [System.Text.Json.Nodes.JsonNode]::Parse($State.draftValue)
    $public = [System.Text.Json.Nodes.JsonNode]::Parse($State.publishedValue)
    $expectedCount = 17
    if ($manifest['entries'].Count -ne $expectedCount) { throw '裁定清单条数不符' }

    function Get-RulingIndex($document) {
        if ($document['schemaVersion'].ToString() -ne '2' -or
            $document['entries'] -isnot [System.Text.Json.Nodes.JsonArray]) { throw '裁定库格式已变化' }
        $index = @{}
        foreach ($entry in $document['entries']) { $index.Add($entry['id'].ToString(), $entry) }
        return $index
    }
    $privateIndex = Get-RulingIndex $draft
    $publicIndex = Get-RulingIndex $public
    $targets = [Collections.Generic.List[object]]::new()
    $added = 0
    for ($n = 1; $n -le $expectedCount; $n++) {
        $entry = $manifest['entries'][$n-1]
        $id = 'L12-QA-20261221-{0:d2}' -f $n
        $status = if ($n -le 2) { 'published' } else { 'pending' }
        if ($entry['id'].ToString() -cne $id -or $entry['status'].ToString() -cne $status) {
            throw "裁定清单编号或状态不符 $id"
        }
        $published = $entry.DeepClone()
        $published['status'] = [System.Text.Json.Nodes.JsonValue]::Create('published')
        if ($publicIndex.ContainsKey($id)) {
            if (![System.Text.Json.Nodes.JsonNode]::DeepEquals($published, $publicIndex[$id])) {
                throw "同编号公开裁定已有变更 $id"
            }
            # Preserve any independent draft edit of a previously published item.
            continue
        }
        if ($n -le 2) { throw "已公开裁定不在当前快照中 $id" }
        foreach ($other in (@($publicIndex.Values) + @($privateIndex.Values))) {
            if ($other['id'].ToString() -ine $id -and
                $other['question'].ToString().Trim() -eq $entry['question'].ToString().Trim()) {
                throw "同题已有其他编号 $id"
            }
        }
        if ($privateIndex.ContainsKey($id)) {
            if (![System.Text.Json.Nodes.JsonNode]::DeepEquals($entry, $privateIndex[$id])) {
                throw "同编号草稿已有变更 $id"
            }
        } else {
            $draft['entries'].Add($entry.DeepClone())
            $added++
        }
        $targets.Add(@{ key = 'rules.rulings'; collection = 'entries'; itemId = $id })
    }
    $options = [System.Text.Json.JsonSerializerOptions]::new()
    $options.Encoder = [Text.Encodings.Web.JavaScriptEncoder]::Create([Text.Unicode.UnicodeRanges]::All)
    [pscustomobject]@{
        ExpectedVersion = $State.version
        Added = $added
        DraftValue = $draft.ToJsonString($options)
        Items = $targets.ToArray()
    }
}
