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

# Each app deploys on its own: one named with -App is built, self-checked and
# staged without the others, and an app that fails, Deckle included, leaves
# its copy as it was while the others still go.
#
# The prod copy (src/Deckle.App/ProdUpdate.cs says why this layout):
#   <Root>\current\           the build that runs; autostart points here
#   <Root>\next\              a complete build waiting for the next start
#   <Root>\previous\          the build current\ replaced
#   <Root>\apply-update.ps1   copied from the staged build's Prod\ folder
#
# Agents may run this script: it builds outside every checkout someone works
# in, takes a build slot through build-locked.ps1, and only ever writes next\
# while a Deckle runs. The first deploy, with no current\ yet, writes current\
# directly; starting it the first time stays the maintainer's act.
#
# The other apps of the suite (scripts/lib/suite-install.psm1 says where and
# how) take the same layout and the same helper. An app is rebuilt only when
# the merge gate's own rule (Get-GateTouchedApps) finds that a path changed
# since its installed commit reaches it, so a merge that touches Mail alone
# builds Mail alone. An app not installed yet is installed, with its Start
# menu shortcut.
#
# Why build rather than publish: the prod copy is what the maintainer ran
# from the main checkout until now, a Release build, framework-dependent on the
# installed .NET runtime. Publishing a self-contained payload is the GitHub
# release's job (release/publish-app.ps1) and stays the maintainer's act.

[CmdletBinding()]
param(
    # What to deploy: a branch, a tag or a commit of the repository.
    [string]$Ref = 'main',
    # The prod copy root. By default prod\ in the primary checkout, ignored by
    # git: the prod copy is part of the project's development setup, not an
    # installed application. No build writes there, and clean.ps1 spares it:
    # it deletes only folders named as build outputs (bin, obj, artifacts...).
    # git clean -x would delete it, as it deletes every ignored folder.
    [string]$Root,
    # Stage previous\ as next\ instead of building: the next start rolls back.
    [switch]$Rollback,
    # Stage even when the commit is already the one in place or staged.
    [switch]$Force,
    [switch]$SkipSelfCheck,
    # Where the other apps of the suite are installed, one folder each, and
    # where their Start menu shortcuts go.
    [string]$AppsRoot = (Join-Path $env:LOCALAPPDATA 'Programs'),
    [string]$StartMenu = [Environment]::GetFolderPath('Programs'),
    # The apps to deploy, by the names build-run.ps1 takes (deckle, mail,
    # folders, movies, projects, browser). A named app is built whenever its
    # installed commit is not this one. Empty, the run after a merge: Deckle,
    # and each other app the commits since its installed build reach.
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

# The primary checkout, whatever worktree this script runs from: the prod
# root and the build worktree are both derived from it.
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
    # The informational version carries the commit: 0.96.0+<sha>.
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

# The Anytype backend the deployed commit pins against the one this machine
# activates. The supervisor spawns what active.json names and never reads the
# pin, so a deploy that moves the pin changes nothing until someone switches;
# the summary says so. Read through git show so it works whether or not the
# build tree is checked out. Information only: it never fails a deploy and
# downloads nothing.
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

# The helper the staged build ships: the swap is run by the code of the build it
# installs, so a fix to it lands with that build.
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

# The build worktree: a detached checkout in the worktrees container, beside
# the primary checkout (AGENTS.md, Worktrees), reserved to this script.
Write-WorkflowStep -Output $WorkflowOutput -Message "Resolve $Ref"
$Commit = (git -C $primary rev-parse --verify "$Ref^{commit}").Trim()
if ($LASTEXITCODE -ne 0) { throw "Unknown ref: $Ref" }
$BuildTree = Join-Path (Split-Path -Parent (Split-Path -Parent $primary)) ('worktrees\' + (Split-Path -Leaf $primary) + '\prod-build')
Write-WorkflowMessage -Output $WorkflowOutput -Message "$Ref = $Commit"

# Deckle's own build is skipped when this commit is already in place; the
# other apps are still looked at, each against its own installed commit.
$place = $null
if (-not $DeployDeckle) {
    $place = 'skipped'
} elseif (-not $Force) {
    $place = if ((Get-BuildCommit $next) -eq $Commit) { 'staged' }
             elseif (-not (Test-Path -LiteralPath $next) -and (Get-BuildCommit $current) -eq $Commit) { 'running' }
}

Write-WorkflowStep -Output $WorkflowOutput -Message "Check out $Commit in $BuildTree"
if (Test-Path -LiteralPath (Join-Path $BuildTree '.git')) {
    # Nobody edits this tree; --force discards whatever an interrupted run left.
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

    # Prod is the published Deckle alone: Mail, Deckle Folders, Deckle Movies and Deckle Browser are
    # separate apps (DeckleMail.exe, DeckleFolders.exe, DeckleMovies.exe, DeckleBrowser.exe) the maintainer
    # tests from a checkout. The guard test in Deckle.App.Tests (PublishedClosureTests) covers the references;
    # this checks the artifact itself, which is what would reach the maintainer.
    # The apps' own assemblies are named DeckleMail, DeckleFolders, DeckleMovies and DeckleBrowser,
    # so the libraries to look for are the Deckle.Mail*, Deckle.Folders*, Deckle.Movies* and
    # Deckle.Browser* ones.
    $unpublished = @(Get-ChildItem -LiteralPath $output -File |
        Where-Object { $_.Name -like 'Deckle.Mail*' -or $_.Name -like 'Deckle.Folders*' -or $_.Name -like 'DeckleMail*' -or $_.Name -like 'DeckleFolders*' -or $_.Name -like 'Deckle.Movies*' -or $_.Name -like 'DeckleMovies*' -or $_.Name -like 'Deckle.Browser*' -or $_.Name -like 'DeckleBrowser*' } |
        ForEach-Object { $_.Name })
    if ($unpublished.Count -gt 0) {
        throw "The Release build holds files of an unpublished app: $($unpublished -join ', '). Mail, Deckle Folders, Deckle Movies and Deckle Browser are not part of the published Deckle; nothing was staged."
    }

    if (-not $SkipSelfCheck) {
        # A separate, reduced instance on its own data root: the resident Deckle
        # is left as it runs.
        Write-WorkflowStep -Output $WorkflowOutput -Message 'Self-check the build'
        & pwsh -NoProfile -File (Join-Path $ScriptDir 'self-check.ps1') -Configuration Release -Target $BuildTree
        if ($LASTEXITCODE -ne 0) { throw "The self-check of the Release build failed (exit code $LASTEXITCODE)." }
    }

    Write-WorkflowStep -Output $WorkflowOutput -Message "Stage into $Root"
    Copy-Helper $output
    # Written whole under a name no start looks at, then renamed: a start never
    # sees half a build in next\.
    if (Test-Path -LiteralPath $staging) { Remove-Item -LiteralPath $staging -Recurse -Force }
    & robocopy $output $staging /MIR /NFL /NDL /NJH /NJS /NP | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "robocopy failed copying $output (exit code $LASTEXITCODE)." }

    $firstDeploy = -not (Test-Path -LiteralPath (Join-Path $current 'Deckle.exe'))
    if ($firstDeploy) {
        if (Test-Path -LiteralPath $current) { Remove-Item -LiteralPath $current -Recurse -Force }
        Rename-Item -LiteralPath $staging -NewName 'current'
        $sentence = 'The prod copy is installed; start current\Deckle.exe once to run it.'
    } else {
        # A build staged earlier and never applied gives way to this one.
        if (Test-Path -LiteralPath $next) { Remove-Item -LiteralPath $next -Recurse -Force }
        Rename-Item -LiteralPath $staging -NewName 'next'
        $sentence = 'The build is staged; Deckle runs it from its next start.'
    }
} catch {
    # Deckle's failure is its own: the other apps still go.
    $deckleFailed = $true
    $sentence = "Deckle FAILED, the prod copy is as it was: $($_.Exception.Message)"
} }

# The other apps of the suite, each on its own: one that fails leaves its copy
# as it was, says why, and the others still go.
$appResults = [ordered]@{}
$appFailed = $false
$suite = Get-SuiteApps
$named = [bool]$App
# Not $app: PowerShell names are case-blind, so $app is the -App parameter,
# a [string[]] that turns every name assigned to it into an array.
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
        # The helper of the commit deployed, the one Deckle's own build carries.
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
