#Requires -Version 7
<#
.SYNOPSIS
Proof 3 (uncertain): exports one board as PNG through the exporter with a share link and no session cookie, to see whether export works without a browser tab.

.EXAMPLE
pwsh -NoProfile -File .\proofs\Proof3-Export.ps1 -TokenFile C:\Users\someone\penpot-token.txt -FileId <file id> -BoardId <board id>
#>
param(
    [Parameter(Mandatory)][string]$TokenFile,
    [Parameter(Mandatory)][string]$FileId,
    [Parameter(Mandatory)][string]$BoardId,
    [string]$BaseUrl = 'https://deb-serv.home:8443'
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$token = (Get-Content -LiteralPath $TokenFile -Raw).Trim()
$BaseUrl = $BaseUrl.TrimEnd('/')
$script:OutDir = Join-Path $PSScriptRoot ("out\Proof3-Export-" + (Get-Date -Format 'yyyyMMdd-HHmmss'))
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

$profile = Invoke-Penpot 'get-profile' @{}
if ($profile.id -eq '00000000-0000-0000-0000-000000000000') {
    throw 'The token was refused: create a new access token in Penpot, Your account > Access tokens.'
}
$profileId = $profile.id
Write-Host 'get-profile: token accepted'

$file = Invoke-Penpot 'get-file' @{ id = $FileId }
$pageId = $null
foreach ($candidate in $file.data.pages) {
    $page = Get-Prop $file.data.pagesIndex $candidate
    if ($null -ne (Get-Prop $page.objects $BoardId)) { $pageId = $candidate; break }
}
if (-not $pageId) { throw "Board $BoardId was not found on any page of file $FileId." }
$boardName = (Get-Prop $page.objects $BoardId).name
Write-Host "get-file: board $boardName is on page $($page.name) ($pageId)"

# Accepted values of who-comment / who-inspect: the schema only says string (max 250)
# (backend/src/app/rpc/commands/files_share.clj:29-30); the values the code compares
# are "all" (backend/src/app/rpc/permissions.clj:82) and "team"
# (backend/src/app/rpc/commands/files.clj:102-103). "team" is the most restrictive, used for both.
# The frontend, which would settle the values for who-inspect, is not in the source checkout: uncertain.
$share = Invoke-Penpot 'create-share-link' @{
    fileId = $FileId; whoComment = 'team'; whoInspect = 'team'; pages = @($pageId)
}
Write-Host "create-share-link: share link $($share.id) for page $($page.name)"

# Body conformity (exporter/src):
# - http.cljs:75 decodes the body only when Content-Type is exactly application/transit+json.
# - handlers/export.cljs:23-33 (::params): cmd required, wait optional; export_shapes.cljs:46-48: exports and profile-id required.
# - export_shapes.cljs:36-41 (::export): page-id, file-id, object-id, type, suffix, scale, name required; share-id optional, per export.
# - export_shapes.cljs:178 copies share-id of the first export of a group to the render, renderer/bitmap.cljs:59 passes it to render.html.
# - handlers.cljs:87-101: POST /api/export; the session profile wins when there is a cookie, otherwise the body profile-id stays.
$export = [ordered]@{
    '~:cmd'        = '~:export-shapes'
    '~:wait'       = $true
    '~:profile-id' = "~u$profileId"
    '~:exports'    = @([ordered]@{
        '~:page-id'   = "~u$pageId"
        '~:file-id'   = "~u$FileId"
        '~:share-id'  = "~u$($share.id)"
        '~:object-id' = "~u$BoardId"
        '~:type'      = '~:png'
        '~:suffix'    = ''
        '~:scale'     = 1
        '~:name'      = 'proof'
    })
}
$failure = "Export without a session failed: drawing stays possible, export goes through Penpot's own MCP."
$response = Invoke-WebRequest -Method Post -Uri "$BaseUrl/api/export" `
    -Body ($export | ConvertTo-Json -Depth 50 -Compress) -ContentType 'application/transit+json' `
    -SkipHttpErrorCheck
# The exporter answers transit, which PowerShell hands back as bytes.
$exportText = if ($response.Content -is [byte[]]) { [Text.Encoding]::UTF8.GetString($response.Content) } else { [string]$response.Content }
Set-Content -LiteralPath (Join-Path $script:OutDir 'export-response.json') -Value $exportText -Encoding utf8
$status = [int]$response.StatusCode
if ($status -ge 400) {
    Write-Host "export answered $status"
    Write-Host $exportText
    throw $failure
}

$answer = $exportText | ConvertFrom-Json -Depth 100
$uri = Get-Prop $answer '~:uri'
if (-not $uri) {
    Write-Host "export answered $status without a download address"
    Write-Host $exportText
    throw $failure
}
Write-Host "export: answered $status, download address received"

$target = Join-Path $script:OutDir 'board.png'
$download = Invoke-WebRequest -Method Get -Uri ([Uri]::new([Uri]"$BaseUrl/", $uri)) -OutFile $target -PassThru -SkipHttpErrorCheck
if ([int]$download.StatusCode -ge 400) {
    Write-Host "download answered $([int]$download.StatusCode)"
    throw $failure
}
Write-Host "download: board.png, $((Get-Item -LiteralPath $target).Length) bytes"
Write-Host 'PROOF PASSED'
