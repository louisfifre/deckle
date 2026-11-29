<#
.SYNOPSIS
    Install Deckle Browser
.DESCRIPTION
    Copy the Release build of Deckle Browser already made in this checkout to
    a folder of the user's programs, and write its Start menu shortcut, named
    Deckle Browser with the browser's icon. No build happens here. Run it again
    after a new Release build to replace the installed copy; a browser running
    from that copy is never stopped, and the script refuses until it is closed.
.NOTES
    section: Run
    order: 135
    action: Install Browser | | Copy the Release build of Deckle Browser to your programs and add it to the Start menu.
#>

# Why this place: %LOCALAPPDATA%\Programs is the per-user install root that
# Windows documents and that Deckle's own installer already uses
# (src/Deckle.Install/InstallPaths.cs: "Deckle", "Deckle Providers"). No
# build, no clean and no git command writes there, so the shortcut's target
# stays put while a checkout is rebuilt. The browser's data root follows its
# app identity under %LOCALAPPDATA%, never the exe's folder, so moving the exe
# keeps the person's profile.
#
# Why no build: copying only reads the build output, so it works while a
# browser runs from the checkout, and a build stays the gesture that
# build-run.ps1 and build-locked.ps1 already own.

[CmdletBinding()]
param(
    # The checkout whose Release build is installed. This checkout by default.
    [string]$Target,
    # The folder the browser is copied to.
    [string]$Root = (Join-Path $env:LOCALAPPDATA 'Programs\Deckle Browser'),
    # The folder the shortcut is written to: the user's Start menu Programs.
    [string]$StartMenu = [Environment]::GetFolderPath('Programs')
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'lib\action-summary.ps1')

$WorkflowOutput = New-WorkflowOutput -Category 'install'
$Workflow = 'Install Browser'
$ExeName = 'DeckleBrowser.exe'
$ShortcutName = 'Deckle Browser'
$RepoRoot = $null
$Version = $null

trap {
    Write-ActionSummary -Workflow $Workflow -Result Failed `
        -Sentence 'Deckle Browser was not installed; the copy and the shortcut already in place are unchanged.' `
        -Details ([ordered]@{ Worktree = $RepoRoot; Root = $Root; StartMenu = $StartMenu; Error = $_.Exception.Message })
    throw $_
}

$RepoRoot = if ($Target) { (Get-Item -LiteralPath $Target).FullName } else { Split-Path -Parent $PSScriptRoot }
$build = Join-Path $RepoRoot 'artifacts\bin\Deckle.Browser.App\release'
$builtExe = Join-Path $build $ExeName
if (-not (Test-Path -LiteralPath $builtExe)) {
    throw "No Release build of $ExeName under $build. Build it first: scripts/build-run.ps1 -App browser -Configuration Release -NoRun"
}
$Version = (Get-Item -LiteralPath $builtExe).VersionInfo.ProductVersion

$installedExe = Join-Path $Root $ExeName
# /MIR deletes what the source does not hold: never aim it at a folder that is
# not already this browser's.
if ((Test-Path -LiteralPath $Root) -and -not (Test-Path -LiteralPath $installedExe) -and
    @(Get-ChildItem -LiteralPath $Root -Force).Count -gt 0) {
    throw "$Root already holds files that are not Deckle Browser's; nothing was copied. Choose an empty folder with -Root."
}

# A running browser holds its files open; it is the person's, so it is never stopped.
$rootPrefix = [IO.Path]::GetFullPath($Root).TrimEnd('\') + '\'
$running = @(Get-Process -Name ([IO.Path]::GetFileNameWithoutExtension($ExeName)) -ErrorAction SilentlyContinue |
    Where-Object { $_.Path -and $_.Path.StartsWith($rootPrefix, [StringComparison]::OrdinalIgnoreCase) })
if ($running.Count -gt 0) {
    throw "Deckle Browser runs from $Root (PID $($running.Id -join ', ')). Close it, then run this again."
}

Write-WorkflowStep -Output $WorkflowOutput -Message "Copy $build to $Root"
& robocopy $build $Root /MIR /NFL /NDL /NJH /NJS /NP | Out-Null
if ($LASTEXITCODE -ge 8) { throw "robocopy failed copying $build (exit code $LASTEXITCODE)." }

Write-WorkflowStep -Output $WorkflowOutput -Message "Write the shortcut in $StartMenu"
New-Item -ItemType Directory -Force -Path $StartMenu | Out-Null
$shortcutPath = Join-Path $StartMenu "$ShortcutName.lnk"
$shortcut = (New-Object -ComObject WScript.Shell).CreateShortcut($shortcutPath)
$shortcut.TargetPath = $installedExe
$shortcut.WorkingDirectory = $Root
$shortcut.IconLocation = "$installedExe,0"
$shortcut.Description = $ShortcutName
$shortcut.Save()

Write-ActionSummary -Workflow $Workflow -Result Success `
    -Sentence 'Deckle Browser is installed and opens from the Start menu.' `
    -Details ([ordered]@{ Worktree = $RepoRoot; Version = $Version; Executable = $installedExe; Shortcut = $shortcutPath })
