<#
.SYNOPSIS
    Scan the browser shell's code for animations and texts and icons outside their catalogues
.DESCRIPTION
    The scans of D2.6 and D4.8 of the Deckle Browser quality rubric, over every *.xaml and *.cs of src/Deckle.Browser.Views, src/Deckle.Browser and src/Deckle.Browser.App (this last without the walk and self-check files the scan of point 17 leaves out). D2.6: every animation the shell declares (a Storyboard, an animation, a key frame or a transition in XAML; a Storyboard, a Compositor animation or an implicit animation in C#) must take its duration from Fluent's set (83, 167, 250 or 333 ms, or the theme resource of that set) and its easing from Fluent's (a theme resource KeySpline or the published cubic beziers); every other value is a finding. D4.8: every text the user reads (a literal on Text, Content, Header, PlaceholderText, ToolTip, AutomationProperties.Name, Title, Label, Description, in XAML or set in C#) must come from the localization catalogue (x:Uid with the resw, BrowserText.Get), and every icon from Deckle's icon catalogue (the Icon.* keys of src/Deckle.Catalog.Themes/Icons.xaml): a literal word or a literal glyph is a finding. A gate holds when its scan finds nothing. The result is written as JSON: { "d2.6": { holds, findings [file, line, what, value], animations }, "d4.8": { holds, findings, texts, icons } }.
.PARAMETER Root
    The repository root. The repository of this script by default.
.PARAMETER OutFile
    Where to write the JSON. Without it the JSON goes to the output.
.NOTES
    order: 135
#>

[CmdletBinding()]
param(
    [string]$Root,
    [string]$OutFile
)

$ErrorActionPreference = 'Stop'
if (-not $Root) { $Root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot) }
$Root = (Resolve-Path -LiteralPath $Root).Path

# Fluent's motion set, Windows 11 motion guidance
# (learn.microsoft.com/windows/apps/design/signature-experiences/motion):
# durations 83 (faster), 167 (fast), 250 (normal), 333 (slow) ms, and WinUI's
# theme resources of that set. The cubic beziers are the three the plan names.
# Names and values from the WinUI theme resources; not re-read from the page.
$fluentMs = @(83, 167, 250, 333)
$fluentResources = @('ControlFasterAnimationDuration', 'ControlFastAnimationDuration', 'ControlNormalAnimationDuration', 'ControlSlowAnimationDuration',
    'ControlFastOutSlowInKeySpline', 'ControlFastOutLinearInKeySpline')
$fluentBeziers = @('0,0,0,1', '0.55,0.55,0,1', '0.13,1.62,0,0.92')

$appExcluded = @('BrowserSelfCheck.cs', 'AdblockProbe.cs', 'WalkChecks.cs', 'WalkMeasures.cs', 'WindowRender.cs', 'App.SelfCheck.cs', 'UiStallProbe.cs', 'RenderedClock.cs', 'WalkClipboard.cs')
$catalogueFiles = @('Icons.xaml', 'IconSymbolGlyphs.cs')

$files = foreach ($folder in 'Deckle.Browser.Views', 'Deckle.Browser', 'Deckle.Browser.App') {
    $dir = Join-Path $Root "src\$folder"
    if (-not (Test-Path -LiteralPath $dir)) { continue }
    Get-ChildItem -LiteralPath $dir -Recurse -File -Include '*.cs', '*.xaml' | Where-Object {
        $_.FullName -notmatch '[\\/](obj|bin)[\\/]' -and
        -not ($folder -eq 'Deckle.Browser.App' -and ($_.Name -like '*Walk.cs' -or $_.Name -like '*Review.cs' -or $_.Name -in $appExcluded))
    }
}

$motion = [Collections.Generic.List[object]]::new()
$ui = [Collections.Generic.List[object]]::new()
$counts = @{ animations = 0; texts = 0; icons = 0 }

function Get-LineOf([string]$Text, [int]$Index) { [regex]::Matches($Text.Substring(0, $Index), "`n").Count + 1 }
function Add-Finding($List, [string]$File, [int]$Line, [string]$What, [string]$Value) {
    if ($Value.Length -gt 60) { $Value = $Value.Substring(0, 60) }
    $List.Add([pscustomobject]@{ file = $File; line = $Line; what = $What; value = $Value })
}
function Hide-Comments([string]$Text, [bool]$Xaml) {
    $blank = { param($m) [regex]::Replace($m.Value, '[^\r\n]', ' ') }
    if ($Xaml) { return [regex]::Replace($Text, '<!--[\s\S]*?-->', $blank) }
    # Strings and chars are kept whole; // and /* */ are blanked, newlines kept.
    [regex]::Replace($Text, '@"(?:[^"]|"")*"|"(?:[^"\\\r\n]|\\.)*"|''(?:[^''\\\r\n]|\\.)''|//[^\r\n]*|/\*[\s\S]*?\*/', {
            param($m) if ($m.Value.StartsWith('//') -or $m.Value.StartsWith('/*')) { [regex]::Replace($m.Value, '[^\r\n]', ' ') } else { $m.Value }
        })
}
# A duration: null when it is not a readable time. Seconds or a TimeSpan text.
function Get-Ms([string]$Value) {
    $ts = [timespan]::Zero
    if ([timespan]::TryParse($Value.Trim(), [cultureinfo]::InvariantCulture, [ref]$ts)) { return [math]::Round($ts.TotalMilliseconds) }
    $null
}
function Test-Duration([string]$Value, [bool]$ZeroOk) {
    $v = $Value.Trim()
    if ($v -match '^\{(?:ThemeResource|StaticResource)\s+(\w+)\}$') { return $fluentResources -contains $Matches[1] }
    $ms = Get-Ms $v
    if ($null -eq $ms) { return $false }
    ($fluentMs -contains $ms) -or ($ZeroOk -and $ms -eq 0)
}
function Test-Bezier([string]$Value) {
    $v = $Value.Trim()
    if ($v -match '^\{(?:ThemeResource|StaticResource)\s+(\w+)\}$') { return $fluentResources -contains $Matches[1] }
    $nums = @($v -split '[,\s]+' | Where-Object { $_ -ne '' } | ForEach-Object { $d = 0.0; if ([double]::TryParse($_, [cultureinfo]::InvariantCulture, [ref]$d)) { $d.ToString([cultureinfo]::InvariantCulture) } else { 'x' } })
    $fluentBeziers -contains ($nums -join ',')
}

$iconCatalogued = '^\{(?:ThemeResource|StaticResource)\s+Icon\.[\w.]+\}$|^\{(?:x:Bind|Binding)\b'
$textProps = 'Text|Content|Header|PlaceholderText|ToolTipService\.ToolTip|AutomationProperties\.Name|Title|Label|Description'
$cTextProps = 'Text|Content|Header|PlaceholderText|Title|Label|Description|Subtitle|PrimaryButtonText|SecondaryButtonText|CloseButtonText'

foreach ($f in $files) {
    $relative = $f.FullName.Substring($Root.Length).TrimStart('\', '/').Replace('\', '/')
    $raw = [IO.File]::ReadAllText($f.FullName)
    $isXaml = $f.Extension -eq '.xaml'
    $text = Hide-Comments $raw $isXaml
    $isCatalogue = $catalogueFiles -contains $f.Name

    if ($isXaml) {
        # ---- D2.6: animation elements and their durations and easings.
        foreach ($m in [regex]::Matches($text, '<((?:\w+:)?(?:Storyboard|\w*Animation\w*|\w*KeyFrame|\w*Transition|\w*Ease\w*))\b([^>]*)>')) {
            $name = $m.Groups[1].Value
            $line = Get-LineOf $text $m.Index
            if ($name -match 'Ease|Easing') { Add-Finding $motion $relative $line "easing $name outside Fluent's set" $name; continue }
            if ($name -notmatch 'KeyFrame$') { $counts.animations++ }
            foreach ($a in [regex]::Matches($m.Groups[2].Value, '\b(Duration|GeneratedDuration|BeginTime|KeyTime|KeySpline)\s*=\s*"([^"]*)"')) {
                $kind = $a.Groups[1].Value; $val = $a.Groups[2].Value
                $ok = if ($kind -eq 'KeySpline') { Test-Bezier $val } else { Test-Duration $val ($kind -ne 'Duration') }
                if (-not $ok) { Add-Finding $motion $relative $line "$kind outside Fluent's set" $val }
            }
        }
        # ---- D4.8: texts and icons.
        if (-not $isCatalogue) {
            foreach ($m in [regex]::Matches($text, '\bx:Uid\s*=\s*"')) { $counts.texts++ }
            foreach ($m in [regex]::Matches($text, "(?<![\w.])($textProps)\s*=\s*`"([^`"]*)`"")) {
                $val = $m.Groups[2].Value
                if ($val.StartsWith('{')) { $counts.texts++; continue }
                if ($val -match '&#x[0-9A-Fa-f]+;') { Add-Finding $ui $relative (Get-LineOf $text $m.Index) 'literal glyph code in a text property' $val; continue }
                if ($val -notmatch '\p{L}') { continue }
                $counts.texts++
                Add-Finding $ui $relative (Get-LineOf $text $m.Index) "literal text on $($m.Groups[1].Value)" $val
            }
            foreach ($m in [regex]::Matches($text, '<(?:TextBlock|Run|\w*Button|\w*Item|Hyperlink)\b[^>]*>\s*([^<>{}\r\n]*\p{L}[^<>{}\r\n]*?)\s*</')) {
                $counts.texts++
                Add-Finding $ui $relative (Get-LineOf $text $m.Index) 'literal text as element content' $m.Groups[1].Value
            }
            foreach ($m in [regex]::Matches($text, '<(FontIcon|SymbolIcon|BitmapIcon|ImageIcon|PathIcon|\w+IconSource)\b([^>]*)>')) {
                $counts.icons++
                $tag = $m.Groups[1].Value; $attrs = $m.Groups[2].Value
                $line = Get-LineOf $text $m.Index
                $g = [regex]::Match($attrs, '\bGlyph\s*=\s*"([^"]*)"')
                if ($tag -eq 'FontIcon') {
                    if (-not $g.Success) { Add-Finding $ui $relative $line 'FontIcon without a catalogue glyph' '' }
                    elseif ($g.Groups[1].Value -notmatch $iconCatalogued) { Add-Finding $ui $relative $line 'glyph not from the icon catalogue' $g.Groups[1].Value }
                }
                elseif ($attrs -notmatch '\{(?:ThemeResource|StaticResource)\s+Icon\.|\{x:Bind|\{Binding') { Add-Finding $ui $relative $line "$tag not from the icon catalogue" $tag }
            }
            foreach ($m in [regex]::Matches($text, '(?<![\w.])Icon\s*=\s*"([^"{][^"]*)"')) {
                $counts.icons++
                Add-Finding $ui $relative (Get-LineOf $text $m.Index) 'literal icon on Icon' $m.Groups[1].Value
            }
        }
    }
    else {
        # ---- D2.6: animations in code. A marker, then the next lines up to the next marker.
        $lines = $text -split "`n"
        $markers = @()
        for ($i = 0; $i -lt $lines.Count; $i++) {
            if ($lines[$i] -match '\bnew\s+Storyboard\b|\bCreate\w*Animation\s*\(|\bnew\s+\w*Animation(?:UsingKeyFrames)?\b|ElementCompositionPreview\s*\.\s*Set\w*Animation') { $markers += $i }
        }
        for ($k = 0; $k -lt $markers.Count; $k++) {
            $counts.animations++
            $end = if ($k + 1 -lt $markers.Count) { $markers[$k + 1] - 1 } else { $lines.Count - 1 }
            $end = [math]::Min($end, $markers[$k] + 12)
            $window = ($lines[$markers[$k]..$end]) -join "`n"
            $at = $markers[$k] + 1
            foreach ($d in [regex]::Matches($window, '\b(Duration|DelayTime|BeginTime)\s*=\s*([^;]+);|\bnew\s+Duration\(([^;]+)\);')) {
                $expr = if ($d.Groups[2].Success) { $d.Groups[2].Value.Trim() } else { $d.Groups[3].Value.Trim() }
                $zeroOk = $d.Groups[1].Value -ne 'Duration' -and -not $d.Groups[3].Success
                $ms = $null
                if ($expr -match 'TimeSpan\.FromMilliseconds\(\s*([\d.]+)\s*\)') { $ms = [double]::Parse($Matches[1], [cultureinfo]::InvariantCulture) }
                elseif ($expr -match 'TimeSpan\.FromSeconds\(\s*([\d.]+)\s*\)') { $ms = 1000 * [double]::Parse($Matches[1], [cultureinfo]::InvariantCulture) }
                elseif ($expr -match 'TimeSpan\.Zero') { $ms = 0 }
                if ($null -eq $ms -or -not (($fluentMs -contains [math]::Round($ms)) -or ($zeroOk -and $ms -eq 0))) {
                    Add-Finding $motion $relative ($at + (Get-LineOf $window $d.Index) - 1) "$($d.Groups[1].Value) outside Fluent's set" $expr
                }
            }
            foreach ($e in [regex]::Matches($window, '\bCreate(\w+)EasingFunction\s*\(([^;]*)\)')) {
                $isFluent = $e.Groups[1].Value -eq 'CubicBezier' -and (Test-Bezier (($e.Groups[2].Value -replace 'new\s+Vector2|[()]|f\b', '' -replace '(?<=\d)f', '')))
                if (-not $isFluent) { Add-Finding $motion $relative ($at + (Get-LineOf $window $e.Index) - 1) "easing $($e.Groups[1].Value) outside Fluent's set" $e.Groups[2].Value.Trim() }
            }
        }
        # ---- D4.8
        if (-not $isCatalogue) {
            $counts.texts += [regex]::Matches($text, '\b(?:BrowserText|Loc)\s*\.\s*Get\w*\s*\(').Count
            $lit = '\$?@?"(?:[^"\\\r\n]|\\.)*"'
            foreach ($m in [regex]::Matches($text, "(?<!\w)(?:$cTextProps)\s*=\s*($lit)|\bSet(?:ToolTip|Name)\s*\(\s*[^,()]+,\s*($lit)|\bAddText\s*\(\s*($lit)")) {
                $val = ($m.Groups[1].Value + $m.Groups[2].Value + $m.Groups[3].Value)
                if ($val -notmatch '\p{L}' -or $val -match 'BrowserText\.Get') { continue }
                $counts.texts++
                Add-Finding $ui $relative (Get-LineOf $text $m.Index) 'literal text set in code' $val.Trim('$', '@', '"')
            }
            foreach ($m in [regex]::Matches($text, '\bnew\s+(FontIcon|SymbolIcon|BitmapIcon|ImageIcon|PathIcon)\b|\w+IconSource\b')) { $counts.icons++
                $line = Get-LineOf $text $m.Index
                if ($m.Groups[1].Value -in 'SymbolIcon', 'BitmapIcon', 'ImageIcon', 'PathIcon') {
                    $stmt = ($lines[($line - 1)..([math]::Min($line + 2, $lines.Count - 1))]) -join ' '
                    if ($stmt -notmatch '"Icon\.') { Add-Finding $ui $relative $line "$($m.Groups[1].Value) not from the icon catalogue" $m.Groups[1].Value }
                }
            }
            foreach ($m in [regex]::Matches($text, '\bGlyph\s*=\s*"[^"]+"|"(?:\\u[EeFf][0-9A-Fa-f]{3})+"|[-]')) {
                Add-Finding $ui $relative (Get-LineOf $text $m.Index) 'literal glyph code' ($m.Value -replace '[-]', '<private-use>')
            }
        }
    }
}

$result = [ordered]@{
    'd2.6' = [ordered]@{ holds = ($motion.Count -eq 0); findings = @($motion | Sort-Object file, line); animations = $counts.animations }
    'd4.8' = [ordered]@{ holds = ($ui.Count -eq 0); findings = @($ui | Sort-Object file, line); texts = $counts.texts; icons = $counts.icons }
}
$json = $result | ConvertTo-Json -Depth 6
if ($OutFile) {
    $null = New-Item -ItemType Directory -Force -Path (Split-Path -Parent ([IO.Path]::GetFullPath($OutFile)))
    Set-Content -LiteralPath $OutFile -Value $json -Encoding utf8
}
else { $json }
Write-Host ("browser-ui-scan: D2.6 {0} animation(s), {1} finding(s); D4.8 {2} text(s), {3} icon(s), {4} finding(s)" -f $counts.animations, $motion.Count, $counts.texts, $counts.icons, $ui.Count)
exit 0
