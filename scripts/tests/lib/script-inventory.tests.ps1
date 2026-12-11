$ErrorActionPreference = 'Stop'
$ScriptsDir = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$RepoRoot = Split-Path -Parent $ScriptsDir

$output = @(& pwsh -NoProfile -File (Join-Path $ScriptsDir 'setup\update-inventory.ps1') -Target $RepoRoot 2>&1 6>&1) -join "`n"
if ($LASTEXITCODE -ne 0) { throw "update-inventory.ps1 failed:`n$output" }
if ($output -notmatch 'Changed\s*:\s*no') {
    throw "scripts/INVENTORY.md is stale. Run: pwsh -NoProfile -File scripts/setup/update-inventory.ps1 -Apply, then commit it."
}

Write-Host 'script-inventory.tests.ps1: PASS' -ForegroundColor Green
