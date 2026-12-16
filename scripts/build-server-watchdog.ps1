# build-server-watchdog.ps1 - Shut the .NET build servers down after five idle minutes.
# Roslyn starts VBCSCompiler at NORMAL_PRIORITY_CLASS, which cancels the BelowNormal priority MSBuild nodes pass down

[CmdletBinding()]
param(
    [string]$StateDir = (Join-Path ([IO.Path]::GetTempPath()) 'Deckle.Build'),
    [switch]$Arm,
    [switch]$Run,
    [int]$IdleMinutes = 5,
    [int]$TickSeconds = 30
)

$ErrorActionPreference = 'Stop'

$HeartbeatPath = Join-Path $StateDir 'watchdog.heartbeat'

function Get-LastBuildTime {
    param(
        [Parameter(Mandatory)][string]$StateDir,
        [Parameter(Mandatory)][datetime]$Now
    )

    $stamps = @(Get-ChildItem -LiteralPath $StateDir -Filter '*.stamp' -File -ErrorAction SilentlyContinue)
    if ($stamps.Count -eq 0) { return $Now }
    return ($stamps | Measure-Object -Property LastWriteTime -Maximum).Maximum
}

function Get-HeartbeatStaleSeconds {
    param([int]$TickSeconds)
    return 4 * $TickSeconds
}

function Get-BuildServerIdleDecision {
    param(
        [Parameter(Mandatory)][datetime]$LastBuild,
        [Parameter(Mandatory)][datetime]$Now,
        [Parameter(Mandatory)][int]$IdleMinutes,
        [bool]$BuildLockHeld = $false
    )

    if ($BuildLockHeld) { return 'Wait' }
    if (($Now - $LastBuild).TotalMinutes -lt $IdleMinutes) { return 'Wait' }
    return 'Shutdown'
}

function Test-WatchdogAlive {
    param(
        [Parameter(Mandatory)][string]$HeartbeatPath,
        [Parameter(Mandatory)][datetime]$Now,
        [Parameter(Mandatory)][int]$StaleSeconds
    )

    if (-not (Test-Path -LiteralPath $HeartbeatPath)) { return $false }
    $age = $Now - (Get-Item -LiteralPath $HeartbeatPath).LastWriteTime
    return $age.TotalSeconds -lt $StaleSeconds
}

function Test-BuildLockHeld {
    foreach ($name in 'Global\Deckle.Build', 'Global\Deckle.Build.2', 'Global\Deckle.Build.3') {
        $mutex = [System.Threading.Mutex]::new($false, $name)
        try {
            $acquired = $false
            try {
                $acquired = $mutex.WaitOne(0)
            } catch [System.Threading.AbandonedMutexException] {
                $acquired = $true
            }
            if ($acquired) { $mutex.ReleaseMutex() }
            if (-not $acquired) { return $true }
        } finally {
            $mutex.Dispose()
        }
    }
    return $false
}

function Write-Heartbeat {
    New-Item -ItemType Directory -Force -Path $StateDir | Out-Null
    [IO.File]::WriteAllText($HeartbeatPath, [string]$PID)
}

function Set-BuildServerLowPriority {
    param([System.Diagnostics.Process[]]$Processes)

    $lowered = 0
    foreach ($process in @($Processes)) {
        try {
            if ($process.PriorityClass -in 'Normal', 'AboveNormal', 'High', 'RealTime') {
                $process.PriorityClass = 'BelowNormal'
                $lowered++
            }
        } catch {
        }
    }
    return $lowered
}

function Invoke-WatchdogLoop {
    $staleSeconds = Get-HeartbeatStaleSeconds -TickSeconds $TickSeconds
    try {
        while ($true) {
            Write-Heartbeat
            $null = Set-BuildServerLowPriority -Processes @(Get-Process -Name VBCSCompiler -ErrorAction SilentlyContinue)
            Start-Sleep -Seconds $TickSeconds

            if ((Test-Path -LiteralPath $HeartbeatPath) -and
                ([IO.File]::ReadAllText($HeartbeatPath) -ne [string]$PID)) { return }

            $now = Get-Date
            $decision = Get-BuildServerIdleDecision -LastBuild (Get-LastBuildTime -StateDir $StateDir -Now $now) `
                -Now $now -IdleMinutes $IdleMinutes -BuildLockHeld (Test-BuildLockHeld)
            if ($decision -ne 'Shutdown') { continue }

            & dotnet build-server shutdown *> $null
            return
        }
    } finally {
        if ((Test-Path -LiteralPath $HeartbeatPath) -and
            ([IO.File]::ReadAllText($HeartbeatPath) -eq [string]$PID)) {
            Remove-Item -LiteralPath $HeartbeatPath -Force -ErrorAction SilentlyContinue
        }
    }
}

if ($Arm) {
    $staleSeconds = Get-HeartbeatStaleSeconds -TickSeconds $TickSeconds
    if (Test-WatchdogAlive -HeartbeatPath $HeartbeatPath -Now (Get-Date) -StaleSeconds $staleSeconds) { exit 0 }

    Start-Process -FilePath 'pwsh' -WindowStyle Hidden -WorkingDirectory $StateDir -ArgumentList @(
        '-NoProfile', '-NonInteractive', '-File', "`"$PSCommandPath`"",
        '-Run', '-StateDir', "`"$StateDir`"",
        '-IdleMinutes', $IdleMinutes, '-TickSeconds', $TickSeconds
    )
    exit 0
}

if ($Run) {
    Invoke-WatchdogLoop
    exit 0
}
