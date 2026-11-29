# Scoring rules of the Deckle Browser quality rubric ("How a score is made"):
# values to scores, exactly as the rubric says. Pure functions: no file, no
# network, no clock. Every score is rounded to one decimal, half away from zero.

Set-StrictMode -Version Latest

$script:Zones = @('buttons-row', 'address-field', 'pinned-sites', 'new-tab-and-tabs', 'media-card', 'foot')
# Least to most severe.
$script:Kinds = @('height', 'order', 'elsewhere', 'missing')

function Round-Score([double]$Value) {
    return [math]::Round($Value, 1, [MidpointRounding]::AwayFromZero)
}

function Get-RankPercentile {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][AllowEmptyCollection()][double[]]$Values,
        [double]$Percent = 95
    )
    if ($Values.Count -eq 0) { throw 'Get-RankPercentile: the list of values is empty.' }
    $sorted = @($Values | Sort-Object)
    $rank = [int][math]::Ceiling($Percent / 100.0 * $sorted.Count)
    if ($rank -lt 1) { $rank = 1 }
    if ($rank -gt $sorted.Count) { $rank = $sorted.Count }
    return [double]$sorted[$rank - 1]
}

function Get-MeasureScore {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][double]$Value,
        [Parameter(Mandatory)][double]$At9,
        [Parameter(Mandatory)][double]$At7,
        [Parameter(Mandatory)][double]$At5,
        [switch]$NineIsBest
    )
    $lowerIsBetter = ($At9 -lt $At7) -and ($At7 -lt $At5)
    $higherIsBetter = ($At9 -gt $At7) -and ($At7 -gt $At5)
    if (-not ($lowerIsBetter -or $higherIsBetter)) {
        throw "Get-MeasureScore: the anchors must be strictly monotonic (At9=$At9, At7=$At7, At5=$At5)."
    }

    # Positions along the axis, oriented so that a larger position is better.
    $sign = if ($lowerIsBetter) { -1.0 } else { 1.0 }
    $p = $sign * $Value
    $p9 = $sign * $At9
    $p7 = $sign * $At7
    $p5 = $sign * $At5

    if ($NineIsBest -and $p -ge $p9) { return 9.5 }

    # The line keeps the slope of the nearest segment beyond the outer anchors.
    if ($p -ge $p7) {
        $score = 7.0 + 2.0 * ($p - $p7) / ($p9 - $p7)
    }
    else {
        $score = 5.0 + 2.0 * ($p - $p5) / ($p7 - $p5)
    }
    if ($score -gt 9.9) { $score = 9.9 }
    if ($score -lt 0.0) { $score = 0.0 }
    if ($NineIsBest -and $score -gt 9.5) { $score = 9.5 }
    return Round-Score $score
}

function Get-GateScore {
    [CmdletBinding()]
    param([AllowNull()][object]$Holds)
    if ($null -eq $Holds) { return $null }
    if ([bool]$Holds) { return 9.5 }
    return 3.0
}

function Get-TimedMeasure {
    [CmdletBinding()]
    param([Parameter(Mandatory)][AllowEmptyCollection()][object[]]$Runs)
    $all = @($Runs)
    $made = $all.Count
    $thrownRuns = @($all | Where-Object { $_.thrown })
    $kept = @($all | Where-Object { -not $_.thrown } | ForEach-Object { [double]$_.ms })

    $reasons = [System.Collections.Generic.List[string]]::new()
    if ($thrownRuns.Count * 5 -gt $made) { $reasons.Add("more than one run in five thrown away ($($thrownRuns.Count) of $made)") }
    if ($kept.Count -lt 20) { $reasons.Add("fewer than 20 runs kept ($($kept.Count))") }
    if (@($kept | Where-Object { $_ -le 0 }).Count -gt 0) { $reasons.Add('a kept run is 0 ms or less') }
    if ($kept.Count -ge 2) {
        $distinct = @($kept | ForEach-Object { [math]::Round($_, 0, [MidpointRounding]::AwayFromZero) } | Select-Object -Unique)
        if ($distinct.Count -eq 1) { $reasons.Add('all kept runs are equal to the millisecond') }
    }

    $p95 = $null
    $worst = $null
    if ($kept.Count -gt 0) {
        $p95 = Get-RankPercentile -Values $kept -Percent 95
        $worst = ($kept | Measure-Object -Maximum).Maximum
    }
    return [pscustomobject]@{
        made        = $made
        thrown      = $thrownRuns.Count
        kept        = $kept.Count
        p95         = $p95
        worst       = $worst
        void        = ($reasons.Count -gt 0)
        voidReasons = [string[]]$reasons.ToArray()
    }
}

function Get-Spread {
    [CmdletBinding()]
    param([Parameter(Mandatory)][AllowEmptyCollection()][double[]]$Scores)
    if ($Scores.Count -eq 0) { throw 'Get-Spread: the list of scores is empty.' }
    $m = $Scores | Measure-Object -Maximum -Minimum
    return Round-Score ($m.Maximum - $m.Minimum)
}

function Get-CountedFindings {
    [CmdletBinding()]
    param([Parameter(Mandatory)][AllowEmptyCollection()][object[]]$Judges)
    $invalid = [System.Collections.Generic.List[object]]::new()
    # zone -> judge -> least severe rank that judge gave
    $byZone = @{}
    foreach ($judge in @($Judges)) {
        foreach ($finding in @($judge.findings)) {
            if ($null -eq $finding) { continue }
            $zone = [string]$finding.zone
            $kind = [string]$finding.kind
            if ($script:Zones -notcontains $zone -or $script:Kinds -notcontains $kind) {
                $invalid.Add([pscustomobject]@{ judge = $judge.judge; zone = $zone; kind = $kind })
                continue
            }
            if (-not $byZone.ContainsKey($zone)) { $byZone[$zone] = @{} }
            $rank = [array]::IndexOf($script:Kinds, $kind)
            $name = [string]$judge.judge
            if (-not $byZone[$zone].ContainsKey($name) -or $rank -lt $byZone[$zone][$name]) { $byZone[$zone][$name] = $rank }
        }
    }
    $counted = [System.Collections.Generic.List[object]]::new()
    $single = [System.Collections.Generic.List[object]]::new()
    foreach ($zone in $script:Zones) {
        if (-not $byZone.ContainsKey($zone)) { continue }
        $names = @($byZone[$zone].Keys | Sort-Object)
        $least = ($names | ForEach-Object { $byZone[$zone][$_] } | Measure-Object -Minimum).Minimum
        if ($names.Count -ge 2) {
            $counted.Add([pscustomobject]@{ zone = $zone; kind = $script:Kinds[$least]; judges = [string[]]$names })
        }
        else {
            $single.Add([pscustomobject]@{ zone = $zone; kind = $script:Kinds[$least]; judge = $names[0] })
        }
    }
    return [pscustomobject]@{
        counted = $counted.ToArray()
        single  = $single.ToArray()
        invalid = $invalid.ToArray()
    }
}

function Get-LayoutScore {
    [CmdletBinding()]
    param([Parameter(Mandatory)][AllowEmptyCollection()][object[]]$Zones)
    $items = @($Zones | Where-Object { $null -ne $_ })
    if (@($items | Where-Object { $_.kind -in @('missing', 'elsewhere') }).Count -gt 0) { return 3.0 }
    $n = @($items | ForEach-Object { $_.zone } | Select-Object -Unique).Count
    if ($n -eq 0) { return 9.0 }
    if ($n -eq 1) { return 7.0 }
    if ($n -le 3) { return 5.0 }
    return 3.0
}

function Get-JudgeSpread {
    [CmdletBinding()]
    param([Parameter(Mandatory)][AllowEmptyCollection()][object[]]$Judges)
    $scores = [System.Collections.Generic.List[object]]::new()
    foreach ($judge in @($Judges)) {
        $own = @{}
        foreach ($finding in @($judge.findings)) {
            if ($null -eq $finding) { continue }
            $zone = [string]$finding.zone
            $kind = [string]$finding.kind
            if ($script:Zones -notcontains $zone -or $script:Kinds -notcontains $kind) { continue }
            $rank = [array]::IndexOf($script:Kinds, $kind)
            if (-not $own.ContainsKey($zone) -or $rank -gt $own[$zone]) { $own[$zone] = $rank }
        }
        $zones = @($own.Keys | ForEach-Object { [pscustomobject]@{ zone = $_; kind = $script:Kinds[$own[$_]] } })
        $scores.Add([pscustomobject]@{ judge = $judge.judge; score = (Get-LayoutScore -Zones $zones) })
    }
    $values = [double[]]@($scores | ForEach-Object { $_.score })
    $spread = if ($values.Count -gt 0) { Get-Spread -Scores $values } else { 0.0 }
    return [pscustomobject]@{
        scores  = $scores.ToArray()
        spread  = $spread
        unclear = ($spread -gt 1.5)
    }
}

Export-ModuleMember -Function Get-RankPercentile, Get-MeasureScore, Get-GateScore, Get-TimedMeasure, Get-Spread, Get-CountedFindings, Get-LayoutScore, Get-JudgeSpread
