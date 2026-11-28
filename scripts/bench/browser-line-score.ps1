<#
.SYNOPSIS
    Score a run of the browser thin line
.DESCRIPTION
    Reads one run folder made by browser-line.ps1 and writes scores.json and scores.md in it: D1.3 (a measure, from d1.3\measure.json: anchors 100, 200 and 400 ms, lower is better), D7.7 (a gate, from d7.7\gate.json) and D4.1 (judged, from the judges' replies when they are given). The values become scores through rubric-score.psm1, exactly as the rubric's "How a score is made" says. A rule whose evidence is missing or void is not seen: its score is null, with the reason. When the smoke did not pass, or is void (a value that cannot be true), nothing is scored and the exit code is 1; a void gate is not seen, with its reason.
.PARAMETER Run
    A run folder made by browser-line.ps1.
.PARAMETER Judges
    A folder of judge replies, judge-*.json, each the JSON object of the D4.1 judge schema: can_judge, cannot_judge_reason, findings, leads. A judge's name is its file name. Without it D4.1 is waiting for judges.
.NOTES
    order: 133
#>

[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string]$Run,
    [string]$Judges
)

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'rubric-score.psm1') -Force

if (-not (Test-Path -LiteralPath $Run -PathType Container)) { [Console]::Error.WriteLine("No run folder at $Run."); exit 2 }
$Run = (Resolve-Path -LiteralPath $Run).Path

function Read-Json([string]$RelativePath) {
    $path = Join-Path $Run $RelativePath
    if (-not (Test-Path -LiteralPath $path)) { return $null }
    try { Get-Content -LiteralPath $path -Raw | ConvertFrom-Json } catch { $null }
}

function Get-Prop($Object, [string]$Name) {
    if ($null -eq $Object) { return $null }
    $p = $Object.PSObject.Properties[$Name]
    if ($p) { $p.Value } else { $null }
}

function New-Rule([string]$Kind, [string]$Evidence) {
    [ordered]@{ kind = $Kind; seen = $false; value = $null; score = $null; reasons = @(); evidence = $Evidence }
}

$smoke = Read-Json 'smoke\smoke.json'
$smokePassed = [bool](Get-Prop $smoke 'passed')
# A void smoke measured a value that cannot be true: it is neither passed nor failed.
$smokeVoid = [bool](Get-Prop $smoke 'void')
$result = [ordered]@{
    run   = Split-Path -Leaf $Run
    smoke = [ordered]@{ passed = $smokePassed; void = $smokeVoid; seconds = Get-Prop $smoke 'seconds'; reason = Get-Prop $smoke 'reason' }
    rules = [ordered]@{}
}

$d13 = New-Rule 'measure' 'd1.3\measure.json'
$d77 = New-Rule 'gate' 'd7.7\gate.json'
$d41 = New-Rule 'judged' 'd4.1'

if (-not $smokePassed) {
    $why = if ($smokeVoid) { "the smoke is void: $(Get-Prop $smoke 'reason')" }
    elseif ($smoke) { "the smoke did not pass: $(Get-Prop $smoke 'reason')" }
    else { 'the smoke did not run' }
    foreach ($rule in $d13, $d77, $d41) { $rule.value = 'not scored'; $rule.reasons = @($why) }
}
else {
    # D1.3
    $measure = Read-Json 'd1.3\measure.json'
    if (-not $measure) {
        $rest = Read-Json 'd1.3\rest.json'
        $d13.reasons = @($(if ($rest -and -not $rest.atRest) { "not run: $($rest.reason)" } else { 'not run: no measure in the run' }))
        $d13.value = 'not seen'
    }
    else {
        $n = "$($measure.kept) kept of $($measure.made)"
        if ($measure.void -or $null -eq $measure.p95) {
            $d13.reasons = @($measure.voidReasons | Where-Object { $_ })
            $d13.value = "void ($n)"
        }
        else {
            $d13.seen = $true
            $d13.value = 'p95 {0} ms, worst {1} ms, {2}' -f [math]::Round([double]$measure.p95, 1), [math]::Round([double]$measure.worst, 1), $n
            $d13.score = Get-MeasureScore -Value ([double]$measure.p95) -At9 100 -At7 200 -At5 400
        }
    }

    # D7.7
    $gate = Read-Json 'd7.7\gate.json'
    if (-not $gate) {
        $d77.reasons = @('not run: no gate in the run')
        $d77.value = 'not seen'
    }
    elseif ([bool](Get-Prop $gate 'void')) {
        # The self-check of the gate measured a value that cannot be true.
        $d77.reasons = @("the gate is void: $(Get-Prop $gate 'reason')")
        $d77.value = 'not seen'
    }
    else {
        $holds = Get-Prop $gate 'holds'
        $score = Get-GateScore -Holds $holds
        if ($null -eq $score) {
            $d77.reasons = @('not decided: a check of the gate is missing')
            $d77.value = 'not decided'
        }
        else {
            $d77.seen = $true
            $d77.value = if ([bool]$holds) { 'holds' } else { 'does not hold' }
            $d77.score = $score
        }
    }

    # D4.1
    if (-not $Judges) {
        $d41.value = 'waiting for judges'
        $d41.reasons = @('no judges given')
    }
    else {
        $files = @(Get-ChildItem -LiteralPath $Judges -Filter 'judge-*.json' -File | Sort-Object Name)
        $parsed = [Collections.Generic.List[object]]::new()
        $cannot = [Collections.Generic.List[string]]::new()
        foreach ($file in $files) {
            $name = [IO.Path]::GetFileNameWithoutExtension($file.Name)
            try { $reply = Get-Content -LiteralPath $file.FullName -Raw | ConvertFrom-Json } catch { $reply = $null }
            if (-not $reply) { $cannot.Add("${name}: the reply is not valid JSON"); continue }
            if (-not [bool](Get-Prop $reply 'can_judge')) {
                $cannot.Add("${name}: $(Get-Prop $reply 'cannot_judge_reason')")
                continue
            }
            $parsed.Add([pscustomobject]@{ judge = $name; findings = @(Get-Prop $reply 'findings'); leads = @(Get-Prop $reply 'leads') })
        }
        $d41.judges = @($parsed | ForEach-Object { $_.judge })
        $d41.judgesWhoCannot = $cannot.ToArray()
        if ($files.Count -eq 0) {
            $d41.value = 'waiting for judges'
            $d41.reasons = @("no judge-*.json in $Judges")
        }
        elseif ($cannot.Count -gt 0) {
            $d41.value = 'not seen'
            $d41.reasons = @($cannot | ForEach-Object { "a judge cannot judge, $_" })
        }
        else {
            $judgeList = $parsed.ToArray()
            $found = Get-CountedFindings -Judges $judgeList
            $spread = Get-JudgeSpread -Judges $judgeList
            $d41.seen = $true
            $d41.score = Get-LayoutScore -Zones $found.counted
            $zoneText = if ($found.counted.Count -eq 0) { 'no zone counted' } else { (@($found.counted | ForEach-Object { "$($_.zone) ($($_.kind))" }) -join ', ') }
            $d41.value = "$($found.counted.Count) zone(s) counted by two judges or more: $zoneText"

            $detail = {
                param($zone, [string[]]$names)
                @($judgeList | Where-Object { $names -contains $_.judge } | ForEach-Object {
                        $j = $_.judge
                        foreach ($f in @($_.findings | Where-Object { $_ -and $_.zone -eq $zone })) {
                            [ordered]@{ judge = $j; kind = $f.kind; capture = Get-Prop $f 'capture'; box = Get-Prop $f 'box'; note = Get-Prop $f 'note' }
                        }
                    })
            }
            $d41.counted = @($found.counted | ForEach-Object { [ordered]@{ zone = $_.zone; kind = $_.kind; judges = $_.judges; findings = @(& $detail $_.zone $_.judges) } })
            $d41.single = @($found.single | ForEach-Object { [ordered]@{ zone = $_.zone; kind = $_.kind; judge = $_.judge; findings = @(& $detail $_.zone @($_.judge)) } })
            $d41.invalid = @($found.invalid)
            $d41.judgeScores = @($spread.scores)
            $d41.spread = $spread.spread
            $d41.unclear = $spread.unclear
            $d41.leads = @($judgeList | ForEach-Object { $j = $_.judge; foreach ($l in @($_.leads | Where-Object { $_ })) { [ordered]@{ judge = $j; lead = $l } } })
            if ($spread.unclear) { $d41.reasons = @("the judges' own scores spread by $($spread.spread) (over 1.5): unclear") }
        }
    }
}

$result.rules['D1.3'] = $d13
$result.rules['D7.7'] = $d77
$result.rules['D4.1'] = $d41
$result | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath (Join-Path $Run 'scores.json') -Encoding utf8

$md = [Collections.Generic.List[string]]::new()
$md.Add("# Scores of $($result.run)")
$md.Add('')
$md.Add("Smoke: $(if ($smokePassed) { "passed in $($result.smoke.seconds) s" } elseif ($smokeVoid) { 'void' } else { 'did not pass' })")
$md.Add('')
$md.Add('| Rule | Kind | Value | Score | Evidence |')
$md.Add('|---|---|---|---|---|')
foreach ($id in $result.rules.Keys) {
    $r = $result.rules[$id]
    $scoreText = if ($null -ne $r.score) { ([double]$r.score).ToString('0.0', [Globalization.CultureInfo]::InvariantCulture) } elseif (-not $smokePassed) { 'not scored' } else { 'not seen' }
    $valueText = ([string]$r.value).Replace('|', '/')
    if ($r.reasons.Count -gt 0) { $valueText += ' - ' + ((@($r.reasons) -join '; ').Replace('|', '/')) }
    $md.Add("| $id | $($r.kind) | $valueText | $scoreText | ``$($r.evidence)`` |")
}
$md.Add('')
Set-Content -LiteralPath (Join-Path $Run 'scores.md') -Value $md -Encoding utf8

Write-Host ($md -join "`n")
if (-not $smokePassed) { exit 1 }
exit 0
