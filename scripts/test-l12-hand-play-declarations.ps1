[CmdletBinding()]
param([string]$ProjectRoot)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
if ([string]::IsNullOrWhiteSpace($ProjectRoot)) {
    $ProjectRoot = Split-Path -Parent $PSScriptRoot
}

function Read-Source([string]$FileName) {
    $file = Get-ChildItem -LiteralPath $ProjectRoot -Filter $FileName -Recurse -File | Select-Object -First 1
    if ($null -eq $file) { throw "Missing source file: $FileName" }
    return [System.IO.File]::ReadAllText($file.FullName, [System.Text.Encoding]::UTF8)
}

function Assert-Contains([string]$Text, [string]$Pattern, [string]$Message) {
    if ($Text.IndexOf($Pattern, [StringComparison]::Ordinal) -lt 0) { throw $Message }
}

$plans = Read-Source 'L12CompositeEffectPlans.cs'
$actions = Read-Source 'L12Actions.cs'
$kernel = Read-Source 'L12RuleKernelIntegration.cs'
$prompts = Read-Source 'L12PromptsAndSetup.cs'
$s1 = Read-Source 'L12S1ExtendedEffects.cs'
$s1Faction = Read-Source 'L12S1FactionEffects.cs'
$cards = Read-Source 'L12CardEffects.cs'
$s2 = Read-Source 'L12S2UniversalEffects.cs'
$s2Faction = Read-Source 'L12S2FactionEffects.cs'
$continuations = Read-Source 'L12EffectContinuations.cs'
$effectGeneratedPlay = Read-Source 'L12EffectGeneratedPlay.cs'
$triggerGateway = Read-Source 'L12PublicTriggerEffectPlans.cs'
$allRuntime = $s1 + "`n" + $s1Faction + "`n" + $cards + "`n" + $s2 + "`n" + $s2Faction + "`n" + $continuations

foreach ($cardId in @(
    'S01-0005', 'S01-0006', 'S01-0009', 'S01-0010', 'S01-0011', 'S01-0118', 'S01-0221',
    'S01-0318', 'S01-0319', 'S02-0009', 'S02-0010', 'S02-0011', 'S02-0013',
    'S01-0007', 'S01-0013',
    'S01-0014', 'S01-0015', 'S01-0119', 'S01-0419', 'S02-0306'
)) {
    Assert-Contains $plans ('["' + $cardId + '"]') "Sixth-batch hand-play declaration plan is missing card $cardId."
}

foreach ($flow in @(
    'volley-effect', 'evil-ritual-effect', 'strategic-transfer-effect', 'forged-orders-effect',
    'plague-effect', 'march-buff-effect', 'march-kill-effect', 'duat-effect',
    'valkyrie-summon-effect', 'hunt-effect', 'defense-deployment-set',
    'defense-deployment-draw', 'black-lotus-disaster', 'black-lotus-morale',
    'chaotic-arrows-effect', 'holy-lock-effect',
    'ritual-draw', 'ritual-disaster', 'peace-draw', 'peace-negotiation',
    'camp-search', 'camp-heal', 'camp-draw', 'scout-reveal', 'scout-shuffle-effect',
    'observing-stars-reorder', 'observing-stars-morale', 'oiran-search',
    'oiran-ready-morale', 'mimir-recover-draw', 'mimir-mill'
)) {
    Assert-Contains ($plans + $allRuntime) ('"' + $flow + '"') "Sixth-batch atomic hand-play flow is missing: $flow"
}

Assert-Contains $plans 'PreStackCost: true' 'Known sixth-batch colon costs must be marked for pre-stack payment.'
# BATCH266: Hunt's return is an effect, not a colon cost. Other costs remain guarded below.
$huntPlan = [regex]::Match($plans, '(?s)\["S01-0319"\]\s*=\s*\[(.*?)\],\s*\["S01-0419"\]').Groups[1].Value
if ([string]::IsNullOrWhiteSpace($huntPlan) -or [regex]::Matches($huntPlan, 'new\(').Count -ne 1) {
    throw 'Hunting Moment must retain one whole-effect stack item.'
}
Assert-Contains $huntPlan '"hunt-effect"' 'Hunting Moment whole-effect plan is missing.'
Assert-Contains $huntPlan 'PublicTargetKeys: ["graveEffect", "killTarget"]' 'Hunting Moment must bind both public effect declarations.'
if ($huntPlan -match 'hunt-kill-effect|hunt-grave-bottom-effect|grave-bottom|PreStackCost|CostKind|CostKey') {
    throw 'Hunting Moment must not restore a grave cost or independent second stack item.'
}
$huntDeclaration = [regex]::Match($plans, '(?s)case "S01-0319":(.*?)case "S01-0419":').Groups[1].Value
foreach ($pattern in @('Math.Min(4, graveCards.Sum(L12StructuredCardRules.StarterGraveCardCopies))',
    'if (graveRequired > 0)', 'GraveEffectSelectionStep', '"graveEffect", graveCards, required: graveRequired', '"killTarget"')) {
    Assert-Contains $huntDeclaration $pattern 'Hunting Moment must declare every available copy up to four and still select the kill target.'
}
$huntValidation = [regex]::Match($plans, '(?s)private static bool ValidateHuntingMomentGraveEffect\(.*?\n    \}').Value
foreach ($pattern in @('Math.Min(4, available)', 'required <= 0 ? values.Length == 0',
    'TryResolveFixedGraveEffectDeclaration(player, values, required,')) {
    Assert-Contains $huntValidation $pattern 'Hunting Moment validation must enforce the same available-copy count.'
}
$huntResolver = [regex]::Match($s1Faction, '(?s)case "hunt-effect":(.*?)case "法老王的庆典":').Groups[1].Value
foreach ($pattern in @('Math.Min(4, player.Graveyard.Where(CanEnterHandOrLibrary)', 'StarterGraveCardCopies',
    'graveRequired > 0 && TryResolveFixedGraveEffectDeclaration(player, declared, graveRequired,', 'graveRequired == 0')) {
    Assert-Contains $huntResolver $pattern 'Hunting Moment must recheck the available-copy count at resolution.'
}
$huntLowGraveTests = Read-Source 'Bq20260905_01RegressionTests.cs'
foreach ($test in @('HuntingMomentReturnsEveryAvailableGraveCardWhenFewerThanFour',
    'HuntingMomentWithOneGraveCardReturnsItAndStillKills', 'HuntingMomentWithEmptyGraveSkipsTheReturnAndStillKills')) {
    Assert-Contains $huntLowGraveTests $test "Missing low-grave regression: $test"
}
Assert-Contains $huntResolver '不返回墓地卡牌' 'Hunting Moment needs an explicit unavailable-return path.'
if ($huntResolver.IndexOf('MoveGraveToLibraryBottom', [StringComparison]::Ordinal) -lt 0 -or
    $huntResolver.IndexOf('KillTarget', [StringComparison]::Ordinal) -le
    $huntResolver.IndexOf('MoveGraveToLibraryBottom', [StringComparison]::Ordinal)) {
    throw 'Hunting Moment must resolve ordered return before independently rechecking the kill.'
}
$huntCatalogPath = Join-Path $ProjectRoot '服务端WebSocket/TwelveLegions/Data/cards.s1.json'
$huntCatalog = ([IO.File]::ReadAllText($huntCatalogPath, [Text.Encoding]::UTF8) | ConvertFrom-Json) |
    Where-Object id -eq 'S01-0319'
$expectedHuntText = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String(
    '5bCG5aKT5ZywNOW8oOWNoeeJjOiHqumAiemhuuW6j+i/lOWbnuaIkeaWueeJjOW6k+W6lemDqO+8jOWHu+adgOWvueaWuTHlvKDlhbXlipvkuI3pq5jkuo42MDAw55qE5Yab5Zui44CC'))
if ($huntCatalog.effect -ne $expectedHuntText) {
    throw 'Hunting Moment catalog text must match the approved non-cost wording.'
}
$huntTests = Read-Source 'Bq20260907_266RegressionTests.cs'
foreach ($test in @('NegatedHuntingMomentReturnsNoCardsAndKillsNoTarget',
    'HuntingMomentKeepsItsOrderedReturnWhenTheKillTargetBecomesInvalid',
    'HuntingMomentWithAStaleGraveDeclarationReturnsNothingButStillKills',
    'CancellingHuntingMomentSelectionPaysNothingAndMovesNothing',
    'PtolemyRepeatedHuntingMomentAlsoReturnsTheGraveCardsBeforeKilling')) {
    Assert-Contains $huntTests $test "Hunting Moment regression coverage missing: $test"
}
foreach ($reservedCost in @('campHealCost', 'campDrawCost', 'scoutCost')) {
    Assert-Contains $plans $reservedCost "Batch 6J-B base play payment must reserve declared follow-up cost: $reservedCost"
}
Assert-Contains $plans 'case "discard-hand"' 'Composite hand play must support a shared discard-from-hand colon cost.'
Assert-Contains $plans 'case "conditional-master-damage"' 'Composite hand play must support conditional master-damage costs.'
Assert-Contains $plans 'case "grave-bottom"' 'Composite hand play must support ordered grave-to-library-bottom costs.'
Assert-Contains $plans '!next.PreStackCost && !TryPayCompositeSegmentCost' 'Prepaid costs must not be charged again between independent segments.'
Assert-Contains $actions 'TryCommitCompositePreStackCosts(playerIndex, card, compositeDeclaration)' 'Ordinary hand play must atomically commit declared colon costs before stack entry.'
Assert-Contains $triggerGateway 'L12StructuredCardRules.RequiresPreStackEnterCost(source)' 'Every entry source must pass the shared pre-stack enter-cost gateway.'
Assert-Contains $triggerGateway 'data?.GetValueOrDefault("entryCostPaid") != "true"' 'The shared entry gateway must distinguish paid entry costs.'
Assert-Contains $triggerGateway 'data?.GetValueOrDefault("entryCostUnavailable") != "true"' 'The shared entry gateway must preserve the mandatory unavailable-cost fallback.'
Assert-Contains $s2Faction 'L12StructuredCardRules.CurrentCostEquals(card, 8)' 'Yingzheng must validate the current, not printed, cost of the discarded legion.'
$yingzhengGatewayCalls = [regex]::Matches(($actions + "`n" + $triggerGateway + "`n" + $allRuntime),
    'BeginYingzhengEnterActivation\(').Count
if ($yingzhengGatewayCalls -ne 2) {
    throw "Yingzheng pre-stack entry payment must have exactly one caller plus its definition; found $yingzhengGatewayCalls references."
}
Assert-Contains $actions 'HasHandPlayPlan(card.CardId)' 'Ordinary hand play must route every composite plan through the shared declaration entry.'
Assert-Contains $s2Faction 'BeginEffectGeneratedFreePlay(item.Controller, card, item, "library"' 'Every effect-generated free play must enter the shared authority transaction.'
Assert-Contains $effectGeneratedPlay 'BeginCommittedCompositeEffectDeclaration(activation.Controller, card, parent, "finish-parent")' 'Free composite tactics must enter the same composite declaration planner.'
Assert-Contains $effectGeneratedPlay 'HasHandPlayPlan(card.CardId)' 'The shared free-play transaction must recognize every composite hand-play plan.'
Assert-Contains $plans 'ResumeCommittedCompositeParent(activation)' 'Free composite play must resume its parent only through the shared completion path.'
Assert-Contains $effectGeneratedPlay 'EffectGeneratedFreePlaySlots' 'Effect-generated legion play must share public slot declaration and counter-cover legality.'
Assert-Contains $effectGeneratedPlay 'TrySummonFromAnyPrivateZone' 'Effect-generated legion play must use the authoritative private-zone entry transaction.'
Assert-Contains $effectGeneratedPlay '["effectGeneratedPlay"] = "free"' 'Effect-generated tactics must mark the immutable free-play stack transaction.'
Assert-Contains $kernel 'step.Kind == "composite-defense-slot"' 'Defense Deployment must publicly declare each destination slot.'
Assert-Contains $kernel 'step.Kind == "composite-opposite-slot"' 'Forged Orders must retain its public destination in declaration data.'
Assert-Contains $plans 'CompositeFirstSegmentTargets' 'Public targets and locations must be projected onto the first stack item.'
Assert-Contains $prompts '!queuedCompositeContinuation && !IsPendingCombatDeath' 'A tactic source must remain in resolving across deferred independent segments.'
Assert-Contains $plans 'new[] { handCard, bottomCard }.Any' 'Blood Eagle must preserve a still-legal declared grave target when its peer fails.'
Assert-Contains $plans 'HandPlayPlansWithoutControllerDeclaration' 'Affected-player-only composite plans must not create an empty controller declaration prompt.'
Assert-Contains $plans '"moraleTarget"' 'Oiran Gift must retain the exact public morale target in immutable declaration data.'
Assert-Contains $plans '"disasterValue"' 'Sacrifice to Heaven must retain its public disaster delta in immutable declaration data.'
Assert-Contains $plans 'L12CardNameUsageRules.TryUse(player, source.CardId)' 'Mimir name usage must be recorded through the shared card-name usage rule when its declaration commits, before stack response.'
Assert-Contains $plans '!L12CardNameUsageRules.HasUsed(player, card.CardId)' 'Mimir declaration must revalidate the same name usage rule.'
Assert-Contains $actions 'L12CardNameUsageRules.HasUsed(player, card.CardId)' 'Mimir play eligibility must use the same name usage rule.'
Assert-Contains (Read-Source 'L12CardNameUsageRules.cs') '["S02-0306"] = "s2-mimir-used"' 'Mimir shared name usage must preserve the checkpoint key.'

foreach ($modeLabel in @('mode:front', 'mode:back', 'mode:single', 'mode:kill', 'mode:morale', 'mode:mill')) {
    Assert-Contains $prompts ('["' + $modeLabel + '"]') "Sixth-batch player-facing label is missing: $modeLabel"
}

foreach ($legacy in @(
    'volley-mode', 'volley-single', 'evil-ritual-discard', 'strategic-return', 'strategic-buff',
    'orders-pick', 'orders-row', 'plague-lock', 'march-buff"', 'march-kill"',
    'duat-mode', 'duat-kill', 'valkyrie-card', 'hunt-return', 'hunt-kill"',
    's2-defense-deployment', 's2-black-lotus-disaster', 's2-black-lotus-morale',
    's2-chaotic-arrows', 's2-holy-lock-attach',
    '["action"] = "ritual-disaster"', '["action"] = "s2-mimir-mill"',
    '["action"] = "observing-stars-morale"', 'case "oiran-morale":',
    '是否从士气牌库追加 1 张活跃士气？', '是否将 1 张士气转为活跃？',
    'case "camp-mode":', 'case "scout-shuffle": BeginEffectMoralePayment',
    's2-okita-slot', 'PushEffect(item.Controller, card, "play"'
)) {
    if ($allRuntime.IndexOf($legacy, [StringComparison]::Ordinal) -ge 0) {
        throw "Legacy post-stack hand-play prompt returned: $legacy"
    }
}

Write-Host 'Public hand-play declaration, pre-stack cost, and independent-segment guard passed.'
