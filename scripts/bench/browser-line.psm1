# Helpers of the thin line of the Deckle Browser quality rubric (browser-line.ps1
# runs it, browser-line-score.ps1 scores it). Pure functions where they decide:
# no browser, no machine sampler, so the tests reach them without either.

Set-StrictMode -Version Latest

Import-Module (Join-Path $PSScriptRoot 'machine-sample.psm1')

$script:SmokeChecks = @(
    'smoke-window-opens',
    'smoke-local-page-shown',
    'smoke-page-pixels-shown',
    'smoke-new-tab-line-adds-tab',
    'smoke-tab-close-button-closes-tab'
)
$script:GateChecks = @('popup-after-gesture-opens-one-tab', 'popup-without-gesture-refused')

function Read-JsonLines {
    # One object per line; a blank or half-written line is skipped. Dates stay
    # strings, so a record written back keeps the stamp it was read with.
    [CmdletBinding()]
    param([Parameter(Mandatory)][string]$Path)
    if (-not (Test-Path -LiteralPath $Path)) { return @() }
    $stream = [IO.FileStream]::new($Path, 'Open', 'Read', 'ReadWrite,Delete')
    $reader = [IO.StreamReader]::new($stream)
    $items = [Collections.Generic.List[object]]::new()
    try {
        while ($null -ne ($line = $reader.ReadLine())) {
            if ([string]::IsNullOrWhiteSpace($line)) { continue }
            try { $items.Add(($line | ConvertFrom-Json -DateKind String)) } catch { }
        }
    } finally { $reader.Dispose(); $stream.Dispose() }
    return $items.ToArray()
}

function Write-JsonLines {
    [CmdletBinding()]
    param([Parameter(Mandatory)][string]$Path, [Parameter(Mandatory)][AllowEmptyCollection()][object[]]$Records)
    $lines = @($Records | ForEach-Object { $_ | ConvertTo-Json -Compress -Depth 6 })
    Set-Content -LiteralPath $Path -Value $lines -Encoding utf8
}

function Get-ChecksVerdict {
    # Whether the named checks are all present and all hold. $null when one is
    # missing: the walk did not say. A check written twice counts by its last line.
    [CmdletBinding()]
    param([AllowEmptyCollection()][object[]]$Checks, [Parameter(Mandatory)][string[]]$Names)
    $last = @{}
    foreach ($c in @($Checks)) { if ($null -ne $c -and $c.PSObject.Properties['check']) { $last[[string]$c.check] = [bool]$c.holds } }
    foreach ($n in $Names) { if (-not $last.ContainsKey($n)) { return $null } }
    foreach ($n in $Names) { if (-not $last[$n]) { return $false } }
    return $true
}

function Get-GateHolds {
    [CmdletBinding()]
    param([AllowEmptyCollection()][object[]]$Checks)
    Get-ChecksVerdict -Checks $Checks -Names $script:GateChecks
}

function Get-SmokeVerdict {
    # The rubric's point 20: LHM answered, the exit code is 0, the four steps
    # hold, and the wall time is under 60 s.
    [CmdletBinding()]
    param(
        [AllowEmptyCollection()][object[]]$Checks,
        [Parameter(Mandatory)][bool]$LhmOk,
        [AllowNull()]$ExitCode,
        [Parameter(Mandatory)][double]$Seconds,
        [double]$LimitSeconds = 60
    )
    $reasons = [Collections.Generic.List[string]]::new()
    if (-not $LhmOk) { $reasons.Add('LibreHardwareMonitor did not answer') }
    if ($null -eq $ExitCode -or [int]$ExitCode -ne 0) { $reasons.Add("self-check exit code $(if ($null -eq $ExitCode) { 'none' } else { $ExitCode })") }
    $byName = @{}
    foreach ($c in @($Checks)) { if ($null -ne $c -and $c.PSObject.Properties['check']) { $byName[[string]$c.check] = [bool]$c.holds } }
    foreach ($n in $script:SmokeChecks) {
        if (-not $byName.ContainsKey($n)) { $reasons.Add("step '$n' not recorded") }
        elseif (-not $byName[$n]) { $reasons.Add("step '$n' does not hold") }
    }
    if ($Seconds -ge $LimitSeconds) { $reasons.Add("took $([math]::Round($Seconds, 1)) s (limit $LimitSeconds s)") }
    [pscustomobject]@{ passed = ($reasons.Count -eq 0); reason = ($reasons -join '; ') }
}

function Get-SelfCheckVoid {
    # How self-check.ps1 reports a void run: its last line "self-check: VOID",
    # after the "FAILED: <surface>: void: <why>" lines. $null when the run is
    # not void; else the void failures' lines, without their "FAILED: ".
    [CmdletBinding()]
    param([AllowEmptyString()][string]$Text)
    if ($Text -notmatch '(?m)^self-check: VOID\s*$') { return $null }
    $lines = @([regex]::Matches($Text, '(?m)^FAILED: (.*: void: .*?)\s*$') | ForEach-Object { $_.Groups[1].Value })
    if ($lines.Count -eq 0) { return 'the self-check says VOID, with no void line' }
    return ($lines -join '; ')
}

function Test-FocusGuardViolation {
    # How self-check.ps1 reports one: "FAILED: seen or focused: ...".
    [CmdletBinding()]
    param([AllowEmptyString()][string]$Text)
    return ($Text -match 'FAILED: seen or focused:')
}

function ConvertTo-PressRecords {
    # Lines of pinned-return.jsonl to the records Join-ByTime reads: the span
    # runs from the press to the frame (or to the press, for a timeout).
    [CmdletBinding()]
    param([AllowEmptyCollection()][object[]]$Lines)
    foreach ($l in @($Lines)) {
        $timedOut = [bool]$l.timedOut
        $end = if ($timedOut -or [string]::IsNullOrEmpty([string]$l.frameUtc)) { [string]$l.pressUtc } else { [string]$l.frameUtc }
        [pscustomobject][ordered]@{
            i               = $l.i
            startUtc        = [string]$l.pressUtc
            endUtc          = $end
            ms              = [double]$l.ms
            frames          = $l.frames
            frameDurationMs = $l.frameDurationMs
            awake           = [bool]$l.awake
            timedOut        = $timedOut
        }
    }
}

function Set-AsleepThrownAway {
    # A press on a site that was not awake is D1.4's, not D1.3's. A press
    # already thrown away keeps its own reason.
    [CmdletBinding()]
    param([Parameter(Mandatory)][AllowEmptyCollection()][object[]]$Records)
    foreach ($r in @($Records)) {
        $copy = $r.PSObject.Copy()
        if (-not [bool]$copy.awake -and -not [bool]$copy.thrown) {
            $copy.thrown = $true
            $copy.thrownReason = 'not awake (that would be D1.4)'
        }
        $copy
    }
}

function Get-FrameRange {
    [CmdletBinding()]
    param([AllowEmptyCollection()][object[]]$Records)
    $frames = @(@($Records) | Where-Object { $null -ne $_.frames } | ForEach-Object { [int]$_.frames })
    if ($frames.Count -eq 0) { return [pscustomobject]@{ min = $null; max = $null } }
    $m = $frames | Measure-Object -Minimum -Maximum
    [pscustomobject]@{ min = [int]$m.Minimum; max = [int]$m.Maximum }
}

function Get-StoryRow {
    # The header and the row of one user story in the rubric's user stories
    # table, as a small Markdown table.
    [CmdletBinding()]
    param([Parameter(Mandatory)][string]$RubricText, [Parameter(Mandatory)][string]$Id)
    $lines = $RubricText -split "\r?\n"
    $index = -1
    for ($i = 0; $i -lt $lines.Count; $i++) {
        if ($lines[$i] -match ('^\|\s*' + [regex]::Escape($Id) + '\s*\|')) { $index = $i; break }
    }
    if ($index -lt 0) { throw "The user stories table has no row $Id." }
    # Up through the table to its header line (the one above the |---| line).
    $top = $index
    while ($top -gt 0 -and $lines[$top - 1] -match '^\|') { $top-- }
    if (($top + 1) -ge $lines.Count -or $lines[$top + 1] -notmatch '^\|\s*-') { throw "The table holding $Id has no header." }
    @($lines[$top], $lines[$top + 1], $lines[$index]) -join "`n"
}

function New-StoryText {
    [CmdletBinding()]
    param([Parameter(Mandatory)][string]$Row)
    "$Row`n`nD4.1 is read on the whole panel.`n"
}

function New-CapturesText {
    [CmdletBinding()]
    param([Parameter(Mandatory)][string[]]$ZenFileNames)
    $lines = [Collections.Generic.List[string]]::new()
    $lines.Add("deckle-tabs.png: Deckle's window with eight pinned sites and a tab, panel open.")
    # The media walk pins no site: said, so that a judge does not take the
    # walk's state for a zone missing from the product (two of six did).
    $lines.Add("deckle-media.png: Deckle's window while a tone plays, with the media card. In this state no site has been pinned, so the panel shows no pinned sites.")
    $lines.Add("Both Deckle images are the window's content as its UI framework renders it: the panel is drawn as a user sees it; the web page's own pixels and the window's translucent backdrop are not drawn.")
    foreach ($n in ($ZenFileNames | Sort-Object)) { $lines.Add("${n}: a capture of Zen, the reference (file name: $n).") }
    ($lines -join "`n") + "`n"
}

function Join-LogLines {
    # Each line of a run's log with the machine sample of its second attached.
    # The log's time field is "timestamp" (ISO, with an offset).
    [CmdletBinding()]
    param([AllowEmptyCollection()][object[]]$Lines, [AllowEmptyCollection()][object[]]$Samples)
    $points = @(@($Lines) | ForEach-Object {
        if ($_.PSObject.Properties['timestamp']) {
            $utc = ([DateTimeOffset]::Parse([string]$_.timestamp, [Globalization.CultureInfo]::InvariantCulture)).UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", [Globalization.CultureInfo]::InvariantCulture)
            $copy = $_.PSObject.Copy()
            Add-Member -InputObject $copy -NotePropertyName utc -NotePropertyValue $utc -Force
            $copy
        }
    })
    @(Join-ByTime -Records $points -Samples @($Samples))
}

Export-ModuleMember -Function Read-JsonLines, Write-JsonLines, Get-ChecksVerdict, Get-GateHolds, Get-SmokeVerdict, Get-SelfCheckVoid, Test-FocusGuardViolation, ConvertTo-PressRecords, Set-AsleepThrownAway, Get-FrameRange, Get-StoryRow, New-StoryText, New-CapturesText, Join-LogLines
