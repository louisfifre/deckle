$ErrorActionPreference = 'Stop'
$ScriptsDir = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$scorePath = Join-Path $ScriptsDir 'bench\browser-line-score.ps1'
$linePath = Join-Path $ScriptsDir 'bench\browser-line.ps1'
$scanPath = Join-Path $ScriptsDir 'bench\browser-test-names-scan.ps1'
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
foreach ($path in $scorePath, $linePath, $scanPath) {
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

# timed.jsonl: lines of every gesture; the end is endUtc, a void press is thrown away with the walk's reason, D1.4 throws away a press on an awake site
$timedLines = @(
    [pscustomobject]@{ gesture = 'wake-pinned'; i = 1; warmup = $true; pressUtc = '2026-01-01T10:00:00.100Z'; endUtc = '2026-01-01T10:00:00.400Z'; ms = 300.0; frames = 20; frameDurationMs = 16.7; timedOut = $false; via = 'control'; asleep = $true; void = $false; voidReason = '' },
    [pscustomobject]@{ gesture = 'wake-pinned'; i = 3; warmup = $false; pressUtc = '2026-01-01T10:00:01.100Z'; endUtc = '2026-01-01T10:00:01.300Z'; ms = 200.0; frames = 12; frameDurationMs = 16.7; timedOut = $false; via = 'control'; asleep = $false; void = $false; voidReason = '' },
    [pscustomobject]@{ gesture = 'enter-to-content-shown'; i = 3; warmup = $false; pressUtc = '2026-01-01T10:00:02.100Z'; endUtc = ''; ms = 0; frames = 0; frameDurationMs = 0; timedOut = $false; via = 'handler'; void = $true; voidReason = 'no first-contentful-paint entry' },
    [pscustomobject]@{ gesture = 'show-loaded-tab'; i = 3; warmup = $false; pressUtc = '2026-01-01T10:00:03.100Z'; endUtc = '2026-01-01T10:00:03.130Z'; ms = 30.0; frames = 3; frameDurationMs = 16.7; timedOut = $false; via = 'control'; awake = $false; void = $false; voidReason = '' }
)
$timed = @(ConvertTo-PressRecords -Lines $timedLines)
Assert-Equal $timed[0].gesture 'wake-pinned' 'a timed line keeps its gesture'
Assert-Equal $timed[1].endUtc '2026-01-01T10:00:01.300Z' 'a timed line ends at its endUtc'
Assert-Equal $timed[2].endUtc '2026-01-01T10:00:02.100Z' 'a timed line with no end ends at its press'
Assert-True ($timed[0].warmup -eq $true -and $timed[0].asleep -eq $true -and $timed[2].void -eq $true -and $timed[2].voidReason -match 'paint') 'warmup, asleep, void and its reason are kept'
Assert-Equal (@(ConvertTo-PressRecords -Lines @($lines[0]) -Gesture 'pinned-return')[0].gesture) 'pinned-return' 'a line of pinned-return.jsonl takes the gesture it is given'
Assert-True ($timed[3].awake -eq $false) 'an awake field of a timed gesture is kept as information'
$timedJudged = @(Set-ThrownAway -Records @(Join-ByTime -Records $timed -Samples $samples))
$wakeJudged = @(Set-AwakeThrownAway -Records $timedJudged)
Assert-True (-not $wakeJudged[0].thrown -and $wakeJudged[1].thrown -and $wakeJudged[1].thrownReason -match 'D1\.3') 'a wake on an awake site is thrown away'
Assert-True (-not $wakeJudged[3].thrown) 'a gesture with no asleep field is left to its own rules'
$voidJudged = @(Set-VoidThrownAway -Records $timedJudged)
Assert-True ($voidJudged[2].thrown -and $voidJudged[2].thrownReason -eq 'void: no first-contentful-paint entry') 'a void press is thrown away with the walk''s reason'
Assert-True (-not $voidJudged[3].thrown) 'a press that is not void is kept'

# One measure per rule: warm-ups left out, the gesture's runs by Get-TimedMeasure, D1.2 the worst of its gestures and void when one is
function New-TimedRecords([string]$Gesture, [double[]]$Ms, [int]$Warmups = 2, [switch]$AllEqual) {
    for ($k = 0; $k -lt $Ms.Count; $k++) {
        [pscustomobject]@{ gesture = $Gesture; i = $k + 1; warmup = ($k -lt $Warmups); ms = $Ms[$k]; timedOut = $false; thrown = $false; thrownReason = $null; frames = 3 }
    }
}
$twenty = @(1..20 | ForEach-Object { [double](10 + $_) })
$records = @(
    New-TimedRecords 'show-loaded-tab' (@(900.0, 900.0) + $twenty)
    New-TimedRecords 'close-tab-shows-neighbour' (@(900.0, 900.0) + $twenty)
    New-TimedRecords 'panel-close' (@(900.0, 900.0) + $twenty)
    New-TimedRecords 'panel-open' (@(900.0, 900.0) + @(1..20 | ForEach-Object { [double](100 + $_) }))
    New-TimedRecords 'new-empty-tab' (@(900.0, 900.0) + $twenty)
    New-TimedRecords 'focus-address' (@(900.0, 900.0) + $twenty)
    New-TimedRecords 'pinned-return' (@(1..20 | ForEach-Object { [double](40 + $_) }) ) 0
    New-TimedRecords 'enter-to-navigation-start' (@(9.0, 9.0) + @(1..20 | ForEach-Object { 5.0 }))
)
$m = Get-TimedRuleMeasures -Records $records
Assert-Equal @($m.Keys).Count 6 'one measure per rule of the timed target'
Assert-True ((-not $m['d1.3'].void) -and $m['d1.3'].p95 -eq 59 -and $m['d1.3'].kept -eq 20) 'D1.3 is the p95 of its 20 runs (rank 19)'
Assert-True ((-not $m['d1.2'].void) -and $m['d1.2'].p95 -eq 119 -and $m['d1.2'].worstGesture -eq 'panel-open' -and @($m['d1.2'].gestures).Count -eq 6) 'D1.2 takes the highest p95 of its six gestures, warm-ups left out'
Assert-Equal $m['d1.2'].kept 120 'D1.2 counts the runs kept of every gesture'
Assert-True ($m['d1.5'].void -and $m['d1.5'].voidReasons -match 'equal to the millisecond') 'runs all equal to the millisecond make a measure void'
Assert-True ($m['d1.4'].void -and $m['d1.4'].voidReasons -match 'fewer than 20') 'a gesture with no press is void'
$m2 = Get-TimedRuleMeasures -Records @($records | Where-Object { $_.gesture -ne 'focus-address' })
Assert-True ($m2['d1.2'].void -and $m2['d1.2'].voidReasons -match '^focus-address: fewer than 20') 'D1.2 is void when one gesture is, naming it'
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

# ---- The launch step's helpers (D1.1, D3.8, D6.5, D6.7)
$rows = @(
    [pscustomobject]@{ Name = 'msedgewebview2.exe'; ProcessId = 1; CommandLine = '"x\msedgewebview2.exe" --type=renderer --user-data-dir="C:\Temp\deckle-self-check\launch-aaaa\apps\browser\WebView2"' },
    [pscustomobject]@{ Name = 'msedgewebview2.exe'; ProcessId = 2; CommandLine = '"x\msedgewebview2.exe" --user-data-dir="C:\Temp\deckle-self-check\launch-bbbb\apps\browser\WebView2"' },
    [pscustomobject]@{ Name = 'msedgewebview2.exe'; ProcessId = 3; CommandLine = '"x\msedgewebview2.exe" --embedded-browser-webview=1 --user-data-dir="C:\Users\someone\AppData\Local\Packages\system\EBWebView"' },
    [pscustomobject]@{ Name = 'DeckleBrowser.exe'; ProcessId = 4; CommandLine = '"C:\Code\r\DeckleBrowser.exe" --self-check C:\Code\evidence\run\launch\launch-03 --only browser/launch' },
    [pscustomobject]@{ Name = 'DeckleBrowser.exe'; ProcessId = 5; CommandLine = '"C:\Code\r\DeckleBrowser.exe" --self-check C:\Code\evidence\other\smoke\out --only browser/smoke' },
    [pscustomobject]@{ Name = 'DeckleBrowser.exe'; ProcessId = 6; CommandLine = $null }
)
$left = @(Select-LaunchLeftovers -Rows $rows -DataRoot 'C:\Temp\deckle-self-check\launch-aaaa\' -OutputBase 'C:\Code\evidence\run\launch')
Assert-True (@($left | ForEach-Object { $_.ProcessId }) -join ',' -eq '1,4') 'the engine of this root and the browser of this run''s launches are left over; the system''s web views, another root and another run are not'
Assert-Equal @(Select-LaunchLeftovers -Rows @() -DataRoot 'C:\Code\x' -OutputBase 'C:\Code\y').Count 0 'no row, nothing left'

$runs20 = @(1..20 | ForEach-Object { [pscustomobject]@{ ms = [double](600 + $_ * 10); thrown = $false } })
$lm = Get-LaunchMeasure -Runs $runs20
Assert-True ((-not $lm.void) -and $lm.p95 -eq 790 -and $lm.worst -eq 800 -and $lm.kept -eq 20 -and @($lm.keptTimes).Count -eq 20) 'D1.1 is the p95 of 20 launches (rank 19), with the kept times listed'
$lm = Get-LaunchMeasure -Runs @($runs20 | ForEach-Object { [pscustomobject]@{ ms = $_.ms; thrown = $false } }; [pscustomobject]@{ ms = 900.0; thrown = $true })
Assert-True ((-not $lm.void) -and $lm.made -eq 21 -and $lm.thrown -eq 1 -and $lm.kept -eq 20 -and @($lm.keptTimes).Count -eq 20) 'a thrown launch is not kept, and is counted'
$lm = Get-LaunchMeasure -Runs @($runs20[0..18])
Assert-True ($lm.void -and $lm.voidReasons -match 'fewer than 20') 'nineteen launches void the measure'
$lm = Get-LaunchMeasure -Runs @(1..20 | ForEach-Object { [pscustomobject]@{ ms = 650.0; thrown = $false } })
Assert-True ($lm.void -and $lm.voidReasons -match 'equal to the millisecond') 'twenty equal launches void the measure'
$lm = Get-LaunchMeasure -Runs @(1..20 | ForEach-Object { [pscustomobject]@{ ms = [double](150 + $_); thrown = $false } })
Assert-True ($lm.void -and $lm.voidReasons -match 'under 200 ms') 'a launch under 200 ms is a value that cannot be true'
$lm = Get-LaunchMeasure -Runs @(1..26 | ForEach-Object { [pscustomobject]@{ ms = [double](600 + $_); thrown = ($_ -gt 20) } })
Assert-True ($lm.void -and $lm.voidReasons -match 'more than one run in five') 'six launches thrown away in 26 void the measure'

$bytesRoot = Join-Path ([IO.Path]::GetTempPath()) "deckle-line-bytes-$([guid]::NewGuid().ToString('N'))"
$null = New-Item -ItemType Directory -Path (Join-Path $bytesRoot 'sub')
try {
    $damagedBytes = [byte[]](0x7B, 0xFF, 0xFE, 0x00, 0x44, 0x41, 0x4D)
    [IO.File]::WriteAllBytes((Join-Path $bytesRoot 'sub\other.bin'), [byte[]](1, 2, 3, 4, 5, 6, 7, 8))
    $none = Find-BytesInRoot -Root $bytesRoot -Bytes $damagedBytes
    Assert-True ($none.files.Count -eq 0 -and $none.read -eq 1) 'bytes that are nowhere are not found'
    [IO.File]::WriteAllBytes((Join-Path $bytesRoot 'session.json.bad'), $damagedBytes)
    [IO.File]::WriteAllBytes((Join-Path $bytesRoot 'sub\inside.bin'), [byte[]](@(9, 9, 9) + $damagedBytes + @(8, 8)))
    [IO.File]::WriteAllBytes((Join-Path $bytesRoot 'session.json'), [Text.Encoding]::UTF8.GetBytes('{"Tabs":[]}'))
    $some = Find-BytesInRoot -Root $bytesRoot -Bytes $damagedBytes
    Assert-True ((@($some.files | Sort-Object) -join '|') -eq ('session.json.bad|sub\inside.bin')) 'the damaged bytes are found, as a whole file or inside another'
    [IO.File]::WriteAllBytes((Join-Path $bytesRoot 'near.bin'), [byte[]](0x7B, 0xFF, 0xFE, 0x00, 0x44, 0x41, 0x4E))
    Assert-Equal (Find-BytesInRoot -Root $bytesRoot -Bytes $damagedBytes).files.Count 2 'a file that differs by one byte is not a copy'
}
finally { Remove-Item -LiteralPath $bytesRoot -Recurse -Force -ErrorAction SilentlyContinue }

$seedLines = @([pscustomobject]@{ utc = 'a'; check = 'launch-seed-saved'; holds = $true; detail = 'seed' })
$launchLines = @(
    [pscustomobject]@{ utc = 'b'; check = 'd6.7-cookie-read-back'; holds = $true; detail = 'present' },
    [pscustomobject]@{ utc = 'b'; check = 'd3.8-only-shown-tab-loads'; holds = $true; detail = 'one view' },
    [pscustomobject]@{ utc = 'c'; check = 'd6.7-cookie-read-back'; holds = $false; detail = 'absent' },
    [pscustomobject]@{ utc = 'c'; check = 'd3.8-only-shown-tab-loads'; holds = $true; detail = 'one view' }
)
$merged = @(Merge-LaunchChecks -Seed $seedLines -Launches $launchLines -Damaged @([pscustomobject]@{ utc = 'd'; check = 'd6.5-says-so'; holds = $false; detail = 'no bar' }))
Assert-Equal @($merged | ForEach-Object { $_.check }).Count 4 'one line per check name, the seed''s and the damaged launch''s kept'
$cookie = $merged | Where-Object { $_.check -eq 'd6.7-cookie-read-back' }
Assert-True ((-not $cookie.holds) -and $cookie.detail -match '^1 of 2 launches hold; absent') 'a check that failed in one launch does not hold, and says how many did'
Assert-True (($merged | Where-Object { $_.check -eq 'd3.8-only-shown-tab-loads' }).holds) 'a check that held in every launch holds'

# ---- The log and test scans (synthetic lines; the log's own words are read in src/Deckle.Diagnostics)
function Ln([string]$Time, [string]$Event, $Payload = @{}, [string]$Level = 'Informational', [switch]$Milestone, [switch]$Summary, [string]$Provider = 'Deckle-BrowserViews', [string]$Message = 'a sentence') {
    $line = [ordered]@{ timestamp = $Time; kind = 'log'; session = 's1'; provider = $Provider; event = $Event; level = $Level }
    if ($Milestone) { $line.milestone = $true }
    if ($Summary) { $line.summary = $true }
    $line.message = $Message
    $line.payload = $Payload
    [pscustomobject]($line | ConvertTo-Json -Depth 6 | ConvertFrom-Json -DateKind String)
}
$cleanLog = @(
    (Ln '2026-01-01T10:00:00.000+01:00' 'AppStarting' @{ version = '1'; session = 's1'; pid = 7 } -Milestone),
    (Ln '2026-01-01T10:00:01.000+01:00' 'ToolCallCompleted' @{ outcome = 'done'; ex_type = '' } -Milestone)
)
$f = Get-LogFailures -Logs @{ walks = $cleanLog } -Texts @('self-check: passed')
Assert-True ($f.holds -and $f.errorLines -eq 0) 'a clean log has no failure'
$f = Get-LogFailures -Logs @{ walks = @($cleanLog + (Ln '2026-01-01T10:00:02.000+01:00' 'UnhandledException' @{ origin = 'app_domain'; ex_type = 'IOException'; ex_message = 'secret' } -Level 'Error' -Milestone)) } -Texts @()
Assert-True ((-not $f.holds) -and $f.errorLines -eq 1 -and $f.exceptionLines -eq 1 -and $f.events -contains 'UnhandledException') 'an Error line with an exception fails, by event name'
Assert-True ($f.detail -notmatch 'secret|IOException') 'the failure detail carries counts and event names only'
$f = Get-LogFailures -Logs @{ d = @(Ln '2026-01-01T10:00:02.000+01:00' 'SurvivedException' @{ origin = 'ui_thread'; ex_type = 'NullReferenceException'; site = 'X.Y' } -Level 'Warning') } -Texts @()
Assert-True ((-not $f.holds) -and $f.errorLines -eq 0 -and $f.exceptionLines -eq 1) 'a survived exception (a Warning with ex_type) fails'
$f = Get-LogFailures -Logs @{ walks = $cleanLog } -Texts @("x`nFAILED: crash: the app ended with 0xC0000005")
Assert-True ((-not $f.holds) -and $f.crash) 'a crash in the self-check text fails'

$names = [pscustomobject]@{ hosts = @('browser.test'); files = @('g1.html'); titles = @('Gesture one') }
$l = Get-LogLeaks -Logs @{ walks = $cleanLog } -Names $names
Assert-True ($l.holds -and $l.detail -match 'host=0') 'a log without a name holds'
$leaky = @($cleanLog + (Ln '2026-01-01T10:00:02.000+01:00' 'NavigationEnded' @{ target = 'https://BROWSER.test/g1.html'; label = 'Gesture one' }) + (Ln '2026-01-01T10:00:03.000+01:00' 'Listening' @{ at = 'http://127.0.0.1:5000/' }))
$l = Get-LogLeaks -Logs @{ walks = $leaky; 'walks/trace' = @() } -Names $names
Assert-True ((-not $l.holds) -and $l.counts.host -eq 1 -and $l.counts.file -eq 1 -and $l.counts.title -eq 1 -and $l.counts.address -eq 1) 'a host, a file, a title and an address are counted by kind'
Assert-True ($l.events -contains 'NavigationEnded' -and $l.detail -notmatch 'browser\.test|g1\.html|Gesture|127\.0') 'the leak detail has event names, never the value'
$l = Get-LogLeaks -Logs @{ 'walks/trace' = $leaky } -Names $names
Assert-True (-not $l.holds) 'a trace is searched like a log'

$goodPairs = @(
    (Ln '2026-01-01T10:00:00.000+01:00' 'AppStarting' @{ session = 's1'; pid = 7 } -Milestone),
    (Ln '2026-01-01T10:00:01.000+01:00' 'NavigationStarted' @{ work_id = 'w1' } -Milestone),
    (Ln '2026-01-01T10:00:01.100+01:00' 'NavigationEnded' @{ outcome = 'done'; duration_ms = 100; work_id = 'w1' } -Milestone),
    (Ln '2026-01-01T10:00:02.000+01:00' 'AppEnded' @{ session = 's1'; pid = 7; outcome = 'done'; duration_ms = 2000 } -Milestone)
)
$pairs = Get-LogPairs -Lines $goodPairs
Assert-True ($pairs.holds -and $pairs.starts -eq 2 -and $pairs.ends -eq 2) 'a start with its end, an outcome and a duration holds (the app by its session and pid, the work by its work_id)'
$pairs = Get-LogPairs -Lines @($goodPairs[0..1] + $goodPairs[3])
Assert-True ((-not $pairs.holds) -and $pairs.unpaired -eq 1 -and $pairs.events -contains 'NavigationStarted') 'a start without its end is unpaired, by event name'
$noDuration = @($goodPairs[0..1] + (Ln '2026-01-01T10:00:01.100+01:00' 'NavigationEnded' @{ outcome = 'done'; work_id = 'w1' } -Milestone) + $goodPairs[3])
$pairs = Get-LogPairs -Lines $noDuration
Assert-True ((-not $pairs.holds) -and $pairs.missingDuration -eq 1 -and $pairs.missingOutcome -eq 0) 'an end without a duration is counted'
$noOutcome = @($goodPairs[0..1] + (Ln '2026-01-01T10:00:01.100+01:00' 'NavigationEnded' @{ duration_ms = 1; work_id = 'w1' } -Milestone) + $goodPairs[3])
Assert-Equal (Get-LogPairs -Lines $noOutcome).missingOutcome 1 'an end without an outcome is counted'
Assert-True ($null -eq (Get-LogPairs -Lines @($cleanLog[1]))) 'a log with no start is not decided'
$otherProvider = @($goodPairs[0..1] + (Ln '2026-01-01T10:00:01.100+01:00' 'VisionEnded' @{ outcome = 'done'; duration_ms = 1; work_id = 'w1' } -Milestone -Provider 'Deckle-Vision') + $goodPairs[3])
Assert-Equal (Get-LogPairs -Lines $otherProvider).unpaired 1 'a work id of another provider is not the end'

# D10.4: 8 lines of the default verbosity between the first start and the last end, 2 gestures: 4.0
$gestures = @(
    (Ln '2026-01-01T10:00:00.000+01:00' 'AppStarting' @{ session = 's1'; pid = 7 } -Milestone),
    (Ln '2026-01-01T10:00:01.000+01:00' 'GestureStarted' @{ gesture_kind = 'a'; work_id = 'w1' } -Milestone),
    (Ln '2026-01-01T10:00:01.010+01:00' 'Detail' @{} -Level 'Verbose'),
    (Ln '2026-01-01T10:00:01.020+01:00' 'ActivitySummary' @{} -Level 'Verbose' -Summary),
    (Ln '2026-01-01T10:00:01.030+01:00' 'NavigationEnded' @{} -Milestone),
    (Ln '2026-01-01T10:00:01.040+01:00' 'GestureEnded' @{ gesture_kind = 'a'; outcome = 'done'; duration_ms = 40; work_id = 'w1' } -Milestone),
    (Ln '2026-01-01T10:00:02.000+01:00' 'GestureStarted' @{ gesture_kind = 'a'; work_id = 'w2' } -Milestone),
    (Ln '2026-01-01T10:00:02.010+01:00' 'Slow' @{} -Level 'Warning'),
    (Ln '2026-01-01T10:00:02.020+01:00' 'Slow' @{} -Level 'Warning'),
    (Ln '2026-01-01T10:00:02.030+01:00' 'GestureEnded' @{ gesture_kind = 'a'; outcome = 'done'; duration_ms = 30; work_id = 'w2' } -Milestone),
    (Ln '2026-01-01T10:00:03.000+01:00' 'AppEnded' @{ session = 's1'; pid = 7 } -Milestone)
)
$perGesture = Get-LinesPerGesture -Lines $gestures
Assert-True ($perGesture.value -eq 4.0 -and $perGesture.lines -eq 8 -and $perGesture.gestures -eq 2) 'lines per gesture: a line below the default verbosity does not count'
Assert-True ($null -eq (Get-LinesPerGesture -Lines $cleanLog)) 'no gesture, no measure'

# D10.9: three presses, the largest gap 12.5 ms; one gesture before the first press is left out
$ends = @(
    (Ln '2026-01-01T11:00:00.050+01:00' 'GestureEnded' @{ outcome = 'done'; duration_ms = 9; work_id = 'w0' } -Milestone),
    (Ln '2026-01-01T11:00:00.140+01:00' 'GestureEnded' @{ outcome = 'done'; duration_ms = 25; work_id = 'w1' } -Milestone),
    (Ln '2026-01-01T11:00:01.130+01:00' 'GestureEnded' @{ outcome = 'done'; duration_ms = 20; work_id = 'w2' } -Milestone),
    (Ln '2026-01-01T11:00:02.150+01:00' 'GestureEnded' @{ outcome = 'done'; duration_ms = 52.5; work_id = 'w3' } -Milestone)
)
$pressRecords = @(
    [pscustomobject]@{ i = 1; pressUtc = '2026-01-01T10:00:00.100Z'; frameUtc = '2026-01-01T10:00:00.130Z'; ms = 30.0; timedOut = $false },
    [pscustomobject]@{ i = 2; pressUtc = '2026-01-01T10:00:01.100Z'; frameUtc = '2026-01-01T10:00:01.120Z'; ms = 20.0; timedOut = $false },
    [pscustomobject]@{ i = 3; pressUtc = '2026-01-01T10:00:02.100Z'; frameUtc = '2026-01-01T10:00:02.140Z'; ms = 40.0; timedOut = $false }
)
$gap = Get-LogTimingGap -Presses $pressRecords -Lines $ends
Assert-True ((-not $gap.void) -and $gap.gapMs -eq 12.5 -and $gap.pairs -eq 3) 'the largest gap between the log and the instrument'
$gap = Get-LogTimingGap -Presses @($pressRecords + [pscustomobject]@{ i = 4; pressUtc = '2026-01-01T10:00:05.100Z'; ms = 10.0; timedOut = $false }) -Lines $ends
Assert-True ($gap.void -and $gap.reason -match '1 of 4 presses') 'an unpaired press makes the measure void, with the reason'
$timedOut = @($pressRecords[0..1] + [pscustomobject]@{ i = 3; startUtc = '2026-01-01T10:00:02.100Z'; ms = 3000.0; timedOut = $true })
Assert-Equal (Get-LogTimingGap -Presses $timedOut -Lines $ends).gapMs 5 'a timed-out press is paired but its 3000 ms is not compared (startUtc read too)'

$trxPath = Join-Path ([IO.Path]::GetTempPath()) "deckle-line-$([guid]::NewGuid()).trx"
$trx = @"
<?xml version="1.0" encoding="utf-8"?>
<TestRun xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010">
  <Results>
    <UnitTestResult testId="1" testName="A" outcome="Passed" />
    <UnitTestResult testId="2" testName="B" outcome="Failed" />
    <UnitTestResult testId="3" testName="C" outcome="NotExecuted" />
    <UnitTestResult testId="4" testName="D" outcome="Passed" />
  </Results>
  <TestDefinitions>
    <UnitTest id="1"><TestMethod className="Deckle.Browser.Tests.SiteNameTests" name="A" /></UnitTest>
    <UnitTest id="2"><TestMethod className="Deckle.Browser.Tests.SiteNameTests" name="B" /></UnitTest>
    <UnitTest id="3"><TestMethod className="Deckle.Browser.Tests.SiteNameTests" name="C" /></UnitTest>
    <UnitTest id="4"><TestMethod className="Deckle.Browser.Tests.OtherTests" name="D" /></UnitTest>
  </TestDefinitions>
</TestRun>
"@
Set-Content -LiteralPath $trxPath -Value $trx -Encoding utf8
try {
    $c = Get-TrxClassCounts -Path $trxPath -Classes @('SiteNameTests', 'NoneTests')
    Assert-True ($c['SiteNameTests'].passed -eq 1 -and $c['SiteNameTests'].failed -eq 1 -and $c['SiteNameTests'].skipped -eq 1 -and $c['SiteNameTests'].failedTests -contains 'B') 'the TRX counts per class, with the failed names'
    Assert-Equal ($c['NoneTests'].passed + $c['NoneTests'].failed + $c['NoneTests'].skipped) 0 'a class that ran nothing has zeros'
}
finally { Remove-Item -LiteralPath $trxPath -Force -ErrorAction SilentlyContinue }

# ---- Get-UiStalls: the probe's stalls, the instrument's own set apart
function St([double]$Ms, [bool]$Instrument = $false) { [pscustomobject]@{ startUtc = '2026-01-01T10:00:00.000Z'; ms = $Ms; instrument = $Instrument } }
function Sum([double]$ActiveMs) { [pscustomobject]@{ summary = $true; activeMs = $ActiveMs; posts = [int]($ActiveMs / 10); maxLatencyMs = 1.0; browserStalls = 0; instrumentStalls = 0 } }
$u = Get-UiStalls -Files @{ smoke = @((St 80), (St 400 $true), (Sum 30000)); walks = @((St 60), (St 120), (Sum 90000)) }
Assert-True ((-not $u.void) -and $u.count -eq 3 -and $u.worstMs -eq 120 -and $u.instrumentStalls -eq 1 -and $u.instrumentWorstMs -eq 400) 'browser and instrument stalls are counted apart'
Assert-True ($u.minutes -eq 2 -and $u.perMinute -eq 1.5 -and $u.overOneSecond -eq 0) 'the minutes are the summed active time, the rate is the count per minute'
$u = Get-UiStalls -Files @{ smoke = @((St 1200), (St 90), (Sum 60000)) }
Assert-True ((-not $u.void) -and $u.overOneSecond -eq 1 -and $u.worstMs -eq 1200) 'a stall of 1200 ms is over one second'
$u = Get-UiStalls -Files @{ smoke = @((St 2500 $true), (Sum 60000)) }
Assert-True ($u.count -eq 0 -and $u.worstMs -eq 0 -and $u.overOneSecond -eq 0 -and $u.perMinute -eq 0 -and $u.instrumentWorstMs -eq 2500) 'an instrument stall of 2.5 s is not the browser''s'
$u = Get-UiStalls -Files @{ smoke = @((St 80), (Sum 30000)); walks = @((St 70)) }
Assert-True ($u.void -and $u.reason -match 'walks: no summary') 'a file with no summary is void, naming it'
$u = Get-UiStalls -Files @{ smoke = @((Sum 4000)); walks = @((Sum 5000)) }
Assert-True ($u.void -and $u.reason -match 'under 10 s') 'under 10 s of probe time is void'
Assert-True ((Get-UiStalls -Files @{}).void) 'no file is void'
$u = Get-UiStalls -Files @{ smoke = @('{"startUtc": "2026-01-01T10:00:00.000Z", "ms": 77.5, "instrument": false}', '{"summary": true, "activeMs": 20000, "posts": 2000, "maxLatencyMs": 77.5, "browserStalls": 1, "instrumentStalls": 0}') }
Assert-True ((-not $u.void) -and $u.count -eq 1 -and $u.worstMs -eq 77.5) 'lines given as text are read'
# ---- The rest step's helpers (D3.1, D3.3, D3.6, D3.7, D3.10)
$restRows = @(
    [pscustomobject]@{ Name = 'DeckleBrowser.exe'; ProcessId = 100; ParentProcessId = 50; CommandLine = '"C:\Code\bin\DeckleBrowser.exe" --self-check C:\Code\evidence\run\rest\walk --only browser/rest' },
    [pscustomobject]@{ Name = 'msedgewebview2.exe'; ProcessId = 101; ParentProcessId = 100; CommandLine = '"x\msedgewebview2.exe" --user-data-dir="C:\Temp\deckle-self-check\rest-aaaa\apps\browser\WebView2"' },
    [pscustomobject]@{ Name = 'msedgewebview2.exe'; ProcessId = 102; ParentProcessId = 101; CommandLine = '"x\msedgewebview2.exe" --type=renderer' },
    [pscustomobject]@{ Name = 'msedgewebview2.exe'; ProcessId = 103; ParentProcessId = 1; CommandLine = '"x\msedgewebview2.exe" --type=gpu-process --user-data-dir="C:\Temp\deckle-self-check\rest-aaaa\apps\browser\WebView2"' },
    [pscustomobject]@{ Name = 'msedgewebview2.exe'; ProcessId = 104; ParentProcessId = 1; CommandLine = '"x\msedgewebview2.exe" --user-data-dir="C:\Temp\deckle-self-check\rest-bbbb\apps\browser\WebView2"' },
    [pscustomobject]@{ Name = 'DeckleBrowser.exe'; ProcessId = 105; ParentProcessId = 50; CommandLine = '"C:\Code\bin\DeckleBrowser.exe" --self-check C:\Code\evidence\other\smoke\out' },
    [pscustomobject]@{ Name = 'DeckleBrowser.exe'; ProcessId = 106; ParentProcessId = 50; CommandLine = $null }
)
$tree = @(Select-RestTree -Rows $restRows -OutputFolder 'C:\Code\evidence\run\rest\walk' -DataRoot 'C:\Temp\deckle-self-check\rest-aaaa\')
Assert-True ((@($tree | ForEach-Object { $_.id }) -join ',') -eq '100,101,102,103') 'the tree is the browser of this run, its descendants, and the engine of this data root: not another run, not another root'
Assert-True (@($tree | Where-Object { $_.isBrowser }).Count -eq 1 -and ($tree | Where-Object { $_.isBrowser }).id -eq 100) 'the browser''s own process is marked'
Assert-Equal @(Select-RestTree -Rows @() -OutputFolder 'C:\Code\x' -DataRoot 'C:\Code\y').Count 0 'no row, no tree'

function RestSample([string]$Utc, [double[]]$Cpu, [object]$Ws = 70000000, [int[]]$Ids = @(100, 101, 102)) {
    [pscustomobject]@{ utc = $Utc; items = @(for ($k = 0; $k -lt $Cpu.Count; $k++) { [pscustomobject]@{ id = $Ids[$k]; name = 'x'; cpuMs = $Cpu[$k] } }); unreadable = 0; browserId = 100; browserWsBytes = $Ws }
}
$c = Measure-TreeCpu -Before (RestSample '2026-01-01T10:00:00.000Z' @(1000, 500, 200)) -After (RestSample '2026-01-01T10:05:00.000Z' @(1900, 650, 200))
Assert-True ($c.cpuMs -eq 1050 -and $c.wallMs -eq 300000 -and $c.sharePct -eq 0.35 -and $c.lost -eq 0 -and $c.added -eq 0) 'the tree''s share of one core is the processor time gained over the wall time (1050 ms in 300 s = 0.35 %)'
$c = Measure-TreeCpu -Before (RestSample '2026-01-01T10:00:00.000Z' @(1000, 500) -Ids @(100, 101)) -After (RestSample '2026-01-01T10:05:00.000Z' @(1300, 40) -Ids @(100, 107))
Assert-True ($c.cpuMs -eq 340 -and $c.added -eq 1 -and $c.lost -eq 1) 'a process that appeared counts whole, one that ended is lost (and counted)'

$gpuSamples = @(0..5 | ForEach-Object { [pscustomobject]@{ utc = "2026-01-01T10:00:0$_.500Z"; lhmOk = $true; gpuLoadPct = [double](2 * $_) } }) + @([pscustomobject]@{ utc = '2026-01-01T10:00:09.500Z'; lhmOk = $true; gpuLoadPct = 99 })
$g = Get-WindowGpuLoad -Samples $gpuSamples -StartUtc '2026-01-01T10:00:01.000Z' -EndUtc '2026-01-01T10:00:04.900Z'
Assert-True ($g.samples -eq 4 -and $g.meanPct -eq 5 -and $g.maxPct -eq 8) 'the graphics load of a window is the mean of the samples inside it (1.5 to 4.5 s: 2, 4, 6, 8), the one at 5.5 s and 9.5 s left out'
$g = Get-WindowGpuLoad -Samples @(1..4 | ForEach-Object { [pscustomobject]@{ utc = "2026-01-01T10:00:0$_.500Z"; lhmOk = $false; gpuLoadPct = $null } }) -StartUtc '2026-01-01T10:00:00.000Z' -EndUtc '2026-01-01T10:00:09.000Z'
Assert-True ($null -eq $g.meanPct -and $g.samples -eq 0 -and $g.inWindow -eq 4) 'samples LibreHardwareMonitor did not give are no reading'

$quiet = @(0..6 | ForEach-Object { [pscustomobject]@{ utc = "2026-01-01T10:05:0$_.500Z"; otherPct = 2.0; lhmOk = $true; gpuLoadPct = 3.0 } })
$w = New-RestWindow -Window 1 -Start (RestSample '2026-01-01T10:05:00.100Z' @(1000, 500, 200)) -End (RestSample '2026-01-01T10:05:06.100Z' @(1060, 520, 200) -Ws 80000000) -Samples $quiet
Assert-True ((-not $w.thrown) -and $w.sharePct -eq 1.3333 -and $w.gpuMeanPct -eq 3 -and $w.browserWsBytes -eq 80000000 -and $w.maxOtherPct -eq 2) 'a quiet window is kept, with its share, graphics load and the shell''s memory'
$busy = @($quiet | ForEach-Object { [pscustomobject]@{ utc = $_.utc; otherPct = 31.0; lhmOk = $true; gpuLoadPct = 3.0 } })
$w = New-RestWindow -Window 2 -Start (RestSample '2026-01-01T10:05:00.100Z' @(1000, 500, 200)) -End (RestSample '2026-01-01T10:05:06.100Z' @(1060, 520, 200)) -Samples $busy
Assert-True ($w.thrown -and $w.thrownReason -match '31') 'a window during which another process took more than 20 % is thrown away'
$w = New-RestWindow -Window 3 -Start (RestSample '2026-01-01T10:05:00.100Z' @(1000, 500, 200)) -End (RestSample '2026-01-01T10:05:06.100Z' @(1060, 520, 200)) -Samples @()
Assert-True ($w.thrown -and $w.thrownReason -match 'no machine sample') 'a window with no machine sample cannot show the rest, and is thrown away'
$w = New-RestWindow -Window 4 -Start (RestSample '2026-01-01T10:05:00.100Z' @(1000)) -End (RestSample '2026-01-01T10:05:06.100Z' @(1060) -Ws $null) -Samples $quiet
Assert-True ($w.thrown -and $w.thrownReason -match 'working set') 'a window whose shell memory could not be read is thrown away'

$kept = @(1..3 | ForEach-Object { [pscustomobject]@{ thrown = $false } })
Assert-Equal (Get-RestVerdict -Windows @($kept[0])) 'more' 'one kept window: more'
Assert-Equal (Get-RestVerdict -Windows $kept) 'stop' 'three kept windows: stop'
Assert-Equal (Get-RestVerdict -Windows @($kept[0], $kept[1], [pscustomobject]@{ thrown = $true })) 'more' 'two kept and one thrown: a fourth is made'
Assert-Equal (Get-RestVerdict -Windows @([pscustomobject]@{ thrown = $true }, [pscustomobject]@{ thrown = $true })) 'stop' 'two thrown of four: three cannot be kept any more, stop'
Assert-Equal (Get-RestVerdict -Windows @([pscustomobject]@{ thrown = $true })) 'more' 'one thrown: three of the three left can still be kept'
Assert-Equal (Get-RestVerdict -Windows @([pscustomobject]@{ thrown = $true }, $kept[0], $kept[1], [pscustomobject]@{ thrown = $true })) 'stop' 'four windows made: stop, whatever they were'

# Watch-RestWindows on made-up files: window 1 thrown away (a busy machine), then three kept: the walk is told "more" until three are kept
$watch = Join-Path ([IO.Path]::GetTempPath()) "deckle-rest-watch-$([guid]::NewGuid().ToString('N'))"
$null = New-Item -ItemType Directory -Path $watch
try {
    foreach ($n in 1..4) {
        Add-Content -LiteralPath (Join-Path $watch 'rest-started.jsonl') -Value (@{ window = $n; startUtc = '2026-01-01T10:00:00.000Z' } | ConvertTo-Json -Compress)
        Add-Content -LiteralPath (Join-Path $watch 'rest.jsonl') -Value (@{ window = $n; startUtc = '2026-01-01T10:00:00.000Z'; endUtc = '2026-01-01T10:05:00.000Z'; seconds = 300 } | ConvertTo-Json -Compress)
    }
    $script:reads = 0
    $readTree = {
        $script:reads++
        # the four starts are read first (readings 1 to 4), then the four ends (5 to 8): the instants five minutes apart inside a window
        $window = ($script:reads - 1) % 4
        $isEnd = $script:reads -gt 4
        $at = [datetime]::Parse('2026-01-01T10:00:00Z', [Globalization.CultureInfo]::InvariantCulture, [Globalization.DateTimeStyles]::AdjustToUniversal).AddMinutes(10 * $window + $(if ($isEnd) { 5 } else { 0 }))
        RestSample ($at.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'")) @((1000 * $window + $(if ($isEnd) { 600 } else { 0 })), 500, 200)
    }
    $machineAll = @(0..4 | ForEach-Object { $m = $_; foreach ($sec in 0..305) { [pscustomobject]@{ utc = ([datetime]::Parse('2026-01-01T10:00:00Z', [Globalization.CultureInfo]::InvariantCulture, [Globalization.DateTimeStyles]::AdjustToUniversal).AddMinutes(10 * $m).AddSeconds($sec).ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'")); otherPct = $(if ($m -eq 0) { 45.0 } else { 1.0 }); lhmOk = $false; gpuLoadPct = $null } } })
    $judgedWindows = @(Watch-RestWindows -WalkFolder $watch -ReadTree $readTree -ReadMachine { $machineAll } -HasExited { $true } -SettleMs 1)
    Assert-Equal $judgedWindows.Count 4 'every window of the walk is judged'
    Assert-True ($judgedWindows[0].thrown -and -not $judgedWindows[1].thrown -and -not $judgedWindows[2].thrown -and -not $judgedWindows[3].thrown) 'the window on a busy machine is thrown away, the others kept'
    Assert-Equal (Get-Content -LiteralPath (Join-Path $watch 'rest-verdict-1.txt')).Trim() 'more' 'the walk is told to make another window after a thrown one'
    Assert-Equal (Get-Content -LiteralPath (Join-Path $watch 'rest-verdict-3.txt')).Trim() 'more' 'two kept windows: more'
    Assert-Equal (Get-Content -LiteralPath (Join-Path $watch 'rest-verdict-4.txt')).Trim() 'stop' 'three kept windows: stop'
    $measures = Get-RestMeasures -Windows $judgedWindows
    Assert-True ($measures.kept -eq 3 -and $measures.thrown -eq 1 -and $measures.made -eq 4) 'the measures count the windows made, thrown and kept'
    Assert-True ((-not $measures.d31.void) -and @($measures.d31.values).Count -eq 3) 'D3.1 has its three readings'
    Assert-True ($measures.d310.void -and $measures.d310.voidReasons -match 'LibreHardwareMonitor') 'D3.10 is void without a graphics load, naming LibreHardwareMonitor'
    Assert-Equal @($measures.browserBytes).Count 3 'three readings of the shell''s memory'
}
finally { Remove-Item -LiteralPath $watch -Recurse -Force -ErrorAction SilentlyContinue }

$wr = Get-WorstReading -Values @(0.4, 1.8, 0.9)
Assert-True ((-not $wr.void) -and $wr.worst -eq 1.8) 'the worst of three readings stands (the highest)'
$wr = Get-WorstReading -Values @(0.4, 1.8)
Assert-True ($wr.void -and $wr.voidReasons -match '2 readings of the 3') 'two readings void the measure'
$rm = Get-RatioMeasure -Browser @(100e6, 120e6, 110e6) -Mail @(80e6, 80e6, 80e6)
# [string] writes a number the same under every culture; -join alone does not.
Assert-True ((-not $rm.void) -and $rm.worst -eq 150 -and (@($rm.values | ForEach-Object { [string]$_ }) -join ',') -eq '125,150,137.5') 'each browser reading as a percent of the mean of Mail''s; the worst ratio stands'
$rm = Get-RatioMeasure -Browser @(100e6, 120e6, 110e6) -Mail @(80e6)
Assert-True ($rm.void -and $rm.voidReasons -match '1 Mail readings') 'one Mail reading voids D3.3'
$hm = Get-HiddenMemoryMeasure -Lines @(
    [pscustomobject]@{ cycle = 1; processes = 1; awakePrivateWorkingSetBytes = 10e6; hiddenPrivateWorkingSetBytes = 4e6; lost = 0; suspended = $true },
    [pscustomobject]@{ cycle = 2; processes = 1; awakePrivateWorkingSetBytes = 10e6; hiddenPrivateWorkingSetBytes = 5e6; lost = 0; suspended = $true },
    [pscustomobject]@{ cycle = 3; processes = 1; awakePrivateWorkingSetBytes = 10e6; hiddenPrivateWorkingSetBytes = 3e6; lost = 0; suspended = $false })
Assert-True ((-not $hm.void) -and $hm.worst -eq 50 -and $hm.suspendedByProduct -eq 2) 'D3.6 is the worst of the cycles'' percents, with how many the product suspended'
$hm = Get-HiddenMemoryMeasure -Lines @(
    [pscustomobject]@{ cycle = 1; processes = 1; awakePrivateWorkingSetBytes = 10e6; hiddenPrivateWorkingSetBytes = 4e6; lost = 0; suspended = $true },
    [pscustomobject]@{ cycle = 2; processes = 0; awakePrivateWorkingSetBytes = 0; hiddenPrivateWorkingSetBytes = 0; lost = 0; suspended = $true },
    [pscustomobject]@{ cycle = 3; processes = 1; awakePrivateWorkingSetBytes = 10e6; hiddenPrivateWorkingSetBytes = 4e6; lost = 1; suspended = $true }) -ThrownCycles @(1)
Assert-True ($hm.void -and (@($hm.voidReasons) -join '|') -match 'cycle 1 thrown' -and (@($hm.voidReasons) -join '|') -match 'cycle 2: the site''s process could not be read' -and (@($hm.voidReasons) -join '|') -match 'cycle 3: a process of the site ended' -and (@($hm.voidReasons) -join '|') -match '0 readings of the 3') 'a thrown cycle, a process not found and a process lost are no readings, and the measure is void'
Assert-True ($null -eq (Get-PinnedSoundVerdict -Lines @())) 'no press, no verdict on the site that plays sound'
$ps = Get-PinnedSoundVerdict -Lines @(1..30 | ForEach-Object { [pscustomobject]@{ i = $_; awake = $true } })
Assert-True ($ps.holds -and $ps.presses -eq 30 -and $ps.asleep -eq 0) 'thirty presses on an awake site: it is never suspended'
$ps = Get-PinnedSoundVerdict -Lines @(1..30 | ForEach-Object { [pscustomobject]@{ i = $_; awake = ($_ -ne 7) } })
Assert-True ((-not $ps.holds) -and $ps.asleep -eq 1) 'one press on a site found asleep: it was suspended while it played'

# Watch-MailRest: three readings at the offsets after the hold's start
$mailWatch = Join-Path ([IO.Path]::GetTempPath()) "deckle-mail-watch-$([guid]::NewGuid().ToString('N'))"
$null = New-Item -ItemType Directory -Path $mailWatch
try {
    Set-Content -LiteralPath (Join-Path $mailWatch 'rest-started.jsonl') -Value (@{ window = 1; startUtc = (Get-Date).ToUniversalTime().AddSeconds(-5).ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'") } | ConvertTo-Json -Compress)
    $script:mailReads = 0
    $got = @(Watch-MailRest -OutputFolder $mailWatch -FindProcess { 4242 } -ReadWorkingSet { param($id) $script:mailReads++; 50e6 + $script:mailReads } -HasExited { $false } -OffsetsSec @(0, 0.2, 0.4) -PollMs 20)
    Assert-True ($got.Count -eq 3 -and $got[0] -eq 50000001 -and $got[2] -eq 50000003) 'three readings of Mail''s private working set'
    $got = @(Watch-MailRest -OutputFolder $mailWatch -FindProcess { $null } -ReadWorkingSet { 1 } -HasExited { $false } -OffsetsSec @(0, 0) -PollMs 20)
    Assert-Equal $got.Count 0 'no process of Mail found: no reading'
}
finally { Remove-Item -LiteralPath $mailWatch -Recurse -Force -ErrorAction SilentlyContinue }
# Save-RestEvidence: the files the scoring reads, from made-up windows, cycles and samples
$evidenceFolder = Join-Path ([IO.Path]::GetTempPath()) "deckle-rest-evidence-$([guid]::NewGuid().ToString('N'))"
$null = New-Item -ItemType Directory -Path $evidenceFolder
try {
    $win = @(1..3 | ForEach-Object { [pscustomobject]@{ window = $_; startUtc = '2026-01-01T10:00:00.000Z'; endUtc = '2026-01-01T10:05:00.000Z'; wallSeconds = 300.0; cpuMs = 600.0 * $_; sharePct = 0.2 * $_; processes = 9; added = 0; lost = 0; browserWsBytes = 90e6 + $_ * 1e6; gpuMeanPct = $null; gpuMaxPct = $null; gpuSamples = 0; maxOtherPct = 1.0; thrown = $false; thrownReason = $null } })
    $cyc = @(1..3 | ForEach-Object { [pscustomobject]@{ cycle = $_; startUtc = "2026-01-01T10:0$_`:00.000Z"; endUtc = "2026-01-01T10:0$_`:59.000Z"; processes = 1; awakePrivateWorkingSetBytes = 10e6; hiddenPrivateWorkingSetBytes = 10e6 - $_ * 1e6; lost = 0; suspended = $true } })
    $machine = @(0..400 | ForEach-Object { [pscustomobject]@{ utc = ([datetime]::Parse('2026-01-01T10:00:00Z', [Globalization.CultureInfo]::InvariantCulture, [Globalization.DateTimeStyles]::AdjustToUniversal).AddSeconds($_).ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'")); otherPct = 3.0; lhmOk = $false; gpuLoadPct = $null } })
    $ev = Save-RestEvidence -Folder $evidenceFolder -Windows $win -CycleLines $cyc -MachineSamples $machine -MailBytes @(60e6, 60e6, 60e6) -Rest ([pscustomobject]@{ atRest = $true })
    foreach ($f in 'windows.jsonl', 'd3.1.json', 'd3.3.json', 'd3.6.json', 'd3.10.json') { Assert-True (Test-Path -LiteralPath (Join-Path $evidenceFolder $f)) "$f is written" }
    $d31 = Get-Content -LiteralPath (Join-Path $evidenceFolder 'd3.1.json') -Raw | ConvertFrom-Json
    Assert-True ((-not $d31.void) -and [math]::Abs($d31.worst - 0.6) -lt 1e-9 -and @($d31.values).Count -eq 3 -and @($d31.windows).Count -eq 3) 'd3.1.json holds the three shares and the worst'
    $d33 = Get-Content -LiteralPath (Join-Path $evidenceFolder 'd3.3.json') -Raw | ConvertFrom-Json
    Assert-True ((-not $d33.void) -and $d33.worst -eq 155 -and @($d33.mailBytes).Count -eq 3) 'd3.3.json holds the ratios against the mean of Mail''s readings (93 MB over 60 MB = 155 %)'
    $d36 = Get-Content -LiteralPath (Join-Path $evidenceFolder 'd3.6.json') -Raw | ConvertFrom-Json
    Assert-True ((-not $d36.void) -and $d36.worst -eq 90 -and @($d36.cycles).Count -eq 3 -and $d36.suspendedByProduct -eq 3) 'd3.6.json holds the worst cycle (9 MB of 10 MB = 90 %)'
    $d310 = Get-Content -LiteralPath (Join-Path $evidenceFolder 'd3.10.json') -Raw | ConvertFrom-Json
    Assert-True ($d310.void -and $d310.voidReasons -match 'LibreHardwareMonitor') 'd3.10.json is void without a graphics load'
    # the run itself failed: every file is void, with its reason; Mail's failure voids d3.3 only
    $ev = Save-RestEvidence -Folder $evidenceFolder -Windows $win -CycleLines $cyc -MachineSamples $machine -MailBytes @(60e6, 60e6) -Rest $null -RunReasons @('the rest target ended with exit code 1') -MailReasons @('the Mail rest target ended with exit code 1')
    $d31 = Get-Content -LiteralPath (Join-Path $evidenceFolder 'd3.1.json') -Raw | ConvertFrom-Json
    $d33 = Get-Content -LiteralPath (Join-Path $evidenceFolder 'd3.3.json') -Raw | ConvertFrom-Json
    Assert-True ($d31.void -and $d31.voidReasons -match 'exit code 1' -and $d33.void -and @($d33.voidReasons).Count -ge 2) 'a failed run voids the files, with its reason'
    # a cycle read while another process took 40 % of the processor is thrown away
    $busyMachine = @($machine | ForEach-Object { [pscustomobject]@{ utc = $_.utc; otherPct = $(if ($_.utc -like '2026-01-01T10:01:*') { 40.0 } else { 3.0 }); lhmOk = $false; gpuLoadPct = $null } })
    $null = Save-RestEvidence -Folder $evidenceFolder -Windows $win -CycleLines $cyc -MachineSamples $busyMachine -MailBytes @(60e6, 60e6, 60e6) -Rest $null
    $d36 = Get-Content -LiteralPath (Join-Path $evidenceFolder 'd3.6.json') -Raw | ConvertFrom-Json
    Assert-True ($d36.void -and ($d36.voidReasons -join '|') -match 'cycle 1 thrown away') 'a cycle on a busy machine is thrown away and the measure is void'
}
finally { Remove-Item -LiteralPath $evidenceFolder -Recurse -Force -ErrorAction SilentlyContinue }
# ---- The scoring script on synthetic run folders
$root = Join-Path ([IO.Path]::GetTempPath()) "deckle-browser-line-$([guid]::NewGuid())"
function New-Json([string]$Path, $Value) {
    $null = New-Item -ItemType Directory -Force -Path (Split-Path -Parent $Path)
    $Value | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $Path -Encoding utf8
}
function New-Lines([string]$Path, $Records) {
    $null = New-Item -ItemType Directory -Force -Path (Split-Path -Parent $Path)
    Set-Content -LiteralPath $Path -Value @($Records | ForEach-Object { $_ | ConvertTo-Json -Compress -Depth 8 }) -Encoding utf8
}
function New-RunFolder([string]$Name, [bool]$SmokePassed, $Measure, $Holds, [switch]$NoGate, [switch]$SmokeVoid, [switch]$GateVoid) {
    $run = Join-Path $root $Name
    $smoke = @{ passed = $SmokePassed; seconds = 21.5; lhmOk = $true; exitCode = 0; checks = @(); reason = $(if ($SmokePassed) { '' } else { 'step x does not hold' }) }
    if ($SmokeVoid) { $smoke.void = $true; $smoke.reason = "browser/smoke: void: the system's capture is one colour (#FFFFFF)" }
    New-Json (Join-Path $run 'smoke\smoke.json') $smoke
    if ($Measure) { New-Json (Join-Path $run 'timed\d1.3.json') $Measure }
    if ($GateVoid) { New-Json (Join-Path $run 'walks\walks.json') @{ void = $true; reason = 'browser/tabs: void: one colour'; exitCode = 1 } }
    elseif (-not $NoGate -and $null -ne $Holds) {
        New-Json (Join-Path $run 'walks\walks.json') @{ void = $false; exitCode = 0 }
        New-Lines (Join-Path $run 'walks\checks.jsonl') @((Chk 'popup-after-gesture-opens-one-tab' $true), (Chk 'popup-without-gesture-refused' $Holds))
    }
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

    # The timed rules: D1.2 is its worst gesture, D1.4 to D1.7 each by its own anchors, a void measure is void with its reasons
    $gm = @(
        @{ gesture = 'show-loaded-tab'; made = 20; thrown = 0; kept = 20; p95 = 60.0; worst = 80.0; void = $false; voidReasons = @() },
        @{ gesture = 'panel-open'; made = 20; thrown = 0; kept = 20; p95 = 150.0; worst = 170.0; void = $false; voidReasons = @() }
    )
    $d12 = @{ made = 40; thrown = 0; kept = 40; p95 = 150.0; worst = 170.0; worstGesture = 'panel-open'; void = $false; voidReasons = @(); gestures = $gm; rest = @{ atRest = $true } }
    $d14 = @{ made = 22; thrown = 2; kept = 20; p95 = 500.0; worst = 600.0; void = $false; voidReasons = @(); rest = @{ atRest = $true } }
    $d15void = @{ made = 20; thrown = 0; kept = 20; p95 = 2.5; worst = 2.5; void = $true; voidReasons = @('all kept runs are equal to the millisecond'); rest = @{ atRest = $true } }
    $d16 = @{ made = 20; thrown = 0; kept = 20; p95 = 300.0; worst = 320.0; void = $false; voidReasons = @(); rest = @{ atRest = $true } }
    $d17 = @{ made = 20; thrown = 0; kept = 20; p95 = 100.0; worst = 120.0; void = $false; voidReasons = @(); rest = @{ atRest = $true } }
    $run = New-RunFolder 'timed-rules' $true $good $true
    New-Json (Join-Path $run 'timed\d1.2.json') $d12
    New-Json (Join-Path $run 'timed\d1.4.json') $d14
    New-Json (Join-Path $run 'timed\d1.5.json') $d15void
    New-Json (Join-Path $run 'timed\d1.6.json') $d16
    New-Json (Join-Path $run 'timed\d1.7.json') $d17
    $r = Invoke-Score $run
    $x = $r.scores.rules
    Assert-Equal $x.'D1.2'.score (Get-MeasureScore -Value 150 -At9 100 -At7 200 -At5 400) 'D1.2 is scored on its worst gesture'
    Assert-Equal $x.'D1.2'.score 8.0 'D1.2 at 150 ms'
    Assert-True ($x.'D1.2'.value -match 'panel-open' -and $x.'D1.2'.value -match 'show-loaded-tab p95 60 ms = 9\.' ) 'D1.2 lists each gesture beside, with its own score'
    Assert-Equal @($x.'D1.2'.gestures).Count 2 'D1.2 keeps every gesture in the scores'
    Assert-Equal $x.'D1.3'.score 8.0 'D1.3 is read from timed\d1.3.json'
    Assert-Equal $x.'D1.4'.score (Get-MeasureScore -Value 500 -At9 300 -At7 500 -At5 1000) 'D1.4 at its anchor of 500 ms is 7.0'
    Assert-Equal $x.'D1.4'.score 7.0 'D1.4 at 500 ms'
    Assert-True ($null -eq $x.'D1.5'.score -and $x.'D1.5'.value -match '^void' -and $x.'D1.5'.reasons[0] -match 'equal to the millisecond') 'a void timed measure has no score, with its reason'
    Assert-Equal $x.'D1.6'.score 9.0 'D1.6 at 300 ms is its 9.0 anchor'
    Assert-Equal $x.'D1.7'.score 7.0 'D1.7 at 100 ms'
    Assert-True ($r.md -match 'timed\\d1\.2\.json') 'scores.md names the evidence of D1.2'

    # One gesture void makes D1.2 void
    $d12void = @{ made = 40; thrown = 0; kept = 40; p95 = 150.0; worst = 170.0; void = $true; voidReasons = @('focus-address: fewer than 20 runs kept (0)'); gestures = $gm; rest = @{ atRest = $true } }
    New-Json (Join-Path $run 'timed\d1.2.json') $d12void
    $x = (Invoke-Score $run).scores.rules.'D1.2'
    Assert-True ($null -eq $x.score -and $x.reasons[0] -match 'focus-address') 'D1.2 is void when a gesture is, with its reason'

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
    Assert-True ($null -eq $r.scores.rules.'D5.7'.score) 'every rule of the void walks is not seen'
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
    Assert-True ($r.md -match '\| D1\.3 \| measure \|' -and $r.md -match 'walks\\checks\.jsonl') 'scores.md has one line per rule with its evidence'

    # A void measure gives null, with its reasons.
    $void = @{ made = 30; thrown = 10; kept = 20; p95 = 150.0; worst = 180.0; void = $true; voidReasons = @('more than one run in five thrown away (10 of 30)'); frames = @{ min = 5; max = 9 }; rest = @{ atRest = $true } }
    $r = Invoke-Score (New-RunFolder 'void' $true $void $false)
    Assert-True ($null -eq $r.scores.rules.'D1.3'.score) 'a void measure has no score'
    Assert-True ($r.scores.rules.'D1.3'.reasons[0] -match 'thrown away') 'a void measure says why'
    Assert-Equal $r.scores.rules.'D7.7'.score 3.0 'gate false'

    # No measure (the machine never rested), and a gate not decided.
    $runNoMeasure = New-RunFolder 'unrun' $true $null $null
    New-Json (Join-Path $runNoMeasure 'timed\rest.json') @{ atRest = $false; reason = 'no rest within 900 s' }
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

    # A full run folder: every new evidence file, each rule scored.
    $run = New-RunFolder 'full' $true $good $true
    $full = @(
        (Chk 'popup-after-gesture-opens-one-tab' $true), (Chk 'popup-without-gesture-refused' $true),
        (Chk 'd5.7-card-shows-what-plays' $true), (Chk 'd5.7-card-names-its-tab' $true), (Chk 'd5.7-play-pause-acts-on-tab' $false), (Chk 'd5.7-title-selects-tab' $true), (Chk 'd5.7-close-pauses-tab' $true),
        (Chk 'd5.6-one-press-opens-pinned-panel-open' $true), (Chk 'd5.6-one-press-opens-pinned-rail' $true),
        (Chk 'd5.4-close-button-undone' $true), (Chk 'd5.4-menu-close-undone' $true), (Chk 'd5.4-middle-click-undone' $true),
        [pscustomobject]@{ check = 'd5.4-other-destroying-controls'; holds = $false; detail = 'tile unpin' },
        (Chk 'd7.9-web-messages-off' $true), (Chk 'd7.9-host-objects-off' $true), (Chk 'd7.9-devtools-off' $true), (Chk 'd7.9-autofill-off' $true), (Chk 'd7.9-password-saving-off' $true), (Chk 'd7.9-data-folder-own' $true),
        [pscustomobject]@{ check = 'd9.3-edge-shortcuts-missing'; holds = $false; detail = 'missing=3; Ctrl+L, Ctrl+T, F5' }
    )
    New-Lines (Join-Path $run 'walks\checks.jsonl') $full
    New-Json (Join-Path $run 'walks\walks.json') @{ void = $false; exitCode = 0 }
    New-Json (Join-Path $run 'tests\tests.json') @{ exitCode = 0; trx = $true; classes = @{ SiteNameTests = @{ rule = 'D7.2'; passed = 6; failed = 0; skipped = 0; failedTests = @() } } }
    New-Json (Join-Path $run 'scan\scan.json') @{ holds = $true; names = @{ hosts = @('browser.test'); files = @('g1.html'); titles = @('Gesture one') }; hits = @() }
    New-Lines (Join-Path $run 'walks\log.jsonl') $cleanLog
    New-Lines (Join-Path $run 'smoke\log.jsonl') $cleanLog
    New-Lines (Join-Path $run 'timed\log.jsonl') @($ends + $gestures)
    New-Lines (Join-Path $run 'timed\presses.jsonl') @($pressRecords | ForEach-Object { [pscustomobject]@{ i = $_.i; startUtc = $_.pressUtc; endUtc = $_.frameUtc; ms = $_.ms; timedOut = $false } })
    $r = Invoke-Score $run
    $rules = $r.scores.rules
    Assert-Equal $rules.'D7.7'.score 9.5 'D7.7 holds from the checks of the walks'
    Assert-Equal $rules.'D5.7'.score 3.0 'D5.7 does not hold when one check does not'
    Assert-Equal $rules.'D5.6'.score 9.5 'D5.6 holds'
    Assert-Equal $rules.'D5.4'.score 9.5 'D5.4 scores its three undone checks'
    Assert-True ($rules.'D5.4'.beside.holds -eq $false -and $rules.'D5.4'.beside.check -eq 'd5.4-other-destroying-controls') 'the other destroying controls are reported beside, not scored'
    Assert-True ($null -eq $rules.'D9.7'.score -and $rules.'D9.7'.value -eq 'not decided' -and $rules.'D9.7'.reasons[0] -match 'd9\.7-tab-moves-without-drag') 'a gate whose check is missing is not decided'
    Assert-Equal $rules.'D7.9'.score 9.5 'D7.9 holds'
    Assert-Equal $rules.'D9.3'.score 5.0 'D9.3 with missing=3 is 5.0'
    Assert-True ($rules.'D9.3'.blocked -eq $true -and $r.md -match 'BLOCKED') 'D9.3 is marked blocked'
    Assert-Equal $rules.'D7.2'.score 9.5 'D7.2 holds when its class ran and none failed'
    Assert-Equal $rules.'D6.3'.score 9.5 'D6.3 holds on clean logs'
    Assert-Equal $rules.'D7.12'.score 9.5 'D7.12 holds when no name is in the logs'
    # The fixtures' AppStarting has no AppEnded in the smoke and walks logs: unpaired.
    Assert-Equal $rules.'D10.2'.score 3.0 'D10.2 does not hold when a start has no end'
    Assert-Equal $rules.'D10.4'.score 8.0 'D10.4 at 4 lines per gesture'
    Assert-Equal $rules.'D10.9'.score (Get-MeasureScore -Value 12.5 -At9 20 -At7 50 -At5 100) 'D10.9 at 12.5 ms'
    Assert-True ($r.md -match 'walks\\log\.jsonl' -and $r.md -match '\| D10\.9 \| measure \|') 'scores.md has the evidence of each new rule'

    # D10.2 holds when each log's starts have their ends
    New-Lines (Join-Path $run 'walks\log.jsonl') $goodPairs
    New-Lines (Join-Path $run 'smoke\log.jsonl') $goodPairs
    New-Lines (Join-Path $run 'timed\log.jsonl') $goodPairs
    Assert-Equal (Invoke-Score $run).scores.rules.'D10.2'.score 9.5 'D10.2 holds when every start has its end with an outcome and a duration'
    New-Lines (Join-Path $run 'timed\log.jsonl') @($ends + $gestures)

    # D7.2: a failed test, a class that ran nothing, no result
    New-Json (Join-Path $run 'tests\tests.json') @{ exitCode = 1; trx = $true; classes = @{ SiteNameTests = @{ rule = 'D7.2'; passed = 5; failed = 1; skipped = 0; failedTests = @('X') } } }
    Assert-Equal (Invoke-Score $run).scores.rules.'D7.2'.score 3.0 'D7.2 fails with a failed test'
    New-Json (Join-Path $run 'tests\tests.json') @{ exitCode = 0; trx = $true; classes = @{ SiteNameTests = @{ rule = 'D7.2'; passed = 0; failed = 0; skipped = 0; failedTests = @() } } }
    $x = (Invoke-Score $run).scores.rules.'D7.2'
    Assert-True ($null -eq $x.score -and $x.value -eq 'not decided') 'D7.2 is not decided when its class ran nothing'
    Remove-Item -LiteralPath (Join-Path $run 'tests') -Recurse -Force
    Assert-True ($null -eq (Invoke-Score $run).scores.rules.'D7.2'.score) 'D7.2 is not seen without tests'

    # D6.3 and D7.12 fail on a line that carries an exception or a name
    New-Lines (Join-Path $run 'walks\log.jsonl') @($cleanLog + (Ln '2026-01-01T10:00:05.000+01:00' 'NavigationEnded' @{ label = 'Gesture one'; ex_type = 'Foo' }))
    $x = (Invoke-Score $run).scores.rules
    Assert-Equal $x.'D6.3'.score 3.0 'D6.3 fails on an exception'
    Assert-Equal $x.'D7.12'.score 3.0 'D7.12 fails on a title in the log'
    Assert-True ($x.'D7.12'.reasons[0] -notmatch 'Gesture one') 'the leak is not written back'

    # D10.9 void: a press with no gesture end
    New-Lines (Join-Path $run 'timed\presses.jsonl') @([pscustomobject]@{ i = 1; startUtc = '2026-01-01T10:09:00.000Z'; ms = 5; timedOut = $false })
    $x = (Invoke-Score $run).scores.rules.'D10.9'
    Assert-True ($null -eq $x.score -and $x.value -eq 'void' -and $x.reasons[0] -match 'no gesture end') 'D10.9 is void, with its reason, when a press is unpaired'

    # D2.1 to D2.3 from the stalls of the three launches: a stall of 1200 ms fails the gate, the instrument's own stalls are set apart
    function New-StallFiles($Run, $Smoke, $Walks, $Timed) {
        if ($Smoke) { New-Lines (Join-Path $Run 'smoke\out\stalls.jsonl') $Smoke }
        if ($Walks) { New-Lines (Join-Path $Run 'walks\stalls.jsonl') $Walks }
        if ($Timed) { New-Lines (Join-Path $Run 'timed\walk\stalls.jsonl') $Timed }
    }
    $run = New-RunFolder 'stalls' $true $good $true
    New-StallFiles $run @((St 60), (Sum 60000)) @((St 100), (St 900 $true), (Sum 120000)) @((St 140), (Sum 180000))
    $x = (Invoke-Score $run).scores.rules
    Assert-Equal $x.'D2.1'.score 8.5 'D2.1 at a worst browser stall of 140 ms'
    Assert-Equal $x.'D2.2'.score 9.3 'D2.2 at 3 stalls in 6 minutes'
    Assert-Equal $x.'D2.3'.score 9.5 'D2.3 holds with no stall of 1 s'
    Assert-True ($x.'D2.1'.value -match '3 stalls over 50 ms in 6\.00 min' -and $x.'D2.1'.value -match 'instrument.s own work set apart: 1 stalls, worst 900\.0 ms') 'the value says the count, the minutes and the instrument''s stalls'
    New-StallFiles $run @((St 60), (Sum 60000)) @((St 1200), (Sum 120000)) @((Sum 180000))
    $x = (Invoke-Score $run).scores.rules
    Assert-Equal $x.'D2.3'.score 3.0 'D2.3 fails with a stall of 1200 ms'
    Assert-True ($x.'D2.1'.score -lt 5) 'D2.1 is low with a stall of 1200 ms'
    # a rule whose file is missing is not seen; a summary missing is void
    $run = New-RunFolder 'stalls-missing' $true $good $true
    New-StallFiles $run @((Sum 60000)) @((Sum 60000)) $null
    $x = (Invoke-Score $run).scores.rules.'D2.1'
    Assert-True ($null -eq $x.score -and $x.value -eq 'not seen' -and $x.reasons[0] -match 'timed') 'D2.1 is not seen without the timed walk''s stalls, with the reason'
    $run = New-RunFolder 'stalls-void' $true $good $true
    New-StallFiles $run @((Sum 60000)) @((St 70)) @((Sum 60000))
    $x = (Invoke-Score $run).scores.rules
    Assert-True ($null -eq $x.'D2.2'.score -and $x.'D2.2'.value -eq 'void' -and $null -eq $x.'D2.3'.score) 'a stalls file with no summary is void, not scored'

    # The real launch: D1.1 from launch\d1.1.json, D3.8, D6.5 and D6.7 from launch\checks.jsonl
    $launchGood = @{ made = 21; thrown = 1; kept = 20; p95 = 2000.0; worst = 2400.0; void = $false; voidReasons = @(); keptTimes = @(1..20 | ForEach-Object { 1900.0 + $_ }); rest = @{ atRest = $true } }
    $launchChecks = @(
        (Chk 'launch-seed-saved' $true), (Chk 'launch-window-listed' $true),
        (Chk 'd3.8-only-shown-tab-loads' $true), (Chk 'd3.8-no-engine-process-for-pinned' $true), (Chk 'd3.8-no-request-but-lists' $true),
        (Chk 'd6.7-cookie-read-back' $true),
        (Chk 'd6.5-empty-session' $true), (Chk 'd6.5-says-so' $false), (Chk 'd6.5-keeps-damaged-file' $true)
    )
    $run = New-RunFolder 'launch' $true $good $true
    New-Json (Join-Path $run 'launch\d1.1.json') $launchGood
    New-Lines (Join-Path $run 'launch\checks.jsonl') $launchChecks
    $x = (Invoke-Score $run).scores.rules
    Assert-Equal $x.'D1.1'.score 8.0 'D1.1 at a p95 of 2000 ms is 8.0 (9.0 at 1000, 7.0 at 3000)'
    Assert-True ($x.'D1.1'.value -match 'p95 2000 ms, worst 2400 ms, 20 kept of 21') 'D1.1 value text'
    Assert-Equal $x.'D3.8'.score 9.5 'D3.8 holds from the three checks of the launch'
    Assert-Equal $x.'D6.7'.score 9.5 'D6.7 holds when the cookie is read back'
    Assert-Equal $x.'D6.5'.score 3.0 'D6.5 does not hold when the window does not say so'
    Assert-True ($x.'D7.7'.score -eq 9.5 -and $x.'D7.7'.evidence -match 'walks') 'the rows of the walks still read walks\checks.jsonl'
    # a launch check false moves its gate only
    New-Lines (Join-Path $run 'launch\checks.jsonl') @($launchChecks | ForEach-Object { if ($_.check -eq 'd6.7-cookie-read-back') { Chk $_.check $false } elseif ($_.check -eq 'd6.5-says-so') { Chk $_.check $true } else { $_ } })
    $x = (Invoke-Score $run).scores.rules
    Assert-Equal $x.'D6.7'.score 3.0 'D6.7 does not hold when the cookie is gone'
    Assert-Equal $x.'D6.5'.score 9.5 'D6.5 holds with its three checks true'
    Assert-Equal $x.'D3.8'.score 9.5 'D3.8 is left as it was'
    # a check missing: not decided, naming it
    New-Lines (Join-Path $run 'launch\checks.jsonl') @($launchChecks | Where-Object { $_.check -ne 'd6.5-keeps-damaged-file' })
    $x = (Invoke-Score $run).scores.rules.'D6.5'
    Assert-True ($null -eq $x.score -and $x.value -eq 'not decided' -and $x.reasons[0] -match 'd6\.5-keeps-damaged-file') 'D6.5 is not decided without its check of the kept file'
    # a launch step that did not run: not seen, from the launch's own files
    $run = New-RunFolder 'no-launch' $true $good $true
    $x = (Invoke-Score $run).scores.rules
    Assert-True ($null -eq $x.'D1.1'.score -and $x.'D1.1'.value -eq 'not seen' -and $x.'D1.1'.reasons[0] -match 'no measure') 'D1.1 is not seen when the launch did not run'
    Assert-True ($null -eq $x.'D3.8'.score -and $x.'D3.8'.value -eq 'not seen' -and $x.'D3.8'.reasons[0] -match 'launch\\checks\.jsonl') 'D3.8 is not seen when the launch did not run'
    New-Json (Join-Path $run 'launch\rest.json') @{ atRest = $false; reason = 'no rest within 900 s' }
    $x = (Invoke-Score $run).scores.rules.'D1.1'
    Assert-True ($null -eq $x.score -and $x.reasons[0] -match 'no rest within') 'D1.1 says the machine never rested'
    # a void measure
    New-Json (Join-Path $run 'launch\d1.1.json') @{ made = 26; thrown = 6; kept = 20; p95 = 900.0; worst = 950.0; void = $true; voidReasons = @('more than one run in five thrown away (6 of 26)'); keptTimes = @(); rest = @{ atRest = $true } }
    $x = (Invoke-Score $run).scores.rules.'D1.1'
    Assert-True ($null -eq $x.score -and $x.value -match '^void' -and $x.reasons[0] -match 'thrown away') 'a void launch measure has no score, with its reason'

    # Group 3 processes: D3.1, D3.3, D3.6, D3.10 from the rest step, D3.7 from the rest step and the timed presses, D7.11 from the walks
    $run = New-RunFolder 'rest' $true $good $true
    New-Json (Join-Path $run 'rest\d3.1.json') @{ values = @(0.4, 1.0, 0.7); worst = 1.0; void = $false; voidReasons = @(); made = 3; thrown = 0; kept = 3 }
    New-Json (Join-Path $run 'rest\d3.3.json') @{ values = @(150.0, 160.0, 155.0); worst = 160.0; void = $false; voidReasons = @() }
    New-Json (Join-Path $run 'rest\d3.6.json') @{ values = @(40.0, 60.0, 50.0); worst = 60.0; void = $false; voidReasons = @() }
    New-Json (Join-Path $run 'rest\d3.10.json') @{ values = @(1.0, 2.0, 3.0); worst = 3.0; void = $false; voidReasons = @() }
    New-Lines (Join-Path $run 'rest\walk\checks.jsonl') @((Chk 'd3.7-suspended-takes-no-processor' $true))
    New-Lines (Join-Path $run 'timed\walk\pinned-return.jsonl') @(1..30 | ForEach-Object { [pscustomobject]@{ i = $_; awake = $true; ms = 50.0 } })
    New-Lines (Join-Path $run 'walks\checks.jsonl') @((Chk 'popup-after-gesture-opens-one-tab' $true), (Chk 'popup-without-gesture-refused' $true), (Chk 'd7.11-nothing-leaves-before-enter' $true))
    New-Json (Join-Path $run 'walks\walks.json') @{ void = $false; exitCode = 0 }
    $r = Invoke-Score $run
    $x = $r.scores.rules
    Assert-Equal $x.'D3.1'.score (Get-MeasureScore -Value 1.0 -At9 0.5 -At7 2 -At5 5) 'D3.1 is scored on its worst window'
    Assert-Equal $x.'D3.1'.score 8.3 'D3.1 at 1.0 % of one core'
    Assert-True ($x.'D3.1'.value -match '^1 % of one core, the worst of 3 readings \(0\.4, 1, 0\.7\)') 'D3.1 says its three readings'
    Assert-Equal $x.'D3.3'.score 6.8 'D3.3 at 160 % of Mail'
    Assert-Equal $x.'D3.6'.score 7.0 'D3.6 at 60 % of the awake memory is its 7.0 anchor'
    Assert-Equal $x.'D3.10'.score 7.0 'D3.10 at a worst window of 3 % is its 7.0 anchor'
    Assert-Equal $x.'D3.7'.score 9.5 'D3.7 holds when the suspended site takes none and the site that plays is never suspended'
    Assert-True ($x.'D3.7'.reasons[0] -match 'suspended site: holds' -and $x.'D3.7'.reasons[1] -match '30 presses, 0 found it asleep') 'D3.7 says both clauses'
    Assert-Equal $x.'D7.11'.score 9.5 'D7.11 holds from the walks'' check'
    Assert-True ($r.md -match 'rest\\d3\.1\.json' -and $r.md -match 'rest\\walk\\checks\.jsonl') 'scores.md names the evidence of the rest rules'
    # D3.7: a press on a site found asleep, a suspended site that took processor time, a missing clause
    New-Lines (Join-Path $run 'timed\walk\pinned-return.jsonl') @(1..30 | ForEach-Object { [pscustomobject]@{ i = $_; awake = ($_ -ne 12); ms = 50.0 } })
    Assert-Equal (Invoke-Score $run).scores.rules.'D3.7'.score 3.0 'D3.7 does not hold when a site that plays sound was suspended'
    New-Lines (Join-Path $run 'timed\walk\pinned-return.jsonl') @(1..30 | ForEach-Object { [pscustomobject]@{ i = $_; awake = $true; ms = 50.0 } })
    New-Lines (Join-Path $run 'rest\walk\checks.jsonl') @([pscustomobject]@{ check = 'd3.7-suspended-takes-no-processor'; holds = $false; detail = 'value=15.600' }, [pscustomobject]@{ check = 'd3.7-asked-suspension-takes-no-processor'; holds = $true; detail = 'value=0.000' })
    $y = (Invoke-Score $run).scores.rules.'D3.7'
    Assert-True ($y.score -eq 3.0 -and $y.reasons[0] -match 'does not hold \(value=15\.600\)' -and $y.beside.check -eq 'd3.7-asked-suspension-takes-no-processor' -and $y.beside.holds -eq $true) 'D3.7 does not hold when the suspended site took processor time, and the asked cycle is beside'
    Remove-Item -LiteralPath (Join-Path $run 'timed') -Recurse -Force
    $y = (Invoke-Score $run).scores.rules.'D3.7'
    Assert-True ($y.score -eq 3.0 -and $y.reasons[0] -match 'does not hold' -and ($y.reasons -join '|') -match 'not seen: the timed target') 'D3.7 does not hold when the suspended site took processor time, whatever the missing presses'
    New-Lines (Join-Path $run 'rest\walk\checks.jsonl') @((Chk 'd3.7-suspended-takes-no-processor' $true))
    $y = (Invoke-Score $run).scores.rules.'D3.7'
    Assert-True ($null -eq $y.score -and $y.value -eq 'not decided' -and $y.reasons[0] -match 'presses on a site that plays sound') 'D3.7 is not decided without the timed presses when the other clause holds'
    Remove-Item -LiteralPath (Join-Path $run 'rest\walk') -Recurse -Force
    $y = (Invoke-Score $run).scores.rules.'D3.7'
    Assert-True ($null -eq $y.score -and $y.value -eq 'not seen') 'D3.7 is not seen with neither'
    # D7.11 false, and missing
    New-Lines (Join-Path $run 'walks\checks.jsonl') @((Chk 'popup-after-gesture-opens-one-tab' $true), (Chk 'popup-without-gesture-refused' $true), (Chk 'd7.11-nothing-leaves-before-enter' $false))
    Assert-Equal (Invoke-Score $run).scores.rules.'D7.11'.score 3.0 'D7.11 does not hold when something left'
    New-Lines (Join-Path $run 'walks\checks.jsonl') @((Chk 'popup-after-gesture-opens-one-tab' $true), (Chk 'popup-without-gesture-refused' $true))
    $y = (Invoke-Score $run).scores.rules.'D7.11'
    Assert-True ($null -eq $y.score -and $y.value -eq 'not decided') 'D7.11 is not decided without its check'
    # a void rest measure, and a rest step that never ran
    New-Json (Join-Path $run 'rest\d3.1.json') @{ values = @(0.4, 1.0); worst = 1.0; void = $true; voidReasons = @('2 readings of the 3 that the rule needs', 'window 2 thrown away: another process took 41 % of the processor (limit 20 %)') }
    $y = (Invoke-Score $run).scores.rules.'D3.1'
    Assert-True ($null -eq $y.score -and $y.value -match '^void' -and $y.reasons.Count -eq 2) 'a void rest measure has no score, with its reasons'
    $run2 = New-RunFolder 'no-rest' $true $good $true
    $y = (Invoke-Score $run2).scores.rules
    Assert-True ($null -eq $y.'D3.1'.score -and $y.'D3.1'.value -eq 'not seen' -and $y.'D3.1'.reasons[0] -match 'no rest step') 'D3.1 is not seen when the rest step did not run'
    New-Json (Join-Path $run2 'rest\rest.json') @{ atRest = $false; reason = 'no rest within 900 s' }
    Assert-True ((Invoke-Score $run2).scores.rules.'D3.10'.reasons[0] -match 'no rest within') 'D3.10 says the machine never rested'
}
finally {
    Remove-Item -LiteralPath $root -Recurse -Force -ErrorAction SilentlyContinue
}

Write-Host 'browser-line-score.tests.ps1: PASS' -ForegroundColor Green
