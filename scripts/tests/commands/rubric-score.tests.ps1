$ErrorActionPreference = 'Stop'
$ScriptsDir = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
Import-Module (Join-Path $ScriptsDir 'bench\rubric-score.psm1') -Force

function Assert-Equal($Actual, $Expected, [string]$Case) {
    if ($Actual -ne $Expected) { throw "${Case}: expected '$Expected', got '$Actual'" }
}
function Assert-True([bool]$Condition, [string]$Case) {
    if (-not $Condition) { throw "${Case}: condition was false" }
}
function Assert-Throws([scriptblock]$Block, [string]$Case) {
    $threw = $false
    try { & $Block | Out-Null } catch { $threw = $true }
    if (-not $threw) { throw "${Case}: expected an exception" }
}

# Synthetic data only.
function New-Runs([double[]]$Values, [int]$Thrown = 0) {
    $runs = @()
    foreach ($value in $Values) { $runs += [pscustomobject]@{ ms = $value; thrown = $false } }
    for ($i = 0; $i -lt $Thrown; $i++) { $runs += [pscustomobject]@{ ms = 999.0; thrown = $true } }
    return , $runs
}
function F([string]$Zone, [string]$Kind) { [pscustomobject]@{ zone = $Zone; kind = $Kind; capture = 'c1'; box = [pscustomobject]@{ x = 0; y = 0; w = 1; h = 0.1 }; note = 'n' } }
function J([string]$Name, [object[]]$Findings) { [pscustomobject]@{ judge = $Name; findings = $Findings } }

# Rank percentile
Assert-Equal (Get-RankPercentile -Values (1..20)) 19 'p95 of 20'
Assert-Equal (Get-RankPercentile -Values (21..1)) 20 'p95 of 21, unsorted'
Assert-Equal (Get-RankPercentile -Values @(5)) 5 'p95 of one'
Assert-Equal (Get-RankPercentile -Values (1..10) -Percent 50) 5 'p50 of 10'
Assert-Throws { Get-RankPercentile -Values @() } 'empty percentile'

# Measure score, lower is better (D1.3)
foreach ($c in @(@(100, 9.0), @(200, 7.0), @(400, 5.0), @(150, 8.0), @(300, 6.0), @(50, 9.9), @(600, 3.0), @(900, 0.0), @(2000, 0.0))) {
    Assert-Equal (Get-MeasureScore -Value $c[0] -At9 100 -At7 200 -At5 400) $c[1] "D1.3 at $($c[0])"
}
# Higher is better with NineIsBest (D8.1)
Assert-Equal (Get-MeasureScore -Value 100 -At9 100 -At7 98 -At5 90 -NineIsBest) 9.5 'D8.1 at 100'
Assert-Equal (Get-MeasureScore -Value 120 -At9 100 -At7 98 -At5 90 -NineIsBest) 9.5 'D8.1 above best'
Assert-Equal (Get-MeasureScore -Value 99 -At9 100 -At7 98 -At5 90 -NineIsBest) 8.0 'D8.1 at 99'
Assert-Equal (Get-MeasureScore -Value 94 -At9 100 -At7 98 -At5 90 -NineIsBest) 6.0 'D8.1 at 94'
Assert-Equal (Get-MeasureScore -Value 100 -At9 100 -At7 98 -At5 90) 9.0 'higher without NineIsBest'
Assert-Equal (Get-MeasureScore -Value 102 -At9 100 -At7 98 -At5 90) 9.9 'higher clamped'
Assert-Equal (Get-MeasureScore -Value 0 -At9 0 -At7 1 -At5 3 -NineIsBest) 9.5 'lower-is-better count, nine is best'
Assert-Throws { Get-MeasureScore -Value 1 -At9 100 -At7 50 -At5 80 } 'non-monotonic anchors'
Assert-Throws { Get-MeasureScore -Value 1 -At9 100 -At7 100 -At5 400 } 'equal anchors'

# Gate
Assert-Equal (Get-GateScore -Holds $true) 9.5 'gate true'
Assert-Equal (Get-GateScore -Holds $false) 3.0 'gate false'
Assert-True ($null -eq (Get-GateScore -Holds $null)) 'gate not seen'

# Timed measure
$ok = Get-TimedMeasure -Runs (New-Runs (101..120))
Assert-True (-not $ok.void) 'twenty distinct runs are valid'
Assert-Equal $ok.p95 119 'timed p95'
Assert-Equal $ok.worst 120 'timed worst'
Assert-Equal $ok.made 20 'timed made'
$four = Get-TimedMeasure -Runs (New-Runs (101..120) -Thrown 4)
Assert-True (-not $four.void) 'thrown 4 of 24 is valid'
Assert-Equal $four.thrown 4 'thrown count'
Assert-Equal $four.kept 20 'kept count'
Assert-Equal $four.worst 120 'a thrown run never counts as the worst'
$five = Get-TimedMeasure -Runs (New-Runs (101..119) -Thrown 5)
Assert-Equal $five.made 24 'five of 24 made'
Assert-True ($five.void) 'thrown 5 of 24 is void'
Assert-True ($five.voidReasons.Count -eq 2) 'too many thrown and too few kept'
Assert-Equal $five.p95 119 'void keeps p95'
$fiveOf25 = Get-TimedMeasure -Runs (New-Runs (101..120) -Thrown 5)
Assert-True (-not $fiveOf25.void) 'thrown 5 of 25 is valid'
$few = Get-TimedMeasure -Runs (New-Runs (101..119))
Assert-True ($few.void) 'fewer than 20 kept is void'
$zero = Get-TimedMeasure -Runs (New-Runs (@(0) + (102..120)))
Assert-True ($zero.void) 'a zero is void'
$neg = Get-TimedMeasure -Runs (New-Runs (@(-3) + (102..120)))
Assert-True ($neg.void) 'a negative is void'
$same = Get-TimedMeasure -Runs (New-Runs (@(100.2) * 10 + @(99.6) * 10))
Assert-True ($same.void) 'all equal once rounded is void'
$near = Get-TimedMeasure -Runs (New-Runs (@(100.2) * 19 + @(101.6)))
Assert-True (-not $near.void) 'not all equal once rounded is valid'
$none = Get-TimedMeasure -Runs (New-Runs @())
Assert-True ($none.void -and $null -eq $none.p95) 'no run is void without p95'

# Counted findings
$two = Get-CountedFindings -Judges @(
    (J 'a' @((F 'foot' 'height'))), (J 'b' @((F 'foot' 'order'))), (J 'c' @()))
Assert-Equal $two.counted.Count 1 'two judges on one zone count'
Assert-Equal $two.counted[0].zone 'foot' 'counted zone'
Assert-Equal $two.counted[0].kind 'height' 'least severe kind'
Assert-Equal ($two.counted[0].judges -join ',') 'a,b' 'counted judges'
Assert-Equal $two.single.Count 0 'no single'

$alone = Get-CountedFindings -Judges @((J 'a' @((F 'media-card' 'order'))), (J 'b' @()), (J 'c' @()))
Assert-Equal $alone.counted.Count 0 'one judge alone does not count'
Assert-Equal $alone.single.Count 1 'one judge alone is single'
Assert-Equal $alone.single[0].judge 'a' 'single judge'

$three = Get-CountedFindings -Judges @(
    (J 'a' @((F 'foot' 'missing'))), (J 'b' @((F 'foot' 'elsewhere'))), (J 'c' @((F 'foot' 'order'))))
Assert-Equal $three.counted.Count 1 'three judges one zone'
Assert-Equal $three.counted[0].judges.Count 3 'three judges named'
Assert-Equal $three.counted[0].kind 'order' 'least severe of three'

$twice = Get-CountedFindings -Judges @(
    (J 'a' @((F 'foot' 'height'), (F 'foot' 'order'))), (J 'b' @()), (J 'c' @()))
Assert-Equal $twice.counted.Count 0 'a judge naming a zone twice counts once'
Assert-Equal $twice.single[0].kind 'height' 'own least severe kind'

$bad = Get-CountedFindings -Judges @(
    (J 'a' @((F 'sidebar' 'height'))), (J 'b' @((F 'sidebar' 'height'))), (J 'c' @()))
Assert-Equal $bad.counted.Count 0 'an invalid zone never counts'
Assert-Equal $bad.invalid.Count 2 'invalid zones returned'

# Layout score
function Z([string[]]$Zones, [string]$Kind = 'height') { return , @($Zones | ForEach-Object { [pscustomobject]@{ zone = $_; kind = $Kind } }) }
$ids = @('buttons-row', 'address-field', 'pinned-sites', 'new-tab-and-tabs', 'media-card', 'foot')
Assert-Equal (Get-LayoutScore -Zones @()) 9.0 'no zone differs'
Assert-Equal (Get-LayoutScore -Zones (Z $ids[0..0])) 7.0 'one zone'
Assert-Equal (Get-LayoutScore -Zones (Z $ids[0..1])) 5.0 'two zones'
Assert-Equal (Get-LayoutScore -Zones (Z $ids[0..2] 'order')) 5.0 'three zones'
Assert-Equal (Get-LayoutScore -Zones (Z $ids[0..3])) 3.0 'four zones'
Assert-Equal (Get-LayoutScore -Zones (Z $ids[0..0] 'missing')) 3.0 'missing zone'
Assert-Equal (Get-LayoutScore -Zones (Z $ids[0..0] 'elsewhere')) 3.0 'elsewhere zone'

# Spread and unclear
Assert-Equal (Get-Spread -Scores @(7.0, 5.0, 9.0)) 4.0 'spread'
Assert-Equal (Get-Spread -Scores @(7.0)) 0.0 'spread of one'
$even = Get-JudgeSpread -Judges @((J 'a' @((F 'foot' 'height'))), (J 'b' @((F 'foot' 'order'))), (J 'c' @((F 'foot' 'height'))))
Assert-Equal $even.spread 0.0 'equal judges'
Assert-True (-not $even.unclear) 'equal judges are clear'
$apart = Get-JudgeSpread -Judges @(
    (J 'a' @()), (J 'b' @((F 'foot' 'height'), (F 'foot' 'order'))), (J 'c' @((F 'foot' 'height'), (F 'media-card' 'height'))))
Assert-Equal ($apart.scores | Where-Object judge -eq 'b').score 7.0 'a zone twice scores once'
Assert-Equal $apart.spread 4.0 'spread 9 to 5'
Assert-True $apart.unclear 'spread 4 is unclear'
$edge = Get-JudgeSpread -Judges @((J 'a' @()), (J 'b' @((F 'foot' 'height'))))
Assert-Equal $edge.spread 2.0 'spread 9 to 7'
Assert-True $edge.unclear 'spread 2 is unclear'
$mild = Get-JudgeSpread -Judges @((J 'a' @((F 'foot' 'height'))), (J 'b' @((F 'foot' 'height'), (F 'media-card' 'height'))))
Assert-Equal $mild.spread 2.0 'spread 7 to 5'
$flat = Get-JudgeSpread -Judges @((J 'a' @((F 'foot' 'height'))), (J 'b' @((F 'foot' 'height'))), (J 'c' @((F 'foot' 'height'), (F 'foot' 'missing'))))
Assert-Equal $flat.spread 4.0 'missing is the most severe a judge gave'

Write-Host 'rubric-score.tests.ps1: PASS' -ForegroundColor Green
