$ErrorActionPreference = 'Stop'
$ScriptsDir = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$scanPath = Join-Path $ScriptsDir 'bench\browser-log-scan.ps1'

function Assert-Equal($Actual, $Expected, [string]$Case) {
    if ($Actual -ne $Expected) { throw "${Case}: expected '$Expected', got '$Actual'" }
}
function Assert-True([bool]$Condition, [string]$Case) {
    if (-not $Condition) { throw "${Case}: condition was false" }
}

$errors = $null
[void][System.Management.Automation.Language.Parser]::ParseFile($scanPath, [ref]$null, [ref]$errors)
Assert-True ($errors.Count -eq 0) 'the scan parses'

$base = Join-Path ([IO.Path]::GetTempPath()) "deckle-log-scan-$([guid]::NewGuid())"
$root = $null
function New-Root([string]$Name) {
    $script:root = Join-Path $base $Name
    $null = New-Item -ItemType Directory -Force -Path $script:root
}
function New-Source([string]$Relative, [string]$Text) {
    $path = Join-Path $root $Relative
    $null = New-Item -ItemType Directory -Force -Path (Split-Path -Parent $path)
    Set-Content -LiteralPath $path -Value $Text -Encoding utf8
}
function Invoke-Scan {
    $out = Join-Path $root 'scan.json'
    $null = & pwsh -NoProfile -File $scanPath -Root $root -OutFile $out 2>&1
    Assert-Equal $LASTEXITCODE 0 'the scan exits 0'
    Get-Content -LiteralPath $out -Raw | ConvertFrom-Json
}
function Get-TimerWindow([string]$Interval) {
    @"
namespace Fake;
public sealed partial class Window
{
    private Microsoft.UI.Dispatching.DispatcherQueueTimer _watch;

    public Window()
    {
        _watch = DispatcherQueue.CreateTimer();
        _watch.Interval = TimeSpan.$Interval;
        _watch.IsRepeating = true;
        _watch.Tick += (_, _) => Check();
        _watch.Start();
    }

    private void Check() { }
}
"@
}

try {
    # D3.9: a timer under a second started in a constructor is a finding; one at 2 s is not.
    New-Root 'timer-fast'
    New-Source 'src\Deckle.Browser.Views\Window.cs' (Get-TimerWindow 'FromMilliseconds(100)')
    $r = Invoke-Scan
    Assert-True (-not $r.'d3.9'.holds) 'a 100 ms timer started in a constructor does not hold'
    Assert-Equal @($r.'d3.9'.findings).Count 1 'one timer finding'
    Assert-Equal @($r.'d3.9'.timers).Count 1 'the timer is listed'
    Assert-Equal $r.'d3.9'.timers[0].intervalMs 100 'its interval'
    Assert-Equal $r.'d3.9'.findings[0].file 'src/Deckle.Browser.Views/Window.cs' 'the finding has its file'
    Assert-Equal $r.'d3.9'.findings[0].line 8 'the finding has its line'

    New-Root 'timer-slow'
    New-Source 'src\Deckle.Browser.Views\Window.cs' (Get-TimerWindow 'FromSeconds(2)')
    $r = Invoke-Scan
    Assert-True $r.'d3.9'.holds 'a 2 s timer holds'
    Assert-Equal @($r.'d3.9'.timers).Count 1 'a timer without a finding is listed too'

    New-Root 'timer-gesture'
    New-Source 'src\Deckle.Browser.Views\Window.cs' ((Get-TimerWindow 'FromMilliseconds(100)').Replace('        _watch.Start();', '').Replace('private void Check() { }', 'private void OnPlay() { _watch.Start(); }'))
    $r = Invoke-Scan
    Assert-True $r.'d3.9'.holds 'a fast timer started only by a gesture holds'

    # D10.5: a log call per request is a finding; a counter a summary carries is not.
    $events = @'
namespace Fake;
public sealed class FakeSource
{
    public static readonly FakeSource Log = new();
    [Event(1, Level = EventLevel.Verbose, Message = "n={0}")]
    public void Summary(long request_count) { }
    [Event(2, Level = EventLevel.Verbose, Message = "x")]
    public void PerRequest() { }
}
'@
    New-Root 'frequent-log'
    New-Source 'src\Deckle.Browser.Views\FakeSource.cs' $events
    New-Source 'src\Deckle.Browser.Views\Window.cs' @'
namespace Fake;
public sealed class Window
{
    void Wire(Core core) { core.WebResourceRequested += (_, args) => { FakeSource.Log.PerRequest(); }; }
}
'@
    $r = Invoke-Scan
    Assert-True (-not $r.'d10.5'.holds) 'a log event per request does not hold'
    Assert-Equal @($r.'d10.5'.findings).Count 1 'one frequent finding'
    Assert-Equal $r.'d10.5'.findings[0].value 'PerRequest' 'the finding names the event'
    Assert-Equal @($r.'d10.5'.frequentSources).Count 1 'the source is listed'

    New-Root 'frequent-counted'
    New-Source 'src\Deckle.Browser.Views\FakeSource.cs' $events
    New-Source 'src\Deckle.Browser.Views\Window.cs' @'
namespace Fake;
public sealed class Window
{
    void Wire(Core core) { core.WebResourceRequested += (_, args) => Activity.Request(); }
}
static class Activity
{
    private static long _requests;
    public static void Request() => Interlocked.Increment(ref _requests);
    public static void Flush()
    {
        long requests = Interlocked.Exchange(ref _requests, 0);
        FakeSource.Log.Summary(requests);
    }
}
'@
    $r = Invoke-Scan
    Assert-True $r.'d10.5'.holds 'a counter carried by a summary holds'
    Assert-True $r.'d10.5'.frequentSources[0].counted 'the source is counted'
    Assert-Equal $r.'d10.5'.frequentSources[0].summary 'Summary' 'the summary event is named'

    # D10.8: a measure without its unit, an event no test names.
    New-Root 'vocabulary'
    New-Source 'src\Deckle.Browser.Views\FakeSource.cs' @'
namespace Fake;
public sealed class FakeSource
{
    [Event(1, Level = EventLevel.Verbose, Message = "d={0}")]
    public void Slow(long duration, string work_id) { }
    [Event(2, Level = EventLevel.Verbose, Message = "d={0}")]
    public void Fast(long duration_ms, string workId) { }
    [Event(3, Level = EventLevel.Verbose, Message = "d={0}")]
    public void Untested(long wait_ms) { }
}
'@
    New-Source 'tests\Deckle.Browser.Tests\FakeTests.cs' @'
public class FakeTests
{
    [Fact] public void Names() { FakeSource.Log.Slow(1, "a"); Assert.True(true); FakeSource.Log.Fast(1, "a"); }
}
'@
    New-Source 'tests\Deckle.Other.Tests\OtherTests.cs' 'public class OtherTests { void T() { FakeSource.Log.Untested(1); Assert.True(true); } }'
    $r = Invoke-Scan
    $found = @($r.'d10.8'.findings)
    Assert-True (-not $r.'d10.8'.holds) 'the vocabulary does not hold'
    Assert-Equal @($found | Where-Object { $_.what -like 'a measure*' -and $_.value -eq 'duration' }).Count 1 'a parameter named duration is a finding'
    Assert-Equal @($found | Where-Object { $_.what -like 'a measure*' -and $_.value -eq 'duration_ms' }).Count 0 'duration_ms is not'
    Assert-Equal @($found | Where-Object { $_.what -like 'no test*' }).Count 1 'one event without a test'
    Assert-Equal (@($found | Where-Object { $_.what -like 'no test*' })[0].value) 'Untested' 'the event no browser test names is the finding'
    Assert-Equal @($found | Where-Object { $_.what -like 'one term*' }).Count 2 'work_id and workId are a pair, one finding each'
    Assert-Equal @($r.'d10.8'.events).Count 3 'three events listed'
    $slow = $r.'d10.8'.events | Where-Object { $_.event -eq 'Slow' }
    Assert-Equal $slow.testedBy 'tests/Deckle.Browser.Tests/FakeTests.cs' 'the tested-by file is listed'
}
finally {
    Remove-Item -LiteralPath $base -Recurse -Force -ErrorAction SilentlyContinue
}

Write-Host 'browser-log-scan.tests.ps1: PASS' -ForegroundColor Green
