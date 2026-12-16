<#
.SYNOPSIS
    Run the thin line of the browser quality rubric
.DESCRIPTION
    One run of the Deckle Browser quality rubric's instrument on the built DeckleBrowser.exe of this checkout (it never builds the app): the smoke (point 20); one launch of every walk (point 30: a full self-check, whose checks.jsonl, measures.txt, captures and the app's own log decide the gates, the log rules and the measures that those walks give); the timed gestures of D1 (D1.2 to D1.7: every press of the timed target, read on the rendering clock, in one launch); the real launch of D1.1, D3.8, D6.5 and D6.7 (a seed launch on a data root of the run's own, then 20 launches of that root, each started once no process of the browser or of its engine is left from it, then a launch after its session file is damaged; the checks go to launch\checks.jsonl, the times to launch\d1.1.json); the unit tests that decide gates (the classes named in the table at the top of the script, through build-locked.ps1); the scan of the product's code for the names the walks use (point 17); and the captures and input folder of the D4.1 judges. Every launch is a separate instance through self-check.ps1 on a data root of its own, off screen; nothing is taken from the desktop. A machine sampler writes machine.jsonl for the whole run. The self-check's UI-stall probe writes stalls.jsonl (D2.1 to D2.3) in each launch's output folder, so it stays in smoke\out, walks and timed\walk. Everything goes in one new folder of the evidence root, named by date, commit, configuration and label; score it with browser-line-score.ps1. The run refuses to start when src/ holds uncommitted changes, since the build would not be the commit named.
.PARAMETER EvidenceRoot
    The folder that holds one folder per run.
.PARAMETER Label
    A short word kept in the run folder's name ("baseline-1", "faults").
.PARAMETER Configuration
    Which build to run. Release by default.
.PARAMETER Steps
    Which steps to run, in this order: smoke, walks, timed, launch, rest, tests, scan, d4.1 (all but rest by default). D4.1 needs the captures of the walks step. d1.3 is still accepted as another name of timed. rest is asked by name (-Steps smoke,rest): it lasts about half an hour (the browser at rest for three windows of 5 minutes, and Deckle Mail's window at rest for a minute) and is read for D3.1, D3.3, D3.6, D3.7 and D3.10.
.PARAMETER MaxRestWaitSec
    How long to wait for the machine to be at rest before the timed measures. They are not made for this run when it never is.
.PARAMETER RubricPath
    The rubric file: hashed in run.json and copied into the judges' input.
.PARAMETER ZenCaptures
    The folder that holds the three zen-*.png captures of Zen (the maintainer's
    own, kept outside this repository).
.NOTES
    order: 132
#>

[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string]$EvidenceRoot,
    [string]$Label = 'run',
    [ValidateSet('Release', 'Debug')]
    [string]$Configuration = 'Release',
    [string[]]$Steps = @('smoke', 'walks', 'timed', 'launch', 'tests', 'scan', 'd4.1'),
    [ValidateRange(0, 7200)]
    [int]$MaxRestWaitSec = 900,
    [Parameter(Mandatory)]
    [string]$RubricPath,
    [Parameter(Mandatory)]
    [string]$ZenCaptures
)

$ErrorActionPreference = 'Stop'
$Steps = @($Steps | ForEach-Object { $_ -split ',' } | ForEach-Object { $_.Trim() } | Where-Object { $_ })
foreach ($s in $Steps) { if ($s -notin 'smoke', 'walks', 'timed', 'd1.3', 'launch', 'rest', 'tests', 'scan', 'd4.1') { throw "Unknown step '$s': smoke, walks, timed (or d1.3), launch, rest, tests, scan, d4.1." } }
$RepoRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)

$TestProject = 'tests/Deckle.Browser.Tests/Deckle.Browser.Tests.csproj'
$TestClasses = [ordered]@{
    'D7.2' = @('SiteNameTests')
}
Import-Module (Join-Path $PSScriptRoot 'machine-sample.psm1') -Force
Import-Module (Join-Path $PSScriptRoot 'rubric-score.psm1') -Force
Import-Module (Join-Path $PSScriptRoot 'browser-line.psm1') -Force

function Get-Git([string[]]$GitArguments) {
    $out = & git -C $RepoRoot @GitArguments 2>&1
    if ($LASTEXITCODE -ne 0) { throw "git $($GitArguments -join ' ') failed: $out" }
    return (@($out) -join "`n").Trim()
}

if (-not (Test-Path -LiteralPath $RubricPath)) { throw "The rubric is not at $RubricPath." }
$dirty = Get-Git @('status', '--porcelain', '--', 'src')
if ($dirty) { throw "src/ holds uncommitted changes; the build would not be the commit named:`n$dirty" }

$commit = Get-Git @('rev-parse', '--short=8', 'HEAD')
$branch = Get-Git @('rev-parse', '--abbrev-ref', 'HEAD')
$startedUtc = (Get-Date).ToUniversalTime()
$runName = '{0}-{1}-{2}-{3}' -f (Get-Date -Format 'yyyy-MM-dd-HHmm'), $commit, $Configuration.ToLowerInvariant(), $Label
$run = Join-Path $EvidenceRoot $runName
if (Test-Path -LiteralPath $run) { throw "The run folder exists already: $run" }
$null = New-Item -ItemType Directory -Path $run

$exe = Join-Path $RepoRoot "artifacts\bin\Deckle.Browser.App\$($Configuration.ToLowerInvariant())\DeckleBrowser.exe"
if (-not (Test-Path -LiteralPath $exe)) { throw "No built app at $exe. Build it first (scripts/build-locked.ps1 -Project src/Deckle.Browser.App/Deckle.Browser.App.csproj -Configuration $Configuration)." }

$selfCheck = Join-Path $RepoRoot 'scripts\self-check.ps1'
$stamp = { (Get-Date).ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", [Globalization.CultureInfo]::InvariantCulture) }

$record = [ordered]@{
    commit        = $commit
    branch        = $branch
    configuration = $Configuration
    label         = $Label
    startedUtc    = & $stamp
    rubricSha256  = (Get-FileHash -LiteralPath $RubricPath -Algorithm SHA256).Hash.ToLowerInvariant()
    exe           = $exe
    exeLastWrite  = (Get-Item -LiteralPath $exe).LastWriteTimeUtc.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", [Globalization.CultureInfo]::InvariantCulture)
    steps         = [ordered]@{}
    stoppedAt     = $null
    endedUtc      = $null
}
function Save-Record { $record | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $run 'run.json') -Encoding utf8 }
Save-Record

function New-Folder([string]$Path) { $null = New-Item -ItemType Directory -Force -Path $Path; return $Path }

function Invoke-SelfCheck([string]$Only, [string]$OutputFolder, [string]$TextFile, [int]$TimeoutSeconds, [switch]$KeepData, [string]$DataRoot) {
    $arguments = @('-NoProfile', '-File', $selfCheck, '-App', 'browser', '-Configuration', $Configuration)
    if ($Only) { $arguments += @('-Only', $Only) }
    $arguments += @('-OutputFolder', $OutputFolder, '-TimeoutSeconds', $TimeoutSeconds, '-Capture', 'render')
    if ($KeepData) { $arguments += '-KeepData' }
    if ($DataRoot) { $arguments += @('-DataRoot', $DataRoot) }
    $clock = [Diagnostics.Stopwatch]::StartNew()
    $lines = @(& pwsh @arguments 2>&1 | ForEach-Object { "$_" })
    $code = $LASTEXITCODE
    $clock.Stop()
    $text = $lines -join "`n"
    Set-Content -LiteralPath $TextFile -Value $text -Encoding utf8
    if (-not $KeepData) { Remove-KeptDataRoot (Get-DataRoot $OutputFolder) }
    $cause = $null
    if ($text -match '(?m)^FAILED: timeout:.*$') { $cause = $Matches[0] }
    $voidReason = Get-SelfCheckVoid $text
    [pscustomobject]@{ exitCode = $code; seconds = [math]::Round($clock.Elapsed.TotalSeconds, 2); text = $text; cause = $cause; void = ($null -ne $voidReason); voidReason = $voidReason }
}

function Get-DataRoot([string]$OutputFolder) {
    $reportPath = Join-Path $OutputFolder 'report.json'
    if (-not (Test-Path -LiteralPath $reportPath)) { return $null }
    $report = Get-Content -LiteralPath $reportPath -Raw | ConvertFrom-Json
    $base = [IO.Path]::GetFullPath((Join-Path ([IO.Path]::GetTempPath()) 'deckle-self-check')) + [IO.Path]::DirectorySeparatorChar
    foreach ($name in 'data_root', 'dataRoot') {
        if ($report.PSObject.Properties[$name] -and $report.$name) {
            $path = [IO.Path]::GetFullPath([string]$report.$name)
            if (-not $path.StartsWith($base, [StringComparison]::OrdinalIgnoreCase)) { return $null }
            return $base + $path.Substring($base.Length).Split([IO.Path]::DirectorySeparatorChar)[0]
        }
    }
    return $null
}

function Remove-KeptDataRoot([string]$DataRoot) {
    if (-not $DataRoot -or -not (Test-Path -LiteralPath $DataRoot)) { return }
    $allowed = [IO.Path]::GetFullPath((Join-Path ([IO.Path]::GetTempPath()) 'deckle-self-check')) + [IO.Path]::DirectorySeparatorChar
    $full = [IO.Path]::GetFullPath($DataRoot)
    if (-not $full.StartsWith($allowed, [StringComparison]::OrdinalIgnoreCase)) { return }
    foreach ($folder in 'data\native', 'data\models') {
        $link = Join-Path $full $folder
        if (Test-Path -LiteralPath $link) { (Get-Item -LiteralPath $link).Delete() }
    }
    foreach ($try in 1..10) {
        try { Remove-Item -LiteralPath $full -Recurse -Force -ErrorAction Stop } catch { }
        if (-not (Test-Path -LiteralPath $full)) { return }
        Start-Sleep -Seconds 1
    }
    Write-Warning "browser-line: could not remove $full"
}

function Copy-AppLog([string]$DataRoot, [string]$Folder) {
    $diagnostics = if ($DataRoot) { Join-Path $DataRoot 'data\diagnostics\browser' } else { $null }
    $logPath = if ($diagnostics) { Join-Path $diagnostics 'log.jsonl' } else { $null }
    if ($logPath -and (Test-Path -LiteralPath $logPath)) {
        Copy-Item -LiteralPath $logPath -Destination (Join-Path $Folder 'log.jsonl')
        $tracePath = Join-Path $diagnostics 'trace.jsonl'
        if (Test-Path -LiteralPath $tracePath) { Copy-Item -LiteralPath $tracePath -Destination (Join-Path $Folder 'trace.jsonl') }
        return $true
    }
    Set-Content -LiteralPath (Join-Path $Folder 'log-missing.txt') -Value "no log at '$logPath' (data root '$DataRoot')" -Encoding utf8
    return $false
}

function Save-Json($Value, [string]$Path) { $Value | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $Path -Encoding utf8 }

$wants = { param($n) $Steps -contains $n }
$sampler = $null
$smokePassed = $true
$smokeVoid = $false
try {
    $sampler = Start-MachineSampler -OutFile (Join-Path $run 'machine.jsonl') -ExcludeTreeOf $PID

    function Invoke-Step([string]$Name, [scriptblock]$Body) {
        $begin = Get-Date
        $outcome = $null
        try { $outcome = & $Body } catch { $outcome = "failed: $($_.Exception.Message)" }
        $end = Get-Date
        $record.steps[$Name] = [ordered]@{
            startUtc = $begin.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", [Globalization.CultureInfo]::InvariantCulture)
            endUtc   = $end.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", [Globalization.CultureInfo]::InvariantCulture)
            minutes  = [math]::Round(($end - $begin).TotalMinutes, 2)
            outcome  = [string]$outcome
        }
        Save-Record
        Write-Host ("browser-line: {0}: {1}" -f $Name, $outcome)
    }

    if (& $wants 'smoke') {
        Invoke-Step 'smoke' {
            $folder = New-Folder (Join-Path $run 'smoke')
            $lhm = Get-LhmSample
            $result = Invoke-SelfCheck -Only 'browser/smoke' -OutputFolder (Join-Path $folder 'out') -TextFile (Join-Path $folder 'self-check.txt') -TimeoutSeconds 120 -KeepData
            $smokeData = Get-DataRoot (Join-Path $folder 'out')
            [void](Copy-AppLog $smokeData $folder)
            Remove-KeptDataRoot $smokeData
            $checks = @(Read-JsonLines (Join-Path $folder 'out\checks.jsonl'))
            if ($result.void) {
                Save-Json ([ordered]@{ passed = $false; void = $true; seconds = $result.seconds; lhmOk = [bool]$lhm.lhmOk; exitCode = $result.exitCode; checks = $checks; reason = $result.voidReason }) (Join-Path $folder 'smoke.json')
                $script:smokePassed = $false
                $script:smokeVoid = $true
                return "void: $($result.voidReason)"
            }
            $verdict = Get-SmokeVerdict -Checks $checks -LhmOk ([bool]$lhm.lhmOk) -ExitCode $result.exitCode -Seconds $result.seconds
            $reason = $verdict.reason
            if ($result.cause) { $reason = (($reason, $result.cause) | Where-Object { $_ }) -join '; ' }
            Save-Json ([ordered]@{ passed = $verdict.passed; seconds = $result.seconds; lhmOk = [bool]$lhm.lhmOk; exitCode = $result.exitCode; checks = $checks; reason = $reason }) (Join-Path $folder 'smoke.json')
            if (-not $verdict.passed) { $script:smokePassed = $false; return "failed: $reason" }
            return 'passed'
        }
        if ($smokeVoid) {
            $record.stoppedAt = 'smoke (void)'
            Write-Host 'browser-line: the smoke is void; nothing else is run or scored.' -ForegroundColor Red
        }
        elseif (-not $smokePassed) {
            $record.stoppedAt = 'smoke'
            Write-Host 'browser-line: the smoke failed; nothing else is run or scored.' -ForegroundColor Red
        }
    }

    if ($smokePassed -and (& $wants 'walks')) {
        Invoke-Step 'walks' {
            $folder = New-Folder (Join-Path $run 'walks')
            $result = Invoke-SelfCheck -OutputFolder $folder -TextFile (Join-Path $folder 'self-check.txt') -TimeoutSeconds 600 -KeepData
            $dataRoot = Get-DataRoot $folder
            $logCopied = Copy-AppLog $dataRoot $folder
            Remove-KeptDataRoot $dataRoot
            $checks = @(Read-JsonLines (Join-Path $folder 'checks.jsonl'))
            Save-Json ([ordered]@{ void = $result.void; reason = $result.voidReason; exitCode = $result.exitCode; seconds = $result.seconds; cause = $result.cause; checks = $checks.Count; log = $logCopied }) (Join-Path $folder 'walks.json')
            if ($result.void) { return "void: $($result.voidReason)" }
            $held = @($checks | Where-Object { [bool]$_.holds }).Count
            if ($result.exitCode -ne 0) { return "failed: self-check exit code $($result.exitCode)$(if ($result.cause) { ": $($result.cause)" }); $held of $($checks.Count) checks hold" }
            return "walked: $held of $($checks.Count) checks hold, $($result.seconds) s"
        }
    }

    if ($smokePassed -and ((& $wants 'timed') -or (& $wants 'd1.3'))) {
        Invoke-Step 'timed' {
            $folder = New-Folder (Join-Path $run 'timed')
            $rest = Wait-MachineAtRest -ExcludeTreeOf $PID -MaxWaitSec $MaxRestWaitSec
            Save-Json $rest (Join-Path $folder 'rest.json')
            if (-not $rest.atRest) { return "skipped: $($rest.reason)" }

            $retryReason = $null
            $walk = Join-Path $folder 'walk'
            $result = Invoke-SelfCheck -Only 'browser/timed' -OutputFolder $walk -TextFile (Join-Path $folder 'self-check.txt') -TimeoutSeconds 600 -KeepData
            if (Test-FocusGuardViolation $result.text) {
                $retryReason = 'the focus guard reported a violation; the whole walk was run again once'
                Remove-KeptDataRoot (Get-DataRoot $walk)
                $walk = Join-Path $folder 'walk-2'
                $result = Invoke-SelfCheck -Only 'browser/timed' -OutputFolder $walk -TextFile (Join-Path $folder 'self-check-2.txt') -TimeoutSeconds 600 -KeepData
            }
            $dataRoot = Get-DataRoot $walk
            $timedRuleNames = @('d1.2', 'd1.3', 'd1.4', 'd1.5', 'd1.6', 'd1.7')
            $noMeasure = {
                param([string]$Why)
                foreach ($rule in $timedRuleNames) {
                    Save-Json ([ordered]@{ made = 0; thrown = 0; kept = 0; p95 = $null; worst = $null; void = $true; voidReasons = @($Why); frames = [ordered]@{ min = $null; max = $null }; rest = $rest; retry = $retryReason }) (Join-Path $folder "$rule.json")
                }
            }
            if ($result.void) {
                & $noMeasure $result.voidReason
                Remove-KeptDataRoot $dataRoot
                return "void: $($result.voidReason)"
            }
            Start-Sleep -Seconds 2

            $pinnedLines = @(Read-JsonLines (Join-Path $walk 'pinned-return.jsonl'))
            $timedLines = @(Read-JsonLines (Join-Path $walk 'timed.jsonl'))
            if ($pinnedLines.Count + $timedLines.Count -eq 0) {
                $why = "the walk left no press (exit code $($result.exitCode))" + $(if ($result.cause) { ": $($result.cause)" } else { '' })
                & $noMeasure $why
                Remove-KeptDataRoot $dataRoot
                return "failed: $why"
            }

            $samples = @(Read-JsonLines (Join-Path $run 'machine.jsonl'))
            $presses = @(ConvertTo-PressRecords -Lines $pinnedLines -Gesture 'pinned-return') + @(ConvertTo-PressRecords -Lines $timedLines)
            $joined = @(Set-ThrownAway -Records @(Join-ByTime -Records $presses -Samples $samples) -OtherPct 20)
            $judged = @(foreach ($r in $joined) {
                    $one = @(Set-VoidThrownAway -Records @($r))
                    if ($r.PSObject.Properties['gesture'] -and $r.gesture -eq 'pinned-return') { $one = @(Set-AsleepThrownAway -Records $one) }
                    if ($r.PSObject.Properties['gesture'] -and $r.gesture -eq 'wake-pinned') { $one = @(Set-AwakeThrownAway -Records $one) }
                    $one
                })
            Write-JsonLines -Path (Join-Path $folder 'presses.jsonl') -Records $judged
            $measures = Get-TimedRuleMeasures -Records $judged
            foreach ($rule in $measures.Keys) {
                $m = $measures[$rule]
                $file = [ordered]@{}
                foreach ($p in $m.PSObject.Properties) { $file[$p.Name] = $p.Value }
                $file.rest = $rest
                $file.retry = $retryReason
                Save-Json $file (Join-Path $folder "$rule.json")
            }

            $logPath = if ($dataRoot) { Join-Path $dataRoot 'data\diagnostics\browser\log.jsonl' } else { $null }
            if ($logPath -and (Test-Path -LiteralPath $logPath)) {
                Copy-Item -LiteralPath $logPath -Destination (Join-Path $folder 'log.jsonl')
                $tracePath = Join-Path (Split-Path -Parent $logPath) 'trace.jsonl'
                if (Test-Path -LiteralPath $tracePath) { Copy-Item -LiteralPath $tracePath -Destination (Join-Path $folder 'trace.jsonl') }
                $log = @(Read-JsonLines (Join-Path $folder 'log.jsonl'))
                Write-JsonLines -Path (Join-Path $folder 'log-joined.jsonl') -Records @(Join-LogLines -Lines $log -Samples $samples)
            }
            else {
                Set-Content -LiteralPath (Join-Path $folder 'log-missing.txt') -Value "no log at '$logPath' (data root '$dataRoot')" -Encoding utf8
            }
            Remove-KeptDataRoot $dataRoot

            $line = ($timedRuleNames | ForEach-Object { $m = $measures[$_]; "$_ $(if ($m.void) { 'void' } else { "p95 $($m.p95) ms" })" }) -join ', '
            if ($result.exitCode -ne 0) { return "failed: self-check exit code $($result.exitCode); $line" }
            if (@($measures.Values | Where-Object { $_.void }).Count -gt 0) { return "void in part: $line" }
            return "measured: $line"
        }
    }
    if ($smokePassed -and (& $wants 'launch')) {
        Invoke-Step 'launch' {
            $folder = New-Folder (Join-Path $run 'launch')
            $rest = Wait-MachineAtRest -ExcludeTreeOf $PID -MaxWaitSec $MaxRestWaitSec
            Save-Json $rest (Join-Path $folder 'rest.json')
            if (-not $rest.atRest) { return "skipped: $($rest.reason)" }

            $tempBase = [IO.Path]::GetFullPath((Join-Path ([IO.Path]::GetTempPath()) 'deckle-self-check'))
            $null = New-Item -ItemType Directory -Force -Path $tempBase
            $root = Join-Path $tempBase ('launch-' + [guid]::NewGuid().ToString('N').Substring(0, 12))
            $null = New-Item -ItemType Directory -Path $root
            $launchTimeout = 120
            $maxThrown = 5
            $wanted = 20
            try {
                $seedFolder = Join-Path $folder 'seed'
                $seed = Invoke-SelfCheck -Only 'browser/launch-seed' -OutputFolder $seedFolder -TextFile (Join-Path $folder 'seed.txt') -TimeoutSeconds $launchTimeout -KeepData -DataRoot $root
                $seedChecks = @(Read-JsonLines (Join-Path $seedFolder 'checks.jsonl'))
                if ($seed.void -or $seed.exitCode -ne 0) {
                    Write-JsonLines -Path (Join-Path $folder 'checks.jsonl') -Records $seedChecks
                    return "failed: the seed launch did not complete (exit code $($seed.exitCode))$(if ($seed.void) { ', void' })"
                }

                $records = [Collections.Generic.List[object]]::new()
                $launchChecks = [Collections.Generic.List[object]]::new()
                $made = 0
                $thrownCount = 0
                $keptCount = 0
                $failure = $null
                while ($keptCount -lt $wanted -and $thrownCount -le $maxThrown) {
                    $made++
                    $name = 'launch-{0:00}' -f $made
                    $clear = Wait-NoLaunchLeftovers -DataRoot $root -OutputBase $folder -MaxWaitSec 30
                    if (-not $clear.clear) { $failure = "$name did not start: $($clear.left) process(es) of the browser or its engine from this data root were left after 30 s"; break }
                    $out = Join-Path $folder $name
                    $result = Invoke-SelfCheck -Only 'browser/launch' -OutputFolder $out -TextFile (Join-Path $folder "$name.txt") -TimeoutSeconds $launchTimeout -KeepData -DataRoot $root
                    foreach ($c in @(Read-JsonLines (Join-Path $out 'checks.jsonl'))) { $launchChecks.Add($c) }
                    $line = @(Read-JsonLines (Join-Path $out 'launch.jsonl')) | Select-Object -First 1
                    $record = [ordered]@{ i = $made; startUtc = $null; endUtc = $null; ms = 0.0; exitCode = $result.exitCode; seconds = $result.seconds }
                    if ($line) {
                        $record.startUtc = [string]$line.processStartUtc
                        $record.endUtc = [string]$line.frameUtc
                        $record.ms = [double]$line.ms
                    }
                    $joined = $null
                    if ($line -and $result.exitCode -eq 0 -and -not $result.void) {
                        $samples = @(Read-JsonLines (Join-Path $run 'machine.jsonl'))
                        $joined = @(Set-ThrownAway -Records @(Join-ByTime -Records @([pscustomobject]$record) -Samples $samples) -OtherPct 20)[0]
                    }
                    else {
                        $joined = [pscustomobject]$record
                        $why = if (-not $line) { 'the launch left no time' } elseif ($result.void) { "void: $($result.voidReason)" } else { "self-check exit code $($result.exitCode)" }
                        Add-Member -InputObject $joined -NotePropertyName thrown -NotePropertyValue $true -Force
                        Add-Member -InputObject $joined -NotePropertyName thrownReason -NotePropertyValue $why -Force
                    }
                    if (-not $joined.thrown -and (Test-FocusGuardViolation $result.text)) {
                        $joined.thrown = $true
                        $joined.thrownReason = 'the focus guard reported a violation'
                    }
                    $records.Add($joined)
                    if ($joined.thrown) { $thrownCount++ } else { $keptCount++ }
                }
                Write-JsonLines -Path (Join-Path $folder 'launches.jsonl') -Records $records.ToArray()
                $measure = Get-LaunchMeasure -Runs $records.ToArray()
                $file = [ordered]@{}
                foreach ($p in $measure.PSObject.Properties) { $file[$p.Name] = $p.Value }
                if ($failure) { $file.void = $true; $file.voidReasons = @($file.voidReasons) + @($failure) }
                $file.rest = $rest
                Save-Json $file (Join-Path $folder 'd1.1.json')

                $damagedChecks = @()
                if (-not $failure) {
                    $clear = Wait-NoLaunchLeftovers -DataRoot $root -OutputBase $folder -MaxWaitSec 30
                    $sessionFiles = @(Get-ChildItem -LiteralPath $root -Recurse -File -Filter 'session.json' -ErrorAction SilentlyContinue | Where-Object { $_.FullName -notmatch '\\WebView2\\' })
                    if (-not $clear.clear) { $failure = "the damaged launch did not start: $($clear.left) process(es) were left" }
                    elseif ($sessionFiles.Count -ne 1) { $failure = "the data root holds $($sessionFiles.Count) session files, one expected" }
                    else {
                        $mark = [guid]::NewGuid().ToString('N')
                        $bytes = [byte[]](@(0x7B, 0x22, 0x54, 0x61, 0x62, 0x73, 0x22, 0x3A, 0x5B, 0xFF, 0xFE, 0x00, 0x01) + [Text.Encoding]::ASCII.GetBytes("DAMAGED-$mark"))
                        [IO.File]::WriteAllBytes($sessionFiles[0].FullName, $bytes)
                        [IO.File]::WriteAllBytes((Join-Path $folder 'damaged.bin'), $bytes)
                        $damagedFolder = Join-Path $folder 'damaged'
                        $damaged = Invoke-SelfCheck -Only 'browser/launch-damaged' -OutputFolder $damagedFolder -TextFile (Join-Path $folder 'damaged.txt') -TimeoutSeconds $launchTimeout -KeepData -DataRoot $root
                        $damagedChecks = @(Read-JsonLines (Join-Path $damagedFolder 'checks.jsonl'))
                        $null = Wait-NoLaunchLeftovers -DataRoot $root -OutputBase $folder -MaxWaitSec 30
                        $kept = Find-BytesInRoot -Root $root -Bytes $bytes
                        $damagedChecks += [pscustomobject][ordered]@{
                            utc    = & $stamp
                            check  = 'd6.5-keeps-damaged-file'
                            holds  = ($kept.files.Count -gt 0)
                            detail = "$($kept.files.Count) file(s) of the data root hold the damaged bytes after the launch ($($kept.read) files read, $($kept.skipped) not read); self-check exit code $($damaged.exitCode)"
                        }
                    }
                }

                Write-JsonLines -Path (Join-Path $folder 'checks.jsonl') -Records @(Merge-LaunchChecks -Seed $seedChecks -Launches $launchChecks.ToArray() -Damaged $damagedChecks)
                $logPath = Join-Path $root 'diagnostics\browser\log.jsonl'
                if (Test-Path -LiteralPath $logPath) { Copy-Item -LiteralPath $logPath -Destination (Join-Path $folder 'log.jsonl') }
                else { Set-Content -LiteralPath (Join-Path $folder 'log-missing.txt') -Value "no log at '$logPath'" -Encoding utf8 }

                $line = if ($file.void) { "void ($(@($file.voidReasons) -join '; '))" } else { "p95 $($measure.p95) ms, worst $($measure.worst) ms" }
                if ($failure) { return "failed: $failure; d1.1 $line" }
                return "launched: d1.1 $line, $($measure.kept) kept of $($measure.made)"
            }
            finally {
                $null = Wait-NoLaunchLeftovers -DataRoot $root -OutputBase $folder -MaxWaitSec 30
                Remove-KeptDataRoot $root
            }
        }
    }
    if ($smokePassed -and (& $wants 'rest')) {
        Invoke-Step 'rest' {
            $folder = New-Folder (Join-Path $run 'rest')
            $rest = Wait-MachineAtRest -ExcludeTreeOf $PID -MaxWaitSec $MaxRestWaitSec
            Save-Json $rest (Join-Path $folder 'rest.json')
            if (-not $rest.atRest) { return "skipped: $($rest.reason)" }

            $startSelfCheck = {
                param([string]$App, [string]$Only, [string]$OutputFolder, [string]$TextFile, [int]$TimeoutSeconds, [string]$DataRoot)
                $arguments = @('-NoProfile', '-File', $selfCheck, '-App', $App, '-Configuration', $Configuration, '-Only', $Only, '-OutputFolder', $OutputFolder, '-TimeoutSeconds', $TimeoutSeconds, '-DataRoot', $DataRoot)
                if ($App -eq 'browser') { $arguments += @('-Capture', 'render') }
                $started = Start-Process -FilePath 'pwsh' -ArgumentList $arguments -RedirectStandardOutput $TextFile -RedirectStandardError ($TextFile + '.err') -WindowStyle Hidden -PassThru
                $null = $started.Handle
                $started
            }
            $tempBase = [IO.Path]::GetFullPath((Join-Path ([IO.Path]::GetTempPath()) 'deckle-self-check'))
            $null = New-Item -ItemType Directory -Force -Path $tempBase
            $root = Join-Path $tempBase ('rest-' + [guid]::NewGuid().ToString('N').Substring(0, 12))
            $mailRoot = Join-Path $tempBase ('rest-mail-' + [guid]::NewGuid().ToString('N').Substring(0, 12))
            $null = New-Item -ItemType Directory -Path $root, $mailRoot
            $walk = Join-Path $folder 'walk'
            $mailOut = Join-Path $folder 'mail'
            try {
                $proc = & $startSelfCheck 'browser' 'browser/rest' $walk (Join-Path $folder 'self-check.txt') 1800 $root
                $windows = @(Watch-RestWindows -WalkFolder $walk -ReadTree { Get-RestTreeSample -OutputFolder $walk -DataRoot $root } `
                        -ReadMachine { @(Read-JsonLines (Join-Path $run 'machine.jsonl')) } -HasExited { $proc.HasExited } `
                        -OnWindow { param($w) Add-Content -LiteralPath (Join-Path $folder 'windows-live.jsonl') -Value ($w | ConvertTo-Json -Compress -Depth 6) -Encoding utf8 })
                $proc.WaitForExit()
                $exitCode = $proc.ExitCode
                $text = if (Test-Path -LiteralPath (Join-Path $folder 'self-check.txt')) { Get-Content -LiteralPath (Join-Path $folder 'self-check.txt') -Raw } else { '' }
                $voidReason = Get-SelfCheckVoid $text
                $logPath = Join-Path $root 'diagnostics\browser\log.jsonl'
                if (Test-Path -LiteralPath $logPath) { Copy-Item -LiteralPath $logPath -Destination (Join-Path $folder 'log.jsonl') -Force }
                else { Set-Content -LiteralPath (Join-Path $folder 'log-missing.txt') -Value "no log at '$logPath'" -Encoding utf8 }
                $null = Wait-NoLaunchLeftovers -DataRoot $root -OutputBase $walk -MaxWaitSec 30
                $runReasons = @()
                if ($voidReason) { $runReasons += "the self-check is void: $voidReason" }
                elseif ($exitCode -ne 0) { $runReasons += "the rest target ended with exit code $exitCode" }
                $mailReasons = @()
                $mailProc = & $startSelfCheck 'mail' 'mail/rest' $mailOut (Join-Path $folder 'mail-self-check.txt') 180 $mailRoot
                $mailBytes = @(Watch-MailRest -OutputFolder $mailOut `
                        -FindProcess { $rows = @(Get-CimInstance -ClassName Win32_Process -Filter "Name = 'DeckleMail.exe'" -Property ProcessId, CommandLine); $mine = @($rows | Where-Object { ([string]$_.CommandLine).IndexOf($mailOut, [StringComparison]::OrdinalIgnoreCase) -ge 0 } | Select-Object -First 1); if ($mine.Count -gt 0) { [int]$mine[0].ProcessId } else { $null } } `
                        -ReadWorkingSet { param($id) Get-PrivateWorkingSet -ProcessId $id } -HasExited { $mailProc.HasExited })
                $mailProc.WaitForExit()
                $mailText = if (Test-Path -LiteralPath (Join-Path $folder 'mail-self-check.txt')) { Get-Content -LiteralPath (Join-Path $folder 'mail-self-check.txt') -Raw } else { '' }
                if (Get-SelfCheckVoid $mailText) { $mailReasons += "the Mail self-check is void: $(Get-SelfCheckVoid $mailText)" }
                elseif ($mailProc.ExitCode -ne 0) { $mailReasons += "the Mail rest target ended with exit code $($mailProc.ExitCode)" }
                $evidence = Save-RestEvidence -Folder $folder -Windows $windows -CycleLines @(Read-JsonLines (Join-Path $walk 'd3.6.jsonl')) -MachineSamples @(Read-JsonLines (Join-Path $run 'machine.jsonl')) `
                    -MailBytes $mailBytes -Rest $rest -RunReasons $runReasons -MailReasons $mailReasons
                $m = $evidence.measures
                $line = "d3.1 $(if ($m.d31.void -or $runReasons.Count -gt 0) { 'void' } else { "worst $($m.d31.worst) % of one core" }), d3.3 $(if ($evidence.d33.void) { 'void' } else { "worst $($evidence.d33.worst) %" }), d3.6 $(if ($evidence.d36.void -or $runReasons.Count -gt 0) { 'void' } else { "worst $($evidence.d36.worst) %" }), d3.10 $(if ($m.d310.void -or $runReasons.Count -gt 0) { 'void' } else { "worst $($m.d310.worst) %" }); $($m.made) windows made, $($m.thrown) thrown away"
                if ($runReasons.Count -gt 0) { return "failed: $($runReasons -join '; '); $line" }
                return "rested: $line"
            }
            finally {
                $null = Wait-NoLaunchLeftovers -DataRoot $root -OutputBase $walk -MaxWaitSec 30
                Remove-KeptDataRoot $root
                Remove-KeptDataRoot $mailRoot
            }
        }
    }
    if ($smokePassed -and (& $wants 'tests')) {
        Invoke-Step 'tests' {
            $folder = New-Folder (Join-Path $run 'tests')
            $classes = @($TestClasses.Values | ForEach-Object { $_ })
            $filter = ($classes | ForEach-Object { "FullyQualifiedName~$_" }) -join '|'
            $arguments = @('-NoProfile', '-File', (Join-Path $RepoRoot 'scripts\build-locked.ps1'), '-Test', '-Project', (Join-Path $RepoRoot $TestProject),
                '-Configuration', $Configuration, '--filter', $filter, '--logger', 'trx;LogFileName=browser-tests.trx', '--results-directory', $folder)
            $clock = [Diagnostics.Stopwatch]::StartNew()
            $lines = @(& pwsh @arguments 2>&1 | ForEach-Object { "$_" })
            $code = $LASTEXITCODE
            $clock.Stop()
            Set-Content -LiteralPath (Join-Path $folder 'dotnet.txt') -Value ($lines -join "`n") -Encoding utf8
            $trx = Join-Path $folder 'browser-tests.trx'
            $summary = [ordered]@{ exitCode = $code; seconds = [math]::Round($clock.Elapsed.TotalSeconds, 2); filter = $filter; trx = (Test-Path -LiteralPath $trx); classes = [ordered]@{} }
            if (Test-Path -LiteralPath $trx) {
                $counts = Get-TrxClassCounts -Path $trx -Classes $classes
                foreach ($rule in $TestClasses.Keys) {
                    foreach ($c in $TestClasses[$rule]) {
                        $n = $counts[$c]
                        $summary.classes[$c] = [ordered]@{ rule = $rule; passed = $n.passed; failed = $n.failed; skipped = $n.skipped; failedTests = @($n.failedTests) }
                    }
                }
            }
            Save-Json $summary (Join-Path $folder 'tests.json')
            if (-not (Test-Path -LiteralPath $trx)) { return "failed: no TRX written (dotnet exit code $code)" }
            $failed = ($summary.classes.Values | ForEach-Object { $_.failed } | Measure-Object -Sum).Sum
            $passed = ($summary.classes.Values | ForEach-Object { $_.passed } | Measure-Object -Sum).Sum
            return "tested: $passed passed, $failed failed in $($classes -join ', ')"
        }
    }

    if ($smokePassed -and (& $wants 'scan')) {
        Invoke-Step 'scan' {
            $folder = New-Folder (Join-Path $run 'scan')
            & pwsh -NoProfile -File (Join-Path $PSScriptRoot 'browser-test-names-scan.ps1') -Root $RepoRoot -OutFile (Join-Path $folder 'scan.json') 2>&1 | Out-Null
            if ($LASTEXITCODE -ne 0) { return "failed: the scan exited with $LASTEXITCODE" }
            $scan = Get-Content -LiteralPath (Join-Path $folder 'scan.json') -Raw | ConvertFrom-Json
            return "scanned: $(@($scan.hits).Count) hit(s), holds $($scan.holds)"
        }
    }
    if ($smokePassed -and (& $wants 'd4.1')) {
        Invoke-Step 'd4.1' {
            $folder = New-Folder (Join-Path $run 'd4.1')
            $tabs = Join-Path $run 'walks\captures\browser-tabs-xaml.png'
            if (-not (Test-Path -LiteralPath $tabs)) { throw 'the tabs render of step walks is missing (that step did not run, or rendered nothing)' }
            $zen = @(Get-ChildItem -LiteralPath $ZenCaptures -Filter 'zen-*.png' -File)
            if ($zen.Count -ne 3) { throw "expected the three zen-*.png in $ZenCaptures, found $($zen.Count)" }

            $media = Join-Path $run 'walks\captures\browser-media-xaml.png'
            if (-not (Test-Path -LiteralPath $media)) { throw 'the media render of step walks is missing (that step did not run, or rendered nothing)' }

            $inputFolder = New-Folder (Join-Path $folder 'input')
            Copy-Item -LiteralPath $RubricPath -Destination (Join-Path $inputFolder 'rubric.md')
            $row = Get-StoryRow -RubricText (Get-Content -LiteralPath $RubricPath -Raw) -Id 'U5'
            Set-Content -LiteralPath (Join-Path $inputFolder 'story.md') -Value (New-StoryText -Row $row) -Encoding utf8 -NoNewline
            Copy-Item -LiteralPath $tabs -Destination (Join-Path $inputFolder 'deckle-tabs.png')
            Copy-Item -LiteralPath $media -Destination (Join-Path $inputFolder 'deckle-media.png')
            foreach ($z in $zen) { Copy-Item -LiteralPath $z.FullName -Destination (Join-Path $inputFolder $z.Name) }
            Set-Content -LiteralPath (Join-Path $inputFolder 'captures.md') -Value (New-CapturesText -ZenFileNames @($zen.Name)) -Encoding utf8 -NoNewline
            return 'inputs ready'
        }
    }
}
finally {
    if ($sampler) { Stop-MachineSampler -Job $sampler }
    $record.endedUtc = & $stamp
    Save-Record
}
Write-Host "browser-line: run folder $run"
if (-not $smokePassed) { exit 1 }
exit 0
