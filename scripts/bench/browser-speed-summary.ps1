<#
.SYNOPSIS
    Summarize the navigation speed measures of Deckle Browser and its references
.DESCRIPTION
    Reads one or more speed.jsonl files (the rows that NavigationSpeedWalk writes for Deckle Browser in its three modes of the blocker, and that browser-speed-reference.ps1 writes for Edge and Zen), leaves out the warm-up round and the failed loads, and prints two tables in Markdown: for each page, browser and mode, cold and warm, the median of the first byte (ttfb), the first contentful paint (fcp), the load event (load) and the largest contentful paint (lcp), with the spread of fcp and load (25th to 75th percentile) and the number of loads (a headless Zen paints nothing, so it has no fcp nor lcp); then, for each browser and mode, the mean over the pages of those medians, and for Deckle the handler's cost on the interface thread. All times in milliseconds from the navigation's start.
.PARAMETER Path
    The speed.jsonl files to read.
.PARAMETER Output
    A Markdown file to write the tables to, besides the console.
.NOTES
    order: 134
#>

[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string[]]$Path,
    [string]$Output
)

$ErrorActionPreference = 'Stop'

function Get-Quantile([double[]]$values, [double]$q) {
    if (-not $values -or $values.Count -eq 0) { return $null }
    $sorted = $values | Sort-Object
    $position = ($sorted.Count - 1) * $q
    $low = [math]::Floor($position); $high = [math]::Ceiling($position)
    if ($low -eq $high) { return [double]$sorted[$low] }
    return [double]$sorted[$low] + ([double]$sorted[$high] - [double]$sorted[$low]) * ($position - $low)
}

function Format-Ms($value) { if ($null -eq $value) { '–' } else { '{0:0}' -f $value } }

$rows = foreach ($file in $Path) { Get-Content -LiteralPath $file | Where-Object { $_.Trim() } | ForEach-Object { $_ | ConvertFrom-Json } }
$measured = @($rows | Where-Object { -not $_.warmup -and $_.ok -and $null -ne $_.load })
$failed = @($rows | Where-Object { -not $_.warmup -and -not ($_.ok -and $null -ne $_.load) })

$lines = [System.Collections.Generic.List[string]]::new()
$lines.Add("Loads kept: $($measured.Count); left out (failed, timed out or no load event): $($failed.Count).")
$lines.Add('')
$lines.Add('| page | browser · mode | cache | n | ttfb | fcp (p25–p75) | load (p25–p75) | lcp |')
$lines.Add('|---|---|---|---|---|---|---|---|')

$perPage = foreach ($group in $measured | Group-Object page, browser, mode, cache) {
    $first = $group.Group[0]
    $fcp = [double[]]@($group.Group | Where-Object { $null -ne $_.fcp } | ForEach-Object fcp)
    $load = [double[]]@($group.Group | Where-Object { $null -ne $_.load } | ForEach-Object load)
    $lcp = [double[]]@($group.Group | Where-Object { $null -ne $_.lcp } | ForEach-Object lcp)
    [pscustomobject]@{
        Page = $first.page; Who = "$($first.browser) · $($first.mode)"; Cache = $first.cache; N = $group.Count
        Ttfb = Get-Quantile ([double[]]@($group.Group | Where-Object { $null -ne $_.ttfb } | ForEach-Object ttfb)) 0.5
        Fcp = Get-Quantile $fcp 0.5; FcpLow = Get-Quantile $fcp 0.25; FcpHigh = Get-Quantile $fcp 0.75
        Load = Get-Quantile $load 0.5; LoadLow = Get-Quantile $load 0.25; LoadHigh = Get-Quantile $load 0.75
        Lcp = Get-Quantile $lcp 0.5
        HandlerMs = Get-Quantile ([double[]]@($group.Group | Where-Object { $null -ne $_.handlerMs } | ForEach-Object handlerMs)) 0.5
        Requests = Get-Quantile ([double[]]@($group.Group | Where-Object { $null -ne $_.requests } | ForEach-Object requests)) 0.5
    }
}

foreach ($r in $perPage | Sort-Object Page, Cache, Who) {
    $lines.Add("| $($r.Page) | $($r.Who) | $($r.Cache) | $($r.N) | $(Format-Ms $r.Ttfb) | $(Format-Ms $r.Fcp) ($(Format-Ms $r.FcpLow)–$(Format-Ms $r.FcpHigh)) | $(Format-Ms $r.Load) ($(Format-Ms $r.LoadLow)–$(Format-Ms $r.LoadHigh)) | $(Format-Ms $r.Lcp) |")
}

$lines.Add('')
$lines.Add('Mean over the pages of the per-page medians (only the pages every row of the table measured):')
$lines.Add('')
$lines.Add('| browser · mode | cache | pages | ttfb | fcp | load | lcp | handler ms a page | requests a page |')
$lines.Add('|---|---|---|---|---|---|---|---|---|')
$whoCount = @($perPage | Select-Object -ExpandProperty Who -Unique).Count
$common = @($perPage | Group-Object Page, Cache | Where-Object { $_.Count -eq $whoCount } | ForEach-Object { $_.Group[0].Page } | Select-Object -Unique)
foreach ($group in $perPage | Where-Object { $common -contains $_.Page } | Group-Object Who, Cache | Sort-Object { $_.Group[0].Cache }, Name) {
    $g = $group.Group
    function Mean($name) { $v = @($g | Where-Object { $null -ne $_.$name } | ForEach-Object $name); if ($v.Count) { ($v | Measure-Object -Average).Average } else { $null } }
    $lines.Add("| $($g[0].Who) | $($g[0].Cache) | $($g.Count) | $(Format-Ms (Mean 'Ttfb')) | $(Format-Ms (Mean 'Fcp')) | $(Format-Ms (Mean 'Load')) | $(Format-Ms (Mean 'Lcp')) | $('{0:0.0}' -f (Mean 'HandlerMs')) | $(Format-Ms (Mean 'Requests')) |")
}

$lines | ForEach-Object { Write-Output $_ }
if ($Output) { $lines | Set-Content -LiteralPath $Output -Encoding utf8 }
