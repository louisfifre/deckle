# The installed copies of the suite's small apps, written by
# scripts/deploy-prod.ps1 beside the prod copy of Deckle and in its layout
# (src/Deckle.App/ProdUpdate.cs says why), under the user's programs:
#
#   %LOCALAPPDATA%\Programs\Deckle <App>\current\           the build that runs
#   %LOCALAPPDATA%\Programs\Deckle <App>\next\              the build its next start takes
#   %LOCALAPPDATA%\Programs\Deckle <App>\previous\          the build current\ replaced
#   %LOCALAPPDATA%\Programs\Deckle <App>\apply-update.ps1   the helper that swaps them
#
# The app's start hands off to the helper when next\ waits and no other
# instance runs (src/Deckle.Hosting/StagedUpdate.cs), so an update needs no
# other gesture than closing the app and opening it again. Nothing here stops
# a running app: a copy only ever writes next\ while the app may run.
#
# %LOCALAPPDATA%\Programs is the per-user install root Windows documents and
# Deckle's installer already uses (src/Deckle.Install/InstallPaths.cs). An
# app's data follows its identity under %LOCALAPPDATA%, never the exe's
# folder, so moving the exe into current\ keeps the person's data.

# The apps of the suite that install this way, in the order the merge gate
# names them (scripts/lib/merge-gate.psm1).
$script:SuiteApps = [ordered]@{
    folders  = @{ Project = 'Deckle.Folders.App';  Exe = 'DeckleFolders.exe';  Name = 'Deckle Folders' }
    mail     = @{ Project = 'Deckle.Mail.App';     Exe = 'DeckleMail.exe';     Name = 'Deckle Mail' }
    movies   = @{ Project = 'Deckle.Movies.App';   Exe = 'DeckleMovies.exe';   Name = 'Deckle Movies' }
    projects = @{ Project = 'Deckle.Projects.App'; Exe = 'DeckleProjects.exe'; Name = 'Deckle Projects' }
    browser  = @{ Project = 'Deckle.Browser.App';  Exe = 'DeckleBrowser.exe';  Name = 'Deckle Browser' }
}

function Get-SuiteApps { return $script:SuiteApps }

# The apps a deploy covers, in the suite's order: every app when none is
# named, else the ones named, each checked so a typo fails before any build.
function Resolve-DeployApps([string[]]$Requested) {
    $all = @('deckle') + @($script:SuiteApps.Keys)
    $names = @($Requested | ForEach-Object { $_ -split ',' } | ForEach-Object { $_.Trim().ToLowerInvariant() } | Where-Object { $_ })
    if ($names.Count -eq 0) { return $all }
    $unknown = @($names | Where-Object { $_ -notin $all })
    if ($unknown.Count -gt 0) { throw "-App takes $($all -join ', '); not $($unknown -join ', ')." }
    return @($all | Where-Object { $_ -in $names })
}

# The commit an executable was built from: its informational version carries
# it (0.160.0+<sha>). $null for a missing file or a version without one.
function Get-ExeCommit([string]$Path) {
    if (-not (Test-Path -LiteralPath $Path)) { return $null }
    $version = (Get-Item -LiteralPath $Path).VersionInfo.ProductVersion
    if ($version -match '\+([0-9a-f]{40})') { return $Matches[1] }
    return $null
}

function Get-ExeVersion([string]$Path) {
    if (-not (Test-Path -LiteralPath $Path)) { return $null }
    return ((Get-Item -LiteralPath $Path).VersionInfo.ProductVersion -split '\+')[0]
}

# The build the next start of the app will run: next\ when one waits, else
# current\, else the exe at the root, the layout of a copy made by hand.
function Get-InstalledExe([string]$Root, [string]$Exe) {
    foreach ($candidate in (Join-Path $Root "next\$Exe"), (Join-Path $Root "current\$Exe"), (Join-Path $Root $Exe)) {
        if (Test-Path -LiteralPath $candidate) { return $candidate }
    }
    return $null
}

# The processes of $Exe that run from a folder under $Folder.
function Get-RunningFrom([string]$Folder, [string]$Exe) {
    $prefix = [IO.Path]::GetFullPath($Folder).TrimEnd('\') + '\'
    @(Get-Process -Name ([IO.Path]::GetFileNameWithoutExtension($Exe)) -ErrorAction SilentlyContinue | Where-Object {
            $path = try { $_.Path } catch { $null }
            $path -and $path.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase)
        })
}

# Copies a build into the app's copy and points the Start menu shortcut at
# current\. With a current\ in place the build waits in next\ for the next
# start; without one (the first install, or a copy made by hand with the exe
# at the root) it becomes current\ at once, which nothing runs from yet.
# A copy made by hand is removed once nothing runs from it; while it runs, it
# stays, and the next install removes it. Answers 'staged' or 'installed'.
function Install-StagedApp {
    param(
        [Parameter(Mandatory)][string]$Build,
        [Parameter(Mandatory)][string]$Root,
        [Parameter(Mandatory)][string]$Exe,
        [Parameter(Mandatory)][string]$Helper,
        [Parameter(Mandatory)][string]$ShortcutName,
        [Parameter(Mandatory)][string]$StartMenu
    )

    if (-not (Test-Path -LiteralPath (Join-Path $Build $Exe))) { throw "The build under $Build holds no $Exe." }
    # Never write into, nor clean, a folder that holds another program.
    if ((Test-Path -LiteralPath $Root) -and @(Get-ChildItem -LiteralPath $Root -Force).Count -gt 0 -and
        -not (Get-InstalledExe $Root $Exe)) {
        throw "$Root already holds files that are not ${ShortcutName}'s; nothing was copied."
    }

    $current = Join-Path $Root 'current'
    $next = Join-Path $Root 'next'
    $staging = Join-Path $Root 'next.staging'
    New-Item -ItemType Directory -Force -Path $Root | Out-Null
    Copy-Item -LiteralPath $Helper -Destination (Join-Path $Root 'apply-update.ps1') -Force

    # Written whole under a name no start looks at, then renamed: a start
    # never sees half a build in next\.
    if (Test-Path -LiteralPath $staging) { Remove-Item -LiteralPath $staging -Recurse -Force }
    & robocopy $Build $staging /MIR /NFL /NDL /NJH /NJS /NP | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "robocopy failed copying $Build (exit code $LASTEXITCODE)." }
    $global:LASTEXITCODE = 0

    if (Test-Path -LiteralPath (Join-Path $current $Exe)) {
        # A build staged earlier and never applied gives way to this one.
        if (Test-Path -LiteralPath $next) { Remove-Item -LiteralPath $next -Recurse -Force }
        Rename-Item -LiteralPath $staging -NewName 'next'
        $outcome = 'staged'
    } else {
        if (Test-Path -LiteralPath $current) { Remove-Item -LiteralPath $current -Recurse -Force }
        Rename-Item -LiteralPath $staging -NewName 'current'
        $outcome = 'installed'
    }

    # The copy made by hand: every entry at the root that the layout does not
    # name, once no instance runs from the root itself.
    $handCopy = Join-Path $Root $Exe
    if ((Test-Path -LiteralPath $handCopy) -and
        @(Get-RunningFrom $Root $Exe | Where-Object { (Split-Path -Parent $_.Path) -eq $Root.TrimEnd('\') }).Count -eq 0) {
        $layout = 'current', 'next', 'previous', 'next.staging', 'apply-update.ps1', 'apply-update.log', 'apply-update.log.old', 'staged-update.log'
        Get-ChildItem -LiteralPath $Root -Force | Where-Object { $_.Name -notin $layout } |
            Remove-Item -Recurse -Force
    }

    New-Item -ItemType Directory -Force -Path $StartMenu | Out-Null
    $target = Join-Path $current $Exe
    $shortcut = (New-Object -ComObject WScript.Shell).CreateShortcut((Join-Path $StartMenu "$ShortcutName.lnk"))
    $shortcut.TargetPath = $target
    $shortcut.WorkingDirectory = $current
    $shortcut.IconLocation = "$target,0"
    $shortcut.Description = $ShortcutName
    $shortcut.Save()

    return $outcome
}

Export-ModuleMember -Function Get-SuiteApps, Resolve-DeployApps, Get-ExeCommit, Get-ExeVersion, Get-InstalledExe, Get-RunningFrom, Install-StagedApp
