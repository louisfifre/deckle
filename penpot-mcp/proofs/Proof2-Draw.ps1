#Requires -Version 7
<#
.SYNOPSIS
Proof 2: draws a board, a rectangle and a text in a test file with one update-file call, then reads the file back to check them.

.EXAMPLE
pwsh -NoProfile -File .\proofs\Proof2-Draw.ps1 -TokenFile C:\Users\someone\penpot-token.txt -FileId <file id printed by proof 1>
#>
param(
    [Parameter(Mandatory)][string]$TokenFile,
    [Parameter(Mandatory)][string]$FileId,
    [string]$BaseUrl = 'https://deb-serv.home:8443'
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$token = (Get-Content -LiteralPath $TokenFile -Raw).Trim()
$BaseUrl = $BaseUrl.TrimEnd('/')
$script:OutDir = Join-Path $PSScriptRoot ("out\Proof2-Draw-" + (Get-Date -Format 'yyyyMMdd-HHmmss'))
New-Item -ItemType Directory -Force -Path $script:OutDir | Out-Null
$script:Step = 0

function Invoke-Penpot($command, $body) {
    $script:Step++
    $response = Invoke-WebRequest -Method Post -Uri "$BaseUrl/api/main/methods/$command" `
        -Headers @{ Authorization = "Token $token"; Accept = 'application/json' } `
        -Body ($body | ConvertTo-Json -Depth 50 -Compress) -ContentType 'application/json' `
        -SkipHttpErrorCheck
    if ([int]$response.StatusCode -ge 400) {
        throw "$command answered $([int]$response.StatusCode): $($response.Content)"
    }
    # get-profile carries an email: it is not saved.
    if ($command -ne 'get-profile') {
        Set-Content -LiteralPath (Join-Path $script:OutDir ("{0}-{1}.json" -f $script:Step, $command)) -Value $response.Content -Encoding utf8
    }
    if ([string]::IsNullOrWhiteSpace($response.Content)) { return $null }
    return $response.Content | ConvertFrom-Json -Depth 100
}

function Get-Prop($object, $name) {
    $p = $object.PSObject.Properties[$name]
    if ($null -eq $p) { return $null }
    return $p.Value
}

function Assert-Check($label, $condition) {
    if (-not $condition) { throw "check failed: $label" }
    Write-Host "check: $label ok"
}

$zero = '00000000-0000-0000-0000-000000000000'
$identity = @{ a = 1; b = 0; c = 0; d = 1; e = 0; f = 0 }

# Shape JSON as in out-b.json Q1 (board, rectangle) and Q2 (text).
function New-Geometry($x, $y, $w, $h) {
    @{
        x = $x; y = $y; width = $w; height = $h; rotation = 0
        selrect = @{ x = $x; y = $y; width = $w; height = $h; x1 = $x; y1 = $y; x2 = ($x + $w); y2 = ($y + $h) }
        points = @(
            @{ x = $x; y = $y },
            @{ x = ($x + $w); y = $y },
            @{ x = ($x + $w); y = ($y + $h) },
            @{ x = $x; y = ($y + $h) }
        )
        transform = $identity
        transformInverse = $identity
    }
}

$profile = Invoke-Penpot 'get-profile' @{}
if ($profile.id -eq $zero) {
    throw 'The token was refused: create a new access token in Penpot, Your account > Access tokens.'
}
Write-Host 'get-profile: token accepted'

$file = Invoke-Penpot 'get-file' @{ id = $FileId }
$pageId = $file.data.pages[0]
Write-Host "get-file: $($file.name), revn $($file.revn), vern $($file.vern), first page $pageId"

$b = [guid]::NewGuid().ToString()
$r = [guid]::NewGuid().ToString()
$t = [guid]::NewGuid().ToString()
$sessionId = [guid]::NewGuid().ToString()

$board = New-Geometry 0 0 400 300
$board += @{
    id = $b; type = 'frame'; name = 'Essai planche'; parentId = $zero; frameId = $zero
    shapes = @(); fills = @(@{ fillColor = '#FFFFFF'; fillOpacity = 1 }); strokes = @()
    r1 = 0; r2 = 0; r3 = 0; r4 = 0; hideFillOnExport = $false
}
$rect = New-Geometry 20 20 100 50
$rect += @{
    id = $r; type = 'rect'; name = 'Essai rectangle'; parentId = $b; frameId = $b
    fills = @(@{ fillColor = '#3B82F6'; fillOpacity = 1 }); strokes = @()
    r1 = 0; r2 = 0; r3 = 0; r4 = 0
}
$text = New-Geometry 20 100 200 24
$text += @{
    id = $t; type = 'text'; name = 'Essai texte'; parentId = $b; frameId = $b; growType = 'fixed'
    content = @{
        type = 'root'
        children = @(@{
            type = 'paragraph-set'
            children = @(@{
                type = 'paragraph'
                children = @(@{
                    text = 'Bonjour Penpot'
                    fontFamily = 'sourcesanspro'; fontSize = '16'; fontWeight = '400'
                    fills = @(@{ fillColor = '#000000'; fillOpacity = 1 })
                })
            })
        })
    }
}

$changes = @(
    @{ type = 'add-obj'; id = $b; pageId = $pageId; frameId = $zero; parentId = $zero; obj = $board },
    @{ type = 'add-obj'; id = $r; pageId = $pageId; frameId = $b; parentId = $b; obj = $rect },
    @{ type = 'add-obj'; id = $t; pageId = $pageId; frameId = $b; parentId = $b; obj = $text }
)
$update = Invoke-Penpot 'update-file' @{
    id = $FileId; sessionId = $sessionId; revn = $file.revn; vern = $file.vern; changes = $changes
}
Write-Host "update-file: answered revn $($update.revn) (the revn before this update)"

$after = Invoke-Penpot 'get-file' @{ id = $FileId }
$objects = $after.data.pagesIndex.PSObject.Properties[$pageId].Value.objects
# PowerShell names ignore case: $board is not $b, so the ids above stay intact.
$board = Get-Prop $objects $b
$rectangle = Get-Prop $objects $r
$textShape = Get-Prop $objects $t

Assert-Check 'board Essai planche exists with type frame' ($null -ne $board -and $board.type -eq 'frame')
Assert-Check 'board shapes contain the rectangle' (@($board.shapes) -contains $r)
Assert-Check 'board shapes contain the text' (@($board.shapes) -contains $t)
Assert-Check 'rectangle Essai rectangle exists with type rect' ($null -ne $rectangle -and $rectangle.type -eq 'rect')
Assert-Check 'rectangle parentId is the board' ($rectangle.parentId -eq $b)
Assert-Check 'text Essai texte exists with type text' ($null -ne $textShape -and $textShape.type -eq 'text')
Assert-Check 'text content is "Bonjour Penpot"' ($textShape.content.children[0].children[0].children[0].text -ceq 'Bonjour Penpot')

Write-Host "get-file: final revn $($after.revn)"
Write-Host 'Open the file in Penpot to see if the text renders: it has no position-data (uncertain).'
Write-Host 'PROOF PASSED'
