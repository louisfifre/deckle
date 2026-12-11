$script:SuiteApps = [ordered]@{
    folders  = @{ Project = 'Deckle.Folders.App';  Exe = 'DeckleFolders.exe';  Name = 'Deckle Folders' }
    mail     = @{ Project = 'Deckle.Mail.App';     Exe = 'DeckleMail.exe';     Name = 'Deckle Mail' }
    movies   = @{ Project = 'Deckle.Movies.App';   Exe = 'DeckleMovies.exe';   Name = 'Deckle Movies' }
    projects = @{ Project = 'Deckle.Projects.App'; Exe = 'DeckleProjects.exe'; Name = 'Deckle Projects' }
    browser  = @{ Project = 'Deckle.Browser.App';  Exe = 'DeckleBrowser.exe';  Name = 'Deckle Browser' }
}

function Get-SuiteApps { return $script:SuiteApps }

function Resolve-DeployApps([string[]]$Requested) {
    $all = @('deckle') + @($script:SuiteApps.Keys)
    $names = @($Requested | ForEach-Object { $_ -split ',' } | ForEach-Object { $_.Trim().ToLowerInvariant() } | Where-Object { $_ })
    if ($names.Count -eq 0) { return $all }
    $unknown = @($names | Where-Object { $_ -notin $all })
    if ($unknown.Count -gt 0) { throw "-App takes $($all -join ', '); not $($unknown -join ', ')." }
    return @($all | Where-Object { $_ -in $names })
}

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

function Get-InstalledExe([string]$Root, [string]$Exe) {
    foreach ($candidate in (Join-Path $Root "next\$Exe"), (Join-Path $Root "current\$Exe"), (Join-Path $Root $Exe)) {
        if (Test-Path -LiteralPath $candidate) { return $candidate }
    }
    return $null
}

function Get-RunningFrom([string]$Folder, [string]$Exe) {
    $prefix = [IO.Path]::GetFullPath($Folder).TrimEnd('\') + '\'
    @(Get-Process -Name ([IO.Path]::GetFileNameWithoutExtension($Exe)) -ErrorAction SilentlyContinue | Where-Object {
            $path = try { $_.Path } catch { $null }
            $path -and $path.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase)
        })
}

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
    if ((Test-Path -LiteralPath $Root) -and @(Get-ChildItem -LiteralPath $Root -Force).Count -gt 0 -and
        -not (Get-InstalledExe $Root $Exe)) {
        throw "$Root already holds files that are not ${ShortcutName}'s; nothing was copied."
    }

    $current = Join-Path $Root 'current'
    $next = Join-Path $Root 'next'
    $staging = Join-Path $Root 'next.staging'
    New-Item -ItemType Directory -Force -Path $Root | Out-Null
    Copy-Item -LiteralPath $Helper -Destination (Join-Path $Root 'apply-update.ps1') -Force

    if (Test-Path -LiteralPath $staging) { Remove-Item -LiteralPath $staging -Recurse -Force }
    & robocopy $Build $staging /MIR /NFL /NDL /NJH /NJS /NP | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "robocopy failed copying $Build (exit code $LASTEXITCODE)." }
    $global:LASTEXITCODE = 0

    if (Test-Path -LiteralPath (Join-Path $current $Exe)) {
        if (Test-Path -LiteralPath $next) { Remove-Item -LiteralPath $next -Recurse -Force }
        Rename-Item -LiteralPath $staging -NewName 'next'
        $outcome = 'staged'
    } else {
        if (Test-Path -LiteralPath $current) { Remove-Item -LiteralPath $current -Recurse -Force }
        Rename-Item -LiteralPath $staging -NewName 'current'
        $outcome = 'installed'
    }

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
