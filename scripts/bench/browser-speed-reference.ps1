<#
.SYNOPSIS
    Measure page load speed in the reference browsers (Edge and Zen)
.DESCRIPTION
    Loads the pages of a list, one after the other, in Microsoft Edge (Chrome DevTools Protocol) and in Zen (WebDriver BiDi), cold cache then warm cache, in rounds (round 0 is a warm-up round that is kept in the output but flagged), and appends one JSON line per load to speed.jsonl in the same shape as the rows that the Deckle self-check walk writes: the host time from the navigation command to the load event, then ttfb, fcp, dcl, load, lcp and the cosmetic sheet count read from the page itself. Each browser runs headless on a fresh temporary profile that is deleted at the end; the maintainer's own profiles and windows are never used, and only the process this script started is killed. Nothing is installed.
.PARAMETER PagesFile
    A text file with one URL per line. Blank lines and lines starting with '#' are skipped.
.PARAMETER OutputFolder
    The folder that receives speed.jsonl (created when missing, rows are appended).
.PARAMETER Browsers
    Which browsers to run, in this order: edge, zen (both by default).
.PARAMETER Runs
    The number of measured rounds. Round 0 is an extra warm-up round.
.PARAMETER ZenPath
    Optional path of zen.exe. Without it, zen.exe is looked up on the PATH (a Scoop shim is followed to its real target).
.NOTES
    order: 133
#>

[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$PagesFile,
    [Parameter(Mandatory)][string]$OutputFolder,
    [ValidateSet('edge', 'zen')][string[]]$Browsers = @('edge', 'zen'),
    [int]$Runs = 5,
    [string]$ZenPath
)

$ErrorActionPreference = 'Stop'

# The metrics script, evaluated in the page after each measured load.
$MetricsScript = @'
new Promise(function(resolve){
  var nav=performance.getEntriesByType('navigation')[0]||{};
  var fcpEntry=performance.getEntriesByName('first-contentful-paint')[0];
  var lcp=null;
  try{new PerformanceObserver(function(l){var e=l.getEntries();if(e.length)lcp=e[e.length-1].startTime;}).observe({type:'largest-contentful-paint',buffered:true});}catch(e){}
  setTimeout(function(){resolve(JSON.stringify({status:nav.responseStatus||null,ttfb:nav.responseStart||null,fcp:fcpEntry?fcpEntry.startTime:null,dcl:nav.domContentLoadedEventEnd||null,load:nav.loadEventEnd||null,lcp:lcp,cosmeticSheets:(document.adoptedStyleSheets||[]).filter(function(x){return x.cssRules.length>=400&&x.cssRules[0].cssText.indexOf('display: none !important')>=0;}).length}));},100);
})
'@

# ---------- WebSocket helpers ----------

function Connect-Socket {
    param([string]$Url, [int]$TimeoutMs = 5000)
    $ws = [System.Net.WebSockets.ClientWebSocket]::new()
    $cts = [System.Threading.CancellationTokenSource]::new($TimeoutMs)
    try {
        $null = $ws.ConnectAsync([Uri]$Url, $cts.Token).GetAwaiter().GetResult()
    } catch {
        $ws.Dispose()
        throw
    } finally {
        $cts.Dispose()
    }
    return @{
        Ws      = $ws
        NextId  = 0
        Pending = $null
        Buffer  = [byte[]]::new(65536)
        Events  = [System.Collections.Generic.List[object]]::new()
    }
}

# Receive one whole JSON message (all frames); $null when nothing came within the time.
# The receive task is kept pending on a timeout, so the socket stays usable.
function Receive-Json {
    param($Conn, [int]$TimeoutMs)
    $deadline = [Diagnostics.Stopwatch]::StartNew()
    $stream = [System.IO.MemoryStream]::new()
    while ($true) {
        if ($null -eq $Conn.Pending) {
            $Conn.Pending = $Conn.Ws.ReceiveAsync([ArraySegment[byte]]::new($Conn.Buffer), [System.Threading.CancellationToken]::None)
        }
        $left = [Math]::Max(0, $TimeoutMs - [int]$deadline.ElapsedMilliseconds)
        if (-not $Conn.Pending.Wait($left)) {
            if ($stream.Length -gt 0) {
                # Rare: a message is half read. Keep waiting for the rest.
                if ($deadline.ElapsedMilliseconds -lt $TimeoutMs + 5000) { continue }
            }
            return $null
        }
        $task = $Conn.Pending
        $Conn.Pending = $null
        $r = $task.Result
        if ($r.MessageType -eq [System.Net.WebSockets.WebSocketMessageType]::Close) {
            throw [System.IO.IOException]::new('WebSocket closed by the browser')
        }
        $stream.Write($Conn.Buffer, 0, $r.Count)
        if ($r.EndOfMessage) { break }
    }
    $text = [Text.Encoding]::UTF8.GetString($stream.ToArray())
    return ($text | ConvertFrom-Json -Depth 50)
}

# Store an event message with the time it was read.
function Add-EventMessage {
    param($Conn, $Msg)
    $Conn.Events.Add([pscustomobject]@{ Method = $Msg.method; Ts = [Diagnostics.Stopwatch]::GetTimestamp(); Msg = $Msg })
}

# Send a command and wait for its reply; events met on the way are kept.
function Send-Command {
    param($Conn, [string]$Method, $Params = @{}, [int]$TimeoutMs = 30000, [string]$Dialect = 'cdp')
    $Conn.NextId++
    $id = $Conn.NextId
    $json = ([ordered]@{ id = $id; method = $Method; params = $Params } | ConvertTo-Json -Compress -Depth 20)
    $bytes = [Text.Encoding]::UTF8.GetBytes($json)
    $null = $Conn.Ws.SendAsync([ArraySegment[byte]]::new($bytes), [System.Net.WebSockets.WebSocketMessageType]::Text, $true, [System.Threading.CancellationToken]::None).GetAwaiter().GetResult()
    $sw = [Diagnostics.Stopwatch]::StartNew()
    while ($true) {
        $left = $TimeoutMs - [int]$sw.ElapsedMilliseconds
        if ($left -le 0) { throw [System.TimeoutException]::new("no reply to $Method") }
        $msg = Receive-Json -Conn $Conn -TimeoutMs $left
        if ($null -eq $msg) { throw [System.TimeoutException]::new("no reply to $Method") }
        if ($msg.PSObject.Properties['id'] -and $msg.id -eq $id) {
            $Conn.LastReplyTs = [Diagnostics.Stopwatch]::GetTimestamp()
            if ($msg.PSObject.Properties['error'] -and $null -ne $msg.error) {
                $text = if ($msg.error -is [string]) { "$($msg.error) $($msg.message)" } else { $msg.error.message }
                throw [System.InvalidOperationException]::new("$Method failed: $text")
            }
            if ($msg.PSObject.Properties['type'] -and $msg.type -eq 'error') {
                throw [System.InvalidOperationException]::new("$Method failed: $($msg.error) $($msg.message)")
            }
            return $msg
        }
        if ($msg.PSObject.Properties['method']) { Add-EventMessage -Conn $Conn -Msg $msg }
    }
}

# Wait for an event by method name (buffered ones count); returns its timestamp.
function Wait-EventMessage {
    param($Conn, [string]$Method, [int]$TimeoutMs)
    $sw = [Diagnostics.Stopwatch]::StartNew()
    while ($true) {
        for ($i = 0; $i -lt $Conn.Events.Count; $i++) {
            if ($Conn.Events[$i].Method -eq $Method) {
                $ev = $Conn.Events[$i]
                $Conn.Events.RemoveAt($i)
                return $ev.Ts
            }
        }
        $left = $TimeoutMs - [int]$sw.ElapsedMilliseconds
        if ($left -le 0) { throw [System.TimeoutException]::new("no $Method event") }
        $msg = Receive-Json -Conn $Conn -TimeoutMs $left
        if ($null -eq $msg) { throw [System.TimeoutException]::new("no $Method event") }
        if ($msg.PSObject.Properties['method']) { Add-EventMessage -Conn $Conn -Msg $msg }
    }
}

function Get-FreePort {
    $l = [System.Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, 0)
    $l.Start()
    try { return ([System.Net.IPEndPoint]$l.LocalEndpoint).Port } finally { $l.Stop() }
}

function Round1 {
    param($Value)
    if ($null -eq $Value) { return $null }
    return [Math]::Round([double]$Value, 1)
}

# ---------- Finding the browsers ----------

function Find-Edge {
    $core = Get-ChildItem -Path "${env:ProgramFiles(x86)}\Microsoft\EdgeCore\*\msedge.exe" -ErrorAction SilentlyContinue |
        Sort-Object -Descending -Property @{ Expression = {
                $v = $null
                if ([version]::TryParse($_.Directory.Name, [ref]$v)) { $v } else { [version]'0.0' }
            }
        } | Select-Object -First 1
    if ($core) { return $core.FullName }
    $normal = "${env:ProgramFiles(x86)}\Microsoft\Edge\Application\msedge.exe"
    if (Test-Path -LiteralPath $normal) { return $normal }
    return $null
}

function Find-Zen {
    param([string]$Given)
    if ($Given) {
        if (Test-Path -LiteralPath $Given) { return (Resolve-Path -LiteralPath $Given).Path }
        return $null
    }
    $cmd = Get-Command zen.exe -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $cmd) { return $null }
    $exe = $cmd.Source
    $shim = Join-Path (Split-Path -Parent $exe) 'zen.shim'
    if (Test-Path -LiteralPath $shim) {
        foreach ($line in Get-Content -LiteralPath $shim) {
            if ($line -match '^\s*path\s*=\s*"(.+)"\s*$') {
                $target = $Matches[1]
                if (Test-Path -LiteralPath $target) { return $target }
            }
        }
        return $null
    }
    return $exe
}

# ---------- One load in each protocol ----------

function ConvertTo-Metrics {
    param([string]$Text, $Row)
    $m = $Text | ConvertFrom-Json
    foreach ($k in 'status', 'ttfb', 'fcp', 'dcl', 'load', 'lcp', 'cosmeticSheets') {
        $v = if ($m.PSObject.Properties[$k]) { $m.$k } else { $null }
        $Row[$k] = Round1 $v
    }
}

function Measure-EdgeLoad {
    param($Conn, [string]$Url, [string]$Cache, $Row)
    $freq = [double][Diagnostics.Stopwatch]::Frequency
    if ($Cache -eq 'cold') { $null = Send-Command -Conn $Conn -Method 'Network.clearBrowserCache' }
    $Conn.Events.Clear()
    $null = Send-Command -Conn $Conn -Method 'Page.navigate' -Params @{ url = 'about:blank' }
    $null = Wait-EventMessage -Conn $Conn -Method 'Page.loadEventFired' -TimeoutMs 30000
    $Conn.Events.Clear()
    $start = [Diagnostics.Stopwatch]::GetTimestamp()
    try {
        $null = Send-Command -Conn $Conn -Method 'Page.navigate' -Params @{ url = $Url } -TimeoutMs 30000
        $ts = Wait-EventMessage -Conn $Conn -Method 'Page.loadEventFired' -TimeoutMs 30000
        $Row['hostMs'] = Round1 (($ts - $start) * 1000.0 / $freq)
    } catch [System.TimeoutException] {
        $Row['timedOut'] = $true
        $Row['hostMs'] = Round1 (([Diagnostics.Stopwatch]::GetTimestamp() - $start) * 1000.0 / $freq)
        return
    }
    Start-Sleep -Milliseconds 1500
    $reply = Send-Command -Conn $Conn -Method 'Runtime.evaluate' -Params @{
        expression = $MetricsScript; awaitPromise = $true; returnByValue = $true
    } -TimeoutMs 15000
    ConvertTo-Metrics -Text $reply.result.result.value -Row $Row
    $Row['ok'] = $true
}

function Measure-ZenLoad {
    param($Conn, [string]$Context, [string]$Url, [string]$Cache, $Row)
    $freq = [double][Diagnostics.Stopwatch]::Frequency
    $behavior = if ($Cache -eq 'cold') { 'bypass' } else { 'default' }
    try {
        $null = Send-Command -Conn $Conn -Method 'network.setCacheBehavior' -Params @{ cacheBehavior = $behavior }
    } catch [System.InvalidOperationException] {
        $Row['cacheNote'] = 'setCacheBehavior unsupported'
    }
    $null = Send-Command -Conn $Conn -Method 'browsingContext.navigate' -Params @{ context = $Context; url = 'about:blank'; wait = 'complete' }
    $start = [Diagnostics.Stopwatch]::GetTimestamp()
    try {
        $null = Send-Command -Conn $Conn -Method 'browsingContext.navigate' -Params @{ context = $Context; url = $Url; wait = 'complete' } -TimeoutMs 30000
        $Row['hostMs'] = Round1 (($Conn.LastReplyTs - $start) * 1000.0 / $freq)
    } catch [System.TimeoutException] {
        $Row['timedOut'] = $true
        $Row['hostMs'] = Round1 (([Diagnostics.Stopwatch]::GetTimestamp() - $start) * 1000.0 / $freq)
        return
    }
    Start-Sleep -Milliseconds 1500
    $reply = Send-Command -Conn $Conn -Method 'script.evaluate' -Params @{
        expression = $MetricsScript; target = @{ context = $Context }; awaitPromise = $true
    } -TimeoutMs 15000
    ConvertTo-Metrics -Text $reply.result.result.value -Row $Row
    $Row['ok'] = $true
}

# ---------- One browser, one launch ----------

function Invoke-BrowserRun {
    param([string]$Name, [string]$Exe, [string[]]$Pages, [string]$OutFile)

    $profileDir = Join-Path ([IO.Path]::GetTempPath()) ("deckle-speed-$Name-" + [IO.Path]::GetRandomFileName().Replace('.', ''))
    $null = New-Item -ItemType Directory -Path $profileDir -Force
    $port = Get-FreePort
    $psi = [System.Diagnostics.ProcessStartInfo]::new($Exe)
    $psi.UseShellExecute = $false
    $psi.CreateNoWindow = $true
    if ($Name -eq 'edge') {
        foreach ($a in @('--headless=new', "--remote-debugging-port=$port", "--user-data-dir=$profileDir", '--no-first-run', '--no-default-browser-check', '--disable-extensions', 'about:blank')) { $psi.ArgumentList.Add($a) }
    } else {
        foreach ($a in @('-headless', '-no-remote', '-profile', $profileDir, '--remote-debugging-port', "$port", 'about:blank')) { $psi.ArgumentList.Add($a) }
    }
    $proc = $null
    $conn = $null
    try {
        $proc = [System.Diagnostics.Process]::Start($psi)
        Write-Host "$Name started (pid $($proc.Id), port $port)"
        $version = $null
        $context = $null

        if ($Name -eq 'edge') {
            $wsUrl = $null
            $sw = [Diagnostics.Stopwatch]::StartNew()
            while (-not $wsUrl -and $sw.Elapsed.TotalSeconds -lt 20) {
                try {
                    $list = Invoke-RestMethod -Uri "http://127.0.0.1:$port/json/list" -TimeoutSec 3
                    $page = @($list) | Where-Object { $_.type -eq 'page' } | Select-Object -First 1
                    if ($page) { $wsUrl = $page.webSocketDebuggerUrl }
                } catch { }
                if (-not $wsUrl) { Start-Sleep -Milliseconds 300 }
            }
            if (-not $wsUrl) { throw 'Edge did not expose a page target within 20 s' }
            $conn = Connect-Socket -Url $wsUrl
            $null = Send-Command -Conn $conn -Method 'Page.enable'
            $version = (Send-Command -Conn $conn -Method 'Browser.getVersion').result.product
        } else {
            $sw = [Diagnostics.Stopwatch]::StartNew()
            $lastError = $null
            while (-not $conn -and $sw.Elapsed.TotalSeconds -lt 20) {
                try { $conn = Connect-Socket -Url "ws://127.0.0.1:$port/session" -TimeoutMs 3000 }
                catch { $lastError = $_; Start-Sleep -Milliseconds 400 }
            }
            if (-not $conn) { throw "Zen BiDi socket did not open within 20 s: $($lastError.Exception.Message)" }
            $new = Send-Command -Conn $conn -Method 'session.new' -Params @{ capabilities = @{} }
            $version = $new.result.capabilities.browserVersion
            $tree = Send-Command -Conn $conn -Method 'browsingContext.getTree' -Params @{}
            $context = @($tree.result.contexts)[0].context
        }

        for ($round = 0; $round -le $Runs; $round++) {
            foreach ($url in $Pages) {
                foreach ($cache in 'cold', 'warm') {
                    $row = [ordered]@{
                        browser = $Name; version = $version; mode = 'reference'; cache = $cache
                        round = $round; warmup = ($round -eq 0); page = $url
                        hostMs = $null; ok = $false; timedOut = $false
                        ttfb = $null; fcp = $null; dcl = $null; load = $null; lcp = $null; cosmeticSheets = $null
                    }
                    try {
                        if ($Name -eq 'edge') { Measure-EdgeLoad -Conn $conn -Url $url -Cache $cache -Row $row }
                        else { Measure-ZenLoad -Conn $conn -Context $context -Url $url -Cache $cache -Row $row }
                    } catch {
                        $row['ok'] = $false
                        $row['error'] = $_.Exception.GetType().Name
                    }
                    Add-Content -LiteralPath $OutFile -Value ($row | ConvertTo-Json -Compress) -Encoding utf8
                }
            }
            Write-Host "$Name round $round done"
        }
    } finally {
        if ($conn) { try { $conn.Ws.Dispose() } catch { } }
        if ($proc) {
            try { if (-not $proc.HasExited) { $proc.Kill($true) } } catch { }
            try { $null = $proc.WaitForExit(15000) } catch { }
        }
        for ($i = 0; $i -lt 10; $i++) {
            try { Remove-Item -LiteralPath $profileDir -Recurse -Force -ErrorAction Stop; break }
            catch { Start-Sleep -Milliseconds 500 }
        }
    }
}

# ---------- Main ----------

$pages = @(Get-Content -LiteralPath $PagesFile | ForEach-Object { $_.Trim() } | Where-Object { $_ -and -not $_.StartsWith('#') })
if ($pages.Count -eq 0) { throw "No page in $PagesFile" }
$null = New-Item -ItemType Directory -Path $OutputFolder -Force
$outFile = Join-Path (Resolve-Path -LiteralPath $OutputFolder).Path 'speed.jsonl'

foreach ($name in $Browsers) {
    $exe = if ($name -eq 'edge') { Find-Edge } else { Find-Zen -Given $ZenPath }
    if (-not $exe) {
        Write-Warning "$name not found; skipped."
        continue
    }
    Invoke-BrowserRun -Name $name -Exe $exe -Pages $pages -OutFile $outFile
}
