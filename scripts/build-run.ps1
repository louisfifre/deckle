<#
.SYNOPSIS
    Build the app
.DESCRIPTION
    Build Deckle for the chosen configuration (x64) and, unless told not to,
    launch the fresh build. The build-only variant never stops the running
    instance: when it runs from this build's output directory the build is
    refused before compiling.
    -App mail, folders, movies, projects or browser builds and starts DeckleMail.exe,
    DeckleFolders.exe, DeckleMovies.exe, DeckleProjects.exe or DeckleBrowser.exe instead: separate apps with their
    own resident mutex and data root, so the running Deckle is never stopped
    nor touched (only a previous instance of the same small app is replaced).
.NOTES
    section: Run
    order: 120
    action: Build & run |
    action: Build (no run) | -NoRun
    action: Build & run Mail | -App mail
    action: Build & run Folders | -App folders
    action: Build & run Movies | -App movies
    action: Build & run Projects | -App projects
    action: Build & run Browser | -App browser
#>

[CmdletBinding()]
param(
    [string]$App = 'deckle',
    [switch]$NoRun,
    [switch]$Wait,
    [ValidateSet('Release','Debug')]
    [string]$Configuration = 'Release',
    [string]$Target,
    [switch]$NoAutoRestart,
    [switch]$HudZOrderSelfTest
)

$ErrorActionPreference = 'Stop'
if ($App -notin 'deckle', 'mail', 'folders', 'movies', 'projects', 'browser') { [Console]::Error.WriteLine("-App is deckle, mail, folders, movies, projects or browser, not '$App'."); exit 1 }
$ScriptDir  = $PSScriptRoot
$LibDir = Join-Path $ScriptDir 'lib'
. (Join-Path $LibDir 'action-summary.ps1')
. (Join-Path $LibDir 'deckle-process.ps1')
. (Join-Path $LibDir 'native-console.ps1')

$WorkflowOutput = New-WorkflowOutput -Category 'build'

$Workflow = if ($NoRun) { 'Build' } else { 'Build & run' }
$RepoRoot = $null
$ExePath = $null
$LaunchMode = if ($NoRun) { 'Skipped (-NoRun)' } else { 'Pending' }
$WaitResult = $null

trap {
    Write-ActionSummary `
        -Workflow $Workflow `
        -Result Failed `
        -Sentence "$Workflow failed before completion." `
        -Details ([ordered]@{
            Worktree      = $RepoRoot
            Configuration = "$Configuration x64"
            Executable    = $ExePath
            Launch        = $LaunchMode
            Error         = $_.Exception.Message
        })
    throw $_
}

if ($Target) {
    if (-not (Test-Path $Target)) { throw "Target not found: $Target" }
    $RepoRoot = (Get-Item $Target).FullName
} else {
    $RepoRoot = Split-Path -Parent $ScriptDir
}

Write-OutputText -Text "Repo: $RepoRoot" -Role Muted

$AppProject  = @{ deckle = 'Deckle.App'; mail = 'Deckle.Mail.App'; folders = 'Deckle.Folders.App'; movies = 'Deckle.Movies.App'; projects = 'Deckle.Projects.App'; browser = 'Deckle.Browser.App' }[$App]
$ExeName     = @{ deckle = 'Deckle.exe'; mail = 'DeckleMail.exe'; folders = 'DeckleFolders.exe'; movies = 'DeckleMovies.exe'; projects = 'DeckleProjects.exe'; browser = 'DeckleBrowser.exe' }[$App]
$ProcessName = [System.IO.Path]::GetFileNameWithoutExtension($ExeName)
$ProjectDir = Join-Path $RepoRoot "src\$AppProject"
$Csproj     = Join-Path $ProjectDir "$AppProject.csproj"

if (-not (Test-Path $Csproj)) { throw "csproj not found at $Csproj — is '$RepoRoot' a Deckle repo?" }

$AppArtifactsBin = Join-Path $RepoRoot "artifacts\bin\$AppProject"
$PivotPrefix     = $Configuration.ToLowerInvariant()

if ($NoRun) {
    $OutputDir = Join-Path $AppArtifactsBin $PivotPrefix
    Write-WorkflowStep -Output $WorkflowOutput -Message 'Check running Deckle instance'
    $locking = Get-DeckleProcessInDirectory -Directory $OutputDir -ProcessName $ProcessName
    if ($locking.Count -gt 0) {
        $pids = ($locking | ForEach-Object { $_.Id }) -join ', '
        throw "Deckle PID $pids is running from $OutputDir, the directory this $Configuration build writes to, and -NoRun never stops it. Build Debug (separate output directory), build from another worktree, or drop -NoRun to replace the running instance with the fresh build."
    }
    Write-WorkflowMessage -Output $WorkflowOutput -Message "No running Deckle.exe in $OutputDir; any running instance is left untouched" -Role Muted
} else {
    Write-WorkflowStep -Output $WorkflowOutput -Message "Stop running $ProcessName instance"
    Stop-DeckleProcess -ProcessName $ProcessName -WriteEvent {
        param([string]$Role, [string]$Message)
        Write-WorkflowMessage -Output $WorkflowOutput -Message $Message -Role $Role
    }
}

# The .NET CLI applies its default node count after Directory.Build.rsp, so /m:4 must be passed explicitly
Write-WorkflowStep -Output $WorkflowOutput -Message "dotnet build ($Configuration x64)"
$buildExitCode = Invoke-CapturedProcess -FilePath 'dotnet' -ArgumentList @(
    'build', $Csproj, "-c:$Configuration", '-p:Platform=x64', '-v:m', '-nologo',
    '/m:4'
)
if ($buildExitCode -ne 0) { throw "dotnet build failed (code $buildExitCode)" }
Write-WorkflowResult -Output $WorkflowOutput -Message 'Build succeeded'

if ($NoRun) {
    Write-WorkflowStep -Output $WorkflowOutput -Message 'Done'
    Write-WorkflowMessage -Output $WorkflowOutput -Message 'Launch skipped because -NoRun was set'
    Write-ActionSummary `
        -Workflow $Workflow `
        -Result Success `
        -Sentence "Deckle was built in $Configuration x64; launch was skipped and the running instance was left untouched." `
        -Details ([ordered]@{
            Worktree           = $RepoRoot
            Configuration      = "$Configuration x64"
            Executable         = 'Not resolved (-NoRun)'
            Launch             = $LaunchMode
            'Running instance' = 'Left untouched'
        })
    return
}

Write-WorkflowStep -Output $WorkflowOutput -Message 'Resolve built executable'
$ExeCandidates = Get-ChildItem -Path $AppArtifactsBin -Recurse -Filter $ExeName -ErrorAction SilentlyContinue |
    Where-Object { $_.Directory.Name -like "$PivotPrefix*" } |
    Sort-Object LastWriteTime -Descending
if (-not $ExeCandidates) { throw "Exe not found under $AppArtifactsBin (expected artifacts\bin\$AppProject\$PivotPrefix\$ExeName)" }
$ExePath = $ExeCandidates[0].FullName
Write-WorkflowMessage -Output $WorkflowOutput -Message $ExePath

function Start-DeckleViaShell {
    param(
        [Parameter(Mandatory=$true)][string]$FilePath,
        [string[]]$DeckleArgs = @()
    )

    $psi = [System.Diagnostics.ProcessStartInfo]::new()
    $psi.FileName = $FilePath
    $psi.UseShellExecute = $true
    $psi.WorkingDirectory = Split-Path -Parent $FilePath
    $psi.Arguments = ($DeckleArgs -join ' ')
    [System.Diagnostics.Process]::Start($psi) | Out-Null
}

$launchArgs = @()
if ($App -ne 'deckle') {
    $launchArgs = @()
} elseif ($HudZOrderSelfTest) {
    $launchArgs = @('--post-build-hud-zorder-selftest')
} elseif ($NoAutoRestart) {
    $launchArgs = @()
} else {
    $launchArgs = @('--post-build')
}

Write-WorkflowStep -Output $WorkflowOutput -Message 'Launch Deckle'
Start-DeckleViaShell -FilePath $ExePath -DeckleArgs $launchArgs
if ($launchArgs.Count) {
    Write-WorkflowResult -Output $WorkflowOutput -Message ("Started with args: {0}" -f ($launchArgs -join ' '))
    $LaunchMode = "Started with args: $($launchArgs -join ' ')"
} else {
    Write-WorkflowResult -Output $WorkflowOutput -Message 'Started without post-build restart args'
    $LaunchMode = 'Started without post-build restart args'
}

if ($Wait) {
    $deadline = (Get-Date).AddSeconds(5)
    do {
        Start-Sleep -Milliseconds 100
        $proc = Get-Process -Name $ProcessName -ErrorAction SilentlyContinue | Select-Object -First 1
    } while (-not $proc -and (Get-Date) -lt $deadline)
    if ($proc) {
        Write-WorkflowStep -Output $WorkflowOutput -Message "Wait for Deckle PID $($proc.Id)"
        $proc.WaitForExit()
        Write-WorkflowMessage -Output $WorkflowOutput -Message "Deckle exited with code $($proc.ExitCode)"
        $WaitResult = "Deckle PID $($proc.Id) exited with code $($proc.ExitCode)"
    } else {
        Write-WorkflowMessage -Output $WorkflowOutput -Message 'Deckle process did not appear within 5 seconds' -Role Warning
        $WaitResult = 'Deckle process did not appear within 5 seconds'
    }
}

Write-ActionSummary `
    -Workflow $Workflow `
    -Result Success `
    -Sentence "Deckle was built in $Configuration x64 and launched from this worktree." `
    -Details ([ordered]@{
        Worktree      = $RepoRoot
        Configuration = "$Configuration x64"
        Executable    = $ExePath
        Launch        = $LaunchMode
        Wait          = $WaitResult
    })
