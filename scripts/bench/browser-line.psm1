# Helpers of the thin line of the Deckle Browser quality rubric (browser-line.ps1
# runs it, browser-line-score.ps1 scores it). Pure functions where they decide:
# no browser, no machine sampler, so the tests reach them without either.

Set-StrictMode -Version Latest

Import-Module (Join-Path $PSScriptRoot 'machine-sample.psm1')
Import-Module (Join-Path $PSScriptRoot 'rubric-score.psm1')

$script:SmokeChecks = @(
    'smoke-window-opens',
    'smoke-local-page-shown',
    'smoke-page-pixels-shown',
    'smoke-new-tab-line-adds-tab',
    'smoke-tab-close-button-closes-tab'
)
$script:GateChecks = @('popup-after-gesture-opens-one-tab', 'popup-without-gesture-refused')

# The log's own words, read in src/Deckle.Diagnostics (see the functions below):
#  - an exception travels in the payload field ex_type (the type's short name,
#    empty when there is none; ExceptionTypeName.Of); an unhandled one is the
#    Error event UnhandledException, a survived one the Warning SurvivedException;
#  - the log file (log.jsonl) keeps every Warning and above, every Milestone
#    (milestone=true) and every Summary (summary=true): that is the default
#    verbosity, the file records nothing else;
#  - a start is a milestone named *Started or *Starting, its end a milestone
#    carrying the same work_id (the app's own pair: the same session and pid),
#    with an outcome field and a duration field.
$script:OutcomeFields = @('outcome', 'end_reason')
$script:DurationFields = @('duration_ms', 'elapsed_ms', 'duration_s', 'uptime_s')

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

function Get-PressField {
    # A field of a line of pinned-return.jsonl or timed.jsonl; $null when the line has none.
    param($Line, [string]$Name)
    $p = $Line.PSObject.Properties[$Name]
    if ($p) { $p.Value } else { $null }
}

function ConvertTo-PressRecords {
    # Lines of pinned-return.jsonl or timed.jsonl to the records Join-ByTime reads:
    # the span runs from the press to its end (the frame, or the end the gesture
    # names), or to the press for a timeout. A line of timed.jsonl names its gesture;
    # one of pinned-return.jsonl does not, and takes Gesture when it is given. What
    # only timed.jsonl says (warmup, via, asleep, void and its reason) is kept when
    # the line has it.
    [CmdletBinding()]
    param([AllowEmptyCollection()][object[]]$Lines, [string]$Gesture)
    foreach ($l in @($Lines)) {
        $timedOut = [bool]$l.timedOut
        $endText = [string](Get-PressField $l 'endUtc')
        if (-not $endText) { $endText = [string](Get-PressField $l 'frameUtc') }
        $end = if ($timedOut -or [string]::IsNullOrEmpty($endText)) { [string]$l.pressUtc } else { $endText }
        $awake = Get-PressField $l 'awake'
        $record = [ordered]@{
            i               = $l.i
            startUtc        = [string]$l.pressUtc
            endUtc          = $end
            ms              = [double]$l.ms
            frames          = $l.frames
            frameDurationMs = $l.frameDurationMs
            awake           = if ($null -eq $awake) { $true } else { [bool]$awake }
            timedOut        = $timedOut
        }
        # (PowerShell names are not case-sensitive: the parameter is Gesture, so the line's own is another word.)
        $named = Get-PressField $l 'gesture'
        if (-not $named) { $named = $Gesture }
        if ($named) { $record.gesture = [string]$named }
        foreach ($name in 'warmup', 'asleep', 'void') {
            $v = Get-PressField $l $name
            if ($null -ne $v) { $record[$name] = [bool]$v }
        }
        foreach ($name in 'via', 'voidReason') {
            $v = Get-PressField $l $name
            if ($null -ne $v) { $record[$name] = [string]$v }
        }
        [pscustomobject]$record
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

function Set-AwakeThrownAway {
    # D1.4's press is on a site that was asleep. A press recorded asleep=false found it awake: it
    # is not a wake, and is thrown away. A record without the field (any other gesture) is left.
    [CmdletBinding()]
    param([Parameter(Mandatory)][AllowEmptyCollection()][object[]]$Records)
    foreach ($r in @($Records)) {
        $copy = $r.PSObject.Copy()
        if ($null -ne $copy.PSObject.Properties['asleep'] -and -not [bool]$copy.asleep -and -not [bool]$copy.thrown) {
            $copy.thrown = $true
            $copy.thrownReason = 'awake before the press (that would be D1.3)'
        }
        $copy
    }
}

function Set-VoidThrownAway {
    # A press the walk recorded void (its reason is the walk's) is thrown away, with that reason.
    [CmdletBinding()]
    param([Parameter(Mandatory)][AllowEmptyCollection()][object[]]$Records)
    foreach ($r in @($Records)) {
        $copy = $r.PSObject.Copy()
        if ($null -ne $copy.PSObject.Properties['void'] -and [bool]$copy.void -and -not [bool]$copy.thrown) {
            $copy.thrown = $true
            $copy.thrownReason = "void: $($copy.voidReason)"
        }
        $copy
    }
}

# Which gestures of timed.jsonl make which rule of D1 (D1.2 is the worst of its gestures).
$script:TimedRules = [ordered]@{
    'd1.2' = @('show-loaded-tab', 'close-tab-shows-neighbour', 'panel-close', 'panel-open', 'new-empty-tab', 'focus-address')
    'd1.3' = @('pinned-return')
    'd1.4' = @('wake-pinned')
    'd1.5' = @('enter-to-navigation-start')
    'd1.6' = @('enter-to-content-shown')
    'd1.7' = @('type-to-suggestions')
}

function Get-GestureMeasure {
    # One gesture's measure: the 95th percentile of its kept runs, warm-up presses left out, by Get-TimedMeasure.
    [CmdletBinding()]
    param([Parameter(Mandatory)][AllowEmptyCollection()][object[]]$Records, [Parameter(Mandatory)][string]$Gesture)
    $runs = @(@($Records) | Where-Object {
            $g = Get-PressField $_ 'gesture'
            $w = Get-PressField $_ 'warmup'
            $g -eq $Gesture -and -not [bool]$w
        })
    $measure = Get-TimedMeasure -Runs $runs
    $kept = @($runs | Where-Object { -not $_.thrown })
    $because = @($runs | Where-Object { $_.thrown } | Group-Object { [string]$_.thrownReason } | Sort-Object Count -Descending |
            ForEach-Object { "$($_.Count) x $($_.Name)" })
    [pscustomobject][ordered]@{
        gesture      = $Gesture
        made         = $measure.made
        thrown       = $measure.thrown
        kept         = $measure.kept
        p95          = $measure.p95
        worst        = $measure.worst
        min          = $(if ($kept.Count -gt 0) { ($kept | Measure-Object -Property ms -Minimum).Minimum } else { $null })
        timedOut     = @($kept | Where-Object { [bool]$_.timedOut }).Count
        void         = $measure.void
        voidReasons  = $measure.voidReasons
        thrownBecause = [string[]]$because
        frames       = Get-FrameRange -Records $kept
    }
}

function Get-TimedRuleMeasures {
    # The measure of each rule of the timed target, from the judged presses (thrown set): one per rule,
    # in the order of the table above. D1.2 holds each gesture's measure and takes the highest p95 as its
    # own; it is void when one of its gestures is.
    [CmdletBinding()]
    param([Parameter(Mandatory)][AllowEmptyCollection()][object[]]$Records)
    $result = [ordered]@{}
    foreach ($rule in $script:TimedRules.Keys) {
        $gestures = @($script:TimedRules[$rule] | ForEach-Object { Get-GestureMeasure -Records $Records -Gesture $_ })
        if ($rule -ne 'd1.2') {
            $result[$rule] = $gestures[0]
            continue
        }
        $voidReasons = @($gestures | Where-Object { $_.void } | ForEach-Object { $g = $_.gesture; $_.voidReasons | ForEach-Object { "${g}: $_" } })
        $withP95 = @($gestures | Where-Object { $null -ne $_.p95 })
        $top = if ($withP95.Count -gt 0) { $withP95 | Sort-Object { [double]$_.p95 } -Descending | Select-Object -First 1 } else { $null }
        $result[$rule] = [pscustomobject][ordered]@{
            made        = ($gestures | Measure-Object -Property made -Sum).Sum
            thrown      = ($gestures | Measure-Object -Property thrown -Sum).Sum
            kept        = ($gestures | Measure-Object -Property kept -Sum).Sum
            p95         = $(if ($top) { $top.p95 } else { $null })
            worstGesture = $(if ($top) { $top.gesture } else { $null })
            worst       = $(if ($withP95.Count -gt 0) { ($withP95 | Measure-Object -Property worst -Maximum).Maximum } else { $null })
            void        = ($voidReasons.Count -gt 0)
            voidReasons = [string[]]$voidReasons
            gestures    = $gestures
        }
    }
    $result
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

function Get-LineField {
    # A field of a parsed log line, or $null: the top level first, then the payload.
    [CmdletBinding()]
    param($Line, [Parameter(Mandatory)][string]$Name)
    if ($null -eq $Line) { return $null }
    $payload = $Line.PSObject.Properties['payload']
    if ($payload -and $null -ne $payload.Value) {
        $p = $payload.Value.PSObject.Properties[$Name]
        if ($p) { return $p.Value }
    }
    $top = $Line.PSObject.Properties[$Name]
    if ($top) { return $top.Value }
    return $null
}

function Get-LineStrings {
    # Every string value of a parsed line, however deep.
    [CmdletBinding()]
    param($Value)
    if ($null -eq $Value) { return }
    if ($Value -is [string]) { $Value; return }
    if ($Value -is [ValueType]) { return }
    if ($Value -is [System.Collections.IEnumerable]) { foreach ($v in $Value) { Get-LineStrings $v }; return }
    foreach ($p in @($Value.PSObject.Properties)) { Get-LineStrings $p.Value }
}

function Test-DefaultVerbosityLine {
    # The log file records what the default admits: a Warning or worse, a
    # milestone, a summary. Anything else would be detail the file does not keep.
    [CmdletBinding()]
    param($Line)
    $level = [string](Get-LineField $Line 'level')
    if ($level -in 'Warning', 'Error', 'Critical') { return $true }
    $m = $Line.PSObject.Properties['milestone']; if ($m -and [bool]$m.Value) { return $true }
    $s = $Line.PSObject.Properties['summary']; if ($s -and [bool]$s.Value) { return $true }
    return $false
}

function ConvertTo-Instant([string]$Text) {
    [DateTimeOffset]::Parse($Text, [Globalization.CultureInfo]::InvariantCulture, [Globalization.DateTimeStyles]::AssumeUniversal)
}

function Get-LogFailures {
    # D6.3: no crash, no unhandled exception, no survived exception in the logs
    # of the whole pass. -Logs: a hashtable, a label to the parsed lines of one
    # log. -Texts: the self-check texts. Counts and event names only.
    [CmdletBinding()]
    param([hashtable]$Logs = @{}, [string[]]$Texts = @())
    $errors = 0; $exceptions = 0; $events = [Collections.Generic.SortedSet[string]]::new()
    $crash = $false
    foreach ($label in $Logs.Keys) {
        foreach ($line in @($Logs[$label])) {
            if ($null -eq $line) { continue }
            $level = [string](Get-LineField $line 'level')
            $isError = $level -in 'Error', 'Critical'
            $exType = [string](Get-LineField $line 'ex_type')
            $isException = -not [string]::IsNullOrEmpty($exType)
            if ($isError) { $errors++ }
            if ($isException) { $exceptions++ }
            if ($isError -or $isException) { [void]$events.Add([string](Get-LineField $line 'event')) }
        }
    }
    foreach ($t in @($Texts)) { if ($t -match '(?m)^FAILED: crash:') { $crash = $true } }
    $holds = ($errors -eq 0 -and $exceptions -eq 0 -and -not $crash)
    $detail = "error lines=$errors; exception lines=$exceptions; crash=$($crash.ToString().ToLowerInvariant()); events=$($events -join ',')"
    [pscustomobject]@{ holds = $holds; errorLines = $errors; exceptionLines = $exceptions; crash = $crash; events = @($events); detail = $detail }
}

function Get-LogLeaks {
    # D7.12: no address, no domain and no page title in the log or the trace.
    # -Names: hosts, files and titles (the scan's names). 127.0.0.1 is the
    # address. Every string value of every line is searched; the value found is
    # never written, only a count per kind and the event names.
    [CmdletBinding()]
    param([hashtable]$Logs = @{}, [Parameter(Mandatory)]$Names)
    $kinds = [ordered]@{
        host    = @(Get-LineField $Names 'hosts' | Where-Object { $_ })
        file    = @(Get-LineField $Names 'files' | Where-Object { $_ })
        title   = @(Get-LineField $Names 'titles' | Where-Object { $_ })
        address = @('127.0.0.1')
    }
    $counts = [ordered]@{ host = 0; file = 0; title = 0; address = 0 }
    $events = [Collections.Generic.SortedSet[string]]::new()
    foreach ($label in $Logs.Keys) {
        foreach ($line in @($Logs[$label])) {
            if ($null -eq $line) { continue }
            $strings = @(Get-LineStrings $line)
            $found = $false
            foreach ($kind in $kinds.Keys) {
                $hit = $false
                foreach ($name in $kinds[$kind]) {
                    foreach ($s in $strings) { if ($s.IndexOf([string]$name, [StringComparison]::OrdinalIgnoreCase) -ge 0) { $hit = $true; break } }
                    if ($hit) { break }
                }
                if ($hit) { $counts[$kind]++; $found = $true }
            }
            if ($found) { [void]$events.Add([string](Get-LineField $line 'event')) }
        }
    }
    $total = ($counts.Values | Measure-Object -Sum).Sum
    $detail = "lines with a host=$($counts.host); a file name=$($counts.file); a title=$($counts.title); an address=$($counts.address); events=$($events -join ',')"
    [pscustomobject]@{ holds = ($total -eq 0); counts = [pscustomobject]$counts; events = @($events); detail = $detail }
}

function Get-LogPairs {
    # D10.2: every start has its end, with an outcome and a duration. A start is
    # a milestone named *Started or *Starting; it is paired by its work_id (and
    # its provider), or by session and pid for the app's own start. Its end is
    # another milestone (or a Warning or worse) with the same key. $null when
    # the log holds no start at all.
    [CmdletBinding()]
    param([AllowEmptyCollection()][object[]]$Lines)
    $key = {
        param($l)
        $w = Get-LineField $l 'work_id'
        if (-not [string]::IsNullOrEmpty([string]$w)) { return "$(Get-LineField $l 'provider')|$w" }
        $s = Get-LineField $l 'session'; $p = Get-LineField $l 'pid'
        if ($s -and $null -ne $p) { return "app|$s|$p" }
        return $null
    }
    $isStart = { param($l) $m = $l.PSObject.Properties['milestone']; ($m -and [bool]$m.Value) -and ([string]$l.event -match '(Started|Starting)$') }
    $starts = [Collections.Generic.List[object]]::new()
    $endsByKey = @{}
    foreach ($l in @($Lines)) {
        if ($null -eq $l -or -not $l.PSObject.Properties['event']) { continue }
        if (& $isStart $l) { $starts.Add($l); continue }
        $level = [string](Get-LineField $l 'level')
        $m = $l.PSObject.Properties['milestone']
        if (-not (($m -and [bool]$m.Value) -or $level -in 'Warning', 'Error', 'Critical')) { continue }
        $k = & $key $l
        if ($null -eq $k) { continue }
        if (-not $endsByKey.ContainsKey($k)) { $endsByKey[$k] = [Collections.Generic.List[object]]::new() }
        $endsByKey[$k].Add($l)
    }
    if ($starts.Count -eq 0) { return $null }
    $unpaired = 0; $noOutcome = 0; $noDuration = 0; $ends = 0
    $names = [Collections.Generic.SortedSet[string]]::new()
    foreach ($s in $starts) {
        $k = & $key $s
        $mine = @(if ($null -ne $k -and $endsByKey.ContainsKey($k)) { $endsByKey[$k].ToArray() })
        if ($mine.Count -eq 0) { $unpaired++; [void]$names.Add([string]$s.event); continue }
        $ends++
        # Progress lines of the same work may come between: the last line is the end.
        $end = $mine[$mine.Count - 1]
        $hasOutcome = @($script:OutcomeFields | Where-Object { -not [string]::IsNullOrEmpty([string](Get-LineField $end $_)) }).Count -gt 0
        $hasDuration = @($script:DurationFields | Where-Object { $null -ne (Get-LineField $end $_) }).Count -gt 0
        if (-not $hasOutcome) { $noOutcome++; [void]$names.Add([string]$end.event) }
        if (-not $hasDuration) { $noDuration++; [void]$names.Add([string]$end.event) }
    }
    $holds = ($unpaired -eq 0 -and $noOutcome -eq 0 -and $noDuration -eq 0)
    $detail = "starts=$($starts.Count); ends=$ends; unpaired=$unpaired; ends without outcome=$noOutcome; ends without duration=$noDuration; events=$($names -join ',')"
    [pscustomobject]@{ holds = $holds; starts = $starts.Count; ends = $ends; unpaired = $unpaired; missingOutcome = $noOutcome; missingDuration = $noDuration; events = @($names); detail = $detail }
}

function Get-LinesPerGesture {
    # D10.4: the lines of the log at the default verbosity (all the log file
    # holds), from the first GestureStarted to the last GestureEnded, over the
    # number of gesture starts. $null when no gesture started.
    [CmdletBinding()]
    param([AllowEmptyCollection()][object[]]$Lines)
    $kept = @(@($Lines) | Where-Object { $null -ne $_ -and (Test-DefaultVerbosityLine $_) })
    $starts = 0; $first = -1; $last = -1
    for ($i = 0; $i -lt $kept.Count; $i++) {
        $e = [string](Get-LineField $kept[$i] 'event')
        if ($e -eq 'GestureStarted') { $starts++; if ($first -lt 0) { $first = $i } }
        elseif ($e -eq 'GestureEnded') { $last = $i }
    }
    if ($starts -eq 0 -or $last -lt $first) { return $null }
    $count = $last - $first + 1
    [pscustomobject]@{ value = [math]::Round($count / $starts, 2); lines = $count; gestures = $starts }
}

function Get-LogTimingGap {
    # D10.9: each press of presses.jsonl (pressUtc or startUtc, ms) paired, by
    # time, with the first GestureEnded line after it and before the next press;
    # the largest absolute difference between the two durations, in ms. A press
    # that timed out has no frame: it is paired but its 3000 ms is not compared.
    # Void (with its reason) when a press stays unpaired.
    [CmdletBinding()]
    param([AllowEmptyCollection()][object[]]$Presses, [AllowEmptyCollection()][object[]]$Lines)
    $ends = @(@($Lines) | Where-Object { $null -ne $_ -and [string](Get-LineField $_ 'event') -eq 'GestureEnded' } |
            ForEach-Object { [pscustomobject]@{ at = (ConvertTo-Instant ([string]$_.timestamp)); ms = [double](Get-LineField $_ 'duration_ms') } } | Sort-Object at)
    $ordered = @(@($Presses) | Where-Object { $null -ne $_ } | ForEach-Object {
            $t = if ($_.PSObject.Properties['pressUtc']) { [string]$_.pressUtc } else { [string]$_.startUtc }
            [pscustomobject]@{ i = $_.i; at = (ConvertTo-Instant $t); ms = [double]$_.ms; timedOut = [bool]$_.timedOut }
        } | Sort-Object at)
    if ($ordered.Count -eq 0) { return [pscustomobject]@{ void = $true; reason = 'no press'; gapMs = $null; pairs = 0; unpaired = 0 } }
    $gap = 0.0; $pairs = 0; $unpaired = 0; $used = @{}
    for ($n = 0; $n -lt $ordered.Count; $n++) {
        $p = $ordered[$n]
        $limit = if ($n + 1 -lt $ordered.Count) { $ordered[$n + 1].at } else { [DateTimeOffset]::MaxValue }
        $found = $null
        for ($j = 0; $j -lt $ends.Count; $j++) {
            if ($used.ContainsKey($j)) { continue }
            if ($ends[$j].at -ge $p.at -and $ends[$j].at -lt $limit) { $found = $j; break }
        }
        if ($null -eq $found) { $unpaired++; continue }
        $used[$found] = $true
        $pairs++
        if (-not $p.timedOut) { $gap = [math]::Max($gap, [math]::Abs($p.ms - $ends[$found].ms)) }
    }
    if ($unpaired -gt 0) {
        return [pscustomobject]@{ void = $true; reason = "$unpaired of $($ordered.Count) presses have no gesture end in the log"; gapMs = $null; pairs = $pairs; unpaired = $unpaired }
    }
    [pscustomobject]@{ void = $false; reason = ''; gapMs = [math]::Round($gap, 1); pairs = $pairs; unpaired = 0 }
}
function Get-TrxClassCounts {
    # Per test class, from a TRX file: passed, failed, skipped counts and the
    # names of the failed tests. A class is named by its short name; a class
    # that ran nothing has zeros (its rule is then not decided by the caller).
    [CmdletBinding()]
    param([Parameter(Mandatory)][string]$Path, [Parameter(Mandatory)][string[]]$Classes)
    $xml = [xml](Get-Content -LiteralPath $Path -Raw)
    $classOf = @{}
    foreach ($d in $xml.SelectNodes("//*[local-name()='UnitTest']")) {
        $m = $d.SelectSingleNode("*[local-name()='TestMethod']")
        if ($m) { $classOf[[string]$d.id] = [string]$m.className }
    }
    $counts = @{}
    foreach ($c in $Classes) { $counts[$c] = [pscustomobject]@{ passed = 0; failed = 0; skipped = 0; failedTests = [Collections.Generic.List[string]]::new() } }
    foreach ($r in $xml.SelectNodes("//*[local-name()='UnitTestResult']")) {
        $full = if ($classOf.ContainsKey([string]$r.testId)) { $classOf[[string]$r.testId] } else { [string]$r.testName }
        foreach ($c in $Classes) {
            if ($full -ne $c -and -not $full.EndsWith(".$c", [StringComparison]::Ordinal) -and -not $full.Contains(".$c.")) { continue }
            switch ([string]$r.outcome) {
                'Passed' { $counts[$c].passed++ }
                'NotExecuted' { $counts[$c].skipped++ }
                default { $counts[$c].failed++; $counts[$c].failedTests.Add([string]$r.testName) }
            }
            break
        }
    }
    return $counts
}

function Get-UiStalls {
    # D2.1 to D2.3 from the stalls.jsonl of the steps (label -> its lines, parsed or
    # not): the stalls of the browser and those of the instrument's own work are
    # counted apart. A file with no summary line, or less than 10 s of probe time in
    # all, is a value that cannot be true: void, with the reason.
    [CmdletBinding()]
    param([Parameter(Mandatory)][hashtable]$Files)
    $invariant = [Globalization.CultureInfo]::InvariantCulture
    $browser = [Collections.Generic.List[double]]::new()
    $instrument = [Collections.Generic.List[double]]::new()
    $activeMs = 0.0
    $reasons = [Collections.Generic.List[string]]::new()
    if ($Files.Count -eq 0) { $reasons.Add('no stalls file given') }
    foreach ($label in @($Files.Keys | Sort-Object)) {
        $summaries = 0
        foreach ($raw in @($Files[$label])) {
            $line = if ($raw -is [string]) { try { $raw | ConvertFrom-Json } catch { $null } } else { $raw }
            if ($null -eq $line) { continue }
            if ($line.PSObject.Properties['summary'] -and [bool]$line.summary) {
                $summaries++
                $activeMs += [double]$line.activeMs
            }
            elseif ($line.PSObject.Properties['ms']) {
                $isInstrument = $line.PSObject.Properties['instrument'] -and [bool]$line.instrument
                if ($isInstrument) { $instrument.Add([double]$line.ms) } else { $browser.Add([double]$line.ms) }
            }
        }
        if ($summaries -eq 0) { $reasons.Add("${label}: no summary line (the probe did not stop)") }
    }
    if ($reasons.Count -eq 0 -and $activeMs -lt 10000) { $reasons.Add("the probe was active $([math]::Round($activeMs / 1000, 1)) s in all, under 10 s: a value that cannot be true for a run") }
    $minutes = $activeMs / 60000.0
    $worst = if ($browser.Count -gt 0) { ($browser | Measure-Object -Maximum).Maximum } else { 0 }
    $instrumentWorst = if ($instrument.Count -gt 0) { ($instrument | Measure-Object -Maximum).Maximum } else { 0 }
    [pscustomobject]@{
        worstMs           = [double]$worst
        count             = $browser.Count
        minutes           = [math]::Round($minutes, 3)
        perMinute         = $(if ($minutes -gt 0) { [math]::Round($browser.Count / $minutes, 2) } else { $null })
        overOneSecond     = @($browser | Where-Object { $_ -ge 1000 }).Count
        instrumentStalls  = $instrument.Count
        instrumentWorstMs = [double]$instrumentWorst
        void              = ($reasons.Count -gt 0)
        reason            = ($reasons -join '; ')
    }
}

function Select-LaunchLeftovers {
    # The processes of the browser or of its engine that a launch left: of the rows (Name, ProcessId,
    # CommandLine), the engine's (msedgewebview2.exe) whose command line names the data root, and the
    # browser's (DeckleBrowser.exe) whose command line names the folder that holds the launches' output.
    # The machine's other web views (the system's own) name neither, and are not counted.
    [CmdletBinding()]
    param([AllowEmptyCollection()][object[]]$Rows, [Parameter(Mandatory)][string]$DataRoot, [Parameter(Mandatory)][string]$OutputBase)
    $root = $DataRoot.TrimEnd('\')
    $base = $OutputBase.TrimEnd('\')
    foreach ($row in @($Rows)) {
        if ($null -eq $row) { continue }
        $name = [string]$row.Name
        $command = [string]$row.CommandLine
        if ($name -eq 'msedgewebview2.exe' -and $command.IndexOf($root, [StringComparison]::OrdinalIgnoreCase) -ge 0) { $row }
        elseif ($name -eq 'DeckleBrowser.exe' -and $command.IndexOf($base, [StringComparison]::OrdinalIgnoreCase) -ge 0) { $row }
    }
}

function Wait-NoLaunchLeftovers {
    # Waits (MaxWaitSec, 30 by default) until no process of the browser or of its engine from this data root
    # is left. Counts only: the command lines are never written.
    [CmdletBinding()]
    param([Parameter(Mandatory)][string]$DataRoot, [Parameter(Mandatory)][string]$OutputBase, [int]$MaxWaitSec = 30)
    $clock = [Diagnostics.Stopwatch]::StartNew()
    do {
        $rows = @(Get-CimInstance -ClassName Win32_Process -Filter "Name = 'msedgewebview2.exe' OR Name = 'DeckleBrowser.exe'" -Property ProcessId, Name, CommandLine)
        $left = @(Select-LaunchLeftovers -Rows $rows -DataRoot $DataRoot -OutputBase $OutputBase)
        if ($left.Count -eq 0) { break }
        Start-Sleep -Milliseconds 500
    } while ($clock.Elapsed.TotalSeconds -lt $MaxWaitSec)
    [pscustomobject]@{ clear = ($left.Count -eq 0); left = $left.Count; waitedMs = [int]$clock.ElapsedMilliseconds }
}

function Get-LaunchMeasure {
    # D1.1 from the launches (records with ms, thrown): Get-TimedMeasure, and a time under 200 ms
    # is a value that cannot be true for the launch of a process (the web engine alone takes longer): void.
    [CmdletBinding()]
    param([Parameter(Mandatory)][AllowEmptyCollection()][object[]]$Runs)
    $measure = Get-TimedMeasure -Runs $Runs
    $reasons = [Collections.Generic.List[string]]::new()
    foreach ($r in @($measure.voidReasons)) { if ($r) { $reasons.Add($r) } }
    $keptRuns = @(@($Runs) | Where-Object { -not $_.thrown })
    if (@($keptRuns | Where-Object { [double]$_.ms -gt 0 -and [double]$_.ms -lt 200 }).Count -gt 0) { $reasons.Add('a kept launch took under 200 ms: a value that cannot be true for the launch of a process') }
    [pscustomobject][ordered]@{
        made        = $measure.made
        thrown      = $measure.thrown
        kept        = $measure.kept
        p95         = $measure.p95
        worst       = $measure.worst
        void        = ($reasons.Count -gt 0)
        voidReasons = [string[]]$reasons.ToArray()
        keptTimes   = [double[]]@($keptRuns | ForEach-Object { [double]$_.ms })
    }
}

function Find-BytesInRoot {
    # D6.5's third clause: the files of the folder (at most MaxBytes each) that hold the given bytes as a
    # run of identical bytes, anywhere in the file. The paths are returned, relative to the folder.
    [CmdletBinding()]
    param([Parameter(Mandatory)][string]$Root, [Parameter(Mandatory)][byte[]]$Bytes, [long]$MaxBytes = 67108864)
    $latin = [Text.Encoding]::Latin1
    $needle = $latin.GetString($Bytes)
    $found = [Collections.Generic.List[string]]::new()
    $read = 0
    $skipped = 0
    $prefix = (Resolve-Path -LiteralPath $Root).Path.TrimEnd('\') + '\'
    foreach ($file in Get-ChildItem -LiteralPath $Root -Recurse -File -Force -ErrorAction SilentlyContinue) {
        if ($file.Length -lt $Bytes.Length) { continue }
        if ($file.Length -gt $MaxBytes) { $skipped++; continue }
        try {
            $stream = [IO.FileStream]::new($file.FullName, 'Open', 'Read', 'ReadWrite,Delete')
            try {
                $buffer = [byte[]]::new([int]$stream.Length)
                $got = 0
                while ($got -lt $buffer.Length) { $n = $stream.Read($buffer, $got, $buffer.Length - $got); if ($n -le 0) { break }; $got += $n }
            } finally { $stream.Dispose() }
        } catch { $skipped++; continue }
        $read++
        if ($latin.GetString($buffer, 0, $got).Contains($needle, [StringComparison]::Ordinal)) { $found.Add($file.FullName.Substring($prefix.Length)) }
    }
    [pscustomobject]@{ files = [string[]]$found.ToArray(); read = $read; skipped = $skipped }
}

function Merge-LaunchChecks {
    # The checks of the launches of one root, as launch\checks.jsonl keeps them: the seed's and the damaged
    # launch's lines as they are; the launches' lines (a name each time the launch ran) one line per name,
    # that holds only when it held in every launch; its detail says how many did, and gives the detail of
    # the first launch that did not (or the last's). Details are counts and booleans: nothing is added.
    [CmdletBinding()]
    param([AllowEmptyCollection()][object[]]$Seed, [AllowEmptyCollection()][object[]]$Launches, [AllowEmptyCollection()][object[]]$Damaged)
    $out = [Collections.Generic.List[object]]::new()
    foreach ($c in @($Seed)) { if ($null -ne $c) { $out.Add($c) } }
    $order = [Collections.Generic.List[string]]::new()
    $byName = @{}
    foreach ($c in @($Launches)) {
        if ($null -eq $c -or -not $c.PSObject.Properties['check']) { continue }
        $n = [string]$c.check
        if (-not $byName.ContainsKey($n)) { $byName[$n] = [Collections.Generic.List[object]]::new(); $order.Add($n) }
        $byName[$n].Add($c)
    }
    foreach ($n in $order) {
        $all = @($byName[$n])
        $held = @($all | Where-Object { [bool]$_.holds })
        $pick = @($all | Where-Object { -not [bool]$_.holds } | Select-Object -First 1)
        if ($pick.Count -eq 0) { $pick = @($all[-1]) }
        $detail = "$($held.Count) of $($all.Count) launches hold; " + [string]$pick[0].detail
        $out.Add([pscustomobject][ordered]@{ utc = $(if ($pick[0].PSObject.Properties['utc']) { $pick[0].utc } else { $null }); check = $n; holds = ($held.Count -eq $all.Count); detail = $detail })
    }
    foreach ($c in @($Damaged)) { if ($null -ne $c) { $out.Add($c) } }
    $out.ToArray()
}

# ---- The rest step (D3.1, D3.3, D3.6, D3.7, D3.10): the browser at rest, read from outside
#
# The target browser/rest (RestWalk.cs) holds three windows of 5 minutes and writes rest-started.jsonl as
# each starts and rest.jsonl as each ends. The harness reads the process tree from outside at both marks.

function ConvertTo-RestInstant {
    # A UTC instant from the string a line holds (or a date already parsed).
    param($Value)
    if ($null -eq $Value) { return $null }
    if ($Value -is [DateTime]) { return $Value.ToUniversalTime() }
    if ($Value -is [DateTimeOffset]) { return $Value.UtcDateTime }
    [DateTimeOffset]::Parse([string]$Value, [Globalization.CultureInfo]::InvariantCulture, [Globalization.DateTimeStyles]::AssumeUniversal).UtcDateTime
}

function Get-RestProperty {
    param($Record, [string]$Name)
    $p = $Record.PSObject.Properties[$Name]
    if ($p) { $p.Value } else { $null }
}
function Select-RestTree {
    # The processes of one rest run, of the rows (Name, ProcessId, ParentProcessId, CommandLine): the
    # browser's own (DeckleBrowser.exe whose command line names the output folder), all its descendants,
    # and every engine process (msedgewebview2.exe) whose command line names the data root.
    [CmdletBinding()]
    param([AllowEmptyCollection()][object[]]$Rows, [Parameter(Mandatory)][string]$OutputFolder, [Parameter(Mandatory)][string]$DataRoot, [string]$BrowserName = 'DeckleBrowser.exe')
    $folder = $OutputFolder.TrimEnd('\')
    $root = $DataRoot.TrimEnd('\')
    $all = @(@($Rows) | Where-Object { $null -ne $_ })
    $children = @{}
    foreach ($row in $all) {
        $parent = [int]$row.ParentProcessId
        if (-not $children.ContainsKey($parent)) { $children[$parent] = [Collections.Generic.List[int]]::new() }
        $children[$parent].Add([int]$row.ProcessId)
    }
    $byId = @{}
    foreach ($row in $all) { $byId[[int]$row.ProcessId] = $row }
    $seen = [Collections.Generic.HashSet[int]]::new()
    $queue = [Collections.Generic.Queue[int]]::new()
    $browserIds = [Collections.Generic.List[int]]::new()
    foreach ($row in $all) {
        if ([string]$row.Name -eq $BrowserName -and ([string]$row.CommandLine).IndexOf($folder, [StringComparison]::OrdinalIgnoreCase) -ge 0) {
            $browserIds.Add([int]$row.ProcessId)
            if ($seen.Add([int]$row.ProcessId)) { $queue.Enqueue([int]$row.ProcessId) }
        }
    }
    while ($queue.Count -gt 0) {
        $current = $queue.Dequeue()
        if ($children.ContainsKey($current)) { foreach ($child in $children[$current]) { if ($seen.Add($child)) { $queue.Enqueue($child) } } }
    }
    foreach ($row in $all) {
        if ([string]$row.Name -eq 'msedgewebview2.exe' -and ([string]$row.CommandLine).IndexOf($root, [StringComparison]::OrdinalIgnoreCase) -ge 0) { [void]$seen.Add([int]$row.ProcessId) }
    }
    foreach ($id in ($seen | Sort-Object)) {
        [pscustomobject]@{ id = [int]$id; name = [string]$byId[$id].Name; isBrowser = $browserIds.Contains([int]$id) }
    }
}

function Get-PrivateWorkingSet {
    # A process's private working set in bytes, from the performance counters' raw class; $null when unreadable.
    [CmdletBinding()]
    param([Parameter(Mandatory)][int]$ProcessId)
    try {
        $row = Get-CimInstance -ClassName Win32_PerfRawData_PerfProc_Process -Filter "IDProcess = $ProcessId" -Property IDProcess, WorkingSetPrivate -ErrorAction Stop | Select-Object -First 1
        if ($null -eq $row) { return $null }
        return [int64]$row.WorkingSetPrivate
    }
    catch { return $null }
}

function Get-RestTreeSample {
    # One reading of the rest run's processes from outside: the processor time of every process of the tree
    # (ms), and the browser's own private working set. Counts, ids and numbers only.
    [CmdletBinding()]
    param([Parameter(Mandatory)][string]$OutputFolder, [Parameter(Mandatory)][string]$DataRoot)
    $rows = @(Get-CimInstance -ClassName Win32_Process -Property ProcessId, ParentProcessId, Name, CommandLine)
    $tree = @(Select-RestTree -Rows $rows -OutputFolder $OutputFolder -DataRoot $DataRoot)
    $utc = (Get-Date).ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", [Globalization.CultureInfo]::InvariantCulture)
    $items = foreach ($p in $tree) {
        try {
            $process = [Diagnostics.Process]::GetProcessById($p.id)
            try { [pscustomobject]@{ id = $p.id; name = $p.name; cpuMs = $process.TotalProcessorTime.TotalMilliseconds } } finally { $process.Dispose() }
        }
        catch { }
    }
    $browser = @($tree | Where-Object { $_.isBrowser } | Select-Object -First 1)
    [pscustomobject]@{
        utc            = $utc
        items          = @($items)
        unreadable     = $tree.Count - @($items).Count
        browserId      = $(if ($browser.Count -gt 0) { $browser[0].id } else { $null })
        browserWsBytes = $(if ($browser.Count -gt 0) { Get-PrivateWorkingSet -ProcessId $browser[0].id } else { $null })
    }
}

function Measure-TreeCpu {
    # The processor time the tree took between two readings, as a share of one core. A process read at both
    # ends counts by its difference; one that appeared in between counts whole (it started inside the window);
    # one that ended in between is counted as lost: its time is unknown, so the figure is then a floor.
    [CmdletBinding()]
    param([Parameter(Mandatory)]$Before, [Parameter(Mandatory)]$After)
    $b = @{}
    foreach ($i in @($Before.items)) { $b[[int]$i.id] = [double]$i.cpuMs }
    $a = @{}
    foreach ($i in @($After.items)) { $a[[int]$i.id] = [double]$i.cpuMs }
    $cpu = 0.0
    $added = 0
    $lost = 0
    foreach ($id in $a.Keys) {
        if ($b.ContainsKey($id)) { $cpu += [math]::Max(0.0, $a[$id] - $b[$id]) } else { $cpu += $a[$id]; $added++ }
    }
    foreach ($id in $b.Keys) { if (-not $a.ContainsKey($id)) { $lost++ } }
    $wallMs = ((ConvertTo-RestInstant $After.utc) - (ConvertTo-RestInstant $Before.utc)).TotalMilliseconds
    [pscustomobject][ordered]@{
        cpuMs      = [math]::Round($cpu, 1)
        wallMs     = [math]::Round($wallMs, 1)
        sharePct   = $(if ($wallMs -gt 0) { [math]::Round(100.0 * $cpu / $wallMs, 4) } else { $null })
        processes  = $a.Count
        added      = $added
        lost       = $lost
    }
}

function Get-WindowGpuLoad {
    # The graphics load of the samples (machine.jsonl) whose instant falls in [StartUtc, EndUtc]: the mean
    # and the highest, with the number of samples read. A sample LibreHardwareMonitor did not give (lhmOk
    # false, or no load) is not a reading.
    [CmdletBinding()]
    param([AllowEmptyCollection()][object[]]$Samples, [Parameter(Mandatory)]$StartUtc, [Parameter(Mandatory)]$EndUtc)
    $from = ConvertTo-RestInstant $StartUtc
    $to = ConvertTo-RestInstant $EndUtc
    $values = [Collections.Generic.List[double]]::new()
    $inWindow = 0
    foreach ($s in @($Samples)) {
        if ($null -eq $s) { continue }
        $at = ConvertTo-RestInstant (Get-RestProperty $s 'utc')
        if ($null -eq $at -or $at -lt $from -or $at -gt $to) { continue }
        $inWindow++
        $load = Get-RestProperty $s 'gpuLoadPct'
        $ok = Get-RestProperty $s 'lhmOk'
        if ($null -ne $load -and ($null -eq $ok -or [bool]$ok)) { $values.Add([double]$load) }
    }
    [pscustomobject][ordered]@{
        meanPct = $(if ($values.Count -gt 0) { [math]::Round(($values | Measure-Object -Average).Average, 3) } else { $null })
        maxPct  = $(if ($values.Count -gt 0) { ($values | Measure-Object -Maximum).Maximum } else { $null })
        samples = $values.Count
        inWindow = $inWindow
    }
}

function New-RestWindow {
    # One window of the rest, judged: the two readings of the tree, the machine's samples, and whether another
    # process took more than OtherPct of the processor during it (then it is thrown away).
    [CmdletBinding()]
    param([Parameter(Mandatory)][int]$Window, [Parameter(Mandatory)]$Start, [Parameter(Mandatory)]$End, [AllowEmptyCollection()][object[]]$Samples, [double]$OtherPct = 20)
    $cpu = Measure-TreeCpu -Before $Start -After $End
    $record = [pscustomobject][ordered]@{
        window         = $Window
        startUtc       = [string]$Start.utc
        endUtc         = [string]$End.utc
        wallSeconds    = [math]::Round($cpu.wallMs / 1000.0, 2)
        cpuMs          = $cpu.cpuMs
        sharePct       = $cpu.sharePct
        processes      = $cpu.processes
        added          = $cpu.added
        lost           = $cpu.lost
        browserWsBytes = $End.browserWsBytes
        gpuMeanPct     = $null
        gpuMaxPct      = $null
        gpuSamples     = 0
        maxOtherPct    = $null
        thrown         = $false
        thrownReason   = $null
    }
    $joined = @(Join-ByTime -Records @($record) -Samples @($Samples))[0]
    $judged = @(Set-ThrownAway -Records @($joined) -OtherPct $OtherPct)[0]
    $gpu = Get-WindowGpuLoad -Samples $Samples -StartUtc $Start.utc -EndUtc $End.utc
    $judged.gpuMeanPct = $gpu.meanPct
    $judged.gpuMaxPct = $gpu.maxPct
    $judged.gpuSamples = $gpu.samples
    $judged.maxOtherPct = $(if ($judged.machine) { $judged.machine.maxOtherPct } else { $null })
    if (-not $judged.thrown -and (@($End.items).Count -eq 0 -or @($Start.items).Count -eq 0)) {
        $judged.thrown = $true
        $judged.thrownReason = 'no process of the tree could be read'
    }
    if (-not $judged.thrown -and $null -eq $judged.browserWsBytes) {
        $judged.thrown = $true
        $judged.thrownReason = 'the browser''s private working set could not be read'
    }
    $judged
}

function Get-RestVerdict {
    # What the walk is told after a window: "stop" once Need windows are kept, or when Max windows are made, or
    # when the windows left (up to Max) could not bring the kept ones to Need (the measure is void then, and
    # another 5 minutes of the machine would not change that); "more" otherwise.
    [CmdletBinding()]
    param([AllowEmptyCollection()][object[]]$Windows, [int]$Need = 3, [int]$Max = 4)
    $made = @($Windows).Count
    $kept = @(@($Windows) | Where-Object { -not $_.thrown }).Count
    if ($kept -ge $Need -or $made -ge $Max -or ($kept + ($Max - $made)) -lt $Need) { return 'stop' }
    return 'more'
}

function Watch-RestWindows {
    # Follows a running rest target: takes the first reading as a window starts (rest-started.jsonl), the
    # second as it ends (rest.jsonl), waits for the machine sampler to have written the second of the end,
    # judges the window and tells the walk, through rest-verdict-<n>.txt, whether to make another. Returns
    # the windows judged, in order. ReadTree gives a reading of the tree, ReadMachine the machine samples
    # (machine.jsonl), HasExited whether the target has ended.
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$WalkFolder,
        [Parameter(Mandatory)][scriptblock]$ReadTree,
        [Parameter(Mandatory)][scriptblock]$ReadMachine,
        [Parameter(Mandatory)][scriptblock]$HasExited,
        [int]$Need = 3,
        [int]$Max = 4,
        [double]$OtherPct = 20,
        [int]$PollMs = 150,
        [int]$SettleMs = 2200,
        [scriptblock]$OnWindow
    )
    $starts = @{}
    $judged = [Collections.Generic.List[object]]::new()
    $done = [Collections.Generic.HashSet[int]]::new()
    do {
        $exited = [bool](& $HasExited)
        foreach ($s in @(Read-JsonLines (Join-Path $WalkFolder 'rest-started.jsonl'))) {
            $n = [int]$s.window
            if (-not $starts.ContainsKey($n)) { $starts[$n] = & $ReadTree }
        }
        foreach ($e in @(Read-JsonLines (Join-Path $WalkFolder 'rest.jsonl'))) {
            $n = [int]$e.window
            if ($done.Contains($n)) { continue }
            $end = & $ReadTree
            [void]$done.Add($n)
            Start-Sleep -Milliseconds $SettleMs
            if (-not $starts.ContainsKey($n)) {
                $judged.Add([pscustomobject][ordered]@{ window = $n; thrown = $true; thrownReason = 'the start of the window was not seen'; sharePct = $null; gpuMeanPct = $null; browserWsBytes = $null })
            }
            else {
                $judged.Add((New-RestWindow -Window $n -Start $starts[$n] -End $end -Samples @(& $ReadMachine) -OtherPct $OtherPct))
            }
            Set-Content -LiteralPath (Join-Path $WalkFolder "rest-verdict-$n.txt") -Value (Get-RestVerdict -Windows $judged.ToArray() -Need $Need -Max $Max) -Encoding ascii
            if ($OnWindow) { & $OnWindow $judged[$judged.Count - 1] }
        }
        if (-not $exited) { Start-Sleep -Milliseconds $PollMs }
    } while (-not $exited)
    $judged.ToArray()
}

function Get-WorstReading {
    # A measure of a state held over time: Need readings, the worst standing (the highest, for these measures,
    # where more is worse). Void when fewer than Need readings are given, with the reason.
    [CmdletBinding()]
    param([AllowEmptyCollection()][double[]]$Values, [int]$Need = 3, [string[]]$Reasons = @())
    $why = [Collections.Generic.List[string]]::new()
    foreach ($r in $Reasons) { if ($r) { $why.Add($r) } }
    $list = @($Values)
    if ($list.Count -lt $Need) { $why.Add("$($list.Count) readings of the $Need that the rule needs") }
    [pscustomobject][ordered]@{
        values      = [double[]]$list
        worst       = $(if ($list.Count -gt 0) { ($list | Measure-Object -Maximum).Maximum } else { $null })
        void        = ($why.Count -gt 0)
        voidReasons = [string[]]$why.ToArray()
    }
}

function Get-RestMeasures {
    # D3.1, D3.10 and the browser's readings for D3.3, from the judged windows: the first Need windows that
    # were not thrown away. D3.10 is void when a kept window has no graphics load (LibreHardwareMonitor did not answer).
    [CmdletBinding()]
    param([AllowEmptyCollection()][object[]]$Windows, [int]$Need = 3)
    $all = @($Windows)
    $kept = @($all | Where-Object { -not $_.thrown } | Select-Object -First $Need)
    $thrown = @($all | Where-Object { $_.thrown })
    $note = @($thrown | ForEach-Object { "window $($_.window) thrown away: $($_.thrownReason)" })
    # A window thrown away is a reason only when it leaves fewer than Need windows kept.
    $because = if ($kept.Count -lt $Need) { $note } else { @() }
    $d31 = Get-WorstReading -Values @($kept | ForEach-Object { [double]$_.sharePct }) -Need $Need -Reasons $because
    $gpu = @($kept | Where-Object { $null -ne $_.gpuMeanPct })
    $gpuReasons = [Collections.Generic.List[string]]::new()
    foreach ($n in $because) { $gpuReasons.Add($n) }
    if ($kept.Count -gt 0 -and $gpu.Count -lt $kept.Count) { $gpuReasons.Add("$($kept.Count - $gpu.Count) kept window(s) with no graphics load: LibreHardwareMonitor gave none") }
    $d310 = Get-WorstReading -Values @($gpu | ForEach-Object { [double]$_.gpuMeanPct }) -Need $Need -Reasons $gpuReasons.ToArray()
    $browserBytes = @($kept | Where-Object { $null -ne $_.browserWsBytes } | ForEach-Object { [double]$_.browserWsBytes })
    [pscustomobject][ordered]@{
        d31          = $d31
        d310         = $d310
        browserBytes = [double[]]$browserBytes
        made         = $all.Count
        thrown       = $thrown.Count
        kept         = $kept.Count
        windows      = $all
    }
}

function Get-RatioMeasure {
    # D3.3: the browser shell's private working set (three readings, one at the end of each window) against
    # Deckle Mail's window at rest (three readings of one run): each browser reading as a percent of the
    # mean of Mail's; the worst ratio stands.
    [CmdletBinding()]
    param([AllowEmptyCollection()][double[]]$Browser, [AllowEmptyCollection()][double[]]$Mail, [int]$Need = 3, [string[]]$Reasons = @())
    $why = [Collections.Generic.List[string]]::new()
    foreach ($r in $Reasons) { if ($r) { $why.Add($r) } }
    $b = @($Browser)
    $m = @($Mail)
    if ($b.Count -lt $Need) { $why.Add("$($b.Count) browser readings of the $Need that the rule needs") }
    if ($m.Count -lt $Need) { $why.Add("$($m.Count) Mail readings of the $Need that the rule needs") }
    $ratios = @()
    $mean = $null
    if ($m.Count -gt 0) { $mean = ($m | Measure-Object -Average).Average }
    if ($mean -and $mean -gt 0) { $ratios = @($b | ForEach-Object { [math]::Round(100.0 * $_ / $mean, 2) }) }
    [pscustomobject][ordered]@{
        values      = [double[]]$ratios
        worst       = $(if ($ratios.Count -gt 0) { ($ratios | Measure-Object -Maximum).Maximum } else { $null })
        browserBytes = [double[]]$b
        mailBytes   = [double[]]$m
        mailMeanBytes = $mean
        void        = ($why.Count -gt 0)
        voidReasons = [string[]]$why.ToArray()
        note        = 'each browser reading as a percent of the mean of Mail''s readings'
    }
}

function Get-HiddenMemoryMeasure {
    # D3.6 from d3.6.jsonl (one line per cycle: the site's private working set awake, then hidden for 60 s):
    # each cycle's percent, the worst standing. A cycle read on a busy machine (ThrownCycles, by its number),
    # or whose process could not be read, or whose process ended meanwhile, is not a reading.
    [CmdletBinding()]
    param([AllowEmptyCollection()][object[]]$Lines, [int[]]$ThrownCycles = @(), [int]$Need = 3)
    $values = [Collections.Generic.List[double]]::new()
    $reasons = [Collections.Generic.List[string]]::new()
    foreach ($l in @($Lines)) {
        $c = [int]$l.cycle
        $awake = [double]$l.awakePrivateWorkingSetBytes
        $hidden = [double]$l.hiddenPrivateWorkingSetBytes
        if ($ThrownCycles -contains $c) { $reasons.Add("cycle ${c} thrown away: another process took more than 20 % of the processor"); continue }
        if ([int]$l.processes -le 0 -or $awake -le 0 -or $hidden -le 0) { $reasons.Add("cycle ${c}: the site's process could not be read"); continue }
        if ([int]$l.lost -gt 0) { $reasons.Add("cycle ${c}: a process of the site ended during the minute"); continue }
        $values.Add([math]::Round(100.0 * $hidden / $awake, 2))
    }
    $measure = Get-WorstReading -Values $values.ToArray() -Need $Need -Reasons $reasons.ToArray()
    $measure | Add-Member -NotePropertyName suspendedByProduct -NotePropertyValue (@(@($Lines) | Where-Object { [bool]$_.suspended }).Count) -PassThru
}

function Get-PinnedSoundVerdict {
    # The second clause of D3.7, a pinned site that plays sound is never suspended, from pinned-return.jsonl
    # (the timed target's presses on a site that plays: each line says whether the site was awake). $null when
    # there is no press; holds when every press found it awake.
    [CmdletBinding()]
    param([AllowEmptyCollection()][object[]]$Lines)
    $lines = @(@($Lines) | Where-Object { $null -ne $_ -and $_.PSObject.Properties['awake'] })
    if ($lines.Count -eq 0) { return $null }
    $asleep = @($lines | Where-Object { -not [bool]$_.awake }).Count
    [pscustomobject][ordered]@{ holds = ($asleep -eq 0); presses = $lines.Count; asleep = $asleep }
}

function Watch-MailRest {
    # Follows a running mail/rest target (MailRestWalk.cs): once its rest-started.jsonl says the hold began, reads
    # the private working set of the process FindProcess names (its id, or $null) at each offset (seconds after
    # the start), with ReadWorkingSet (id -> bytes or $null). Returns the readings it got, as bytes.
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$OutputFolder,
        [Parameter(Mandatory)][scriptblock]$FindProcess,
        [Parameter(Mandatory)][scriptblock]$ReadWorkingSet,
        [Parameter(Mandatory)][scriptblock]$HasExited,
        [double[]]$OffsetsSec = @(10, 30, 50),
        [int]$PollMs = 100
    )
    $readings = [Collections.Generic.List[double]]::new()
    $startAt = $null
    $next = 0
    do {
        $exited = [bool](& $HasExited)
        if ($null -eq $startAt) {
            $line = @(Read-JsonLines (Join-Path $OutputFolder 'rest-started.jsonl')) | Select-Object -First 1
            if ($line) { $startAt = ConvertTo-RestInstant $line.startUtc }
        }
        if ($null -ne $startAt -and $next -lt $OffsetsSec.Count -and [DateTime]::UtcNow -ge $startAt.AddSeconds($OffsetsSec[$next])) {
            $id = & $FindProcess
            $bytes = if ($id) { & $ReadWorkingSet $id } else { $null }
            if ($null -ne $bytes) { $readings.Add([double]$bytes) }
            $next++
        }
        if (-not $exited -and $next -lt $OffsetsSec.Count) { Start-Sleep -Milliseconds $PollMs }
    } while (-not $exited -and $next -lt $OffsetsSec.Count)
    [double[]]$readings.ToArray()
}

function Save-RestEvidence {
    # The rest step's evidence files, from what was read: windows.jsonl, d3.1.json, d3.10.json (the judged
    # windows), d3.6.json (the walk's cycles, each judged on the machine's samples of its own minute) and
    # d3.3.json (the browser's readings against Mail's). RunReasons void every file (the run itself failed);
    # MailReasons void d3.3 only. Returns the measures, for the step's one-line outcome.
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$Folder,
        [AllowEmptyCollection()][object[]]$Windows,
        [AllowEmptyCollection()][object[]]$CycleLines,
        [AllowEmptyCollection()][object[]]$MachineSamples,
        [AllowEmptyCollection()][double[]]$MailBytes,
        $Rest,
        [string[]]$RunReasons = @(),
        [string[]]$MailReasons = @()
    )
    $save = {
        param($Value, [string]$Name)
        $Value | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $Folder $Name) -Encoding utf8
    }
    $toFile = {
        param($Measure)
        $file = [ordered]@{}
        foreach ($pr in $Measure.PSObject.Properties) { $file[$pr.Name] = $pr.Value }
        $file.voidReasons = @(@($file.voidReasons) + @($RunReasons) | Where-Object { $_ })
        $file.void = [bool]($file.void -or @($RunReasons).Count -gt 0)
        $file.rest = $Rest
        $file
    }
    Write-JsonLines -Path (Join-Path $Folder 'windows.jsonl') -Records @($Windows)
    $m = Get-RestMeasures -Windows $Windows
    $summary = @($m.windows | ForEach-Object { [ordered]@{ window = $_.window; sharePct = $_.sharePct; cpuMs = $_.cpuMs; wallSeconds = $_.wallSeconds; gpuMeanPct = $_.gpuMeanPct; gpuSamples = $_.gpuSamples; browserWsBytes = $_.browserWsBytes; maxOtherPct = $_.maxOtherPct; lost = $_.lost; added = $_.added; thrown = $_.thrown; thrownReason = $_.thrownReason } })
    foreach ($pair in @(@('d31', 'd3.1.json'), @('d310', 'd3.10.json'))) {
        $file = & $toFile $m.($pair[0])
        $file.made = $m.made; $file.thrown = $m.thrown; $file.kept = $m.kept
        $file.windows = $summary
        & $save $file $pair[1]
    }

    $thrownCycles = @(foreach ($c in @($CycleLines)) {
            $j = @(Set-ThrownAway -Records @(Join-ByTime -Records @([pscustomobject]@{ startUtc = [string]$c.startUtc; endUtc = [string]$c.endUtc }) -Samples @($MachineSamples)) -OtherPct 20)[0]
            if ($j.thrown) { [int]$c.cycle }
        })
    $d36 = Get-HiddenMemoryMeasure -Lines $CycleLines -ThrownCycles $thrownCycles
    $file = & $toFile $d36
    $file.cycles = @($CycleLines)
    & $save $file 'd3.6.json'

    $ratio = Get-RatioMeasure -Browser @($m.browserBytes) -Mail @($MailBytes) -Reasons @(@($MailReasons) + @($RunReasons) | Where-Object { $_ })
    $file = [ordered]@{}
    foreach ($pr in $ratio.PSObject.Properties) { $file[$pr.Name] = $pr.Value }
    $file.rest = $Rest
    & $save $file 'd3.3.json'
    [pscustomobject]@{ measures = $m; d36 = $d36; d33 = $ratio }
}
Export-ModuleMember -Function Read-JsonLines, Write-JsonLines, Get-ChecksVerdict, Get-GateHolds, Get-SmokeVerdict, Get-SelfCheckVoid, Test-FocusGuardViolation, ConvertTo-PressRecords, Set-AsleepThrownAway, Set-AwakeThrownAway, Set-VoidThrownAway, Get-GestureMeasure, Get-TimedRuleMeasures, Get-FrameRange, Get-StoryRow, New-StoryText, New-CapturesText, Join-LogLines, Get-LogFailures, Get-LogLeaks, Get-LogPairs, Get-LinesPerGesture, Get-LogTimingGap, Get-TrxClassCounts, Get-UiStalls, Select-LaunchLeftovers, Wait-NoLaunchLeftovers, Get-LaunchMeasure, Find-BytesInRoot, Merge-LaunchChecks, Select-RestTree, Get-PrivateWorkingSet, Get-RestTreeSample, Measure-TreeCpu, Get-WindowGpuLoad, New-RestWindow, Get-RestVerdict, Watch-RestWindows, Get-WorstReading, Get-RestMeasures, Get-RatioMeasure, Get-HiddenMemoryMeasure, Get-PinnedSoundVerdict, Watch-MailRest, Save-RestEvidence
