<#
.SYNOPSIS
    Scan the browser's product code for its timers, its frequent events and its log vocabulary
.DESCRIPTION
    The three code scans of the Deckle Browser quality rubric about time and the log, each a gate that holds when the scan finds nothing, the findings being its evidence:
      D3.9  at rest the shell does no periodic work more often than once a second. Every repeating timer of the product (DispatcherQueueTimer, DispatcherTimer, System.Threading.Timer, System.Timers.Timer, PeriodicTimer) and every loop that waits a constant Task.Delay, with its interval and the method that starts it. A timer under 1 s is a finding when its start is reached from a constructor, a load, an activation or the app's launch (the starting method, or one of its callers, is one of those) and not only from a gesture, a load of a page, a download or a playing page. A Task.Delay loop whose header compares (a count, an elapsed time) is a bounded wait, not a periodic task: it is listed, never a finding.
      D10.5 whatever happens more than once a second is counted, and a periodic summary carries the count. For each handler of a frequent source (WebResourceRequested, WebResourceResponseReceived, CompositionTarget.Rendering/Rendered, PointerMoved, SizeChanged, ViewChanged/ViewChanging, BytesReceivedChanged, FrameNavigationStarting, ContentLoading, SourceChanged, the Tick of a repeating timer under 1 s, the blocker's per-request decision ShouldBlock): a finding when its own body writes a log event (a call on a .Log. source) or when it counts into a field that no summary carries. A counter is carried when a method that writes a log event swaps the field back to zero (Interlocked.Exchange or "= 0"): that method's event is the summary. The handler's own body and the product methods it calls once are searched for the counter; only its own body is searched for the log call (a log reached through a callee is listed as indirectLogs, not judged: it may be a rare path).
      D10.8 each term is spelled one way, each measure has one unit named by its suffix, and each event has its observability test. For every [Event] method of the browser's EventSource classes: (a) a numeric parameter that is not an identifier (id, pid, hr, hwnd, code, attempt, step, index, port) ends with a unit suffix (_ms, _s, _bytes, _count, _percent, _ticks, _hz; or Ms, Bytes, Count in camel case): the logging skill says "one unit, named by its suffix" without a list, this is the list the suite's providers use; (b) two parameter names of the browser's events that differ only by case, underscores, a trailing plural or "count", or an alias (elapsed/duration, exception/ex) are a pair, each pair a finding; (c) some file of tests/ names the event (its method name as a word) and asserts (Assert, Should, Equal, True, False, Throws, Contains) in the same file.
    The product is every *.cs of src/Deckle.Browser, .Views, .Adblock and .App, leaving out the walks and the self-check (*Walk.cs, BrowserSelfCheck.cs, AdblockProbe.cs, WalkChecks.cs, WalkMeasures.cs, WindowRender.cs, App.SelfCheck.cs, UiStallProbe.cs, RenderedClock.cs, WalkClipboard.cs, LaunchWalk.cs, *Review.cs). Comments and the inside of string literals are blanked before any search. The result is written as JSON: { "d3.9": {holds, findings, timers}, "d10.5": {holds, findings, frequentSources}, "d10.8": {holds, findings, events} }; a finding is {file, line, what, value}, the path relative to the root.
.PARAMETER Root
    The repository root. The repository of this script by default.
.PARAMETER OutFile
    Where to write the JSON. Without it the JSON goes to the output.
.NOTES
    order: 136
#>

[CmdletBinding()]
param(
    [string]$Root,
    [string]$OutFile
)

$ErrorActionPreference = 'Stop'
if (-not $Root) { $Root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot) }
$Root = (Resolve-Path -LiteralPath $Root).Path

# ── The product's files, as code (comments and string contents blanked) ──────
$excludedName = '(Walk|Review)\.cs$|^(BrowserSelfCheck|AdblockProbe|WalkChecks|WalkMeasures|WindowRender|App\.SelfCheck|UiStallProbe|RenderedClock|WalkClipboard|LaunchWalk)\.cs$'
$tokens = [regex]'"""[\s\S]*?"""|@"(?:[^"]|"")*"|"(?:[^"\\\r\n]|\\.)*"|//[^\r\n]*|/\*[\s\S]*?\*/'
function Get-Code([string]$Text) {
    $Text = $Text.Replace("'`"'", "' '")
    $tokens.Replace($Text, {
            param($m)
            $v = $m.Value
            $blank = { param($s) [regex]::Replace($s, '[^\r\n]', ' ') }
            if ($v.StartsWith('//') -or $v.StartsWith('/*')) { return (& $blank $v) }
            $q = $v.IndexOf('"')
            $inner = $v.Substring($q + 1, [Math]::Max(0, $v.Length - $q - 2))
            $v.Substring(0, $q + 1) + (& $blank $inner) + '"'
        })
}

# A member's declaration: modifiers, an optional return type, a name, its parameters, then { or =>.
# A constructor has no return type; the keywords below are statements, not members.
$declRegex = [regex]'(?m)^[ \t]+(?:(?:public|private|internal|protected|static|async|override|sealed|virtual|unsafe|partial|new)\s+)*(?:[\w<>\[\],\.\?]+\s+)?(\w+)\s*\(([^;{}]*?)\)\s*(?::\s*(?:base|this)\([^)]*\)\s*)?(\{|=>)'
$notMember = 'if|for|foreach|while|switch|lock|using|catch|when|return|else|do|fixed|nameof|typeof|await|throw|new'

function Get-Span([string]$Text, [int]$Open, [string]$Kind) {
    # { ... } to its closing brace, or => ... to its ; (outside brackets).
    $depth = 0
    for ($i = $Open; $i -lt $Text.Length; $i++) {
        $c = $Text[$i]
        if ($Kind -eq '{') {
            if ($c -eq '{') { $depth++ } elseif ($c -eq '}') { $depth--; if ($depth -eq 0) { return $i } }
        }
        else {
            if ($c -in '{', '(', '[') { $depth++ } elseif ($c -in '}', ')', ']') { $depth-- }
            elseif ($c -eq ';' -and $depth -le 0) { return $i }
        }
    }
    return $Text.Length - 1
}

$product = [Collections.Generic.List[object]]::new()
foreach ($folder in 'Deckle.Browser', 'Deckle.Browser.Views', 'Deckle.Browser.Adblock', 'Deckle.Browser.App') {
    $dir = Join-Path $Root "src\$folder"
    if (-not (Test-Path -LiteralPath $dir)) { continue }
    foreach ($f in Get-ChildItem -LiteralPath $dir -Recurse -File -Filter *.cs) {
        if ($f.FullName -match '[\\/](obj|bin)[\\/]' -or $f.Name -match $excludedName) { continue }
        $code = Get-Code ([IO.File]::ReadAllText($f.FullName))
        $nl = [int[]]@([regex]::Matches($code, "`n") | ForEach-Object { $_.Index })
        $classes = @([regex]::Matches($code, '\b(?:class|struct|record)\s+(\w+)') | ForEach-Object { [pscustomobject]@{ name = $_.Groups[1].Value; index = $_.Index } })
        $methods = [Collections.Generic.List[object]]::new()
        foreach ($m in $declRegex.Matches($code)) {
            $name = $m.Groups[1].Value
            if ($name -match "^($notMember)$") { continue }
            $open = $m.Index + $m.Length - 1
            $kind = $m.Groups[3].Value
            if ($kind -eq '=>') { $open = $m.Index + $m.Length - 2 }
            $end = Get-Span $code $open $kind
            $methods.Add([pscustomobject]@{
                    name = $name; start = $m.Index; bodyStart = $m.Index + $m.Length; end = $end
                    isCtor = [bool]($classes | Where-Object { $_.name -eq $name })
                    body = $code.Substring($m.Index + $m.Length, [Math]::Max(0, $end - ($m.Index + $m.Length)))
                })
        }
        $product.Add([pscustomobject]@{
                rel = $f.FullName.Substring($Root.Length).TrimStart('\', '/').Replace('\', '/')
                code = $code; nl = $nl; classes = $classes; methods = $methods
            })
    }
}
function Get-Line($File, [int]$Index) {
    $p = [Array]::BinarySearch($File.nl, $Index)
    if ($p -lt 0) { $p = -$p - 1 }
    $p + 1
}
function Get-Enclosing($File, [int]$Index) {
    # The innermost member whose span holds the index.
    $File.methods | Where-Object { $_.start -le $Index -and $Index -le $_.end } | Sort-Object { $_.end - $_.start } | Select-Object -First 1
}
function New-Finding($File, [int]$Index, [string]$What, $Value) {
    [pscustomobject]@{ file = $File.rel; line = (Get-Line $File $Index); what = $What; value = $Value }
}
function Get-Ms([string]$Expr, $File) {
    # TimeSpan.FromMilliseconds(100), FromSeconds(2), FromMinutes(1), a number of ms, or a const of the file.
    $Expr = $Expr.Trim()
    $m = [regex]::Match($Expr, '^(?:System\.)?TimeSpan\.From(Milliseconds|Seconds|Minutes|Hours)\(\s*([\w\.]+)\s*\)$')
    $unit = 1.0
    if ($m.Success) {
        $unit = switch ($m.Groups[1].Value) { 'Milliseconds' { 1.0 } 'Seconds' { 1000.0 } 'Minutes' { 60000.0 } default { 3600000.0 } }
        $Expr = $m.Groups[2].Value
    }
    $Expr = $Expr.Replace('_', '')
    if ($Expr -match '^\d+(\.\d+)?$') { return [double]::Parse($Expr, [Globalization.CultureInfo]::InvariantCulture) * $unit }
    foreach ($f in @($File) + @($product)) {
        $c = [regex]::Match($f.code, '\bconst\s+\w+\s+' + [regex]::Escape($Expr) + '\s*=\s*([\d_\.]+)\s*;')
        if ($c.Success) { return [double]::Parse($c.Groups[1].Value.Replace('_', ''), [Globalization.CultureInfo]::InvariantCulture) * $unit }
    }
    return $null
}

# ── D3.9: the timers ─────────────────────────────────────────────────────────
# Reading of the code (28 November): the browser's one repeating timer under a
# second is BrowserActivity's 100 ms tick; it is started by BrowserActivity.Start,
# called from BrowserWindow's constructor, so it is reached at launch. The 1 s
# media timer is started by UpdateMediaCard only while a card shows. The two
# save timers are not repeating. A "once" guard (if (_tick is not null) return)
# is not a condition of the kind the rule means: it runs the same at every launch.
$loadLike = '^(OnLoaded|Loaded|OnActivated|Activated|OnLaunched|OnNavigatedTo|OnStartup|Main)\w*$'
function Test-LaunchReach($File, $Method, [int]$Depth) {
    # True when the method is a constructor or a load/activation/launch handler, or one of its callers is (one level).
    if (-not $Method) { return $null }
    if ($Method.isCtor -or $Method.name -match $loadLike) { return $Method.name }
    if ($Depth -lt 1) { return $null }
    foreach ($f in $product) {
        foreach ($caller in $f.methods) {
            if ($caller -eq $Method -or $caller.body -notmatch ('(?<![\w])' + [regex]::Escape($Method.name) + '\s*\(')) { continue }
            $via = Test-LaunchReach $f $caller ($Depth - 1)
            if ($via) { return "$($caller.name) (calls $($Method.name))" }
        }
    }
    return $null
}

$timers = [Collections.Generic.List[object]]::new()
$findings39 = [Collections.Generic.List[object]]::new()
$under1sTimerVars = [Collections.Generic.List[string]]::new()
function Add-Timer($File, [int]$Index, [string]$Kind, [string]$Var, $IntervalMs, [bool]$Repeating, [string[]]$StartIndexes) {
    $starters = [Collections.Generic.List[string]]::new()
    $reach = $null
    foreach ($si in $StartIndexes) {
        $m = Get-Enclosing $File ([int]$si)
        if ($m) { $starters.Add($m.name) }
        $r = Test-LaunchReach $File $m 1
        if ($r -and -not $reach) { $reach = $r }
    }
    $timers.Add([pscustomobject]@{
            file = $File.rel; line = (Get-Line $File $Index); kind = $Kind; name = $Var
            intervalMs = $IntervalMs; repeating = $Repeating; startedBy = @($starters | Select-Object -Unique)
            reachedAtLaunchBy = $reach
        })
    if ($Repeating -and $null -ne $IntervalMs -and $IntervalMs -lt 1000) {
        if ($Var) { $under1sTimerVars.Add($Var) }
        if ($reach) { $findings39.Add((New-Finding $File $Index "a $Kind under 1 s is started at launch" "$Var every $IntervalMs ms, started by $($starters -join ', '), reached from $reach")) }
    }
}
foreach ($file in $product) {
    $code = $file.code
    # DispatcherQueueTimer / DispatcherTimer / System.Timers.Timer used through a variable.
    foreach ($m in [regex]::Matches($code, '(\w+)\s*=\s*(?:[\w\.]+\.)?CreateTimer\(\)|(\w+)\s*=\s*new\s+(?:Microsoft\.UI\.Xaml\.)?(DispatcherTimer|System\.Timers\.Timer|Timer)\s*\(')) {
        $var = if ($m.Groups[1].Success) { $m.Groups[1].Value } else { $m.Groups[2].Value }
        $kind = if ($m.Groups[3].Success) { $m.Groups[3].Value } else { 'DispatcherQueueTimer' }
        $v = [regex]::Escape($var)
        $iv = [regex]::Match($code, "\b$v\.Interval\s*=\s*([^;]+);")
        $ms = if ($iv.Success) { Get-Ms $iv.Groups[1].Value $file } else { $null }
        $ctorArg = [regex]::Match($code.Substring($m.Index, $m.Length + 80), 'Timer\s*\(\s*([\d_\.]+)\s*\)')
        if ($null -eq $ms -and $ctorArg.Success -and $kind -ne 'DispatcherQueueTimer') { $ms = Get-Ms $ctorArg.Groups[1].Value $file }
        $rep = $code -match "\b$v\.(IsRepeating|AutoReset)\s*=\s*true"
        $starts = @([regex]::Matches($code, "\b$v\??\.Start\(\)") | ForEach-Object { $_.Index })
        Add-Timer $file $m.Index $kind $var $ms $rep $starts
    }
    # System.Threading.Timer(callback, state, due, period) and PeriodicTimer(period).
    foreach ($m in [regex]::Matches($code, 'new\s+(?:System\.Threading\.)?Timer\s*\(([^;]*?),\s*([^,;]+),\s*([^,;]+),\s*([^,;]+)\)\s*;')) {
        $ms = Get-Ms $m.Groups[4].Value $file
        Add-Timer $file $m.Index 'System.Threading.Timer' '' $ms ($ms -ne 0 -and $ms -ne -1) @($m.Index)
    }
    foreach ($m in [regex]::Matches($code, 'new\s+PeriodicTimer\s*\(\s*([^;]+?)\)\s*;')) {
        Add-Timer $file $m.Index 'PeriodicTimer' '' (Get-Ms $m.Groups[1].Value $file) $true @($m.Index)
    }
    # A loop that waits a constant Task.Delay: bounded when its header compares.
    foreach ($m in [regex]::Matches($code, 'Task\.Delay\(\s*([^;]*?)\)\s*;')) {
        $head = $code.Substring([Math]::Max(0, $m.Index - 300), [Math]::Min($m.Index, 300))
        $loop = [regex]::Matches($head, '(?m)^[ \t]*(?:\w+\s*:\s*)?(while|for|foreach|do)\b[^\r\n]*') | Select-Object -Last 1
        if (-not $loop) { continue }
        if ($loop.Value.TrimEnd().EndsWith('const')) { continue }
        if ($loop.Value.TrimEnd().EndsWith(';') -and $loop.Index + $loop.Length -lt $head.Length) { continue }  # a one-statement loop on one line, closed before this delay
        $between = $head.Substring($loop.Index + $loop.Length)
        if (($between.ToCharArray() | Where-Object { $_ -eq '}' }).Count -gt ($between.ToCharArray() | Where-Object { $_ -eq '{' }).Count) { continue }  # the loop closed before the delay
        $ms = Get-Ms $m.Groups[1].Value $file
        $bounded = ($loop.Value + $between) -match '<|>|Elapsed|\.Count'
        $method = Get-Enclosing $file $m.Index
        $reach = if ($method) { Test-LaunchReach $file $method 1 } else { $null }
        $timers.Add([pscustomobject]@{
                file = $file.rel; line = (Get-Line $file $m.Index); kind = 'Task.Delay loop'; name = ''
                intervalMs = $ms; repeating = (-not $bounded); bounded = $bounded; startedBy = @($method.name)
                reachedAtLaunchBy = $reach
            })
        if (-not $bounded -and $null -ne $ms -and $ms -lt 1000 -and $reach) {
            $findings39.Add((New-Finding $file $m.Index 'a Task.Delay loop under 1 s runs from launch' "every $ms ms in $($method.name), reached from $reach"))
        }
    }
}

# ── D10.5: the frequent sources ──────────────────────────────────────────────
# Reading of the code (28 November): BrowserActivity counts what pages do many
# times a second (Request, Blocked, LabelChanged, SourceChanged, IconChanged...)
# with Interlocked.Increment on a static field; Flush swaps each field to zero
# and writes the ActivitySummary event, from a 10 s timer and as a window closes.
# The tick of its 100 ms timer counts stalls into _stalls, swapped the same way.
$carried = @{}   # field -> the summary event that carries it
foreach ($file in $product) {
    foreach ($method in $file.methods) {
        $log = [regex]::Match($method.body, '\bLog\.(\w+)\(')
        if (-not $log.Success) { continue }
        foreach ($f in [regex]::Matches($method.body, 'Exchange\(\s*ref\s+(\w+)\s*,|\b(_\w+)\s*=\s*0\s*;')) {
            $carried[@(@($f.Groups[1].Value, $f.Groups[2].Value) | Where-Object { $_ })[0]] = $log.Groups[1].Value
        }
    }
}
function Get-MethodsNamed([string]$Name, [string]$Class, $Prefer) {
    # A callee of the same file first (a name is not unique across the product).
    if ($Prefer -and -not $Class) {
        $here = @($Prefer.methods | Where-Object { $_.name -eq $Name })
        if ($here.Count) { $here; return }
    }
    foreach ($f in $product) {
        $from = 0
        if ($Class) {
            $c = $f.classes | Where-Object { $_.name -eq $Class } | Select-Object -First 1
            if (-not $c) { continue }
            $from = $c.index
        }
        $f.methods | Where-Object { $_.name -eq $Name -and $_.start -ge $from }
    }
}
function Get-Counters([string]$Body, $File) {
    # The fields a body (and the product methods it calls once) increments.
    $fields = [Collections.Generic.List[string]]::new()
    $bodies = [Collections.Generic.List[string]]::new()
    $bodies.Add($Body)
    foreach ($c in [regex]::Matches($Body, '(?<![\w\.])(\w+)\s*\(')) { foreach ($mm in (Get-MethodsNamed $c.Groups[1].Value $null $File)) { $bodies.Add($mm.body) } }
    foreach ($c in [regex]::Matches($Body, '\b([A-Z]\w+)\.(\w+)\s*\(')) { foreach ($mm in (Get-MethodsNamed $c.Groups[2].Value $c.Groups[1].Value $null)) { $bodies.Add($mm.body) } }
    foreach ($b in $bodies) {
        foreach ($i in [regex]::Matches($b, 'Interlocked\.Increment\(\s*ref\s+(\w+)\s*\)|\b(_\w+)\s*(?:\+\+|\+=)')) {
            $fields.Add(@(@($i.Groups[1].Value, $i.Groups[2].Value) | Where-Object { $_ })[0])
        }
    }
    @($fields | Select-Object -Unique)
}
function Get-Handler($File, [string]$After) {
    # The body of what is subscribed: a lambda's block or expression, or a named method's.
    $rest = $After.TrimStart()
    if ($rest -match '^(?:async\s+)?(?:\([^)]*\)|\w+)\s*=>\s*') {
        $skip = $Matches[0].Length
        $pos = $After.Length - $rest.Length + $skip
        $first = $After.Substring($pos).TrimStart()
        if ($first.StartsWith('{')) { $open = $After.IndexOf('{', $pos); return @{ name = '(lambda)'; body = $After.Substring($open, (Get-Span $After $open '{') - $open + 1) } }
        $end = Get-Span $After $pos '=>'
        $expr = $After.Substring($pos, $end - $pos)
        # A lambda that only calls one method of the product (a handler written as (_, x) => OnThing(x)): that method is the handler.
        if ($expr -match '^\s*(?:_\s*=\s*)?(?:this\.)?(\w+)\s*\([^;]*\)\s*$') {
            $callee = @(Get-MethodsNamed $Matches[1] $null $File) | Select-Object -First 1
            if ($callee) { return @{ name = $Matches[1]; body = $expr + "`n" + $callee.body } }
        }
        return @{ name = '(lambda)'; body = $expr }
    }
    if ($rest -match '^(?:this\.)?(\w+)\s*;') {
        $named = @(Get-MethodsNamed $Matches[1] $null $null)
        $localHere = @($File.methods | Where-Object { $_.name -eq $Matches[1] })
        $pick = if ($localHere) { $localHere[0] } else { $named | Select-Object -First 1 }
        return @{ name = $Matches[1]; body = $(if ($pick) { $pick.body } else { '' }) }
    }
    return @{ name = '(unknown)'; body = '' }
}
$sourceNames = 'WebResourceRequested|WebResourceResponseReceived|Rendering|Rendered|PointerMoved|SizeChanged|ViewChanged|ViewChanging|BytesReceivedChanged|FrameNavigationStarting|ContentLoading|SourceChanged'
$frequent = [Collections.Generic.List[object]]::new()
$findings105 = [Collections.Generic.List[object]]::new()
function Add-Source($File, [int]$Index, [string]$Source, [string]$HandlerName, [string]$Body) {
    $logs = @([regex]::Matches($Body, '\bLog\.(\w+)\(') | ForEach-Object { $_.Groups[1].Value })
    $fields = Get-Counters $Body $File
    $summaries = @($fields | Where-Object { $carried.ContainsKey($_) } | ForEach-Object { $carried[$_] } | Select-Object -Unique)
    $uncarried = @($fields | Where-Object { -not $carried.ContainsKey($_) })  # kept for the finding above
    # A log in a method this handler calls: told, not judged (it may be a rare path).
    $indirect = @()
    foreach ($c in [regex]::Matches($Body, '(?<![\w\.])(\w+)\s*\(')) {
        foreach ($mm in (Get-MethodsNamed $c.Groups[1].Value $null $File)) {
            foreach ($l in [regex]::Matches($mm.body, '\bLog\.(\w+)\(')) { $indirect += "$($c.Groups[1].Value) -> $($l.Groups[1].Value)" }
        }
    }
    $frequent.Add([pscustomobject]@{
            file = $File.rel; line = (Get-Line $File $Index); source = $Source; handler = $HandlerName
            counted = ($summaries.Count -gt 0); counters = $fields; summary = ($summaries -join ',')
            logsPerOccurrence = $logs; indirectLogs = @($indirect | Select-Object -Unique)
        })
    foreach ($l in $logs) { $findings105.Add((New-Finding $File $Index "the handler of $Source writes a log event per occurrence" $l)) }
    # A handler that counts, and none of whose counters is carried by a summary, counts for nothing. A second
    # counter beside a carried one (a total since launch, read by the instrument) is not judged.
    if ($fields.Count -gt 0 -and $summaries.Count -eq 0) { $findings105.Add((New-Finding $File $Index "the handler of $Source counts into fields no summary carries" ($uncarried -join ', '))) }
}
foreach ($file in $product) {
    $code = $file.code
    $tickVars = @($under1sTimerVars | Select-Object -Unique)
    $subs = [regex]::Matches($code, "\.(?<s>$sourceNames)\s*\+=\s*")
    foreach ($s in $subs) {
        $after = $code.Substring($s.Index + $s.Length)
        $h = Get-Handler $file $after
        Add-Source $file $s.Index $s.Groups['s'].Value $h.name $h.body
    }
    foreach ($v in $tickVars) {
        foreach ($s in [regex]::Matches($code, "\b$([regex]::Escape($v))\.Tick\s*\+=\s*")) {
            $h = Get-Handler $file $code.Substring($s.Index + $s.Length)
            Add-Source $file $s.Index "Tick of the repeating timer $v under 1 s" $h.name $h.body
        }
    }
    # The blocker's per-request decision: the method that asks the engine.
    foreach ($s in [regex]::Matches($code, '\.ShouldBlock\s*\(')) {
        $m = Get-Enclosing $file $s.Index
        if ($m -and $m.name -ne 'ShouldBlock') { Add-Source $file $s.Index 'the blocker decision (ShouldBlock)' $m.name $m.body }
    }
}
$findings105 = @($findings105 | Sort-Object file, line, what, value -Unique)

# ── D10.8: the events ────────────────────────────────────────────────────────
$testsDir = Join-Path $Root 'tests'
$testFiles = @()
if (Test-Path -LiteralPath $testsDir) {
    # Only the browser's own test projects: another app's test that says "AppEnded" is not the browser's.
    foreach ($f in Get-ChildItem -LiteralPath $testsDir -Directory -Filter 'Deckle.Browser*' | ForEach-Object { Get-ChildItem -LiteralPath $_.FullName -Recurse -File -Filter *.cs }) {
        if ($f.FullName -match '[\\/](obj|bin)[\\/]') { continue }
        $testFiles += [pscustomobject]@{
            rel  = $f.FullName.Substring($Root.Length).TrimStart('\', '/').Replace('\', '/')
            code = ([regex]::Replace([IO.File]::ReadAllText($f.FullName), '(?m)^[ \t]*//[^\r\n]*', ''))
        }
    }
}
$numeric = '^(?:u?int|u?long|u?short|byte|sbyte|double|float|decimal|Int32|Int64|UInt32|UInt64)$'
$identifier = '(^|_)(id|pid|hr|hwnd|code|hresult|attempt|step|index|port)$|[a-z](Id|Code)$'
$unit = '_(ms|s|bytes|count|percent|ticks|hz)$|[a-z](Ms|Bytes|Count|Percent|Ticks)$'
$aliases = @{ elapsed = 'duration'; exception = 'ex' }
function Get-TermKey([string]$Name) {
    $k = $Name.Replace('_', '').ToLowerInvariant()
    foreach ($a in $aliases.Keys) { $k = $k -replace "^$a", $aliases[$a] }
    $k = $k -replace 'count$', ''
    $k -replace 's$', ''
}
$events = [Collections.Generic.List[object]]::new()
$findings108 = [Collections.Generic.List[object]]::new()
$spellings = @{}   # key -> raw name -> first place
foreach ($file in $product) {
    foreach ($e in [regex]::Matches($file.code, '\[Event\([^\]]*\]\s*(?:public|internal)\s+void\s+(\w+)\s*\(([^)]*)\)')) {
        $name = $e.Groups[1].Value
        $params = @()
        foreach ($p in ($e.Groups[2].Value -split ',' | Where-Object { $_.Trim() })) {
            $parts = $p.Trim() -split '\s+'
            $params += [pscustomobject]@{ type = $parts[-2]; name = $parts[-1] }
        }
        foreach ($p in $params) {
            if ($p.type -match $numeric -and $p.name -notmatch $identifier -and $p.name -notmatch $unit) {
                $findings108.Add((New-Finding $file $e.Index "a measure of $name has no unit suffix" $p.name))
            }
            $key = Get-TermKey $p.name
            if (-not $spellings.ContainsKey($key)) { $spellings[$key] = @{} }
            if (-not $spellings[$key].ContainsKey($p.name)) { $spellings[$key][$p.name] = New-Finding $file $e.Index '' $p.name }
        }
        $testedBy = @()
        foreach ($t in $testFiles) {
            if ($t.code -match ('\b(?:Evt)?' + [regex]::Escape($name) + '\b') -and $t.code -match '\b(Assert|Should|Equal|True|False|Throws|Contains)\b') { $testedBy += $t.rel }
        }
        if ($testedBy.Count -eq 0) { $findings108.Add((New-Finding $file $e.Index 'no test names and asserts on the event' $name)) }
        $events.Add([pscustomobject]@{
                file = $file.rel; line = (Get-Line $file $e.Index); event = $name
                parameters = @($params | ForEach-Object { "$($_.type) $($_.name)" }); testedBy = $testedBy
            })
    }
}
foreach ($key in $spellings.Keys) {
    if ($spellings[$key].Count -lt 2) { continue }
    $names = @($spellings[$key].Keys | Sort-Object)
    foreach ($n in $names) {
        $at = $spellings[$key][$n]
        $findings108.Add([pscustomobject]@{ file = $at.file; line = $at.line; what = 'one term, two spellings'; value = ($names -join ' / ') })
    }
}

$result = [ordered]@{
    'd3.9'  = [ordered]@{ holds = ($findings39.Count -eq 0); findings = @($findings39 | Sort-Object file, line); timers = @($timers | Sort-Object file, line) }
    'd10.5' = [ordered]@{ holds = ($findings105.Count -eq 0); findings = $findings105; frequentSources = @($frequent | Sort-Object file, line) }
    'd10.8' = [ordered]@{ holds = ($findings108.Count -eq 0); findings = @($findings108 | Sort-Object file, line, value); events = @($events | Sort-Object file, line) }
}
$json = $result | ConvertTo-Json -Depth 8
if ($OutFile) {
    $null = New-Item -ItemType Directory -Force -Path (Split-Path -Parent ([IO.Path]::GetFullPath($OutFile)))
    Set-Content -LiteralPath $OutFile -Value $json -Encoding utf8
}
else { $json }
Write-Host ("browser-log-scan: D3.9 {0} finding(s) in {1} timer(s); D10.5 {2} finding(s) in {3} source(s); D10.8 {4} finding(s) in {5} event(s)" -f $findings39.Count, $timers.Count, $findings105.Count, $frequent.Count, $findings108.Count, $events.Count)
exit 0
