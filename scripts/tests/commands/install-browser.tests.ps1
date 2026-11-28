$ErrorActionPreference = 'Stop'
$ScriptsDir = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$Script = Join-Path $ScriptsDir 'install-browser.ps1'

function Assert-True([bool]$Condition, [string]$Case) {
    if (-not $Condition) { throw "${Case}: condition was false" }
}

# Integration, on a temporary file system: a checkout holding a stand-in
# Release build, a programs folder and a Start menu folder, all under the
# temporary root, so the person's real Start menu and programs are never
# written. The stand-in exe is never started.
$tmp = Join-Path ([IO.Path]::GetTempPath()) "deckle-install-browser-$([guid]::NewGuid())"
try {
    $checkout = Join-Path $tmp 'checkout'
    $build = Join-Path $checkout 'artifacts\bin\Deckle.Browser.App\release'
    $root = Join-Path $tmp 'Programs\Deckle Browser'
    $startMenu = Join-Path $tmp 'Start Menu\Programs'
    $null = New-Item -ItemType Directory -Path $build
    Set-Content -LiteralPath (Join-Path $build 'DeckleBrowser.exe') -Value 'stand-in'
    Set-Content -LiteralPath (Join-Path $build 'DeckleBrowser.dll') -Value 'stand-in'

    # The gesture: the build is copied and the shortcut targets the copy.
    $text = @(& pwsh -NoProfile -File $Script -Target $checkout -Root $root -StartMenu $startMenu 2>&1 6>&1) -join "`n"
    Assert-True ($LASTEXITCODE -eq 0) "the install succeeds ($text)"
    $exe = Join-Path $root 'DeckleBrowser.exe'
    Assert-True (Test-Path -LiteralPath $exe) 'the exe is copied to the programs folder'
    Assert-True (Test-Path -LiteralPath (Join-Path $root 'DeckleBrowser.dll')) 'the whole build is copied'
    $lnk = Join-Path $startMenu 'Deckle Browser.lnk'
    Assert-True (Test-Path -LiteralPath $lnk) 'the shortcut is named Deckle Browser'
    $shortcut = (New-Object -ComObject WScript.Shell).CreateShortcut($lnk)
    Assert-True ($shortcut.TargetPath -eq $exe) "the shortcut targets the installed exe, not the build ($($shortcut.TargetPath))"
    Assert-True ($shortcut.IconLocation -eq "$exe,0") "the shortcut shows the exe's icon ($($shortcut.IconLocation))"
    Assert-True ($shortcut.WorkingDirectory -eq $root) 'the shortcut starts in the programs folder'

    # Run again after a new build: the copy is replaced, a file the build lost goes.
    Remove-Item -LiteralPath (Join-Path $build 'DeckleBrowser.dll')
    $null = & pwsh -NoProfile -File $Script -Target $checkout -Root $root -StartMenu $startMenu 2>&1 6>&1
    Assert-True ($LASTEXITCODE -eq 0) 'a second install succeeds'
    Assert-True (-not (Test-Path -LiteralPath (Join-Path $root 'DeckleBrowser.dll'))) 'the second install mirrors the new build'

    # A folder that is not the browser's is never mirrored over.
    $foreign = Join-Path $tmp 'foreign'
    $null = New-Item -ItemType Directory -Path $foreign
    Set-Content -LiteralPath (Join-Path $foreign 'keep.txt') -Value 'keep'
    $text = @(& pwsh -NoProfile -File $Script -Target $checkout -Root $foreign -StartMenu $startMenu 2>&1 6>&1) -join "`n"
    Assert-True ($LASTEXITCODE -ne 0) 'an install into a foreign folder fails'
    Assert-True ($text -match 'not Deckle Browser') 'the failure says the folder is not the browser''s'
    Assert-True (Test-Path -LiteralPath (Join-Path $foreign 'keep.txt')) 'the foreign folder keeps its files'

    # No Release build: the failure says how to build it.
    $empty = Join-Path $tmp 'empty-checkout'
    $null = New-Item -ItemType Directory -Path $empty
    $text = @(& pwsh -NoProfile -File $Script -Target $empty -Root (Join-Path $tmp 'unused') -StartMenu $startMenu 2>&1 6>&1) -join "`n"
    Assert-True ($LASTEXITCODE -ne 0) 'an install with no build fails'
    Assert-True ($text -match 'No Release build of DeckleBrowser\.exe') 'the failure names the missing build'
    Assert-True ($text -notmatch 'ScriptHalted') 'the trap re-raises the real error'

    Write-Host 'install-browser.tests.ps1: PASS' -ForegroundColor Green
} finally {
    if (Test-Path -LiteralPath $tmp) { Remove-Item -LiteralPath $tmp -Recurse -Force }
}
