$ErrorActionPreference = 'Stop'
$ScriptsDir = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$scorePath = Join-Path $ScriptsDir 'bench\browser-line-score.ps1'
$linePath = Join-Path $ScriptsDir 'bench\browser-line.ps1'
Import-Module (Join-Path $ScriptsDir 'bench\rubric-score.psm1') -Force
Import-Module (Join-Path $ScriptsDir 'bench\machine-sample.psm1') -Force
Import-Module (Join-Path $ScriptsDir 'bench\browser-line.psm1') -Force

function Assert-Equal($Actual, $Expected, [string]$Case) {
    if ($Actual -ne $Expected) { throw "${Case}: expected '$Expected', got '$Actual'" }
}
function Assert-True([bool]$Condition, [string]$Case) {
    if (-not $Condition) { throw "${Case}: condition was false" }
}

# The runner launches the browser, so it is only parsed here.
foreach ($path in $scorePath, $linePath) {
    $errors = $null
    [void][System.Management.Automation.Language.Parser]::ParseFile($path, [ref]$null, [ref]$errors)
    Assert-True ($errors.Count -eq 0) "$(Split-Path -Leaf $path) parses"
}

# ---- Pure helpers (synthetic data only)
function Chk([string]$Name, [bool]$Holds) { [pscustomobject]@{ check = $Name; holds = $Holds } }
$smokeNames = 'smoke-window-opens', 'smoke-local-page-shown', 'smoke-page-pixels-shown', 'smoke-new-tab-line-adds-tab', 'smoke-tab-close-button-closes-tab'
$smokeChecks = @($smokeNames | ForEach-Object { Chk $_ $true })
Assert-True (Get-SmokeVerdict -Checks $smokeChecks -LhmOk $true -ExitCode 0 -Seconds 20).passed 'a good smoke passes'
Assert-True (-not (Get-SmokeVerdict -Checks $smokeChecks -LhmOk $false -ExitCode 0 -Seconds 20).passed) 'no LHM fails the smoke'
Assert-True (-not (Get-SmokeVerdict -Checks $smokeChecks -LhmOk $true -ExitCode 1 -Seconds 20).passed) 'an exit code of 1 fails the smoke'
Assert-True (-not (Get-SmokeVerdict -Checks $smokeChecks -LhmOk $true -ExitCode 0 -Seconds 60).passed) '60 s fails the smoke'
Assert-True (-not (Get-SmokeVerdict -Checks $smokeChecks[0..2] -LhmOk $true -ExitCode 0 -Seconds 20).passed) 'a missing step fails the smoke'
Assert-True (-not (Get-SmokeVerdict -Checks @($smokeChecks[0..3] + (Chk $smokeNames[4] $false)) -LhmOk $true -ExitCode 0 -Seconds 20).passed) 'a step that does not hold fails the smoke'
$withoutPixels = @($smokeChecks | Where-Object { $_.check -ne 'smoke-page-pixels-shown' })
$verdict = Get-SmokeVerdict -Checks $withoutPixels -LhmOk $true -ExitCode 0 -Seconds 20
Assert-True ((-not $verdict.passed) -and $verdict.reason -match 'smoke-page-pixels-shown') 'a smoke without the page pixels check fails, naming it'
$notShown = @($smokeChecks | ForEach-Object { if ($_.check -eq 'smoke-page-pixels-shown') { Chk $_.check $false } else { $_ } })
Assert-True (-not (Get-SmokeVerdict -Checks $notShown -LhmOk $true -ExitCode 0 -Seconds 20).passed) 'a page whose pixels are not shown fails the smoke'

$voidText = "x`nFAILED: browser/smoke: void: the system's capture is one colour (#FFFFFF) on 99.99 % of its interior, a value that cannot be true`nself-check: VOID"
Assert-Equal (Get-SelfCheckVoid $voidText) "browser/smoke: void: the system's capture is one colour (#FFFFFF) on 99.99 % of its interior, a value that cannot be true" 'a void self-check gives its void line'
Assert-True ($null -eq (Get-SelfCheckVoid "FAILED: x: did not load`nself-check: FAILED")) 'a failed self-check is not void'
Assert-True ($null -eq (Get-SelfCheckVoid 'self-check: passed')) 'a passed self-check is not void'

Assert-Equal (Get-GateHolds -Checks @((Chk 'popup-after-gesture-opens-one-tab' $true), (Chk 'popup-without-gesture-refused' $true))) $true 'gate holds'
Assert-Equal (Get-GateHolds -Checks @((Chk 'popup-after-gesture-opens-one-tab' $true), (Chk 'popup-without-gesture-refused' $false))) $false 'gate fails'
Assert-True ($null -eq (Get-GateHolds -Checks @((Chk 'popup-after-gesture-opens-one-tab' $true)))) 'gate with a line missing is not decided'
Assert-True ($null -eq (Get-GateHolds -Checks @())) 'gate with no line is not decided'

Assert-True (Test-FocusGuardViolation "x`nFAILED: seen or focused: a window of the self-check had the foreground.") 'a focus violation is read'
Assert-True (-not (Test-FocusGuardViolation 'FAILED: timeout: the app did not finish')) 'a timeout is not a focus violation'

$lines = @(
    [pscustomobject]@{ i = 1; pressUtc = '2026-01-01T10:00:00.100Z'; frameUtc = '2026-01-01T10:00:00.250Z'; ms = 150.0; frames = 9; frameDurationMs = 16.7; awake = $true; timedOut = $false },
    [pscustomobject]@{ i = 2; pressUtc = '2026-01-01T10:00:01.100Z'; frameUtc = ''; ms = 3000.0; frames = 40; frameDurationMs = 0; awake = $true; timedOut = $true },
    [pscustomobject]@{ i = 3; pressUtc = '2026-01-01T10:00:02.100Z'; frameUtc = '2026-01-01T10:00:02.200Z'; ms = 100.0; frames = 5; frameDurationMs = 16.7; awake = $false; timedOut = $false }
)
$presses = @(ConvertTo-PressRecords -Lines $lines)
Assert-Equal $presses[0].endUtc '2026-01-01T10:00:00.250Z' 'a press ends at its frame'
Assert-Equal $presses[1].endUtc '2026-01-01T10:00:01.100Z' 'a timed-out press ends at its press'
Assert-Equal $presses[1].ms 3000 'a timed-out press keeps its 3000 ms'
$samples = @(0..3 | ForEach-Object { [pscustomobject]@{ utc = "2026-01-01T10:00:0$_.500Z"; otherPct = 2.0; cpuLoadPct = 5; cpuTempC = 50; cpuClockMhzMax = 4000; gpuLoadPct = 1 } })
$judged = @(Set-AsleepThrownAway -Records @(Set-ThrownAway -Records @(Join-ByTime -Records $presses -Samples $samples)))
Assert-True (-not $judged[0].thrown) 'a quiet press is kept'
Assert-True (-not $judged[1].thrown) 'a timed-out press is kept'
Assert-True ($judged[2].thrown -and $judged[2].thrownReason -match 'D1\.4') 'a press on a site not awake is thrown away'
$range = Get-FrameRange -Records @($judged | Where-Object { -not $_.thrown })
Assert-True ($range.min -eq 9 -and $range.max -eq 40) 'the frame range of the kept presses'

$rubricText = "| Id | The user wants to | So that |`n|---|---|---|`n| U4 | open | have |`n| U5 | open, show | keep |`n`nafter"
Assert-Equal (Get-StoryRow -RubricText $rubricText -Id 'U5') "| Id | The user wants to | So that |`n|---|---|---|`n| U5 | open, show | keep |" 'the U5 row with its header'
$threw = $false
try { Get-StoryRow -RubricText $rubricText -Id 'U9' } catch { $threw = $true }
Assert-True $threw 'a missing story row throws'
Assert-True ((New-StoryText -Row 'row') -match 'whole panel') 'the story says D4.1 is read on the whole panel'
$captures = New-CapturesText -ZenFileNames @('zen-b.png', 'zen-a.png')
Assert-Equal @($captures -split "`n" | Where-Object { $_ -match '\.png: ' }).Count 4 'one line per PNG'

$logLine = [pscustomobject]@{ timestamp = '2026-01-01T11:00:00.600+01:00'; event = 'X' }
$joinedLog = @(Join-LogLines -Lines @($logLine, [pscustomobject]@{ event = 'no time' }) -Samples $samples)
Assert-Equal $joinedLog.Count 1 'a log line without a time is left out of the join'
Assert-Equal $joinedLog[0].machine.samples 1 'a log line takes the sample of its second'

# ---- The scoring script on synthetic run folders
$root = Join-Path ([IO.Path]::GetTempPath()) "deckle-browser-line-$([guid]::NewGuid())"
function New-Json([string]$Path, $Value) {
    $null = New-Item -ItemType Directory -Force -Path (Split-Path -Parent $Path)
    $Value | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $Path -Encoding utf8
}
function New-RunFolder([string]$Name, [bool]$SmokePassed, $Measure, $Holds, [switch]$NoGate, [switch]$SmokeVoid, [switch]$GateVoid) {
    $run = Join-Path $root $Name
    $smoke = @{ passed = $SmokePassed; seconds = 21.5; lhmOk = $true; exitCode = 0; checks = @(); reason = $(if ($SmokePassed) { '' } else { 'step x does not hold' }) }
    if ($SmokeVoid) { $smoke.void = $true; $smoke.reason = "browser/smoke: void: the system's capture is one colour (#FFFFFF)" }
    New-Json (Join-Path $run 'smoke\smoke.json') $smoke
    if ($Measure) { New-Json (Join-Path $run 'd1.3\measure.json') $Measure }
    if ($GateVoid) { New-Json (Join-Path $run 'd7.7\gate.json') @{ holds = $null; void = $true; reason = 'browser/tabs: void: one colour'; checks = @(); exitCode = 1 } }
    elseif (-not $NoGate) { New-Json (Join-Path $run 'd7.7\gate.json') @{ holds = $Holds; checks = @(); exitCode = 0 } }
    return $run
}
function Invoke-Score([string]$Run, [string]$Judges) {
    $arguments = @('-NoProfile', '-File', $scorePath, '-Run', $Run)
    if ($Judges) { $arguments += @('-Judges', $Judges) }
    $null = & pwsh @arguments 2>&1
    $code = $LASTEXITCODE
    $scores = Get-Content -LiteralPath (Join-Path $Run 'scores.json') -Raw | ConvertFrom-Json
    return [pscustomobject]@{ code = $code; scores = $scores; md = (Get-Content -LiteralPath (Join-Path $Run 'scores.md') -Raw) }
}
function Finding([string]$Zone, [string]$Kind) { @{ zone = $Zone; kind = $Kind; capture = 'deckle-tabs.png'; box = @{ x = 0; y = 0; w = 1; h = 0.1 }; note = 'a note' } }
function New-Judge([string]$Folder, [string]$Name, [bool]$Can, $Findings, [string]$Why = '') {
    New-Json (Join-Path $Folder "$Name.json") @{ can_judge = $Can; cannot_judge_reason = $Why; findings = @($Findings); leads = @('a lead') }
}

try {
    $good = @{ made = 30; thrown = 0; kept = 30; p95 = 150.0; worst = 180.0; void = $false; voidReasons = @(); frames = @{ min = 5; max = 9 }; rest = @{ atRest = $true } }

    # A failed smoke scores nothing and exits 1.
    $r = Invoke-Score (New-RunFolder 'smoke-failed' $false $good $true)
    Assert-Equal $r.code 1 'a failed smoke exits 1'
    foreach ($id in 'D1.3', 'D7.7', 'D4.1') {
        Assert-True ($null -eq $r.scores.rules.$id.score) "$id is not scored after a failed smoke"
        Assert-Equal $r.scores.rules.$id.value 'not scored' "$id says not scored"
    }

    # A void smoke scores nothing, and every rule says the smoke is void and why.
    $r = Invoke-Score (New-RunFolder 'smoke-void' $false $good $true -SmokeVoid)
    Assert-Equal $r.code 1 'a void smoke exits 1'
    Assert-True ($r.scores.smoke.void -eq $true) 'the scores say the smoke is void'
    foreach ($id in 'D1.3', 'D7.7', 'D4.1') {
        Assert-True ($null -eq $r.scores.rules.$id.score) "$id is not scored after a void smoke"
        Assert-True ($r.scores.rules.$id.reasons[0] -match "^the smoke is void: browser/smoke: void: the system's capture is one colour") "$id says the smoke is void, with the reason"
    }

    # A void gate is not seen, with its reason.
    $r = Invoke-Score (New-RunFolder 'gate-void' $true $good $null -GateVoid)
    Assert-True ($null -eq $r.scores.rules.'D7.7'.score) 'a void gate has no score'
    Assert-Equal $r.scores.rules.'D7.7'.value 'not seen' 'a void gate is not seen'
    Assert-True ($r.scores.rules.'D7.7'.reasons[0] -match 'one colour') 'a void gate says why'
    Assert-Equal $r.scores.rules.'D1.3'.score 8.0 'a void gate leaves the measure scored'

    # A valid measure gives the module's score; the gate true gives 9.5.
    $r = Invoke-Score (New-RunFolder 'valid' $true $good $true)
    Assert-Equal $r.code 0 'a good run exits 0'
    Assert-Equal $r.scores.rules.'D1.3'.score (Get-MeasureScore -Value 150 -At9 100 -At7 200 -At5 400) 'D1.3 score is the module'
    Assert-Equal $r.scores.rules.'D1.3'.score 8.0 'D1.3 at 150 ms'
    Assert-Equal $r.scores.rules.'D1.3'.value 'p95 150 ms, worst 180 ms, 30 kept of 30' 'D1.3 value text'
    Assert-Equal $r.scores.rules.'D7.7'.score 9.5 'gate true'
    Assert-Equal $r.scores.rules.'D4.1'.value 'waiting for judges' 'D4.1 waits for judges'
    Assert-True ($r.md -match '\| D1\.3 \| measure \|' -and $r.md -match 'd7\.7\\gate\.json') 'scores.md has one line per rule with its evidence'

    # A void measure gives null, with its reasons.
    $void = @{ made = 30; thrown = 10; kept = 20; p95 = 150.0; worst = 180.0; void = $true; voidReasons = @('more than one run in five thrown away (10 of 30)'); frames = @{ min = 5; max = 9 }; rest = @{ atRest = $true } }
    $r = Invoke-Score (New-RunFolder 'void' $true $void $false)
    Assert-True ($null -eq $r.scores.rules.'D1.3'.score) 'a void measure has no score'
    Assert-True ($r.scores.rules.'D1.3'.reasons[0] -match 'thrown away') 'a void measure says why'
    Assert-Equal $r.scores.rules.'D7.7'.score 3.0 'gate false'

    # No measure (the machine never rested), and a gate not decided.
    $runNoMeasure = New-RunFolder 'unrun' $true $null $null
    New-Json (Join-Path $runNoMeasure 'd1.3\rest.json') @{ atRest = $false; reason = 'no rest within 900 s' }
    $r = Invoke-Score $runNoMeasure
    Assert-True ($null -eq $r.scores.rules.'D1.3'.score -and $r.scores.rules.'D1.3'.reasons[0] -match 'no rest within') 'a measure not run says why'
    Assert-True ($null -eq $r.scores.rules.'D7.7'.score) 'an undecided gate has no score'

    # Judges: two agree on one zone, one alone on another.
    $run = New-RunFolder 'judged' $true $good $true
    $judges = Join-Path $root 'judges'
    New-Judge $judges 'judge-a' $true @((Finding 'foot' 'height'), (Finding 'media-card' 'order'))
    New-Judge $judges 'judge-b' $true @((Finding 'foot' 'order'))
    New-Judge $judges 'judge-c' $true @()
    $r = Invoke-Score $run $judges
    $d41 = $r.scores.rules.'D4.1'
    Assert-Equal $d41.score 7.0 'one counted zone scores 7'
    Assert-Equal @($d41.counted).Count 1 'one zone counted'
    Assert-Equal $d41.counted[0].zone 'foot' 'the counted zone'
    Assert-Equal $d41.counted[0].kind 'height' 'the counted kind is the least severe'
    Assert-Equal @($d41.counted[0].judges).Count 2 'two judges on the counted zone'
    Assert-Equal $d41.counted[0].findings[0].capture 'deckle-tabs.png' 'the counted finding keeps its capture'
    Assert-Equal @($d41.single).Count 1 'one single finding'
    Assert-Equal $d41.single[0].zone 'media-card' 'the single finding zone'
    Assert-Equal @($d41.invalid).Count 0 'no invalid finding'
    Assert-Equal @($d41.leads).Count 3 'every lead is kept'
    # Own scores: a 5.0 (two zones), b 7.0 (one zone), c 9.0 (none): spread 4.
    Assert-Equal $d41.spread 4.0 'the judges spread'
    Assert-True $d41.unclear 'a spread over 1.5 is unclear'
    Assert-Equal @($d41.judgeScores).Count 3 'each judge has its own score'

    # A judge who cannot judge: the rule is not seen, and says which and why.
    $judges2 = Join-Path $root 'judges2'
    New-Judge $judges2 'judge-a' $true @()
    New-Judge $judges2 'judge-b' $false @() 'the capture is unreadable'
    $r = Invoke-Score (New-RunFolder 'cannot' $true $good $true) $judges2
    Assert-True ($null -eq $r.scores.rules.'D4.1'.score) 'a judge who cannot judge leaves the rule not seen'
    Assert-True ($r.scores.rules.'D4.1'.reasons[0] -match 'judge-b' -and $r.scores.rules.'D4.1'.reasons[0] -match 'unreadable') 'it says which judge and why'

    # Two judges with no finding: 9.0, no spread.
    $judges3 = Join-Path $root 'judges3'
    New-Judge $judges3 'judge-a' $true @()
    New-Judge $judges3 'judge-b' $true @()
    $r = Invoke-Score (New-RunFolder 'clean' $true $good $true) $judges3
    Assert-Equal $r.scores.rules.'D4.1'.score 9.0 'no counted zone scores 9'
    Assert-True (-not $r.scores.rules.'D4.1'.unclear) 'no spread is not unclear'
}
finally {
    Remove-Item -LiteralPath $root -Recurse -Force -ErrorAction SilentlyContinue
}

Write-Host 'browser-line-score.tests.ps1: PASS' -ForegroundColor Green
