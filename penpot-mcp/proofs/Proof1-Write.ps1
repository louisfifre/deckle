#Requires -Version 7
<#
.SYNOPSIS
Proof 1: creates (or reuses) the project Deckle, creates one test file in it and renames it, to prove that one write through the Penpot RPC API works with an access token.

.EXAMPLE
pwsh -NoProfile -File .\proofs\Proof1-Write.ps1 -TokenFile C:\Users\someone\penpot-token.txt
#>
param(
    [Parameter(Mandatory)][string]$TokenFile,
    [string]$BaseUrl = 'https://deb-serv.home:8443'
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$token = (Get-Content -LiteralPath $TokenFile -Raw).Trim()
$BaseUrl = $BaseUrl.TrimEnd('/')
$script:OutDir = Join-Path $PSScriptRoot ("out\Proof1-Write-" + (Get-Date -Format 'yyyyMMdd-HHmmss'))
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

$stamp = Get-Date -Format 'yyyy-MM-dd HH:mm'

$profile = Invoke-Penpot 'get-profile' @{}
if ($profile.id -eq '00000000-0000-0000-0000-000000000000') {
    throw 'The token was refused: create a new access token in Penpot, Your account > Access tokens.'
}
$teamId = $profile.defaultTeamId
Write-Host "get-profile: default team $teamId"

$projects = @(Invoke-Penpot 'get-all-projects' @{})
$project = $projects | Where-Object { $_.name -ceq 'Deckle' -and $_.teamId -eq $teamId } | Select-Object -First 1
if ($project) {
    Write-Host "get-all-projects: project Deckle exists, reused ($($project.id))"
} else {
    Write-Host "get-all-projects: $($projects.Count) projects, none named Deckle in the default team"
    $project = Invoke-Penpot 'create-project' @{ teamId = $teamId; name = 'Deckle' }
    Write-Host "create-project: Deckle ($($project.id))"
}
$projectId = $project.id

$file = Invoke-Penpot 'create-file' @{ name = "Essai API $stamp"; projectId = $projectId }
Write-Host "create-file: $($file.name) ($($file.id))"

$newName = "Essai API renommé $stamp"
$null = Invoke-Penpot 'rename-file' @{ id = $file.id; name = $newName }
Write-Host "rename-file: $newName"

$files = @(Invoke-Penpot 'get-project-files' @{ projectId = $projectId })
$listed = $files | Where-Object { $_.id -eq $file.id -and $_.name -ceq $newName } | Select-Object -First 1
if (-not $listed) {
    throw "get-project-files did not list file $($file.id) with the name '$newName'."
}
Write-Host "get-project-files: $($listed.name) is listed in the project"
Write-Host "file id (give it to proof 2): $($file.id)"
Write-Host 'PROOF PASSED'
