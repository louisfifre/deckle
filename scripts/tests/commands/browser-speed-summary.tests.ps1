$ErrorActionPreference = 'Stop'
$ScriptsDir = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$summaryPath = Join-Path $ScriptsDir 'bench\browser-speed-summary.ps1'

function Assert-True([bool]$Condition, [string]$Case) {
    if (-not $Condition) { throw "${Case}: condition was false" }
}

$errors = $null
[void][System.Management.Automation.Language.Parser]::ParseFile($summaryPath, [ref]$null, [ref]$errors)
Assert-True ($errors.Count -eq 0) 'the summary parses'

$base = Join-Path ([IO.Path]::GetTempPath()) "deckle-speed-summary-$([guid]::NewGuid())"
$null = New-Item -ItemType Directory -Force -Path $base
try {
    function Row($browser, $mode, $round, $fcp, $load, [bool]$ok = $true, $page = 'https://example.com/page', $status = 200) {
        [ordered]@{ browser = $browser; mode = $mode; cache = 'cold'; round = $round; warmup = ($round -eq 0); page = $page
            ok = $ok; status = $status; ttfb = 10; fcp = $fcp; dcl = 20; load = $load; lcp = $fcp; handlerMs = 1.5; requests = 40 } | ConvertTo-Json -Compress
    }
    $file = Join-Path $base 'speed.jsonl'
    @(
        (Row 'deckle' 'blocker' 0 9999 9999)          # the warm-up round is left out
        (Row 'deckle' 'blocker' 1 100 300)
        (Row 'deckle' 'blocker' 2 200 500)
        (Row 'deckle' 'blocker' 3 300 700)
        (Row 'deckle' 'blocker' 4 5000 5000 $false)   # a failed load is left out
        (Row 'zen' 'reference' 1 $null 400)           # a headless Zen paints nothing: kept for its load
        (Row 'edge' 'reference' 1 50 90 $true 'https://example.com/missing' 404)   # an error page loads, but is left out
    ) | Set-Content -LiteralPath $file -Encoding utf8

    # In this process: a child pwsh's output comes back through the console's code page,
    # which turns the table's '–' and '·' into other characters on a console that is not UTF-8.
    $out = & $summaryPath -Path $file | Out-String
    Assert-True ($out -match 'Loads kept: 4; left out \(failed, timed out, no load event or an HTTP status of 400 or more\): 2\.') 'the warm-up round, the failed load and the error page are left out'
    Assert-True ($out -match '- left out: https://example\.com/missing · edge · HTTP 404 · 1 loads') 'a load left out names its page, browser and status'
    Assert-True ($out -match '\| https://example\.com/page \| deckle · blocker \| cold \| 3 \| 10 \| 200 \(150–250\) \| 500 \(400–600\) \| 200 \|') 'a page row gives the medians and the spread of the kept loads'
    Assert-True ($out -match '\| zen · reference \| cold \| 1 \| 10 \| – \| 400 \|') 'a reference without paint keeps its load and shows no paint'
}
finally {
    Remove-Item -LiteralPath $base -Recurse -Force -ErrorAction SilentlyContinue
}
Write-Host 'browser-speed-summary: all cases pass'
