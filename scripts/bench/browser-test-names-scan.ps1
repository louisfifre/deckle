<#
.SYNOPSIS
    Scan the browser's product code for the names its walks use
.DESCRIPTION
    The scan of point 17 of the Deckle Browser quality rubric: outside its walks, the product's code names no test page and no test host. It collects the names the walks use (every host ending in .test, every file name ending in .html, .wav, .css or .png in a string literal of src/Deckle.Browser.App/*Walk.cs, BrowserSelfCheck.cs and AdblockProbe.cs, and every page title written between <title> and </title> in those files), then searches every *.cs and *.xaml of the browser's projects (src/Deckle.Browser*) for each host and file name as a whole word (the titles are collected for the log scan of D7.12, not searched: they are common words), leaving out the walk files and WalkChecks.cs, WalkMeasures.cs, WindowRender.cs and App.SelfCheck.cs of src/Deckle.Browser.App. A name with an interpolated part (page{n}.html) is searched as a pattern. A generic name (index.html) that the product holds for another reason is a hit like any other: the decision to keep it is the manager's. The product's internal host ubo-resources.test is not a walk's name: if the walks list it, it is reported apart and not searched. The result, with the names (the instrument's own use for the log scan), the hits (file, line, name) and holds (no hit), is written as JSON.
.PARAMETER Root
    The repository root. The repository of this script by default.
.PARAMETER OutFile
    Where to write the JSON. Without it the JSON goes to the output.
.NOTES
    order: 134
#>

[CmdletBinding()]
param(
    [string]$Root,
    [string]$OutFile
)

$ErrorActionPreference = 'Stop'
if (-not $Root) { $Root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot) }
$Root = (Resolve-Path -LiteralPath $Root).Path
$appFolder = Join-Path $Root 'src\Deckle.Browser.App'
$internalHosts = @('ubo-resources.test')

$walkFiles = @()
if (Test-Path -LiteralPath $appFolder) {
    $walkFiles = @(Get-ChildItem -LiteralPath $appFolder -File | Where-Object { $_.Name -like '*Walk.cs' -or $_.Name -in 'BrowserSelfCheck.cs', 'AdblockProbe.cs' })
}
$excludedNames = @('WalkChecks.cs', 'WalkMeasures.cs', 'WindowRender.cs', 'App.SelfCheck.cs')
$excluded = @($walkFiles | ForEach-Object { $_.FullName }) + @($excludedNames | ForEach-Object { Join-Path $appFolder $_ })

# String literals of a C# file: raw, verbatim, then regular (interpolated ones
# start with $ outside the quotes). A quote written as a char is taken out first.
$literal = [regex]'"""[\s\S]*?"""|@"(?:[^"]|"")*"|"(?:[^"\\\r\n]|\\.)*"'
$placeholder = [string][char]1
$hostRegex = [regex]('(?<![A-Za-z0-9._-])((?:[A-Za-z0-9](?:[A-Za-z0-9-]*[A-Za-z0-9])?\.)+test)(?![A-Za-z0-9_-])')
$fileRegex = [regex]('(?<![A-Za-z0-9_.' + $placeholder + '-])([A-Za-z0-9_' + $placeholder + '-][A-Za-z0-9_.' + $placeholder + '-]*\.(?:html|wav|css|png))(?![A-Za-z0-9_])')
$titleRegex = [regex]'(?is)<title>(.*?)</title>'

$hosts = [Collections.Generic.SortedSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
$files = [Collections.Generic.SortedSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
$titles = [Collections.Generic.SortedSet[string]]::new([StringComparer]::Ordinal)
$patterns = [Collections.Generic.SortedSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
$titleTemplates = [Collections.Generic.SortedSet[string]]::new([StringComparer]::Ordinal)

foreach ($file in $walkFiles) {
    $text = [IO.File]::ReadAllText($file.FullName)
    $clean = $text.Replace("'`"'", "' '").Replace("'\`"'", "' '")
    # A // comment ends the line, unless the // sits inside a string (an even
    # number of quotes before it means it does not).
    $clean = [regex]::Replace($clean, '(?m)^((?:[^"\r\n/]|/(?!/)|"(?:[^"\\\r\n]|\\.)*")*)//[^\r\n]*', '$1')
    foreach ($m in $literal.Matches($clean)) {
        $body = [regex]::Replace(([regex]::Replace($m.Value, '\\[nrt]', ' ')), '\{[^{}\r\n]*\}', $placeholder)
        foreach ($h in $hostRegex.Matches($body)) { [void]$hosts.Add($h.Groups[1].Value) }
        foreach ($f in $fileRegex.Matches($body)) {
            $name = $f.Groups[1].Value
            if ($name.Contains($placeholder)) {
                if ($name.Replace($placeholder, '').Trim('.', '-', '_') -match '^(html|wav|css|png)$') { continue }
                [void]$patterns.Add($name.Replace($placeholder, '{}'))
            }
            else { [void]$files.Add($name) }
        }
    }
    foreach ($t in $titleRegex.Matches($text)) {
        # A title built from a value ({title}, Page {n}) is a template: the
        # walk's own values are not in the file, so it is reported and not searched.
        $value = $t.Groups[1].Value.Trim()
        if ($value -match '\{') { [void]$titleTemplates.Add("$($file.Name): $value") }
        elseif ($value.Length -ge 3) { [void]$titles.Add($value) }
    }
}

$internalFound = @($hosts | Where-Object { $internalHosts -contains $_ })
foreach ($i in $internalFound) { [void]$hosts.Remove($i) }

# What is searched: literal names, and the patterns turned into regular expressions.
$searched = [Collections.Generic.List[object]]::new()
foreach ($n in @($hosts) + @($files) + @($titles)) {
    $kind = if ($hosts.Contains($n)) { 'host' } elseif ($files.Contains($n)) { 'file' } else { 'title' }
    $searched.Add([pscustomobject]@{ name = $n; kind = $kind; regex = [regex]::Escape($n) })
}
foreach ($p in $patterns) {
    $searched.Add([pscustomobject]@{ name = $p; kind = 'file'; regex = ([regex]::Escape($p).Replace('\{}', '[A-Za-z0-9]+').Replace('{}', '[A-Za-z0-9]+')) })
}

$hits = [Collections.Generic.List[object]]::new()
$scanned = 0
# A host or a file name is searched in the whole text of a product file, as a
# whole word. A title is a common word, so it is searched as it is spelled
# (the case counts) and only inside a string literal of the code (the whole
# text of a XAML file): a page title the product wrote would be one.
function New-Search($Items, [bool]$IgnoreCase) {
    if (@($Items).Count -eq 0) { return $null }
    $options = if ($IgnoreCase) { 'IgnoreCase' } else { 'None' }
    [pscustomobject]@{
        combined = [regex]::new('(?<![A-Za-z0-9_-])(?:' + ((@($Items) | ForEach-Object { $_.regex }) -join '|') + ')(?![A-Za-z0-9_-])', $options)
        single   = @(@($Items) | ForEach-Object { [pscustomobject]@{ name = $_.name; kind = $_.kind; regex = [regex]::new('^(?:' + $_.regex + ')$', $options) } })
    }
}
$textSearch = New-Search @($searched | Where-Object { $_.kind -ne 'title' }) $true
# Titles are kept in the names (the log scan of D7.12 reads them) but not
# searched in the code: point 17 is about the test pages and hosts, and the
# walks' titles are common words ("generic", "asking") the product holds for
# other reasons (28 November: 13 such hits, none a test page).
$titleSearch = $null
if ($searched.Count -gt 0) {
    $src = Join-Path $Root 'src'
    $product = @()
    if (Test-Path -LiteralPath $src) {
        # The product is the browser: its own projects, not the suite's other apps.
        $product = @(Get-ChildItem -LiteralPath $src -Recurse -File -Include '*.cs', '*.xaml' |
                Where-Object { $_.FullName -notmatch '[\\/](obj|bin)[\\/]' -and $excluded -notcontains $_.FullName -and
                    $_.FullName.Substring($src.Length).TrimStart('\', '/') -like 'Deckle.Browser*' })
    }
    foreach ($f in $product) {
        $scanned++
        $text = [IO.File]::ReadAllText($f.FullName)
        $relative = $f.FullName.Substring($Root.Length).TrimStart('\', '/').Replace('\', '/')
        $lineOf = { param($index) 1 + ($text.Substring(0, $index) -split "`n").Count - 1 }
        if ($textSearch) {
            foreach ($m in $textSearch.combined.Matches($text)) {
                $which = $textSearch.single | Where-Object { $_.regex.IsMatch($m.Value) } | Select-Object -First 1
                $hits.Add([pscustomobject]@{ file = $relative; line = (& $lineOf $m.Index); name = $which.name; kind = $which.kind })
            }
        }
        if ($titleSearch) {
            $zones = if ($f.Extension -eq '.xaml') { @([pscustomobject]@{ Index = 0; Value = $text }) } else { @($literal.Matches($text)) }
            foreach ($z in $zones) {
                foreach ($m in $titleSearch.combined.Matches($z.Value)) {
                    $which = $titleSearch.single | Where-Object { $_.regex.IsMatch($m.Value) } | Select-Object -First 1
                    $hits.Add([pscustomobject]@{ file = $relative; line = (& $lineOf ($z.Index + $m.Index)); name = $which.name; kind = $which.kind })
                }
            }
        }
    }
}
$result = [ordered]@{
    holds                = ($hits.Count -eq 0)
    root                 = $Root
    walkFiles            = @($walkFiles | ForEach-Object { $_.Name } | Sort-Object)
    productFilesScanned  = $scanned
    names                = [ordered]@{
        counts   = [ordered]@{ hosts = $hosts.Count; files = $files.Count; patterns = $patterns.Count; titles = $titles.Count }
        hosts    = @($hosts)
        files    = @($files)
        patterns = @($patterns)
        titles   = @($titles)
        titleTemplates = @($titleTemplates)
    }
    internalHostsInWalkNames = $internalFound
    hits                 = @($hits | Sort-Object file, line)
}
$json = $result | ConvertTo-Json -Depth 6
if ($OutFile) {
    $null = New-Item -ItemType Directory -Force -Path (Split-Path -Parent ([IO.Path]::GetFullPath($OutFile)))
    Set-Content -LiteralPath $OutFile -Value $json -Encoding utf8
}
else { $json }
Write-Host ("browser-test-names-scan: {0} hosts, {1} files, {2} patterns, {3} titles; {4} hit(s) in {5} product files" -f $hosts.Count, $files.Count, $patterns.Count, $titles.Count, $hits.Count, $scanned)
exit 0
