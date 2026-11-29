$ErrorActionPreference = 'Stop'
$ScriptsDir = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$scanPath = Join-Path $ScriptsDir 'bench\browser-ui-scan.ps1'

function Assert-Equal($Actual, $Expected, [string]$Case) {
    if ($Actual -ne $Expected) { throw "${Case}: expected '$Expected', got '$Actual'" }
}
function Assert-True([bool]$Condition, [string]$Case) {
    if (-not $Condition) { throw "${Case}: condition was false" }
}

$errors = $null
[void][System.Management.Automation.Language.Parser]::ParseFile($scanPath, [ref]$null, [ref]$errors)
Assert-True ($errors.Count -eq 0) 'the scan parses'

$root = Join-Path ([IO.Path]::GetTempPath()) "deckle-ui-scan-$([guid]::NewGuid())"
$views = 'src\Deckle.Browser.Views\Views'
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
    # A clean shell: Fluent durations and resources, catalogued icons, x:Uid texts.
    New-Source "$views\Clean.xaml" @'
<Page>
  <!-- <DoubleAnimation Duration="0:0:0.120" /> and Text="Commented" are comments -->
  <Page.Resources>
    <Storyboard x:Name="Fade">
      <DoubleAnimation Duration="0:0:0.167" />
      <DoubleAnimation Duration="{ThemeResource ControlNormalAnimationDuration}" />
      <DoubleAnimationUsingKeyFrames Duration="0:0:0.333">
        <SplineDoubleKeyFrame KeyTime="0:0:0.250" KeySpline="0,0,0,1" />
      </DoubleAnimationUsingKeyFrames>
    </Storyboard>
  </Page.Resources>
  <StackPanel>
    <Button x:Uid="BackButton"><FontIcon Glyph="{StaticResource Icon.Browser.Back}" /></Button>
    <TextBlock Text="{x:Bind Title}" />
    <TextBlock Text=" " />
    <TextBlock Text="12:30" />
    <EntranceThemeTransition />
  </StackPanel>
</Page>
'@
    New-Source "$views\Clean.cs" @'
class Clean
{
    void Go(Compositor c)
    {
        var a = c.CreateScalarKeyFrameAnimation();
        a.Duration = TimeSpan.FromMilliseconds(167);
        a.InsertKeyFrame(1f, 1f, c.CreateCubicBezierEasingFunction(new Vector2(0f, 0f), new Vector2(0f, 1f)));
        // a.Duration = TimeSpan.FromMilliseconds(120);
        string s = BrowserText.Get("Key");
        await Task.Delay(120);
        box.Text = "";
    }
}
'@
    New-Source "$views\obj\Generated.cs" 'class G { void F() { Text = "Generated"; } }'
    New-Source 'src\Deckle.Browser.App\SomeWalk.cs' 'class W { void F() { Text = "Walk word"; } }'
    New-Source 'src\Deckle.Projects\Other.xaml' '<Button Content="Elsewhere" />'
    $r = Invoke-Scan 'clean'
    Assert-True $r.'d2.6'.holds 'a clean tree holds D2.6'
    Assert-True $r.'d4.8'.holds 'a clean tree holds D4.8'
    Assert-Equal @($r.'d2.6'.findings).Count 0 'no motion finding'
    Assert-Equal $r.'d2.6'.animations 6 'the animations seen (5 in XAML, 1 in code)'
    Assert-Equal $r.'d4.8'.icons 1 'one icon'

    # An animation at 120 ms, an easing outside the set, a literal word, a literal glyph.
    New-Source "$views\Bad.xaml" @'
<Page>
  <Storyboard>
    <DoubleAnimation Duration="0:0:0.120" />
    <DoubleAnimation Duration="0:0:0.167" />
    <CubicEase />
  </Storyboard>
  <Button Content="Close"><FontIcon Glyph="&#xE711;" /></Button>
  <TextBlock x:Uid="Fine" />
</Page>
'@
    $r = Invoke-Scan 'bad'
    Assert-True (-not $r.'d2.6'.holds) 'a 120 ms animation does not hold'
    Assert-Equal (@($r.'d2.6'.findings | Where-Object { $_.file -like '*Bad.xaml' }).Count) 2 'the 120 ms value and the easing are findings, the 167 ms one is not'
    $first = @($r.'d2.6'.findings | Where-Object { $_.file -like '*Bad.xaml' })[0]
    Assert-Equal $first.value '0:0:0.120' 'the finding says its value'
    Assert-Equal $first.line 3 'the finding has its line'
    Assert-Equal $first.file 'src/Deckle.Browser.Views/Views/Bad.xaml' 'the finding has its relative file'
    Assert-True (-not $r.'d4.8'.holds) 'a literal text does not hold D4.8'
    Assert-Equal (@($r.'d4.8'.findings).Count) 2 'the literal word and the literal glyph'
    Assert-True (@($r.'d4.8'.findings | Where-Object { $_.value -eq 'Close' }).Count -eq 1) 'the literal word is a finding'
    Assert-True (@($r.'d4.8'.findings | Where-Object { $_.what -like '*glyph*' }).Count -eq 1) 'the literal glyph is a finding'

    # The same in code.
    Remove-Item -LiteralPath (Join-Path $root "$views\Bad.xaml")
    New-Source "$views\Bad.cs" @'
class Bad
{
    void Go(Compositor c)
    {
        var a = c.CreateScalarKeyFrameAnimation();
        a.Duration = TimeSpan.FromMilliseconds(120);
        button.Content = "Close";
        var icon = new FontIcon { Glyph = "" };
    }
}
'@
    $r = Invoke-Scan 'bad-code'
    Assert-Equal (@($r.'d2.6'.findings).Count) 1 'the 120 ms duration in code'
    Assert-Equal $r.'d2.6'.findings[0].line 6 'its line'
    Assert-True (@($r.'d4.8'.findings | Where-Object { $_.what -eq 'literal text set in code' }).Count -eq 1) 'a literal text set in code'
    Assert-True (@($r.'d4.8'.findings | Where-Object { $_.what -eq 'literal glyph code' }).Count -ge 1) 'a literal glyph in code'
}
finally {
    Remove-Item -LiteralPath $root -Recurse -Force -ErrorAction SilentlyContinue
}

Write-Host 'browser-ui-scan.tests.ps1: PASS' -ForegroundColor Green
