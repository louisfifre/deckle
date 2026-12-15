<#
.SYNOPSIS
    Self-check the built app
.DESCRIPTION
    Runs a built app of the suite once in its self-check mode and judges its
    report. Takes the already-built executable of this checkout (it never
    builds), runs it with --self-check on a fresh data root of its own, waits
    for it, and reads the report.json it writes. By default the app is the
    published Deckle: it opens its Settings window, walks every page, opens the
    Log window and the small Transcribe and rewrite and Paste to folder
    windows, probes the microphone once and exits (see
    src/Deckle.App/App.SelfCheck.cs for what it composes and why). With -App
    mail, folders, movies, projects or browser the run is the separate app's own walk
    (DeckleMail.exe, DeckleFolders.exe, DeckleMovies.exe, DeckleProjects.exe, DeckleBrowser.exe), which the
    published Deckle no longer holds.

    It runs beside the maintainer's resident Deckle: it takes no mutex of the
    resident app, composes no hook, no hotkey, no tray icon and no engine, and it
    never reads the maintainer's data root. The script prints the process ids of
    the other processes of the same app before and after, so a run that touched
    a resident instance would show. One self-check runs at a time on the machine: a
    second one waits for the first to end.

    A run fails when the app exits with anything but 0 or 1 (a crash exit code
    such as 0xC00000FD, a stack overflow, is named), when it times out, when no
    report was written, or when the report says "failed". A run whose report
    says "void" holds a value that cannot be true (the system's capture of a
    window is one colour over its interior): it is neither passed nor failed,
    and its last line is "self-check: VOID": the app could not see its
    windows, as when the screen is off or the session is locked, and the
    merge gate reports it as not measured. While the app walks, the run asks
    the system to keep the screen on. Exit code of this script: 0
    passed, 1 failed or void (the last line tells which).
.PARAMETER App
    Which app of the suite: deckle (the published Deckle, the default), mail
    (DeckleMail.exe), folders (DeckleFolders.exe), movies (DeckleMovies.exe),
    projects (DeckleProjects.exe) or browser (DeckleBrowser.exe). Each has its own data
    root, so the fresh root of the run isolates all six alike.
.PARAMETER Only
    Check one thing instead of everything: a window (for the published Deckle
    settings, log, transcribe-rewrite, paste-to-folder; for -App folders,
    folders; for -App movies, movies; for -App mail, mail; for -App projects, projects; for -App browser, browser) or one view
    of Settings, Deckle Folders, Projects or a small window's states, named
    as its image is in a full run: settings/general,
    folders/photos-gallery, projects/p3, paste-to-folder/full (its states:
    empty, list, failed, full). A Folders or
    Projects view is a state reached from the ones before it, so the walk is
    played up to it without pictures and stops there. The other windows and the microphone probe are left out, and
    "passed" then speaks of that target alone. A target that names nothing
    fails the run, with the names it could have been. One target is on
    demand only, never part of a full run: tray-menu opens the tray menu on
    the real desktop, with the foreground, and measures where it lands; the
    run then does not fail on its windows being seen or focused.
.PARAMETER Capture
    How the windows are photographed: system (the default), the pixels the
    system composed for each window (Windows.Graphics.Capture), or render, the
    framework's own render of each window's content. A run that reads no
    system-composed pixels need not depend on the system's composition of a
    window nobody sees, which came back one white colour on 28 November;
    the system capture is then judged void, never passed. Only the Browser app
    reads the mode so far.
.PARAMETER Configuration
    Which build to run. Debug by default, as the repository builds.
.PARAMETER Target
    The checkout whose build is run. The checkout this script lives in by default.
.PARAMETER TimeoutSeconds
    How long the app may take. The walk is a few seconds per dozen pages; the
    default leaves room for a cold start. The whole walk of the published
    Deckle took 160 to 180 s while it still held Deckle Projects (2026-11-15,
    161 pages, its sample projects reading git and their script menus), so
    180 s no longer left that room.
.PARAMETER OutputFolder
    Where report.json and the captures go. A new folder under the temp folder by
    default; it is kept, the report and the images are the output.
.PARAMETER LinkModels
    Link the maintainer's models\ folder into the fresh root, so the
    Dictation pages render in their provisioned state. Off by default: the run is
    then the same on every machine, and a page that deletes a model cannot reach
    the maintainer's. A junction cannot be read-only, so this stays opt-in; the
    app never writes there in this mode, but nothing enforces it.
.PARAMETER KeepData
    Keep the fresh data root after the run (it holds the run's log.jsonl).
.NOTES
    section: Run
    order: 125
    action: Self-check |
    action: Self-check Mail | -App mail
    action: Self-check Folders | -App folders
    action: Self-check Movies | -App movies
    action: Self-check Projects | -App projects
    action: Self-check Browser | -App browser
#>

[CmdletBinding()]
param(
    # deckle, mail, folders, movies or projects; checked below, not a [ValidateSet]: the script's one
    # enumerated parameter is Configuration, which the launcher reads as its variant.
    [string]$App = 'deckle',
    [string]$Only,
    # system or render; checked below like App, for the same reason.
    [string]$Capture = 'system',
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Debug',
    [string]$Target,
    [ValidateRange(10, 1800)]
    [int]$TimeoutSeconds = 300,
    [string]$OutputFolder,
    [switch]$LinkModels,
    [switch]$KeepData,
    [string]$DataRoot
)

$ErrorActionPreference = 'Stop'
if ($App -notin 'deckle', 'mail', 'folders', 'movies', 'projects', 'browser') { [Console]::Error.WriteLine("-App is deckle, mail, folders, movies, projects or browser, not '$App'."); exit 1 }
if ($Capture -notin 'system', 'render') { [Console]::Error.WriteLine("-Capture is system or render, not '$Capture'."); exit 1 }

$GivenDataRoot = $false
if ($DataRoot) {
    $tempRoot = [System.IO.Path]::GetFullPath((Join-Path ([System.IO.Path]::GetTempPath()) 'deckle-self-check')).TrimEnd('\') + '\'
    $given = $null
    try { $given = [System.IO.Path]::GetFullPath($DataRoot).TrimEnd('\') } catch { }
    if (-not $given -or -not (Test-Path -LiteralPath $given -PathType Container)) { [Console]::Error.WriteLine("-DataRoot must be an existing folder, '$DataRoot' is not."); exit 1 }
    if (-not ($given + '\').StartsWith($tempRoot, [StringComparison]::OrdinalIgnoreCase) -or ($given + '\').Length -le $tempRoot.Length) { [Console]::Error.WriteLine("-DataRoot must stand under $tempRoot, '$DataRoot' does not."); exit 1 }
    $DataRoot = $given
    $GivenDataRoot = $true
    $KeepData = [switch]$true
}

$RepoRoot = if ($Target) { (Resolve-Path -LiteralPath $Target).Path } else { Split-Path -Parent $PSScriptRoot }
# The six executables of the suite: project folder, executable name.
$apps = @{
    deckle   = @{ Project = 'Deckle.App'; Exe = 'Deckle.exe' }
    mail     = @{ Project = 'Deckle.Mail.App'; Exe = 'DeckleMail.exe' }
    folders  = @{ Project = 'Deckle.Folders.App'; Exe = 'DeckleFolders.exe' }
    movies   = @{ Project = 'Deckle.Movies.App'; Exe = 'DeckleMovies.exe' }
    projects = @{ Project = 'Deckle.Projects.App'; Exe = 'DeckleProjects.exe' }
    browser  = @{ Project = 'Deckle.Browser.App'; Exe = 'DeckleBrowser.exe' }
}
$AppProject = $apps[$App].Project
$ProcessName = [System.IO.Path]::GetFileNameWithoutExtension($apps[$App].Exe)
$ExePath = Join-Path $RepoRoot "artifacts\bin\$AppProject\$($Configuration.ToLowerInvariant())\$($apps[$App].Exe)"
if (-not (Test-Path -LiteralPath $ExePath)) {
    Write-Host "self-check: no built app at $ExePath. Build it first (scripts/build-locked.ps1 -Project src/$AppProject/$AppProject.csproj)." -ForegroundColor Red
    exit 1
}

# A run folder of its own, so two runs never share a log or a report. The
# process id tells apart two runs started in the same second, which the queue
# below makes ordinary.
$RunName = "$(Get-Date -Format 'yyyy-MM-dd_HH-mm-ss')_$PID"
$RunRoot = Join-Path ([System.IO.Path]::GetTempPath()) "deckle-self-check\$RunName"
if (-not $GivenDataRoot) { $DataRoot = Join-Path $RunRoot 'data' }
if (-not $OutputFolder) { $OutputFolder = Join-Path $RunRoot 'out' }
New-Item -ItemType Directory -Force -Path $DataRoot, $OutputFolder | Out-Null

# What the fresh root needs: nothing. The mode never opens the first-run wizard,
# and with no module choice on disk every module counts as present, so every
# settings page is registered, which is what the walk must see. The app writes
# the one setting it needs (Developer mode) in its own root. Nothing is copied
# from the maintainer's root: Anytype data, telemetry, the personal dictionary
# and secrets.dat stay where they are.
if ($LinkModels) {
    $source = Join-Path (Join-Path $env:LOCALAPPDATA 'Deckle') 'models'
    if (Test-Path -LiteralPath $source) {
        New-Item -ItemType Junction -Path (Join-Path $DataRoot 'models') -Target $source | Out-Null
    }
}

function Get-OtherDeckleIds([int]$Except) {
    @(Get-Process -Name $ProcessName -ErrorAction SilentlyContinue | Where-Object { $_.Id -ne $Except } | ForEach-Object { $_.Id } | Sort-Object)
}

# DECKLE_DATA_ROOT goes to the child's environment only: this process, and the
# shell that called it, keep theirs.
$psi = [System.Diagnostics.ProcessStartInfo]::new($ExePath)
$psi.UseShellExecute = $false
$psi.WorkingDirectory = Split-Path -Parent $ExePath
$psi.ArgumentList.Add('--self-check')
$psi.ArgumentList.Add($OutputFolder)
if ($Only) {
    $psi.ArgumentList.Add('--only')
    $psi.ArgumentList.Add($Only)
}
if ($Capture -eq 'render') {
    $psi.ArgumentList.Add('--capture')
    $psi.ArgumentList.Add('render')
}
$psi.Environment['DECKLE_DATA_ROOT'] = $DataRoot

Write-Host "self-check: $ExePath"
Write-Host "self-check: data root $DataRoot"
# The guard: the run must never be seen nor take the focus. While the app runs,
# this script samples every 20 ms which window has the foreground and where the
# app's visible windows stand. A foreground window owned by the app, or a window
# rectangle that touches a monitor, is a failure whatever the report says.
Add-Type -AssemblyName System.Windows.Forms
Add-Type -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
public static class DeckleSelfCheckGuard
{
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int left, top, right, bottom; }
    delegate bool EnumProc(IntPtr hwnd, IntPtr lParam);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc proc, IntPtr lParam);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);
    [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint flags);

    // Asks the system to keep the display on (ES_CONTINUOUS | ES_DISPLAY_REQUIRED)
    // or lets it go (ES_CONTINUOUS alone). Held by this thread until released or
    // until the process ends.
    public static void KeepDisplayOn(bool on) { SetThreadExecutionState(on ? 0x80000002u : 0x80000000u); }

    public static long Foreground() { return GetForegroundWindow().ToInt64(); }

    public static uint ForegroundPid()
    {
        uint pid; GetWindowThreadProcessId(GetForegroundWindow(), out pid); return pid;
    }

    // Visible top-level windows of a process: "hwnd:left,top,right,bottom".
    public static List<string> VisibleWindows(uint ownerPid)
    {
        var found = new List<string>();
        EnumWindows((hwnd, l) =>
        {
            uint pid; GetWindowThreadProcessId(hwnd, out pid);
            RECT r;
            if (pid == ownerPid && IsWindowVisible(hwnd) && GetWindowRect(hwnd, out r)
                && r.right > r.left && r.bottom > r.top)
                found.Add(hwnd.ToInt64() + ":" + r.left + "," + r.top + "," + r.right + "," + r.bottom);
            return true;
        }, IntPtr.Zero);
        return found;
    }
}
'@

$monitors = @([System.Windows.Forms.Screen]::AllScreens | ForEach-Object { $_.Bounds })
$guardViolations = [System.Collections.Generic.List[string]]::new()
$foregroundSeen = [System.Collections.Generic.HashSet[long]]::new()
$windowsSeen = 0

# One self-check at a time on this machine, whatever the session or the
# worktree. The run compares the other Deckle processes before and after, so
# that a run which touched the resident app shows: a second self-check starting
# or ending in between is one more Deckle process, and failed that comparison
# for a run that had touched nothing (2026-11-12, two sessions checking at
# once). The runs queue behind one named mutex, as the builds do in
# build-locked.ps1, and for the same reason a mutex: a killed run abandons it
# and the next one takes it over. The wait is not counted in -TimeoutSeconds,
# which times the app alone. A worktree still on an older copy of this script
# does not queue, and can still fail a run here.
$queue = [System.Threading.Mutex]::new($false, 'Global\Deckle.SelfCheck')
$queueHeld = $false
try {
    while (-not $queueHeld) {
        try {
            $queueHeld = $queue.WaitOne([TimeSpan]::FromSeconds(30))
        } catch [System.Threading.AbandonedMutexException] {
            $queueHeld = $true
        }
        if (-not $queueHeld) {
            Write-Host 'self-check: another self-check is running, waiting...' -ForegroundColor DarkGray
        }
    }

    $Before = Get-OtherDeckleIds -Except 0
    $foregroundBefore = [DeckleSelfCheckGuard]::Foreground()
    [void]$foregroundSeen.Add($foregroundBefore)

    # A screen that turns off during the walk blanks every system capture
    # (2026-11-30): the run asks the system to keep it on while the app walks,
    # and lets it go after. It cannot be relied on to turn on a screen that is
    # already off, so a blank run is still judged void.
    [DeckleSelfCheckGuard]::KeepDisplayOn($true)
    $process = [System.Diagnostics.Process]::Start($psi)
    $deadline = [DateTime]::UtcNow.AddSeconds($TimeoutSeconds)
    while (-not $process.HasExited -and [DateTime]::UtcNow -lt $deadline) {
        [void]$foregroundSeen.Add([DeckleSelfCheckGuard]::Foreground())
        if ([DeckleSelfCheckGuard]::ForegroundPid() -eq [uint32]$process.Id) {
            $guardViolations.Add('a window of the self-check had the foreground')
        }
        foreach ($entry in [DeckleSelfCheckGuard]::VisibleWindows([uint32]$process.Id)) {
            $windowsSeen++
            $rect = ($entry -split ':')[1] -split ','
            $l = [int]$rect[0]; $t = [int]$rect[1]; $r = [int]$rect[2]; $b = [int]$rect[3]
            foreach ($m in $monitors) {
                if ($l -lt $m.Right -and $r -gt $m.Left -and $t -lt $m.Bottom -and $b -gt $m.Top) {
                    $guardViolations.Add("a self-check window ($l,$t,$r,$b) touched the monitor at $($m.Left),$($m.Top),$($m.Right),$($m.Bottom)")
                }
            }
        }
        Start-Sleep -Milliseconds 20
    }
    $foregroundAfter = [DeckleSelfCheckGuard]::Foreground()
    [void]$foregroundSeen.Add($foregroundAfter)
    $timedOut = -not $process.HasExited
    if ($timedOut) {
        # The tree: a hung app may have started helpers.
        try { $process.Kill($true) } catch { }
    }
    # Until the process is gone, so the next run in the queue does not count it.
    $process.WaitForExit(10000) | Out-Null
    $exitCode = if ($timedOut) { $null } else { $process.ExitCode }
    $childId = $process.Id

    $After = Get-OtherDeckleIds -Except $childId
} finally {
    [DeckleSelfCheckGuard]::KeepDisplayOn($false)
    if ($queueHeld) { $queue.ReleaseMutex() }
    $queue.Dispose()
}

# Known process-death codes, named so the summary says what happened.
$crashNames = @{
    'C00000FD' = 'stack overflow'
    'C0000005' = 'access violation'
    'C0000409' = 'fail fast / stack buffer overrun'
    'E0434352' = 'unhandled .NET exception'
    'C0000374' = 'heap corruption'
}

$failures = [System.Collections.Generic.List[string]]::new()
$warnings = [System.Collections.Generic.List[string]]::new()

if ($Only -ne 'tray-menu') {
    foreach ($violation in @($guardViolations | Select-Object -Unique)) {
        $failures.Add("seen or focused: $violation.")
    }
}

$ReportPath = Join-Path $OutputFolder 'report.json'
$report = $null
if (Test-Path -LiteralPath $ReportPath) {
    try { $report = Get-Content -LiteralPath $ReportPath -Raw | ConvertFrom-Json } catch { }
}

if ($timedOut) {
    $failures.Add("timeout: the app did not finish in $TimeoutSeconds s and was killed.")
}
elseif ($exitCode -eq 2) {
    $reason = if ($report -and $report.reason) { $report.reason } else { 'no reason in the report' }
    $failures.Add("refused: the app refused to run ($reason)")
}
elseif ($exitCode -ne 0 -and $exitCode -ne 1) {
    $hex = '{0:X8}' -f [uint32]($exitCode -band 0xFFFFFFFFL)
    $code = "0x$hex"
    $name = $crashNames[$hex]
    $failures.Add("crash: the app ended with exit code $code" + $(if ($name) { " ($name)" } else { '' }) + '.')
}

if (-not $report) {
    $failures.Add("no report: $ReportPath is missing or unreadable.")
}
else {
    if (-not $report.completed) {
        $failures.Add("the run did not complete; the last step it started: $($report.current)")
    }
    foreach ($f in @($report.failures)) { if ($f -and -not $failures.Contains($f)) { $failures.Add($f) } }
    foreach ($w in @($report.warnings)) { if ($w) { $warnings.Add($w) } }
    if ($exitCode -eq 0 -and $report.outcome -ne 'passed') {
        $failures.Add("the app exited 0 but its report says '$($report.outcome)'.")
    }
}

# With no resident Deckle both lists are empty, and Compare-Object refuses a
# null reference set: compare only when there is something to compare.
$Before = @($Before)
$After = @($After)
if ($Before.Count -ne $After.Count -or ($Before.Count -gt 0 -and (Compare-Object $Before $After))) {
    $failures.Add("the other Deckle processes changed during the run: before [$($Before -join ', ')], after [$($After -join ', ')].")
}

# Summary.
Write-Host ''
if ($report -and $report.only) {
    Write-Host "target: $($report.only) only; the other windows and the microphone were not checked"
}
if ($report -and $report.surfaces) {
    $loaded = @($report.surfaces | Where-Object { $_.loaded }).Count
    Write-Host ("pages and windows: {0} walked, {1} loaded" -f @($report.surfaces).Count, $loaded)
    foreach ($s in @($report.surfaces | Where-Object { -not $_.loaded })) {
        $name = if ($s.page) { "$($s.window)/$($s.page)" } else { $s.window }
        Write-Host "  NOT LOADED  $name" -ForegroundColor Red
    }
}
if ($report -and $report.microphone) {
    Write-Host ("microphone: {0} (stage {1}, {2})" -f $report.microphone.outcome, $report.microphone.stage, $report.microphone.error_name)
}
if ($report -and $report.version) { Write-Host "version: $($report.version) ($($report.build))" }
Write-Host ("foreground window: before 0x{0:X}, after 0x{1:X}, {2} distinct during the run; the app's visible windows were sampled {3} time(s)" -f $foregroundBefore, $foregroundAfter, $foregroundSeen.Count, $windowsSeen)
Write-Host "resident Deckle processes before: [$($Before -join ', ')]  after: [$($After -join ', ')]"
foreach ($w in $warnings) { Write-Host "warning: $w" -ForegroundColor Yellow }
foreach ($f in $failures) { Write-Host "FAILED: $f" -ForegroundColor Red }
Write-Host "report: $ReportPath"

if (-not $KeepData) {
    # A junction goes first so the removal never follows it into the maintainer's folders.
    foreach ($folder in 'native', 'models') {
        $link = Join-Path $DataRoot $folder
        if (Test-Path -LiteralPath $link) { (Get-Item -LiteralPath $link).Delete() }
    }
    # Held open for a moment by the app's last writes; a leftover temp folder is harmless.
    try { Remove-Item -LiteralPath $DataRoot -Recurse -Force -ErrorAction Stop } catch { }
}

if ($failures.Count -gt 0) {
    # Void is a verdict of the report: the app said it measured a value that
    # cannot be true. A crash or a timeout is failed whatever the report holds.
    if ($report -and $report.outcome -eq 'void' -and $exitCode -eq 1 -and -not $timedOut) {
        Write-Host 'self-check: VOID' -ForegroundColor Red
        exit 1
    }
    Write-Host 'self-check: FAILED' -ForegroundColor Red
    exit 1
}
Write-Host 'self-check: passed' -ForegroundColor Green
exit 0
