$ErrorActionPreference = 'Stop'
$ScriptsDir = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$Script = Join-Path $ScriptsDir 'self-check.ps1'

function Assert-True([bool]$Condition, [string]$Case) {
    if (-not $Condition) { throw "${Case}: condition was false" }
}

function Invoke-SelfCheck([string[]]$Arguments) {
    $text = @(& pwsh -NoProfile -File $Script @Arguments 2>&1 6>&1) -join "`n"
    return [pscustomobject]@{ ExitCode = $LASTEXITCODE; Text = $text }
}

# The target is an empty temp folder: no build exists there, so no app is
# started and nothing is compiled.
$target = Join-Path ([IO.Path]::GetTempPath()) "deckle-self-check-$([guid]::NewGuid())"
try {
    $null = New-Item -ItemType Directory -Path $target

    # Each app of the suite, with no build: the run fails at once and names the
    # executable it looked for.
    $exes = [ordered]@{ deckle = 'Deckle.exe'; mail = 'DeckleMail.exe'; folders = 'DeckleFolders.exe'; movies = 'DeckleMovies.exe'; projects = 'DeckleProjects.exe'; browser = 'DeckleBrowser.exe' }
    foreach ($app in $exes.Keys) {
        $result = Invoke-SelfCheck @('-App', $app, '-Target', $target)
        Assert-True ($result.ExitCode -eq 1) "$app with no build exits 1"
        Assert-True ($result.Text -match ('no built app at .*' + [regex]::Escape($exes[$app]))) "$app with no build names $($exes[$app])"
        Assert-True ($result.Text -notmatch 'self-check: passed') "$app with no build is not reported as passed"
    }

    # The default app is the published Deckle, and the configuration picks the folder looked in.
    $result = Invoke-SelfCheck @('-Target', $target, '-Configuration', 'Release')
    Assert-True ($result.ExitCode -eq 1 -and $result.Text -match 'no built app at .*\\release\\Deckle\.exe') 'the default app is Deckle, looked for in the Release output'

    # An app the suite does not have is refused, and the message says which exist.
    $result = Invoke-SelfCheck @('-App', 'nonsense', '-Target', $target)
    Assert-True ($result.ExitCode -eq 1) 'an unknown app exits 1'
    Assert-True ($result.Text -match 'nonsense') 'the refusal names the value given'
    Assert-True ($result.Text -match 'deckle, mail, folders, movies, projects or browser') 'the refusal lists the apps that exist'
    Assert-True ($result.Text -notmatch 'no built app') 'an unknown app is refused before any build is looked for'

    # -DataRoot: a folder outside the temp root, or a missing one, is refused before any build is looked for.
    $outside = Join-Path $target 'outside'
    $null = New-Item -ItemType Directory -Path $outside
    $result = Invoke-SelfCheck @('-Target', $target, '-DataRoot', $outside)
    Assert-True ($result.ExitCode -eq 1 -and $result.Text -match 'must stand under') 'a data root outside the temp root is refused'
    Assert-True ($result.Text -notmatch 'no built app') 'the data root is refused before any build is looked for'
    $tempRoot = Join-Path ([IO.Path]::GetTempPath()) 'deckle-self-check'
    $null = New-Item -ItemType Directory -Path $tempRoot -Force
    $result = Invoke-SelfCheck @('-Target', $target, '-DataRoot', $tempRoot)
    Assert-True ($result.ExitCode -eq 1 -and $result.Text -match 'must stand under') 'the temp root itself is refused'
    $result = Invoke-SelfCheck @('-Target', $target, '-DataRoot', (Join-Path $tempRoot "missing-$([guid]::NewGuid())"))
    Assert-True ($result.ExitCode -eq 1 -and $result.Text -match 'existing folder') 'a missing data root is refused'
    $result = Invoke-SelfCheck @('-Target', $target, '-DataRoot', (Join-Path $tempRoot '..\escape'))
    Assert-True ($result.ExitCode -eq 1) 'a path escaping the temp root is refused'
    # A folder under the temp root is accepted: the run goes on to look for the build.
    $inside = Join-Path $tempRoot "dataroot-test-$([guid]::NewGuid())"
    $null = New-Item -ItemType Directory -Path $inside -Force
    try {
        $result = Invoke-SelfCheck @('-Target', $target, '-DataRoot', $inside)
        Assert-True ($result.ExitCode -eq 1 -and $result.Text -match 'no built app') 'a data root under the temp root is accepted'
        Assert-True (Test-Path -LiteralPath $inside) 'the data root is never deleted'
    } finally { Remove-Item -LiteralPath $inside -Recurse -Force }
    Write-Host 'self-check.tests.ps1: PASS' -ForegroundColor Green
} finally {
    if (Test-Path -LiteralPath $target) { Remove-Item -LiteralPath $target -Recurse -Force }
}
