<#
.SYNOPSIS
    Score a run of the browser thin line
.DESCRIPTION
    Reads one run folder made by browser-line.ps1 and writes scores.json and scores.md in it, one line per rule of the table at the top of this script: D1.2 to D1.7 (timed measures from timed\d1.2.json to timed\d1.7.json; D1.2 is the worst of its gestures), D1.1 (the launch's measure, launch\d1.1.json), D3.8, D6.5 and D6.7 (gates from the checks of the real launch, launch\checks.jsonl), D2.1 to D2.3 (the interface thread's stalls over 50 ms of the probe, from the stalls.jsonl of the smoke, the walks and the timed walk, the instrument's own work set apart), the gates decided by the checks of the walks (walks\checks.jsonl: D7.7, D5.7, D5.6, D5.4, D9.7, D7.9), D9.3 (a measure from one check, blocked: the rule needs real keys), D7.2 (a gate from the unit tests, tests\tests.json), D6.3, D7.12 and D10.2 (gates from the logs of the run and the scan of the product's code), D10.4 and D10.9 (measures read in the log) and D4.1 (judged, from the judges' replies when they are given). The values become scores through rubric-score.psm1, exactly as the rubric's "How a score is made" says. A rule whose evidence is missing or void is not seen: its score is null, with the reason; a gate one of whose checks is missing is not decided. When the smoke did not pass, or is void (a value that cannot be true), nothing is scored and the exit code is 1.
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
Import-Module (Join-Path $PSScriptRoot 'browser-line.psm1') -Force

# The rules of the line, in the order of scores.md. The next rules are added
# here. Id; Kind (gate, measure, judged); Source, how the value is read:
#   measure-file  timed\d1.N.json (p95 of the timed runs)
#   measure-gestures  timed\d1.2.json (the highest p95 among the gestures, each listed beside)
#   ui-stalls     the stalls.jsonl of smoke\out, walks and timed\walk, read by Get-UiStalls (D2.1 worst, D2.2 per minute, D2.3 none over 1 s)
#   checks        the named checks of walks\checks.jsonl (or of the file the row's ChecksFile names), all present and all holding
#   check-value   one check of walks\checks.jsonl whose detail holds the value (Pattern)
#   tests         the unit-test classes of tests\tests.json that name this rule
#   tests-and-checks  the classes and the named checks together (the group 2 gates)
#   scan-file     one rule of a scan file (ScanFile, ScanKey): holds when it has no finding (the code scans)
#   log-failures  D6.3, log-pairs  D10.2, log-leaks  D7.12: scans of the logs
#   log-lines     D10.4, log-gap  D10.9: measures read in the log
#   judges        the judges' replies
# Evidence: where it is read. Anchors: the values worth 9.0, 7.0 and 5.0, in that
# order, for a measure; NineIsBest when the 9.0 anchor is the best value there is.
$Rules = @(
    @{ Id = 'D1.2'; Kind = 'measure'; Source = 'measure-gestures'; Evidence = 'timed\d1.2.json'; Anchors = @(100, 200, 400) }
    @{ Id = 'D1.3'; Kind = 'measure'; Source = 'measure-file'; Evidence = 'timed\d1.3.json'; Anchors = @(100, 200, 400) }
    @{ Id = 'D1.4'; Kind = 'measure'; Source = 'measure-file'; Evidence = 'timed\d1.4.json'; Anchors = @(300, 500, 1000) }
    @{ Id = 'D1.5'; Kind = 'measure'; Source = 'measure-file'; Evidence = 'timed\d1.5.json'; Anchors = @(50, 100, 200) }
    @{ Id = 'D1.6'; Kind = 'measure'; Source = 'measure-file'; Evidence = 'timed\d1.6.json'; Anchors = @(300, 500, 1000) }
    @{ Id = 'D1.7'; Kind = 'measure'; Source = 'measure-file'; Evidence = 'timed\d1.7.json'; Anchors = @(50, 100, 200) }
    @{ Id = 'D1.1'; Kind = 'measure'; Source = 'measure-file'; Evidence = 'launch\d1.1.json'; Anchors = @(1000, 3000, 5000) }
    @{ Id = 'D2.1'; Kind = 'measure'; Source = 'ui-stalls'; Field = 'worstMs'; Evidence = 'smoke\out\stalls.jsonl, walks\stalls.jsonl, timed\walk\stalls.jsonl'; Anchors = @(100, 250, 500); Unit = 'ms' }
    @{ Id = 'D2.2'; Kind = 'measure'; Source = 'ui-stalls'; Field = 'perMinute'; Evidence = 'smoke\out\stalls.jsonl, walks\stalls.jsonl, timed\walk\stalls.jsonl'; Anchors = @(1, 5, 15); Unit = 'stalls per minute' }
    @{ Id = 'D2.3'; Kind = 'gate'; Source = 'ui-stalls'; Field = 'overOneSecond'; Evidence = 'smoke\out\stalls.jsonl, walks\stalls.jsonl, timed\walk\stalls.jsonl' }
    @{ Id = 'D3.8'; Kind = 'gate'; Source = 'checks'; ChecksFile = 'launch\checks.jsonl'; Evidence = 'launch\checks.jsonl'; Checks = @('d3.8-only-shown-tab-loads', 'd3.8-no-engine-process-for-pinned', 'd3.8-no-request-but-lists') }
    @{ Id = 'D6.5'; Kind = 'gate'; Source = 'checks'; ChecksFile = 'launch\checks.jsonl'; Evidence = 'launch\checks.jsonl'; Checks = @('d6.5-empty-session', 'd6.5-says-so', 'd6.5-keeps-damaged-file') }
    @{ Id = 'D6.7'; Kind = 'gate'; Source = 'checks'; ChecksFile = 'launch\checks.jsonl'; Evidence = 'launch\checks.jsonl'; Checks = @('d6.7-cookie-read-back') }
    @{ Id = 'D7.7'; Kind = 'gate'; Source = 'checks'; Evidence = 'walks\checks.jsonl'; Checks = @('popup-after-gesture-opens-one-tab', 'popup-without-gesture-refused') }
    @{ Id = 'D5.7'; Kind = 'gate'; Source = 'checks'; Evidence = 'walks\checks.jsonl'; Checks = @('d5.7-card-shows-what-plays', 'd5.7-card-names-its-tab', 'd5.7-play-pause-acts-on-tab', 'd5.7-title-selects-tab', 'd5.7-close-pauses-tab') }
    @{ Id = 'D5.6'; Kind = 'gate'; Source = 'checks'; Evidence = 'walks\checks.jsonl'; Checks = @('d5.6-one-press-opens-pinned-panel-open', 'd5.6-one-press-opens-pinned-rail') }
    @{ Id = 'D5.4'; Kind = 'gate'; Source = 'checks'; Evidence = 'walks\checks.jsonl'; Checks = @('d5.4-close-button-undone', 'd5.4-menu-close-undone', 'd5.4-middle-click-undone'); Beside = 'd5.4-other-destroying-controls' }
    @{ Id = 'D9.7'; Kind = 'gate'; Source = 'checks'; Evidence = 'walks\checks.jsonl'; Checks = @('d9.7-tab-moves-without-drag') }
    @{ Id = 'D7.9'; Kind = 'gate'; Source = 'checks'; Evidence = 'walks\checks.jsonl'; Checks = @(
            'd7.9-web-messages-off', 'd7.9-host-objects-off', 'd7.9-devtools-off', 'd7.9-autofill-off',
            'd7.9-data-folder-own',
            'd7.9-password-saving-off') }
    @{ Id = 'D9.3'; Kind = 'measure'; Source = 'check-value'; Evidence = 'walks\checks.jsonl'; Check = 'd9.3-edge-shortcuts-missing'; Pattern = 'missing=(\d+)'; Anchors = @(0, 1, 3); NineIsBest = $true; Unit = 'shortcut(s) missing'
        Blocked = 'the rule needs real keys (point 11); what is seen without them is the handlers: a failure counts, a success leaves the rule blocked' }
    @{ Id = 'D7.2'; Kind = 'gate'; Source = 'tests'; Evidence = 'tests\tests.json' }
    # Group 2 gates
    # Decided by test classes and walk checks together: the gate holds when every class passed and every check holds; one that fails makes it false; one missing leaves it not decided.
    @{ Id = 'D7.1'; Kind = 'gate'; Source = 'tests-and-checks'; Evidence = 'tests\tests.json, walks\checks.jsonl'; Checks = @('d7.1-field-shows-registrable-domain', 'd7.1-cuts-from-left', 'd7.1-not-secure-in-words') }
    @{ Id = 'D7.5'; Kind = 'gate'; Source = 'tests-and-checks'; Evidence = 'tests\tests.json, walks\checks.jsonl'; Checks = @('d7.5-refused-until-yes', 'd7.5-only-viewed-tab-asks', 'd7.5-prompt-names-domain', 'd7.5-settings-list-grants', 'd7.5-settings-remove-grant') }
    @{ Id = 'D7.10'; Kind = 'gate'; Source = 'tests-and-checks'; Evidence = 'tests\tests.json, walks\checks.jsonl'; Checks = @('d7.10-version-read-at-launch', 'd7.10-out-of-date-shown') }
    @{ Id = 'D8.6'; Kind = 'gate'; Source = 'tests-and-checks'; Evidence = 'tests\tests.json, walks\checks.jsonl'; Checks = @('d8.6-launch-not-delayed-by-lists') }
    @{ Id = 'D6.3'; Kind = 'gate'; Source = 'log-failures'; Evidence = 'walks\log.jsonl, timed\log.jsonl, smoke\log.jsonl, the self-check texts' }
    @{ Id = 'D7.12'; Kind = 'gate'; Source = 'log-leaks'; Evidence = 'scan\scan.json (names), the logs and traces of the run' }
    @{ Id = 'D10.2'; Kind = 'gate'; Source = 'log-pairs'; Evidence = 'walks\log.jsonl, timed\log.jsonl, smoke\log.jsonl' }
    @{ Id = 'D10.4'; Kind = 'measure'; Source = 'log-lines'; Evidence = 'timed\log.jsonl'; Anchors = @(3, 5, 10); Unit = 'lines per gesture' }
    @{ Id = 'D10.9'; Kind = 'measure'; Source = 'log-gap'; Evidence = 'timed\presses.jsonl (the D1.3 presses), timed\log.jsonl'; Anchors = @(20, 50, 100); Unit = 'ms' }
    @{ Id = 'D4.1'; Kind = 'judged'; Source = 'judges'; Evidence = 'd4.1' }
    # Code scans: a gate that holds when its scan finds nothing; the reason lists the first findings.
    @{ Id = 'D2.6'; Kind = 'gate'; Source = 'scan-file'; ScanFile = 'scan\ui-scan.json'; ScanKey = 'd2.6'; Evidence = 'scan\ui-scan.json' }
    @{ Id = 'D4.8'; Kind = 'gate'; Source = 'scan-file'; ScanFile = 'scan\ui-scan.json'; ScanKey = 'd4.8'; Evidence = 'scan\ui-scan.json' }
    @{ Id = 'D3.9'; Kind = 'gate'; Source = 'scan-file'; ScanFile = 'scan\log-scan.json'; ScanKey = 'd3.9'; Evidence = 'scan\log-scan.json' }
    @{ Id = 'D10.5'; Kind = 'gate'; Source = 'scan-file'; ScanFile = 'scan\log-scan.json'; ScanKey = 'd10.5'; Evidence = 'scan\log-scan.json' }
    @{ Id = 'D10.8'; Kind = 'gate'; Source = 'scan-file'; ScanFile = 'scan\log-scan.json'; ScanKey = 'd10.8'; Evidence = 'scan\log-scan.json' }
)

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

function New-Rule($Definition) {
    $rule = [ordered]@{ kind = $Definition.Kind; seen = $false; value = $null; score = $null; reasons = @(); evidence = $Definition.Evidence }
    if ($Definition.Blocked) { $rule.blocked = $true; $rule.blockedWhy = $Definition.Blocked }
    $rule
}

function Set-GateResult($Rule, $Holds, [string]$NotDecided) {
    $score = Get-GateScore -Holds $Holds
    if ($null -eq $score) { $Rule.value = 'not decided'; $Rule.reasons = @($NotDecided); return }
    $Rule.seen = $true
    $Rule.value = if ([bool]$Holds) { 'holds' } else { 'does not hold' }
    $Rule.score = $score
}

function Set-MeasureResult($Rule, $Definition, [double]$Value, [string]$Text) {
    $arguments = @{ Value = $Value; At9 = [double]$Definition.Anchors[0]; At7 = [double]$Definition.Anchors[1]; At5 = [double]$Definition.Anchors[2] }
    if ($Definition.NineIsBest) { $arguments.NineIsBest = $true }
    $Rule.seen = $true
    $Rule.value = $Text
    $Rule.score = Get-MeasureScore @arguments
}

# The unit tests of a rule (tests\tests.json): holds is true, false, or null when a class ran nothing; notSeen when the run has no result.
function Get-TestsVerdict([string]$RuleId) {
    $testsJson = Read-Json 'tests\tests.json'
    if (-not $testsJson) { return [pscustomobject]@{ notSeen = $true; holds = $null; reason = 'not run: no tests in the run'; summary = '' } }
    $mine = @($testsJson.classes.PSObject.Properties | Where-Object { @($_.Value.rule) -contains $RuleId } | ForEach-Object { [pscustomobject]@{ name = $_.Name; passed = [int]$_.Value.passed; failed = [int]$_.Value.failed; skipped = [int]$_.Value.skipped; failedTests = @($_.Value.failedTests) } })
    if (-not (Get-Prop $testsJson 'trx') -or $mine.Count -eq 0) { return [pscustomobject]@{ notSeen = $true; holds = $null; reason = 'not run: the tests left no result'; summary = '' } }
    $ran = @($mine | Where-Object { ($_.passed + $_.failed + $_.skipped) -eq 0 })
    $failed = @($mine | Where-Object { $_.failed -gt 0 })
    $summary = ($mine | ForEach-Object { "$($_.name): $($_.passed) passed, $($_.failed) failed, $($_.skipped) skipped" }) -join '; '
    if ($failed.Count -gt 0) { return [pscustomobject]@{ notSeen = $false; holds = $false; reason = ''; summary = $summary } }
    if ($ran.Count -gt 0) { return [pscustomobject]@{ notSeen = $false; holds = $null; reason = "not decided: a test class ran no test ($(($ran | ForEach-Object { $_.name }) -join ', '))"; summary = $summary } }
    return [pscustomobject]@{ notSeen = $false; holds = $true; reason = ''; summary = $summary }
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
foreach ($def in $Rules) { $result.rules[$def.Id] = New-Rule $def }

if (-not $smokePassed) {
    $why = if ($smokeVoid) { "the smoke is void: $(Get-Prop $smoke 'reason')" }
    elseif ($smoke) { "the smoke did not pass: $(Get-Prop $smoke 'reason')" }
    else { 'the smoke did not run' }
    foreach ($def in $Rules) { $rule = $result.rules[$def.Id]; $rule.value = 'not scored'; $rule.reasons = @($why) }
}
else {
    # What the walks and the logs gave, read once.
    $walksInfo = Read-Json 'walks\walks.json'
    $walksVoid = [bool](Get-Prop $walksInfo 'void')
    $walksChecksPath = Join-Path $Run 'walks\checks.jsonl'
    $checks = @(Read-JsonLines $walksChecksPath)
    $lastCheck = @{}
    foreach ($c in $checks) { if ($null -ne $c -and $c.PSObject.Properties['check']) { $lastCheck[[string]$c.check] = $c } }

    $logs = [ordered]@{}
    $leakLogs = [ordered]@{}
    $texts = [Collections.Generic.List[string]]::new()
    foreach ($label in 'smoke', 'walks', 'timed') {
        $logPath = Join-Path $Run "$label\log.jsonl"
        if (Test-Path -LiteralPath $logPath) { $logs[$label] = @(Read-JsonLines $logPath); $leakLogs[$label] = $logs[$label] }
        $tracePath = Join-Path $Run "$label\trace.jsonl"
        if (Test-Path -LiteralPath $tracePath) { $leakLogs["$label/trace"] = @(Read-JsonLines $tracePath) }
        $textPath = Join-Path $Run "$label\self-check.txt"
        if (Test-Path -LiteralPath $textPath) { $texts.Add((Get-Content -LiteralPath $textPath -Raw)) }
    }
    $scan = Read-Json 'scan\scan.json'
    $testsJson = Read-Json 'tests\tests.json'

    foreach ($def in $Rules) {
        $rule = $result.rules[$def.Id]
        switch ($def.Source) {
            { $_ -in 'measure-file', 'measure-gestures' } {
                $measure = Read-Json $def.Evidence
                if (-not $measure) {
                    $rest = Read-Json (Join-Path (Split-Path -Parent $def.Evidence) 'rest.json')
                    $rule.reasons = @($(if ($rest -and -not $rest.atRest) { "not run: $($rest.reason)" } else { 'not run: no measure in the run' }))
                    $rule.value = 'not seen'
                    break
                }
                $n = "$($measure.kept) kept of $($measure.made)"
                if ($def.Source -eq 'measure-gestures') {
                    # D1.2: the rule's value is its worst gesture; each gesture's own p95 and score are listed beside.
                    $rows = @(@(Get-Prop $measure 'gestures') | Where-Object { $_ } | ForEach-Object {
                            $g = $_
                            $gp = Get-Prop $g 'p95'
                            $gs = if (-not (Get-Prop $g 'void') -and $null -ne $gp) { Get-MeasureScore -Value ([double]$gp) -At9 ([double]$def.Anchors[0]) -At7 ([double]$def.Anchors[1]) -At5 ([double]$def.Anchors[2]) } else { $null }
                            [ordered]@{ gesture = $g.gesture; p95 = $gp; worst = Get-Prop $g 'worst'; kept = $g.kept; made = $g.made; score = $gs; void = [bool](Get-Prop $g 'void'); voidReasons = @(Get-Prop $g 'voidReasons') }
                        })
                    $rule.gestures = $rows
                    if ($measure.void -or $null -eq $measure.p95) {
                        $rule.reasons = @($measure.voidReasons | Where-Object { $_ })
                        $rule.value = "void ($n)"
                        break
                    }
                    $beside = ($rows | ForEach-Object { "$($_.gesture) p95 $([math]::Round([double]$_.p95, 1)) ms = $(([double]$_.score).ToString('0.0', [Globalization.CultureInfo]::InvariantCulture))" }) -join '; '
                    $text = 'p95 {0} ms ({1}, the worst gesture), worst {2} ms, {3}; per gesture: {4}' -f [math]::Round([double]$measure.p95, 1), $measure.worstGesture, [math]::Round([double]$measure.worst, 1), $n, $beside
                    Set-MeasureResult $rule $def ([double]$measure.p95) $text
                    break
                }
                if ($measure.void -or $null -eq $measure.p95) {
                    $rule.reasons = @($measure.voidReasons | Where-Object { $_ })
                    $rule.value = "void ($n)"
                    break
                }
                $text = 'p95 {0} ms, worst {1} ms, {2}' -f [math]::Round([double]$measure.p95, 1), [math]::Round([double]$measure.worst, 1), $n
                Set-MeasureResult $rule $def ([double]$measure.p95) $text
            }            { $_ -in 'checks', 'check-value' } {
                # A row may name its own file of checks (the real launch's); the walks' file is the default.
                $ownFile = $def.ContainsKey('ChecksFile')
                $ruleChecks = $checks
                $ruleLast = $lastCheck
                if ($ownFile) {
                    $ownPath = Join-Path $Run $def.ChecksFile
                    if (-not (Test-Path -LiteralPath $ownPath)) { $rule.value = 'not seen'; $rule.reasons = @("not run: no $($def.ChecksFile) in the run"); break }
                    $ruleChecks = @(Read-JsonLines $ownPath)
                    $ruleLast = @{}
                    foreach ($c in $ruleChecks) { if ($null -ne $c -and $c.PSObject.Properties['check']) { $ruleLast[[string]$c.check] = $c } }
                }
                else {
                    if ($walksVoid) { $rule.value = 'not seen'; $rule.reasons = @("the walks are void: $(Get-Prop $walksInfo 'reason')"); break }
                    if (-not (Test-Path -LiteralPath $walksChecksPath)) { $rule.value = 'not seen'; $rule.reasons = @('not run: no checks of the walks in the run'); break }
                }
                if ($def.Source -eq 'checks') {
                    $holds = Get-ChecksVerdict -Checks $ruleChecks -Names $def.Checks
                    $missing = @($def.Checks | Where-Object { -not $ruleLast.ContainsKey($_) })
                    $why = if ($missing.Count -gt 0) { "not decided: a check of the gate is missing ($($missing -join ', '))" } else { '' }
                    Set-GateResult $rule $holds $why
                    if ($def.Beside) {
                        $b = if ($lastCheck.ContainsKey($def.Beside)) { $lastCheck[$def.Beside] } else { $null }
                        $rule.beside = [ordered]@{ check = $def.Beside; holds = $(if ($b) { [bool]$b.holds } else { $null }); detail = $(if ($b) { [string](Get-Prop $b 'detail') } else { 'not seen' }) }
                    }
                    break
                }
                if (-not $lastCheck.ContainsKey($def.Check)) { $rule.value = 'not seen'; $rule.reasons = @("not run: the check $($def.Check) is missing"); break }
                $detail = [string](Get-Prop $lastCheck[$def.Check] 'detail')
                if ($detail -notmatch $def.Pattern) { $rule.value = 'void'; $rule.reasons = @("the detail of $($def.Check) holds no value: '$detail'"); break }
                $value = [double]$Matches[1]
                # A blocked rule (point 11): a failure seen without the forbidden
                # means counts now; a success leaves the rule blocked, with no score.
                if ($def.Blocked -and $value -eq [double]$def.Anchors[0]) {
                    $rule.value = "$($Matches[1]) $($def.Unit): no failure seen, the rule stays blocked"
                    break
                }
                Set-MeasureResult $rule $def $value "$($Matches[1]) $($def.Unit)"
            }
            'tests' {
                $v = Get-TestsVerdict $def.Id
                if ($v.notSeen) { $rule.value = 'not seen'; $rule.reasons = @($v.reason); break }
                Set-GateResult $rule $v.holds $v.reason
                if ($null -ne $v.holds) { $rule.reasons = @($v.summary) }
            }
            'tests-and-checks' {
                # Both halves: a false decides the gate false, a missing or undecided half leaves it not decided.
                $tv = Get-TestsVerdict $def.Id
                if ($walksVoid) { $rule.value = 'not seen'; $rule.reasons = @("the walks are void: $(Get-Prop $walksInfo 'reason')"); break }
                $haveChecks = Test-Path -LiteralPath $walksChecksPath
                $missing = @($def.Checks | Where-Object { -not $lastCheck.ContainsKey($_) })
                $failing = @($def.Checks | Where-Object { $lastCheck.ContainsKey($_) -and -not [bool]$lastCheck[$_].holds })
                $testsFalse = (-not $tv.notSeen) -and ($tv.holds -eq $false)
                if ($tv.notSeen -and -not $haveChecks) { $rule.value = 'not seen'; $rule.reasons = @($tv.reason, 'not run: no checks of the walks in the run'); break }
                $parts = @()
                if ($tv.notSeen -or $null -eq $tv.holds) { $parts += "tests: $($tv.reason)" } else { $parts += "tests: $($tv.summary)" }
                if (-not $haveChecks) { $parts += 'checks: not run' }
                elseif ($missing.Count -gt 0) { $parts += "checks missing: $($missing -join ', ')" }
                if ($failing.Count -gt 0) { $parts += "checks that do not hold: $($failing -join ', ')" }
                if ($testsFalse -or $failing.Count -gt 0) { Set-GateResult $rule $false ''; $rule.reasons = $parts; break }
                if ($tv.notSeen) { $rule.value = 'not seen'; $rule.reasons = $parts; break }
                if ($tv.notSeen -or $null -eq $tv.holds -or -not $haveChecks -or $missing.Count -gt 0) {
                    Set-GateResult $rule $null "not decided: $($parts -join '; ')"
                    break
                }
                Set-GateResult $rule $true ''
                $rule.reasons = $parts
            }
            'scan-file' {
                $scanFile = Read-Json $def.ScanFile
                if (-not $scanFile) { $rule.value = 'not seen'; $rule.reasons = @("not run: no $($def.ScanFile) in the run"); break }
                $part = Get-Prop $scanFile $def.ScanKey
                if (-not $part -or $null -eq (Get-Prop $part 'holds')) { $rule.value = 'not seen'; $rule.reasons = @("the scan holds no result for $($def.ScanKey)"); break }
                $findings = @(@(Get-Prop $part 'findings') | Where-Object { $_ })
                Set-GateResult $rule ([bool]$part.holds -and $findings.Count -eq 0) ''
                $first = @($findings | Select-Object -First 5 | ForEach-Object { '{0}:{1} {2}' -f (Get-Prop $_ 'file'), (Get-Prop $_ 'line'), (Get-Prop $_ 'what') })
                $rule.reasons = @(if ($findings.Count -eq 0) { 'the scan found nothing' } else { "$($findings.Count) finding(s); first: $($first -join ' | ')" })
            }            { $_ -in 'log-failures', 'log-pairs', 'log-leaks' } {
                if ($logs.Count -eq 0) { $rule.value = 'not seen'; $rule.reasons = @('not run: no log in the run'); break }
                if ($def.Source -eq 'log-failures') {
                    $v = Get-LogFailures -Logs $logs -Texts @($texts)
                    Set-GateResult $rule $v.holds ''
                    $rule.reasons = @($v.detail)
                }
                elseif ($def.Source -eq 'log-pairs') {
                    # A work id is only unique in one log: each log is read on its own.
                    $sum = [ordered]@{ starts = 0; ends = 0; unpaired = 0; missingOutcome = 0; missingDuration = 0 }
                    $any = $false; $names = [Collections.Generic.SortedSet[string]]::new()
                    foreach ($label in $logs.Keys) {
                        $v = Get-LogPairs -Lines $logs[$label]
                        if ($null -eq $v) { continue }
                        $any = $true
                        foreach ($k in @($sum.Keys)) { $sum[$k] += [int]$v.$k }
                        foreach ($e in $v.events) { [void]$names.Add($e) }
                    }
                    if (-not $any) { $rule.value = 'not seen'; $rule.reasons = @('the logs hold no start'); break }
                    $holds = ($sum.unpaired + $sum.missingOutcome + $sum.missingDuration) -eq 0
                    Set-GateResult $rule $holds ''
                    $rule.reasons = @(('starts={0}; ends={1}; unpaired={2}; ends without outcome={3}; ends without duration={4}; events={5}' -f $sum.starts, $sum.ends, $sum.unpaired, $sum.missingOutcome, $sum.missingDuration, ($names -join ',')))
                }
                else {
                    if (-not $scan -or -not (Get-Prop $scan 'names')) { $rule.value = 'not seen'; $rule.reasons = @('not run: no scan of the names in the run'); break }
                    $v = Get-LogLeaks -Logs $leakLogs -Names $scan.names
                    Set-GateResult $rule $v.holds ''
                    $rule.reasons = @($v.detail)
                }
            }
            'ui-stalls' {
                # The probe's stalls of the three launches; the timed walk the run kept is walk-2 when the first was run again.
                $stallFiles = [ordered]@{ smoke = 'smoke\out\stalls.jsonl'; walks = 'walks\stalls.jsonl'; timed = $(if (Test-Path -LiteralPath (Join-Path $Run 'timed\walk-2\stalls.jsonl')) { 'timed\walk-2\stalls.jsonl' } else { 'timed\walk\stalls.jsonl' }) }
                $absent = @($stallFiles.Keys | Where-Object { -not (Test-Path -LiteralPath (Join-Path $Run $stallFiles[$_])) })
                if ($absent.Count -gt 0) { $rule.value = 'not seen'; $rule.reasons = @("not run: no stalls.jsonl for $($absent -join ', ')"); break }
                if ($walksVoid) { $rule.value = 'not seen'; $rule.reasons = @("the walks are void: $(Get-Prop $walksInfo 'reason')"); break }
                $given = @{}
                foreach ($label in $stallFiles.Keys) { $given[$label] = @(Read-JsonLines (Join-Path $Run $stallFiles[$label])) }
                $v = Get-UiStalls -Files $given
                if ($v.void) { $rule.value = 'void'; $rule.reasons = @($v.reason); break }
                $inv = [Globalization.CultureInfo]::InvariantCulture
                $text = '{0} stalls over 50 ms in {1} min of use, worst {2} ms; the instrument''s own work set apart: {3} stalls, worst {4} ms' -f $v.count, $v.minutes.ToString('0.00', $inv), ([math]::Round($v.worstMs, 1)).ToString('0.0', $inv), $v.instrumentStalls, ([math]::Round($v.instrumentWorstMs, 1)).ToString('0.0', $inv)
                if ($def.Kind -eq 'gate') {
                    Set-GateResult $rule ($v.overOneSecond -eq 0) ''
                    $rule.reasons = @("$($v.overOneSecond) browser stall(s) of 1 s or more; $text")
                }
                else {
                    Set-MeasureResult $rule $def ([double]$v.($def.Field)) ("$([double]$v.($def.Field)) $($def.Unit): $text")
                }
            }
            'log-lines' {
                $lines = @(Read-JsonLines (Join-Path $Run 'timed\log.jsonl'))
                if ($lines.Count -eq 0) { $rule.value = 'not seen'; $rule.reasons = @('not run: no log of the timed run'); break }
                $v = Get-LinesPerGesture -Lines $lines
                if ($null -eq $v) { $rule.value = 'not seen'; $rule.reasons = @('the log holds no gesture'); break }
                Set-MeasureResult $rule $def ([double]$v.value) ("$($v.value) $($def.Unit) ($($v.lines) lines, $($v.gestures) gestures)")
            }
            'log-gap' {
                $lines = @(Read-JsonLines (Join-Path $Run 'timed\log.jsonl'))
                # The D1.3 presses: the other gestures of the timed run are not all gestures of the log's own.
                $presses = @(Read-JsonLines (Join-Path $Run 'timed\presses.jsonl') | Where-Object { -not $_.PSObject.Properties['gesture'] -or $_.gesture -eq 'pinned-return' } | Where-Object { -not $_.PSObject.Properties['warmup'] -or -not $_.warmup })
                if ($lines.Count -eq 0 -or $presses.Count -eq 0) { $rule.value = 'not seen'; $rule.reasons = @('not run: no presses or no log of the timed run'); break }
                $v = Get-LogTimingGap -Presses $presses -Lines $lines
                if ($v.void) { $rule.value = 'void'; $rule.reasons = @($v.reason); break }
                Set-MeasureResult $rule $def ([double]$v.gapMs) ("$($v.gapMs) $($def.Unit) over $($v.pairs) presses")
            }
            'judges' {
                $d41 = $rule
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
        }
    }
}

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
    if ($r.Contains('beside') -and $r.beside) { $valueText += " (beside, not scored: $($r.beside.check) $(if ($null -eq $r.beside.holds) { 'not seen' } elseif ($r.beside.holds) { 'holds' } else { 'does not hold' }): $($r.beside.detail))".Replace('|', '/') }
    if ($r.Contains('blocked') -and $r.blocked) { $valueText += " [BLOCKED: $($r.blockedWhy)]".Replace('|', '/') }
    $md.Add("| $id | $($r.kind) | $valueText | $scoreText | ``$($r.evidence)`` |")
}
$md.Add('')
Set-Content -LiteralPath (Join-Path $Run 'scores.md') -Value $md -Encoding utf8

Write-Host ($md -join "`n")
if (-not $smokePassed) { exit 1 }
exit 0
