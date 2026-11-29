# Machine sampler of the Deckle Browser quality rubric (points 8, 9 and 24).
#
# It reads LibreHardwareMonitor's local web server once a second, measures what
# the other processes of the machine take of the processor, decides whether the
# machine is at rest, and joins the samples to the records of a run by time.
# Everything that decides is a pure function, tested without the machine.

Set-StrictMode -Version Latest

$script:ModulePath = $PSCommandPath

function ConvertTo-LhmNumber {
    # "12.3 %", "45.0 °C", "3,600.0 MHz", "12,3 %", "2 457,0 MB" -> value and unit.
    # Both separators present: the last one is the decimal mark. A comma alone is
    # a decimal comma (LHM prints one decimal for loads, clocks and sizes, so a
    # lone "3,600" is not seen in practice). Several of one separator are thousands.
    param([AllowNull()][AllowEmptyString()][string]$Text)
    if ([string]::IsNullOrWhiteSpace($Text)) { return $null }
    $m = [regex]::Match($Text.Trim(), '^(-?[0-9][0-9.,\s  ]*?)\s*([^0-9\s.,-].*)?$')
    if (-not $m.Success) { return $null }
    $num = [regex]::Replace($m.Groups[1].Value, '[\s  ]', '')
    $lastComma = $num.LastIndexOf(',')
    $lastDot = $num.LastIndexOf('.')
    if ($lastComma -ge 0 -and $lastDot -ge 0) {
        if ($lastComma -gt $lastDot) { $num = $num.Replace('.', '').Replace(',', '.') } else { $num = $num.Replace(',', '') }
    } elseif ($lastComma -ge 0) {
        if (($num.Split(',').Count - 1) -gt 1) { $num = $num.Replace(',', '') } else { $num = $num.Replace(',', '.') }
    } elseif (($num.Split('.').Count - 1) -gt 1) {
        $num = $num.Replace('.', '')
    }
    $value = 0.0
    if (-not [double]::TryParse($num, [Globalization.NumberStyles]::Float, [Globalization.CultureInfo]::InvariantCulture, [ref]$value)) { return $null }
    $unit = if ($m.Groups[2].Success) { $m.Groups[2].Value.Trim() } else { '' }
    return [pscustomobject]@{ value = $value; unit = $unit }
}

function Get-LhmSensors {
    # Flattens the node tree into its sensors: a node with a SensorId (or a Type)
    # and a value. Hardware and group nodes carry neither.
    param($Node)
    $stack = [Collections.Generic.Stack[object]]::new()
    $stack.Push($Node)
    while ($stack.Count -gt 0) {
        $n = $stack.Pop()
        if ($null -eq $n) { continue }
        $props = $n.PSObject.Properties.Name
        $id = if ($props -contains 'SensorId') { [string]$n.SensorId } else { '' }
        $type = if ($props -contains 'Type') { [string]$n.Type } else { '' }
        if ($id -or $type) {
            $segments = @($id.Split('/', [StringSplitOptions]::RemoveEmptyEntries))
            $kind = if ($type) { $type.ToLowerInvariant() } elseif ($segments.Count -ge 2) { $segments[-2].ToLowerInvariant() } else { '' }
            $hardware = if ($segments.Count -ge 1) { $segments[0].ToLowerInvariant() } else { '' }
            $parsed = ConvertTo-LhmNumber -Text ([string]$n.Value)
            if ($null -ne $parsed) {
                [pscustomobject]@{ hardware = $hardware; kind = $kind; text = [string]$n.Text; value = $parsed.value; unit = $parsed.unit }
            }
        }
        if ($props -contains 'Children' -and $null -ne $n.Children) {
            foreach ($child in $n.Children) { $stack.Push($child) }
        }
    }
}

function ConvertFrom-LhmData {
    [CmdletBinding()]
    param([Parameter(Mandatory)][string]$Json)

    $tree = $Json | ConvertFrom-Json -Depth 100
    $sensors = @(Get-LhmSensors -Node $tree)
    $cpu = @($sensors | Where-Object { $_.hardware -match 'cpu$' })
    $gpu = @($sensors | Where-Object { $_.hardware -like 'gpu*' })
    $ram = @($sensors | Where-Object { $_.hardware -eq 'ram' })

    $cpuLoad = $cpu | Where-Object { $_.kind -eq 'load' -and $_.text -match '^(CPU )?Total$' } | Select-Object -First 1

    # Package temperature when the CPU has one ("CPU Package" on Intel, "Tctl" on
    # AMD, which is its package reading); else the highest CPU temperature.
    $temps = @($cpu | Where-Object { $_.kind -eq 'temperature' })
    $tempPackage = $temps | Where-Object { $_.text -match 'Package|Tctl' } | Select-Object -First 1
    $cpuTemp = $null
    if ($tempPackage) { $cpuTemp = $tempPackage.value }
    elseif ($temps.Count -gt 0) { $cpuTemp = ($temps | Measure-Object -Property value -Maximum).Maximum }

    # Core clocks: "Core #n" only, not the "(Effective)" ones nor the bus speed.
    $clocks = @($cpu | Where-Object { $_.kind -eq 'clock' -and $_.text -match '^(CPU )?Core #\d+$' })
    $clockMax = $null; $clockAvg = $null
    if ($clocks.Count -gt 0) {
        $stats = $clocks | Measure-Object -Property value -Maximum -Average
        $clockMax = $stats.Maximum
        $clockAvg = [math]::Round($stats.Average, 1)
    }

    # GPU load: the higher of the "GPU Core" and "D3D 3D" loads (the first is the
    # engine's busy share, the second what Windows says drew 3D, and one of them
    # can be missing by driver). With neither, the highest GPU load sensor.
    $gpuLoads = @($gpu | Where-Object { $_.kind -eq 'load' })
    $gpuMain = @($gpuLoads | Where-Object { $_.text -match '^(GPU Core|D3D 3D)$' })
    $gpuLoad = $null
    if ($gpuMain.Count -gt 0) { $gpuLoad = ($gpuMain | Measure-Object -Property value -Maximum).Maximum }
    elseif ($gpuLoads.Count -gt 0) { $gpuLoad = ($gpuLoads | Measure-Object -Property value -Maximum).Maximum }

    $gpuMem = $gpu | Where-Object { $_.text -eq 'GPU Memory Used' } | Select-Object -First 1
    if (-not $gpuMem) { $gpuMem = $gpu | Where-Object { $_.text -eq 'D3D Dedicated Memory Used' } | Select-Object -First 1 }
    $gpuMemMb = $null
    if ($gpuMem) { $gpuMemMb = if ($gpuMem.unit -eq 'GB') { $gpuMem.value * 1024 } else { $gpuMem.value } }

    $ramUsed = $ram | Where-Object { $_.kind -eq 'load' -and $_.text -eq 'Memory' } | Select-Object -First 1

    [pscustomobject][ordered]@{
        cpuLoadPct      = if ($cpuLoad) { $cpuLoad.value } else { $null }
        cpuTempC        = $cpuTemp
        cpuClockMhzMax  = $clockMax
        cpuClockMhzAvg  = $clockAvg
        gpuLoadPct      = $gpuLoad
        gpuMemoryUsedMb = $gpuMemMb
        ramUsedPct      = if ($ramUsed) { $ramUsed.value } else { $null }
    }
}

function Get-UtcStamp {
    (Get-Date).ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", [Globalization.CultureInfo]::InvariantCulture)
}

function Get-LhmSample {
    [CmdletBinding()]
    param(
        [string]$Url = 'http://localhost:8085/data.json',
        [int]$TimeoutSec = 2
    )
    $utc = Get-UtcStamp
    try {
        $response = Invoke-WebRequest -Uri $Url -TimeoutSec $TimeoutSec -UseBasicParsing -ErrorAction Stop
        $data = ConvertFrom-LhmData -Json ([string]$response.Content)
        $ok = $true
    } catch {
        $data = ConvertFrom-LhmData -Json '{"Text":"Sensor","Children":[]}'
        $ok = $false
    }
    $sample = [ordered]@{ utc = $utc; lhmOk = $ok }
    foreach ($p in $data.PSObject.Properties) { $sample[$p.Name] = $p.Value }
    [pscustomobject]$sample
}

function Get-ProcessTree {
    # The pids of the roots and of all their descendants, through CreatingProcessID.
    [CmdletBinding()]
    param([Parameter(Mandatory)][AllowEmptyCollection()][object[]]$Rows, [Parameter(Mandatory)][int[]]$Roots)
    $children = @{}
    foreach ($row in $Rows) {
        $parent = [int]$row.CreatingProcessID
        if (-not $children.ContainsKey($parent)) { $children[$parent] = [Collections.Generic.List[int]]::new() }
        $children[$parent].Add([int]$row.IDProcess)
    }
    $seen = [Collections.Generic.HashSet[int]]::new()
    $queue = [Collections.Generic.Queue[int]]::new()
    foreach ($root in $Roots) { if ($seen.Add($root)) { $queue.Enqueue($root) } }
    while ($queue.Count -gt 0) {
        $current = $queue.Dequeue()
        if ($children.ContainsKey($current)) {
            foreach ($child in $children[$current]) { if ($seen.Add($child)) { $queue.Enqueue($child) } }
        }
    }
    , $seen
}

function Get-OtherProcessCpu {
    # PercentProcessorTime is per core: divided by the logical processor count it
    # is a share of the whole processor. The CIM provider's own host (WmiPrvSE) is
    # outside the tree and counts as another process: it is a few tenths of a percent.
    [CmdletBinding()]
    param([Parameter(Mandatory)][int[]]$ExcludeTreeOf)
    $rows = @(Get-CimInstance -ClassName Win32_PerfFormattedData_PerfProc_Process -Property IDProcess, CreatingProcessID, Name, PercentProcessorTime)
    $excluded = Get-ProcessTree -Rows $rows -Roots $ExcludeTreeOf
    $cores = [Environment]::ProcessorCount
    $others = @($rows | Where-Object { $_.Name -ne '_Total' -and $_.Name -ne 'Idle' -and -not $excluded.Contains([int]$_.IDProcess) } |
        ForEach-Object { [pscustomobject]@{ name = ($_.Name -replace '#\d+$', ''); pct = [math]::Round([double]$_.PercentProcessorTime / $cores, 1) } })
    $total = 0.0
    foreach ($o in $others) { $total += $o.pct }
    [pscustomobject]@{
        otherPct = [math]::Round($total, 1)
        top      = @($others | Sort-Object -Property pct -Descending | Select-Object -First 3)
    }
}

function Get-MachineSampleNow {
    param([int[]]$ExcludeTreeOf, [string]$Url = 'http://localhost:8085/data.json')
    $sample = Get-LhmSample -Url $Url
    $cpu = Get-OtherProcessCpu -ExcludeTreeOf $ExcludeTreeOf
    $merged = [ordered]@{}
    foreach ($p in $sample.PSObject.Properties) { $merged[$p.Name] = $p.Value }
    $merged['otherPct'] = $cpu.otherPct
    $merged['top'] = $cpu.top
    [pscustomobject]$merged
}

function Start-MachineSampler {
    # A thread job: no window, no extra process. Its own CPU is in the runner's
    # process, which the runner passes in ExcludeTreeOf, so it never counts in otherPct.
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$OutFile,
        [Parameter(Mandatory)][int[]]$ExcludeTreeOf,
        [double]$IntervalSec = 1,
        [int]$MaxSeconds = 3600
    )
    $folder = Split-Path -Parent ([IO.Path]::GetFullPath($OutFile))
    if ($folder -and -not (Test-Path -LiteralPath $folder)) { $null = New-Item -ItemType Directory -Path $folder }
    Start-ThreadJob -Name 'machine-sampler' -ArgumentList $script:ModulePath, ([IO.Path]::GetFullPath($OutFile)), $ExcludeTreeOf, $IntervalSec, $MaxSeconds -ScriptBlock {
        param($modulePath, $outFile, $exclude, $interval, $maxSeconds)
        Import-Module $modulePath -Force
        $clock = [Diagnostics.Stopwatch]::StartNew()
        $tick = 0
        while ($clock.Elapsed.TotalSeconds -lt $maxSeconds) {
            $line = Get-MachineSampleNow -ExcludeTreeOf $exclude | ConvertTo-Json -Compress -Depth 4
            Add-Content -LiteralPath $outFile -Value $line -Encoding utf8
            $tick++
            $wait = ($tick * $interval * 1000) - $clock.ElapsedMilliseconds
            if ($wait -gt 0) { Start-Sleep -Milliseconds ([int]$wait) }
        }
    }
}

function Stop-MachineSampler {
    [CmdletBinding()]
    param([Parameter(Mandatory)]$Job)
    Stop-Job -Job $Job -ErrorAction SilentlyContinue
    Remove-Job -Job $Job -Force -ErrorAction SilentlyContinue
}

function Test-AtRest {
    # At rest: the last RestSeconds samples all under RestPct, and the processor
    # not hot (the last temperature, when known, under HotC).
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][AllowEmptyCollection()][object[]]$Samples,
        [double]$RestPct = 10,
        [int]$RestSeconds = 10,
        [double]$HotC = 95
    )
    $all = @($Samples)
    if ($all.Count -lt $RestSeconds) {
        return [pscustomobject]@{ atRest = $false; reason = "only $($all.Count) of $RestSeconds samples" }
    }
    $window = @($all | Select-Object -Last $RestSeconds)
    $busy = @($window | Where-Object { $null -eq $_.otherPct -or [double]$_.otherPct -ge $RestPct })
    if ($busy.Count -gt 0) {
        $peak = ($window | Where-Object { $null -ne $_.otherPct } | Measure-Object -Property otherPct -Maximum).Maximum
        return [pscustomobject]@{ atRest = $false; reason = "other processes at $peak % (limit $RestPct %) within the last $RestSeconds s" }
    }
    $last = $window[-1]
    if ($null -ne $last.cpuTempC -and [double]$last.cpuTempC -ge $HotC) {
        return [pscustomobject]@{ atRest = $false; reason = "processor at $($last.cpuTempC) C (limit $HotC C)" }
    }
    [pscustomobject]@{ atRest = $true; reason = '' }
}

function Wait-MachineAtRest {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][int[]]$ExcludeTreeOf,
        [int]$MaxWaitSec = 600,
        [double]$RestPct = 10,
        [int]$RestSeconds = 10,
        [double]$HotC = 95
    )
    $clock = [Diagnostics.Stopwatch]::StartNew()
    $samples = [Collections.Generic.List[object]]::new()
    $tick = 0
    do {
        $sample = Get-MachineSampleNow -ExcludeTreeOf $ExcludeTreeOf
        $samples.Add($sample)
        $verdict = Test-AtRest -Samples $samples.ToArray() -RestPct $RestPct -RestSeconds $RestSeconds -HotC $HotC
        if ($verdict.atRest) { break }
        $tick++
        $wait = ($tick * 1000) - $clock.ElapsedMilliseconds
        if ($wait -gt 0) { Start-Sleep -Milliseconds ([int]$wait) }
    } while ($clock.Elapsed.TotalSeconds -lt $MaxWaitSec)
    [pscustomobject]@{
        atRest       = [bool]$verdict.atRest
        waitedSec    = [math]::Round($clock.Elapsed.TotalSeconds, 1)
        lastOtherPct = $sample.otherPct
        cpuTempC     = $sample.cpuTempC
        reason       = if ($verdict.atRest) { '' } else { "no rest within $MaxWaitSec s: $($verdict.reason)" }
    }
}

function ConvertTo-UtcDateTime {
    # ConvertFrom-Json turns ISO strings into DateTime on its own; accept both.
    param($Value)
    if ($null -eq $Value) { return $null }
    if ($Value -is [DateTime]) { return $Value.ToUniversalTime() }
    if ($Value -is [DateTimeOffset]) { return $Value.UtcDateTime }
    [DateTimeOffset]::Parse([string]$Value, [Globalization.CultureInfo]::InvariantCulture, [Globalization.DateTimeStyles]::AssumeUniversal).UtcDateTime
}

function Copy-Record {
    param($Record)
    if ($Record -is [Collections.IDictionary]) { return [pscustomobject]$Record }
    $Record.PSObject.Copy()
}

function Get-RecordProperty {
    param($Record, [string]$Name)
    $p = $Record.PSObject.Properties[$Name]
    if ($p) { $p.Value } else { $null }
}

function Get-MaxOrNull {
    param([object[]]$Items, [string]$Property)
    $values = @($Items | ForEach-Object { Get-RecordProperty $_ $Property } | Where-Object { $null -ne $_ })
    if ($values.Count -eq 0) { return $null }
    ($values | Measure-Object -Maximum).Maximum
}

function Get-MinOrNull {
    param([object[]]$Items, [string]$Property)
    $values = @($Items | ForEach-Object { Get-RecordProperty $_ $Property } | Where-Object { $null -ne $_ })
    if ($values.Count -eq 0) { return $null }
    ($values | Measure-Object -Minimum).Minimum
}

function Join-ByTime {
    # A sample covers its whole second [floor(utc), +1 s). A span record takes the
    # samples whose second overlaps it. A point record takes the sample of its own
    # second or, with none, the nearest within 1.5 s.
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][AllowEmptyCollection()][object[]]$Records,
        [Parameter(Mandatory)][AllowEmptyCollection()][object[]]$Samples
    )
    $timed = @($Samples | ForEach-Object {
        $t = ConvertTo-UtcDateTime (Get-RecordProperty $_ 'utc')
        $start = [DateTime]::new($t.Ticks - ($t.Ticks % [TimeSpan]::TicksPerSecond), [DateTimeKind]::Utc)
        [pscustomobject]@{ at = $t; start = $start; end = $start.AddSeconds(1); sample = $_ }
    })
    foreach ($record in $Records) {
        $startRaw = Get-RecordProperty $record 'startUtc'
        $endRaw = Get-RecordProperty $record 'endUtc'
        $near = @()
        if ($null -ne $startRaw -and $null -ne $endRaw) {
            $from = ConvertTo-UtcDateTime $startRaw
            $to = ConvertTo-UtcDateTime $endRaw
            $near = @($timed | Where-Object { $_.start -le $to -and $_.end -gt $from })
        } else {
            $at = ConvertTo-UtcDateTime (Get-RecordProperty $record 'utc')
            if ($null -ne $at) {
                $near = @($timed | Where-Object { $_.start -le $at -and $_.end -gt $at })
                if ($near.Count -eq 0) {
                    $best = $timed | Sort-Object { [math]::Abs(($_.at - $at).TotalSeconds) } | Select-Object -First 1
                    if ($best -and [math]::Abs(($best.at - $at).TotalSeconds) -le 1.5) { $near = @($best) }
                }
            }
        }
        $copy = Copy-Record $record
        $machine = $null
        if ($near.Count -gt 0) {
            $picked = @($near | ForEach-Object { $_.sample })
            $machine = [pscustomobject][ordered]@{
                maxOtherPct        = Get-MaxOrNull $picked 'otherPct'
                maxCpuLoadPct      = Get-MaxOrNull $picked 'cpuLoadPct'
                maxCpuTempC        = Get-MaxOrNull $picked 'cpuTempC'
                minCpuClockMhzMax  = Get-MinOrNull $picked 'cpuClockMhzMax'
                maxGpuLoadPct      = Get-MaxOrNull $picked 'gpuLoadPct'
                samples            = $picked.Count
            }
        }
        Add-Member -InputObject $copy -NotePropertyName machine -NotePropertyValue $machine -Force
        $copy
    }
}

function Set-ThrownAway {
    # A run is thrown away when another process took more than OtherPct of the
    # processor during it, or when no sample shows that none did.
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][AllowEmptyCollection()][object[]]$Records,
        [double]$OtherPct = 20
    )
    foreach ($record in $Records) {
        $copy = Copy-Record $record
        $machine = Get-RecordProperty $copy 'machine'
        $thrown = $false
        $reason = $null
        if ($null -eq $machine) {
            $thrown = $true
            $reason = 'no machine sample: the rest cannot be shown'
        } else {
            $peak = Get-RecordProperty $machine 'maxOtherPct'
            if ($null -eq $peak) {
                $thrown = $true
                $reason = 'no process reading: the rest cannot be shown'
            } elseif ([double]$peak -gt $OtherPct) {
                $thrown = $true
                $reason = "another process took $peak % of the processor (limit $OtherPct %)"
            }
        }
        Add-Member -InputObject $copy -NotePropertyName thrown -NotePropertyValue $thrown -Force
        Add-Member -InputObject $copy -NotePropertyName thrownReason -NotePropertyValue $reason -Force
        $copy
    }
}

Export-ModuleMember -Function Get-MachineSampleNow, ConvertFrom-LhmData, Get-LhmSample, Get-ProcessTree, Get-OtherProcessCpu, Start-MachineSampler, Stop-MachineSampler, Test-AtRest, Wait-MachineAtRest, Join-ByTime, Set-ThrownAway
