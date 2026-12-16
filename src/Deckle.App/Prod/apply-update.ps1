# Windows PowerShell 5.1 reads a file without BOM as ANSI, so this script must stay ASCII

[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$Root,
    [string]$Exe = 'Deckle.exe',
    [Parameter(ValueFromRemainingArguments = $true)][string[]]$AppArguments
)

$ErrorActionPreference = 'Stop'

$current  = Join-Path $Root 'current'
$next     = Join-Path $Root 'next'
$previous = Join-Path $Root 'previous'
$logPath  = Join-Path $Root 'apply-update.log'

function Write-Note([string]$Line) {
    try {
        if ((Test-Path -LiteralPath $logPath) -and (Get-Item -LiteralPath $logPath).Length -gt 256KB) {
            Move-Item -LiteralPath $logPath -Destination "$logPath.old" -Force
        }
        Add-Content -LiteralPath $logPath -Value ('{0} | pid={1} | {2}' -f (Get-Date).ToString('o'), $PID, $Line)
    } catch { }
}

function Get-CurrentDeckle {
    $prefix = $current.TrimEnd('\') + '\'
    @(Get-Process -Name ([System.IO.Path]::GetFileNameWithoutExtension($Exe)) -ErrorAction SilentlyContinue | Where-Object {
        $path = try { $_.Path } catch { $null }
        $path -and $path.StartsWith($prefix, [System.StringComparison]::OrdinalIgnoreCase)
    })
}

function Invoke-WithRetry([scriptblock]$Action) {
    for ($attempt = 1; ; $attempt++) {
        try { & $Action; return }
        catch {
            if ($attempt -ge 10) { throw }
            Start-Sleep -Milliseconds 500
        }
    }
}

function Join-Arguments([string[]]$Values) {
    (@($Values) | ForEach-Object { '"' + ($_ -replace '"', '\"') + '"' }) -join ' '
}

Write-Note "apply started | root=$Root | exe=$Exe"

$deadline = (Get-Date).AddSeconds(60)
do {
    $running = Get-CurrentDeckle
    if ($running.Count -eq 0) { break }
    Start-Sleep -Milliseconds 200
} while ((Get-Date) -lt $deadline)

if ($running.Count -gt 0) {
    Write-Note ('apply skipped | reason=deckle_still_running | pids={0}' -f (($running | ForEach-Object { $_.Id }) -join ','))
    exit 1
}

$swapped = $false
$rollbackFailed = $false
try {
    if (Test-Path -LiteralPath $previous) {
        Invoke-WithRetry { Remove-Item -LiteralPath $previous -Recurse -Force }
    }
    Invoke-WithRetry { Rename-Item -LiteralPath $current -NewName 'previous' }
    try {
        Invoke-WithRetry { Rename-Item -LiteralPath $next -NewName 'current' }
        $swapped = $true
    } catch {
        $swapError = $_.Exception.Message
        try {
            Invoke-WithRetry { Rename-Item -LiteralPath $previous -NewName 'current' }
        } catch {
            $rollbackFailed = $true
            Write-Note ("apply failed | ex_message={0} | rollback_ex_message={1} | outcome=current_missing" -f $swapError, $_.Exception.Message)
        }
        throw $swapError
    }
} catch {
    if (-not $rollbackFailed) {
        Write-Note ("apply failed | ex_message={0} | outcome=runs_current" -f $_.Exception.Message)
    }
}

$exe = Join-Path $current $Exe
if (-not (Test-Path -LiteralPath $exe)) {
    Write-Note "apply aborted | reason=exe_missing | path=$exe"
    exit 1
}
$version = try { (Get-Item -LiteralPath $exe).VersionInfo.ProductVersion } catch { '' }
if ($swapped) {
    Write-Note "apply completed | version=$version"
} else {
    $env:DECKLE_PROD_NO_UPDATE = '1'
}

$start = @{ FilePath = $exe; WorkingDirectory = $current }
if (@($AppArguments).Count -gt 0) { $start.ArgumentList = Join-Arguments $AppArguments }
Start-Process @start
