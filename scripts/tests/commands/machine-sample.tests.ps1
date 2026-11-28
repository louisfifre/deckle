$ErrorActionPreference = 'Stop'
$ScriptsDir = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
Import-Module (Join-Path $ScriptsDir 'bench\machine-sample.psm1') -Force

function Assert-True([bool]$Condition, [string]$Case) {
    if (-not $Condition) { throw "${Case}: condition was false" }
}
function Assert-Equal($Actual, $Expected, [string]$Case) {
    if ($Actual -ne $Expected) { throw "${Case}: expected '$Expected', got '$Actual'" }
}

# Synthetic data.json in the shape LibreHardwareMonitor serves: a tree of nodes,
# the sensors carrying SensorId, Type and a text Value.
function New-Sensor([int]$Id, [string]$Text, [string]$Value, [string]$SensorId, [string]$Type) {
    @{ id = $Id; Text = $Text; Value = $Value; SensorId = $SensorId; Type = $Type; Children = @() }
}
function New-Data([object[]]$Sensors) {
    @{ id = 0; Text = 'Sensor'; Value = ''; Children = @(
        @{ id = 1; Text = 'TEST-PC'; Value = ''; Children = @(
            @{ id = 2; Text = 'Test hardware'; Value = ''; Children = @(
                @{ id = 3; Text = 'Group'; Value = ''; Children = $Sensors }) }) }) } | ConvertTo-Json -Depth 12
}

$full = New-Data @(
    (New-Sensor 10 'CPU Total' '12.3 %' '/intelcpu/0/load/0' 'Load'),
    (New-Sensor 11 'CPU Core #1' '90.0 %' '/intelcpu/0/load/1' 'Load'),
    (New-Sensor 12 'CPU Package' '45.0 °C' '/intelcpu/0/temperature/0' 'Temperature'),
    (New-Sensor 13 'Core #1' '3,600.0 MHz' '/intelcpu/0/clock/1' 'Clock'),
    (New-Sensor 14 'Core #2' '4,200.0 MHz' '/intelcpu/0/clock/2' 'Clock'),
    (New-Sensor 15 'Core #1 (Effective)' '800.0 MHz' '/intelcpu/0/clock/3' 'Clock'),
    (New-Sensor 16 'Bus Speed' '100.0 MHz' '/intelcpu/0/clock/0' 'Clock'),
    (New-Sensor 17 'GPU Core' '7.5 %' '/gpu-amd/0/load/0' 'Load'),
    (New-Sensor 18 'D3D 3D' '9.0 %' '/gpu-amd/0/load/2' 'Load'),
    (New-Sensor 19 'GPU Memory Used' '2,457.0 MB' '/gpu-amd/0/smalldata/0' 'SmallData'),
    (New-Sensor 20 'Memory' '52.2 %' '/ram/load/0' 'Load'))
$d = ConvertFrom-LhmData -Json $full
Assert-Equal $d.cpuLoadPct 12.3 'cpu total load'
Assert-Equal $d.cpuTempC 45 'package temperature'
Assert-Equal $d.cpuClockMhzMax 4200 'core clock max, thousands comma, effective and bus left out'
Assert-Equal $d.cpuClockMhzAvg 3900 'core clock average'
Assert-Equal $d.gpuLoadPct 9 'gpu load is the higher of GPU Core and D3D 3D'
Assert-Equal $d.gpuMemoryUsedMb 2457 'gpu memory used'
Assert-Equal $d.ramUsedPct 52.2 'ram used'

# Sensors missing: nulls, no throw. Without a package sensor, the highest CPU temperature.
$sparse = New-Data @(
    (New-Sensor 10 'Core (Tdie)' '50.0 °C' '/amdcpu/0/temperature/1' 'Temperature'),
    (New-Sensor 11 'CCD1' '61.5 °C' '/amdcpu/0/temperature/2' 'Temperature'),
    (New-Sensor 12 'GPU Memory' '33.0 %' '/gpu-nvidia/0/load/1' 'Load'),
    (New-Sensor 13 'D3D Video Codec' '41.0 %' '/gpu-nvidia/0/load/4' 'Load'))
$s = ConvertFrom-LhmData -Json $sparse
Assert-True ($null -eq $s.cpuLoadPct -and $null -eq $s.cpuClockMhzMax -and $null -eq $s.cpuClockMhzAvg) 'missing cpu load and clocks are null'
Assert-True ($null -eq $s.gpuMemoryUsedMb -and $null -eq $s.ramUsedPct) 'missing memory sensors are null'
Assert-Equal $s.cpuTempC 61.5 'no package sensor: the highest cpu temperature'
Assert-Equal $s.gpuLoadPct 41 'unsure gpu load: the highest gpu load sensor'
$empty = ConvertFrom-LhmData -Json '{"Text":"Sensor","Children":[]}'
Assert-True ($null -eq $empty.cpuLoadPct -and $null -eq $empty.cpuTempC -and $null -eq $empty.gpuLoadPct) 'an empty tree gives nulls'
$noValue = ConvertFrom-LhmData -Json (New-Data @((New-Sensor 10 'CPU Total' '-' '/intelcpu/0/load/0' 'Load')))
Assert-True ($null -eq $noValue.cpuLoadPct) 'a value that is not a number is null'

# Comma decimals, with a space as thousands mark.
$comma = New-Data @(
    (New-Sensor 10 'CPU Total' '12,3 %' '/intelcpu/0/load/0' 'Load'),
    (New-Sensor 12 'CPU Package' '45,5 °C' '/intelcpu/0/temperature/0' 'Temperature'),
    (New-Sensor 13 'Core #1' '3 600,0 MHz' '/intelcpu/0/clock/1' 'Clock'),
    (New-Sensor 19 'GPU Memory Used' '2 457,5 MB' '/gpu-amd/0/smalldata/0' 'SmallData'))
$c = ConvertFrom-LhmData -Json $comma
Assert-Equal $c.cpuLoadPct 12.3 'comma decimal load'
Assert-Equal $c.cpuTempC 45.5 'comma decimal temperature'
Assert-Equal $c.cpuClockMhzMax 3600 'comma decimal with a space as thousands'
Assert-Equal $c.gpuMemoryUsedMb 2457.5 'comma decimal memory'

# Process tree.
$rows = @(
    [pscustomobject]@{ IDProcess = 100; CreatingProcessID = 1 },
    [pscustomobject]@{ IDProcess = 101; CreatingProcessID = 100 },
    [pscustomobject]@{ IDProcess = 102; CreatingProcessID = 101 },
    [pscustomobject]@{ IDProcess = 103; CreatingProcessID = 100 },
    [pscustomobject]@{ IDProcess = 200; CreatingProcessID = 1 },
    [pscustomobject]@{ IDProcess = 201; CreatingProcessID = 200 },
    [pscustomobject]@{ IDProcess = 300; CreatingProcessID = 300 })
$tree = Get-ProcessTree -Rows $rows -Roots @(100)
Assert-True ($tree.Count -eq 4 -and $tree.Contains(100) -and $tree.Contains(102) -and $tree.Contains(103) -and -not $tree.Contains(200)) 'a tree is the pid and all its descendants'
$two = Get-ProcessTree -Rows $rows -Roots @(100, 200)
Assert-True ($two.Count -eq 6 -and $two.Contains(201)) 'two roots give two trees'
Assert-True ((Get-ProcessTree -Rows $rows -Roots @(300)).Count -eq 1) 'a process that is its own creator does not loop'
Assert-True ((Get-ProcessTree -Rows $rows -Roots @(999)).Contains(999)) 'a root that has no row is still in the set'

# At rest.
function New-Run([double[]]$Other, $Temp = 50) { @($Other | ForEach-Object { [pscustomobject]@{ otherPct = $_; cpuTempC = $Temp } }) }
$calm = New-Run (@(1) * 10)
Assert-True (Test-AtRest -Samples $calm -RestPct 10 -RestSeconds 10 -HotC 95).atRest 'ten calm seconds are rest'
Assert-True (Test-AtRest -Samples (New-Run (@(80) * 5 + @(2) * 10)) -RestPct 10 -RestSeconds 10 -HotC 95).atRest 'rest is reached after a busy start'
$broken = Test-AtRest -Samples (New-Run (@(2) * 6 + @(30) + @(2) * 5)) -RestPct 10 -RestSeconds 10 -HotC 95
Assert-True (-not $broken.atRest -and $broken.reason -match '30') 'one busy second in the window breaks the rest'
Assert-True (-not (Test-AtRest -Samples (New-Run (@(2) * 9)) -RestPct 10 -RestSeconds 10 -HotC 95).atRest) 'nine samples are not ten seconds'
$hot = Test-AtRest -Samples (New-Run (@(1) * 10) 97) -RestPct 10 -RestSeconds 10 -HotC 95
Assert-True (-not $hot.atRest -and $hot.reason -match '97') 'a hot processor is not at rest'
Assert-True (Test-AtRest -Samples (New-Run (@(1) * 10) $null) -RestPct 10 -RestSeconds 10 -HotC 95).atRest 'an unknown temperature does not block rest'
Assert-True (-not (Test-AtRest -Samples (New-Run (@(10) * 10)) -RestPct 10 -RestSeconds 10 -HotC 95).atRest) 'exactly the limit is not under it'
Assert-True (-not (Test-AtRest -Samples @() -RestPct 10 -RestSeconds 10 -HotC 95).atRest) 'no sample is no rest'

# Join by time.
function New-Sample([string]$Utc, [double]$Other, [double]$Load = 10, [double]$Temp = 60, [double]$Clock = 4000, [double]$Gpu = 1) {
    [pscustomobject]@{ utc = $Utc; lhmOk = $true; otherPct = $Other; cpuLoadPct = $Load; cpuTempC = $Temp; cpuClockMhzMax = $Clock; gpuLoadPct = $Gpu }
}
$samples = @(
    (New-Sample '2026-01-01T10:00:00.200Z' 2 10 60 4000 1),
    (New-Sample '2026-01-01T10:00:01.200Z' 5 40 62 3900 3),
    (New-Sample '2026-01-01T10:00:02.200Z' 25 90 64 3500 8),
    # gap: nothing in the seconds 10:00:03 to 10:00:09
    (New-Sample '2026-01-01T10:00:10.200Z' 3 12 61 4000 1))
$records = @(
    [pscustomobject]@{ name = 'point-same-second'; utc = '2026-01-01T10:00:01.900Z' },
    [pscustomobject]@{ name = 'span'; startUtc = '2026-01-01T10:00:00.900Z'; endUtc = '2026-01-01T10:00:02.100Z' },
    [pscustomobject]@{ name = 'point-nearest'; utc = '2026-01-01T10:00:03.500Z' },
    [pscustomobject]@{ name = 'point-in-gap'; utc = '2026-01-01T10:00:06.000Z' },
    [pscustomobject]@{ name = 'span-in-gap'; startUtc = '2026-01-01T10:00:04.000Z'; endUtc = '2026-01-01T10:00:08.000Z' })
$joined = @(Join-ByTime -Records $records -Samples $samples)
Assert-Equal $joined.Count 5 'one joined record per record'
Assert-True ($joined[0].machine.samples -eq 1 -and $joined[0].machine.maxOtherPct -eq 5) 'a point takes the sample of its second'
Assert-True ($joined[1].machine.samples -eq 3 -and $joined[1].machine.maxOtherPct -eq 25 -and $joined[1].machine.maxCpuLoadPct -eq 90 -and $joined[1].machine.maxCpuTempC -eq 64 -and $joined[1].machine.minCpuClockMhzMax -eq 3500 -and $joined[1].machine.maxGpuLoadPct -eq 8) 'a span takes every sample whose second overlaps it'
Assert-True ($joined[2].machine.samples -eq 1 -and $joined[2].machine.maxOtherPct -eq 25) 'a point with no sample in its second takes the nearest within 1.5 s'
Assert-True ($null -eq $joined[3].machine) 'a point in a gap has no machine'
Assert-True ($null -eq $joined[4].machine) 'a span in a gap has no machine'
Assert-True ($null -eq $records[0].PSObject.Properties['machine']) 'the input records are left as they were'
$fromJson = @(Join-ByTime -Records @('{"utc":"2026-01-01T10:00:01.900Z"}' | ConvertFrom-Json) -Samples $samples)
Assert-True ($fromJson[0].machine.samples -eq 1) 'a record read back from JSON (dates already parsed) joins too'

# Thrown away.
$thrown = @(Set-ThrownAway -Records $joined)
Assert-True (-not $thrown[0].thrown -and $null -eq $thrown[0].thrownReason) 'a calm run is kept'
Assert-True ($thrown[1].thrown -and $thrown[1].thrownReason -match '25') 'over 20 percent is thrown away'
Assert-True ($thrown[3].thrown -and $thrown[3].thrownReason -match 'no machine sample') 'no sample is thrown away'
$edge = @(Set-ThrownAway -Records @(Join-ByTime -Records @([pscustomobject]@{ utc = '2026-01-01T10:00:00.500Z' }) -Samples @(New-Sample '2026-01-01T10:00:00.200Z' 20)))
Assert-True (-not $edge[0].thrown) 'exactly 20 percent is not over it'
$strict = @(Set-ThrownAway -Records $joined -OtherPct 4)
Assert-True ($strict[0].thrown) 'the limit is a parameter'

# Live smoke: only when LibreHardwareMonitor answers on this machine.
$live = $false
try { $null = Invoke-WebRequest -Uri 'http://localhost:8085/data.json' -TimeoutSec 2 -UseBasicParsing; $live = $true } catch { }
if ($live) {
    $now = Get-LhmSample
    Assert-True ($now.lhmOk -and $null -ne $now.cpuLoadPct -and $now.cpuLoadPct -ge 0 -and $now.cpuLoadPct -le 100) 'the live sample has a cpu load between 0 and 100'
    Assert-True ($now.utc -match '^\d{4}-\d{2}-\d{2}T\d{2}[:]\d{2}[:]\d{2}\.\d{3}Z$') 'the live sample carries a utc stamp'
} else {
    Write-Host 'machine-sample.tests.ps1: live LibreHardwareMonitor check SKIPPED (localhost:8085 does not answer)' -ForegroundColor Yellow
}
$down = Get-LhmSample -Url 'http://localhost:1/data.json' -TimeoutSec 1
Assert-True (-not $down.lhmOk -and $null -eq $down.cpuLoadPct) 'a server that does not answer gives lhmOk false and nulls'

Write-Host 'machine-sample.tests.ps1: PASS' -ForegroundColor Green
