<#
.SYNOPSIS
    Update the prod copy
.DESCRIPTION
    Build main in Release in a build worktree of its own, check it with the
    self-check, and stage it in the prod copy, the Deckle the maintainer runs
    every day. The running Deckle is never stopped: the staged build takes its
    place at its next start. Then the same for each other app of the suite
    (Folders, Mail, Movies, Projects, Browser) that the commits since its
    installed build reach: built in Release, self-checked and staged in
    %LOCALAPPDATA%\Programs\Deckle <App>, it runs from the app's next start
    from the Start menu; an open app is never stopped. -App names the apps to
    deploy, one or a few, and leaves every other app as it is.
.NOTES
    section: Run
    order: 130
    action: Update prod |
    action: Roll back prod | -Rollback
#>

[CmdletBinding()]
param(
    [string]$Ref = 'main',
    [string]$Root,
    [switch]$Rollback,
    [switch]$Force,
    [switch]$SkipSelfCheck,
    [string]$AppsRoot = (Join-Path $env:LOCALAPPDATA 'Programs'),
    [string]$StartMenu = [Environment]::GetFolderPath('Programs'),
    [string[]]$App
)

$ErrorActionPreference = 'Stop'
$ScriptDir = $PSScriptRoot
. (Join-Path $ScriptDir 'lib\action-summary.ps1')
Import-Module (Join-Path $ScriptDir 'lib\anytype-backend.psm1') -Force
Import-Module (Join-Path $ScriptDir 'lib\merge-gate.psm1') -Force
Import-Module (Join-Path $ScriptDir 'lib\suite-install.psm1') -Force

$WorkflowOutput = New-WorkflowOutput -Category 'deploy'
$Workflow = 'Update prod'
$Requested = Resolve-DeployApps $App
$DeployDeckle = $Requested -contains 'deckle'

$commonDir = (git -C $ScriptDir rev-parse --path-format=absolute --git-common-dir).Trim()
if ($LASTEXITCODE -ne 0) { throw "Not a git repository: $ScriptDir" }
$primary = Split-Path -Parent $commonDir
if (-not $Root) { $Root = Join-Path $primary 'prod' }

$current  = Join-Path $Root 'current'
$next     = Join-Path $Root 'next'
$previous = Join-Path $Root 'previous'
$staging  = Join-Path $Root 'next.staging'
$BuildTree = $null
$Commit = $null

trap {
    Write-ActionSummary -Workflow $Workflow -Result Failed `
        -Sentence 'The prod copy was not updated; the running Deckle is untouched.' `
        -Details ([ordered]@{ Root = $Root; Ref = $Ref; Commit = $Commit; BuildTree = $BuildTree; Error = $_.Exception.Message })
    throw
}

function Get-BuildCommit([string]$Folder) {
    $exe = Join-Path $Folder 'Deckle.exe'
    if (-not (Test-Path -LiteralPath $exe)) { return $null }
    $version = (Get-Item -LiteralPath $exe).VersionInfo.ProductVersion
    if ($version -match '\+([0-9a-f]{40})') { return $Matches[1] }
    return $null
}

function Get-BuildVersion([string]$Folder) {
    $exe = Join-Path $Folder 'Deckle.exe'
    if (-not (Test-Path -LiteralPath $exe)) { return $null }
    return ((Get-Item -LiteralPath $exe).VersionInfo.ProductVersion -split '\+')[0]
}

function Get-AnytypeBackendLine([string]$At) {
    try {
        $text = git -C $primary show "${At}:src/Deckle.Anytype/Backend/BackendInstallation.cs" 2>$null
        if ($LASTEXITCODE -ne 0) { return 'no pin in this commit' }
        $pin = Get-AnytypeBackendPin -SourceText ($text -join "`n")
        return (Get-AnytypeBackendPinStatus -PinnedVersion $pin.Version).Line
    } catch {
        return "not read: $($_.Exception.Message)"
    }
}

New-Item -ItemType Directory -Force -Path $Root | Out-Null

function Copy-Helper([string]$Build) {
    $helper = Join-Path $Build 'Prod\apply-update.ps1'
    if (-not (Test-Path -LiteralPath $helper)) { throw "The build under $Build carries no $helper." }
    Copy-Item -LiteralPath $helper -Destination (Join-Path $Root 'apply-update.ps1') -Force
}

if ($Rollback) {
    $Workflow = 'Roll back prod'
    if (-not (Test-Path -LiteralPath (Join-Path $previous 'Deckle.exe'))) {
        throw "No previous build under $previous to roll back to."
    }
    if (Test-Path -LiteralPath $next) { Remove-Item -LiteralPath $next -Recurse -Force }
    Rename-Item -LiteralPath $previous -NewName 'next'
    Write-ActionSummary -Workflow $Workflow -Result Success `
        -Sentence 'The previous build is staged; Deckle runs it from its next start.' `
        -Details ([ordered]@{ Root = $Root; Staged = Get-BuildVersion $next; Running = Get-BuildVersion $current })
    return
}

Write-WorkflowStep -Output $WorkflowOutput -Message "Resolve $Ref"
$Commit = (git -C $primary rev-parse --verify "$Ref^{commit}").Trim()
if ($LASTEXITCODE -ne 0) { throw "Unknown ref: $Ref" }
$BuildTree = Join-Path (Split-Path -Parent (Split-Path -Parent $primary)) ('worktrees\' + (Split-Path -Leaf $primary) + '\prod-build')
Write-WorkflowMessage -Output $WorkflowOutput -Message "$Ref = $Commit"

$place = $null
if (-not $DeployDeckle) {
    $place = 'skipped'
} elseif (-not $Force) {
    $place = if ((Get-BuildCommit $next) -eq $Commit) { 'staged' }
             elseif (-not (Test-Path -LiteralPath $next) -and (Get-BuildCommit $current) -eq $Commit) { 'running' }
}

Write-WorkflowStep -Output $WorkflowOutput -Message "Check out $Commit in $BuildTree"
if (Test-Path -LiteralPath (Join-Path $BuildTree '.git')) {
    git -C $BuildTree checkout --quiet --force --detach $Commit
} else {
    git -C $primary worktree add --detach $BuildTree $Commit
}
if ($LASTEXITCODE -ne 0) { throw "git could not check out $Commit in $BuildTree" }

$sentence = if ($place -eq 'skipped') { 'Deckle was not asked for; its prod copy is as it was.' }
            else { "This commit is already $place in the prod copy." }
$deckleFailed = $false
if (-not $place) { try {
    Write-WorkflowStep -Output $WorkflowOutput -Message 'Build Release'
    & pwsh -NoProfile -File (Join-Path $ScriptDir 'build-locked.ps1') `
        -Project (Join-Path $BuildTree 'src\Deckle.App\Deckle.App.csproj') -Configuration Release /v:m /nologo
    if ($LASTEXITCODE -ne 0) { throw "The Release build failed (exit code $LASTEXITCODE)." }

    $output = Join-Path $BuildTree 'artifacts\bin\Deckle.App\release'
    if ((Get-BuildCommit $output) -ne $Commit) { throw "The build output under $output is not commit $Commit." }

    $unpublished = @(Get-ChildItem -LiteralPath $output -File |
        Where-Object { $_.Name -like 'Deckle.Mail*' -or $_.Name -like 'Deckle.Folders*' -or $_.Name -like 'DeckleMail*' -or $_.Name -like 'DeckleFolders*' -or $_.Name -like 'Deckle.Movies*' -or $_.Name -like 'DeckleMovies*' -or $_.Name -like 'Deckle.Browser*' -or $_.Name -like 'DeckleBrowser*' } |
        ForEach-Object { $_.Name })
    if ($unpublished.Count -gt 0) {
        throw "The Release build holds files of an unpublished app: $($unpublished -join ', '). Mail, Deckle Folders, Deckle Movies and Deckle Browser are not part of the published Deckle; nothing was staged."
    }

    if (-not $SkipSelfCheck) {
        Write-WorkflowStep -Output $WorkflowOutput -Message 'Self-check the build'
        & pwsh -NoProfile -File (Join-Path $ScriptDir 'self-check.ps1') -Configuration Release -Target $BuildTree
        if ($LASTEXITCODE -ne 0) { throw "The self-check of the Release build failed (exit code $LASTEXITCODE)." }
    }

    Write-WorkflowStep -Output $WorkflowOutput -Message "Stage into $Root"
    Copy-Helper $output
    if (Test-Path -LiteralPath $staging) { Remove-Item -LiteralPath $staging -Recurse -Force }
    & robocopy $output $staging /MIR /NFL /NDL /NJH /NJS /NP | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "robocopy failed copying $output (exit code $LASTEXITCODE)." }

    $firstDeploy = -not (Test-Path -LiteralPath (Join-Path $current 'Deckle.exe'))
    if ($firstDeploy) {
        if (Test-Path -LiteralPath $current) { Remove-Item -LiteralPath $current -Recurse -Force }
        Rename-Item -LiteralPath $staging -NewName 'current'
        $sentence = 'The prod copy is installed; start current\Deckle.exe once to run it.'
    } else {
        if (Test-Path -LiteralPath $next) { Remove-Item -LiteralPath $next -Recurse -Force }
        Rename-Item -LiteralPath $staging -NewName 'next'
        $sentence = 'The build is staged; Deckle runs it from its next start.'
    }
} catch {
    $deckleFailed = $true
    $sentence = "Deckle FAILED, the prod copy is as it was: $($_.Exception.Message)"
} }

$appResults = [ordered]@{}
$appFailed = $false
$suite = Get-SuiteApps
$named = [bool]$App
foreach ($appName in @($suite.Keys | Where-Object { $_ -in $Requested })) {
    $spec = $suite[$appName]
    $appRoot = Join-Path $AppsRoot $spec.Name
    try {
        $installed = Get-InstalledExe $appRoot $spec.Exe
        $installedCommit = if ($installed) { Get-ExeCommit $installed }
        if (-not $Force -and $installedCommit -eq $Commit) { $appResults[$appName] = 'already this commit'; continue }
        if (-not $Force -and -not $named -and $installedCommit) {
            $changed = @(git -C $primary diff --name-only $installedCommit $Commit 2>$null)
            if ($LASTEXITCODE -eq 0 -and
                -not (@(Get-GateTouchedApps -RepoRoot $BuildTree -ChangedPaths $changed).App -contains $appName)) {
                $appResults[$appName] = "unchanged since $(Get-ExeVersion $installed)"
                continue
            }
        }

        Write-WorkflowStep -Output $WorkflowOutput -Message "Build $($spec.Name) in Release"
        & pwsh -NoProfile -File (Join-Path $ScriptDir 'build-locked.ps1') `
            -Project (Join-Path $BuildTree "src\$($spec.Project)\$($spec.Project).csproj") -Configuration Release /v:m /nologo
        if ($LASTEXITCODE -ne 0) { throw "the Release build failed (exit code $LASTEXITCODE)" }
        $appOutput = Join-Path $BuildTree "artifacts\bin\$($spec.Project)\release"
        $appExe = Join-Path $appOutput $spec.Exe
        if ((Get-ExeCommit $appExe) -ne $Commit) { throw "the build output under $appOutput is not commit $Commit" }

        if (-not $SkipSelfCheck) {
            Write-WorkflowStep -Output $WorkflowOutput -Message "Self-check $($spec.Name)"
            & pwsh -NoProfile -File (Join-Path $ScriptDir 'self-check.ps1') -App $appName -Configuration Release -Target $BuildTree
            if ($LASTEXITCODE -ne 0) { throw "the self-check of the Release build failed (exit code $LASTEXITCODE)" }
        }

        Write-WorkflowStep -Output $WorkflowOutput -Message "Stage into $appRoot"
        $helper = Join-Path $BuildTree 'src\Deckle.App\Prod\apply-update.ps1'
        $outcome = Install-StagedApp -Build $appOutput -Root $appRoot -Exe $spec.Exe -Helper $helper `
            -ShortcutName $spec.Name -StartMenu $StartMenu
        $appResults[$appName] = if ($outcome -eq 'staged') { "$(Get-ExeVersion $appExe) staged for its next start" }
                            else { "$(Get-ExeVersion $appExe) installed" }
    } catch {
        $appFailed = $true
        $appResults[$appName] = "FAILED, its copy is unchanged: $($_.Exception.Message)"
    }
}

$details = [ordered]@{ Commit = $Commit }
if ($DeployDeckle) {
    $details.Root    = $Root
    $details.Version = Get-BuildVersion (Join-Path $BuildTree 'artifacts\bin\Deckle.App\release')
    $details.Running = Get-BuildVersion $current
    $details.Exe     = Join-Path $current 'Deckle.exe'
    $details.Anytype = Get-AnytypeBackendLine $Commit
}
foreach ($appName in $appResults.Keys) { $details[$suite[$appName].Name] = $appResults[$appName] }

if ($deckleFailed -or $appFailed) {
    $tail = if ($appFailed) { ' An app of the suite failed; its copy is as it was.' } else { '' }
    Write-ActionSummary -Workflow $Workflow -Result Failed -Sentence "$sentence$tail" -Details $details
    exit 1
}
Write-ActionSummary -Workflow $Workflow -Result Success -Sentence $sentence -Details $details
