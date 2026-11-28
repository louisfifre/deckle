$ErrorActionPreference = 'Stop'
$ScriptsDir = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$scanPath = Join-Path $ScriptsDir 'bench\browser-test-names-scan.ps1'

function Assert-Equal($Actual, $Expected, [string]$Case) {
    if ($Actual -ne $Expected) { throw "${Case}: expected '$Expected', got '$Actual'" }
}
function Assert-True([bool]$Condition, [string]$Case) {
    if (-not $Condition) { throw "${Case}: condition was false" }
}

$errors = $null
[void][System.Management.Automation.Language.Parser]::ParseFile($scanPath, [ref]$null, [ref]$errors)
Assert-True ($errors.Count -eq 0) 'the scan parses'

$root = Join-Path ([IO.Path]::GetTempPath()) "deckle-names-scan-$([guid]::NewGuid())"
function New-Source([string]$Relative, [string]$Text) {
    $path = Join-Path $root $Relative
    $null = New-Item -ItemType Directory -Force -Path (Split-Path -Parent $path)
    Set-Content -LiteralPath $path -Value $Text -Encoding utf8
}
function Invoke-Scan([string]$Name) {
    $out = Join-Path $root "$Name.json"
    $null = & pwsh -NoProfile -File $scanPath -Root $root -OutFile $out 2>&1
    Assert-Equal $LASTEXITCODE 0 "$Name scan exits 0"
    Get-Content -LiteralPath $out -Raw | ConvertFrom-Json
}

try {
    $walk = @'
namespace Fake;
internal static class FakeWalk
{
    private const string Host = "x.test";
    private const string Page = "<html><head><title>Fake title</title></head></html>";
    // not a literal: "ignored.test"
    static string File(int n) => $"a.html" + $"page{n}.html";
    static string Net() => "https://ads.x.test/pic.png and \nrule.test and ubo-resources.test";
    static string Made(string title) => $"<title>{title}</title>";
}
'@
    # A clean tree: the walk names things; the product names none of it.
    New-Source 'src\Deckle.Browser.App\FakeWalk.cs' $walk
    New-Source 'src\Deckle.Browser.App\WalkChecks.cs' 'class WalkChecks { string s = "a.html"; }'
    New-Source 'src\Deckle.Browser.Views\Window.cs' 'class Window { string s = "b.html"; string t = "xa.html"; string u = "ubo-resources.test"; /* Fake title */ }'
    New-Source 'src\Deckle.Browser.Views\obj\Generated.cs' 'class G { string s = "a.html"; }'
    $r = Invoke-Scan 'clean'
    Assert-True $r.holds 'a clean tree holds'
    Assert-Equal @($r.hits).Count 0 'a clean tree has no hit'
    Assert-Equal ($r.names.hosts -join ',') 'ads.x.test,rule.test,x.test' 'the hosts of the walk (an escape does not stick to a host)'
    Assert-Equal ($r.names.files -join ',') 'a.html,pic.png' 'the file names of the walk'
    Assert-Equal ($r.names.patterns -join ',') 'page{}.html' 'an interpolated file name is a pattern'
    Assert-Equal ($r.names.titles -join ',') 'Fake title' 'the title of the walk (a template is apart)'
    Assert-Equal @($r.names.titleTemplates).Count 1 'a title built from a value is a template'
    Assert-Equal ($r.internalHostsInWalkNames -join ',') 'ubo-resources.test' 'the internal host is said, not searched'
    Assert-Equal $r.names.counts.hosts 3 'three hosts counted'

    # A product file that names a walk's file, a host, a title, a pattern.
    New-Source 'src\Deckle.Browser.Views\Leak.cs' "class Leak {`n string s = `"open a.html now`";`n}"
    $r = Invoke-Scan 'one-hit'
    Assert-True (-not $r.holds) 'a product naming a walk file does not hold'
    Assert-Equal @($r.hits).Count 1 'one hit'
    Assert-Equal $r.hits[0].name 'a.html' 'the hit names the file'
    Assert-Equal $r.hits[0].line 2 'the hit has its line'
    Assert-True ($r.hits[0].file -eq 'src/Deckle.Browser.Views/Leak.cs') 'the hit has its file'

    Remove-Item -LiteralPath (Join-Path $root 'src\Deckle.Browser.Views\Leak.cs')
    New-Source 'src\Deckle.Browser.Views\Leak.cs' "class Leak { string h = `"x.test`"; string p = `"page7.html`"; string t = `"Fake title`"; }"
    $r = Invoke-Scan 'three-hits'
    Assert-Equal (@($r.hits | ForEach-Object { $_.name }) -join ',') 'x.test,page{}.html' 'a host and a pattern are hits; a title is collected, not searched'

    # Another app of the suite is not the browser's product.
    Remove-Item -LiteralPath (Join-Path $root 'src\Deckle.Browser.Views\Leak.cs')
    New-Source 'src\Deckle.Projects\Sample.cs' "class Sample { string s = `"a.html`"; }"
    $r = Invoke-Scan 'other-app'
    Assert-True $r.holds 'a name in another app of the suite is not a hit'
}
finally {
    Remove-Item -LiteralPath $root -Recurse -Force -ErrorAction SilentlyContinue
}

Write-Host 'browser-test-names-scan.tests.ps1: PASS' -ForegroundColor Green
