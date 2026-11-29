$ErrorActionPreference = 'Stop'
$ScriptsDir = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
Import-Module (Join-Path $ScriptsDir 'lib\suite-install.psm1') -Force

function Assert-True([bool]$Condition, [string]$Case) {
    if (-not $Condition) { throw "${Case}: condition was false" }
}

# Integration, on a temporary file system: a stand-in Release build, a
# programs folder and a Start menu folder, all under the temporary root, so
# the person's real Start menu and programs are never written. The stand-in
# exe is never started.
$tmp = Join-Path ([IO.Path]::GetTempPath()) "deckle-suite-install-$([guid]::NewGuid())"
try {
    $build = Join-Path $tmp 'build'
    $helper = Join-Path $tmp 'apply-update.ps1'
    $startMenu = Join-Path $tmp 'Start Menu\Programs'
    $null = New-Item -ItemType Directory -Path $build
    Set-Content -LiteralPath (Join-Path $build 'DeckleMail.exe') -Value 'build 1'
    Set-Content -LiteralPath (Join-Path $build 'DeckleMail.dll') -Value 'build 1'
    Set-Content -LiteralPath $helper -Value 'helper'
    $install = @{ Build = $build; Exe = 'DeckleMail.exe'; Helper = $helper; ShortcutName = 'Deckle Mail'; StartMenu = $startMenu }

    # The first install: the build is current\ at once, the shortcut targets it.
    $root = Join-Path $tmp 'Programs\Deckle Mail'
    $outcome = Install-StagedApp @install -Root $root
    Assert-True ($outcome -eq 'installed') "a first install is installed ($outcome)"
    $exe = Join-Path $root 'current\DeckleMail.exe'
    Assert-True ((Get-Content -LiteralPath $exe) -eq 'build 1') 'the build is current'
    Assert-True (Test-Path -LiteralPath (Join-Path $root 'current\DeckleMail.dll')) 'the whole build is copied'
    Assert-True ((Get-Content -LiteralPath (Join-Path $root 'apply-update.ps1')) -eq 'helper') 'the helper stands at the root'
    $lnk = Join-Path $startMenu 'Deckle Mail.lnk'
    $shortcut = (New-Object -ComObject WScript.Shell).CreateShortcut($lnk)
    Assert-True ($shortcut.TargetPath -eq $exe) "the shortcut targets current ($($shortcut.TargetPath))"
    Assert-True ($shortcut.IconLocation -eq "$exe,0") "the shortcut shows the exe's icon ($($shortcut.IconLocation))"
    Assert-True ($shortcut.WorkingDirectory -eq (Join-Path $root 'current')) 'the shortcut starts in current'
    Assert-True ((Get-InstalledExe $root 'DeckleMail.exe') -eq $exe) 'the installed build is current'

    # A new build: it waits in next\, the running current\ is not written.
    Set-Content -LiteralPath (Join-Path $build 'DeckleMail.exe') -Value 'build 2'
    Remove-Item -LiteralPath (Join-Path $build 'DeckleMail.dll')
    $before = (Get-Item -LiteralPath $exe).LastWriteTimeUtc
    $outcome = Install-StagedApp @install -Root $root
    Assert-True ($outcome -eq 'staged') "a second install is staged ($outcome)"
    Assert-True ((Get-Content -LiteralPath (Join-Path $root 'next\DeckleMail.exe')) -eq 'build 2') 'the new build waits in next'
    Assert-True (-not (Test-Path -LiteralPath (Join-Path $root 'next\DeckleMail.dll'))) 'next mirrors the new build'
    Assert-True ((Get-Content -LiteralPath $exe) -eq 'build 1' -and (Get-Item -LiteralPath $exe).LastWriteTimeUtc -eq $before) 'current is left as it runs'
    Assert-True (-not (Test-Path -LiteralPath (Join-Path $root 'next.staging'))) 'no half build is left behind'
    Assert-True ((Get-InstalledExe $root 'DeckleMail.exe') -eq (Join-Path $root 'next\DeckleMail.exe')) 'the installed build is the one staged'

    # A third build replaces the one staged and never applied.
    Set-Content -LiteralPath (Join-Path $build 'DeckleMail.exe') -Value 'build 3'
    $null = Install-StagedApp @install -Root $root
    Assert-True ((Get-Content -LiteralPath (Join-Path $root 'next\DeckleMail.exe')) -eq 'build 3') 'a newer build replaces the one staged'

    # A copy made by hand, the exe at the root: the build becomes current\ and
    # the old files go, since nothing runs from them.
    $hand = Join-Path $tmp 'Programs\Deckle Hand'
    $null = New-Item -ItemType Directory -Path (Join-Path $hand 'Assets')
    Set-Content -LiteralPath (Join-Path $hand 'DeckleMail.exe') -Value 'by hand'
    Set-Content -LiteralPath (Join-Path $hand 'Assets\icon.png') -Value 'by hand'
    Assert-True ((Get-InstalledExe $hand 'DeckleMail.exe') -eq (Join-Path $hand 'DeckleMail.exe')) 'a copy made by hand is found at the root'
    $outcome = Install-StagedApp @install -Root $hand
    Assert-True ($outcome -eq 'installed') "a copy made by hand is replaced by current ($outcome)"
    Assert-True ((Get-Content -LiteralPath (Join-Path $hand 'current\DeckleMail.exe')) -eq 'build 3') 'the build is current'
    $left = @(Get-ChildItem -LiteralPath $hand -Force | ForEach-Object Name | Sort-Object)
    Assert-True (($left -join ',') -eq 'apply-update.ps1,current') "the copy made by hand is removed ($($left -join ','))"

    # A folder that holds another program is never written.
    $foreign = Join-Path $tmp 'foreign'
    $null = New-Item -ItemType Directory -Path $foreign
    Set-Content -LiteralPath (Join-Path $foreign 'keep.txt') -Value 'keep'
    $failed = $null
    try { $null = Install-StagedApp @install -Root $foreign } catch { $failed = $_.Exception.Message }
    Assert-True ($failed -match "not Deckle Mail's") "an install into a foreign folder fails ($failed)"
    Assert-True ((@(Get-ChildItem -LiteralPath $foreign -Force).Name -join ',') -eq 'keep.txt') 'the foreign folder keeps its files alone'

    # A build without the app's exe is refused before anything is written.
    $failed = $null
    $other = $install.Clone(); $other.Exe = 'DeckleOther.exe'
    try { $null = Install-StagedApp @other -Root (Join-Path $tmp 'unused') } catch { $failed = $_.Exception.Message }
    Assert-True ($failed -match 'holds no DeckleOther\.exe') "a build without the exe fails ($failed)"
    Assert-True (-not (Test-Path -LiteralPath (Join-Path $tmp 'unused'))) 'nothing is written for it'

    # Every app of the suite but Deckle installs this way, under its own name.
    $apps = Get-SuiteApps
    Assert-True ((@($apps.Keys) -join ',') -eq 'folders,mail,movies,projects,browser') "the suite's apps ($(@($apps.Keys) -join ','))"
    Assert-True ($apps.browser.Exe -eq 'DeckleBrowser.exe' -and $apps.browser.Name -eq 'Deckle Browser') 'an app names its exe and its folder'

    # A deploy covers every app when none is named, else the ones named alone,
    # in the suite's order, whatever the case or the separator the caller used.
    Assert-True (((Resolve-DeployApps @()) -join ',') -eq 'deckle,folders,mail,movies,projects,browser') 'no name deploys every app'
    Assert-True (((Resolve-DeployApps @('mail')) -join ',') -eq 'mail') 'one name deploys that app alone'
    Assert-True (((Resolve-DeployApps @('Browser,deckle')) -join ',') -eq 'deckle,browser') 'a few names deploy those apps alone'
    $failed = $null
    try { $null = Resolve-DeployApps @('mails') } catch { $failed = $_.Exception.Message }
    Assert-True ($failed -match 'not mails') "an unknown app is refused ($failed)"

    Write-Host 'suite-install.tests.ps1: PASS' -ForegroundColor Green
} finally {
    if (Test-Path -LiteralPath $tmp) { Remove-Item -LiteralPath $tmp -Recurse -Force }
}
