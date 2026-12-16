<#
.SYNOPSIS
    Prepare or publish the app release
.DESCRIPTION
    Builds the two artifacts a Deckle GitHub Release carries: the installer
    stub and the self-contained app ZIP with its sha256 sidecar. Without
    -Publish both are built locally for inspection; with -Publish they are
    also uploaded as a GitHub Release under the version tag via gh.
    -App folders or mail builds the portable ZIP of Deckle Folders or Deckle
    Mail instead; with -Publish it is uploaded as a private draft release
    under folders-vX.Y.Z or mail-vX.Y.Z, never made public.
.NOTES
    order: 110
    action: App release / prepare |
    action: App release / publish | -Publish | danger | Publishes a public GitHub Release of the app.
    action: Folders release / prepare | -App folders
    action: Folders release / publish draft | -App folders -Publish | danger | Uploads a private draft GitHub Release of Deckle Folders.
    action: Mail release / prepare | -App mail
    action: Mail release / publish draft | -App mail -Publish | danger | Uploads a private draft GitHub Release of Deckle Mail.
#>

[CmdletBinding()]
param(
    [string]$App = 'deckle',

    [string]$Target,

    [string]$OutDir,

    [switch]$Publish,

    [string]$Notes
)

$ErrorActionPreference = 'Stop'
$ScriptDir = $PSScriptRoot
$ScriptsDir = Split-Path -Parent $ScriptDir
$GitDir = Join-Path $ScriptsDir 'git'
$LibDir = Join-Path $ScriptsDir 'lib'
. (Join-Path $LibDir 'action-summary.ps1')
. (Join-Path $LibDir 'native-console.ps1')
. (Join-Path $LibDir 'version.ps1')
Import-Module (Join-Path $LibDir 'release-validation.psm1') -Force
Import-Module (Join-Path $LibDir 'standalone-app-release.psm1') -Force

if ($App -cne 'deckle' -and $App -cnotin @(Get-StandaloneAppNames)) {
    [Console]::Error.WriteLine("-App is deckle, $((Get-StandaloneAppNames) -join ' or '), not '$App'.")
    exit 1
}

$WorkflowOutput = New-WorkflowOutput -Category 'publish'

$Workflow = if ($App -cne 'deckle') {
    if ($Publish) { "Publish $App draft release" } else { "Prepare $App release archive" }
} elseif ($Publish) { 'Publish app release' } else { 'Prepare app release artifacts' }
$RepoRoot = $null
$Version = $null
$SetupPath = $null
$ZipPath = $null
$ZipSha256 = $null
$Published = $false

trap {
    Write-ActionSummary `
        -Workflow $Workflow `
        -Result Failed `
        -Sentence "$Workflow failed before completion." `
        -Details ([ordered]@{
            Worktree  = $RepoRoot
            Version   = $(if ($Version) { "v$Version" } else { $null })
            OutDir    = $OutDir
            Installer = $SetupPath
            Payload   = $ZipPath
            Published = $Published
            Error     = $_.Exception.Message
        })
    throw
}

if ($Target) {
    if (-not (Test-Path $Target)) { throw "Target not found: $Target" }
    $RepoRoot = (Get-Item $Target).FullName
} else {
    $RepoRoot = Split-Path -Parent $ScriptsDir
}

if ($App -cne 'deckle') {
    Write-OutputText -Text "Repo: $RepoRoot" -Role Muted
    $Version = Get-RepositoryVersion -Path $RepoRoot
    $AppRelease = Get-StandaloneAppRelease -App $App -RepoRoot $RepoRoot -Version $Version
    if (-not (Test-Path -LiteralPath $AppRelease.Csproj)) {
        throw "csproj not found at $($AppRelease.Csproj): is '$RepoRoot' a Deckle repo?"
    }
    Write-WorkflowStep -Output $WorkflowOutput -Message "$($AppRelease.Title) v$Version"
    $HeadSha = (& git -C $RepoRoot rev-parse HEAD).Trim()
    if ($LASTEXITCODE -ne 0) { throw "git rev-parse HEAD failed (code $LASTEXITCODE)" }

    $OwnerRepo = '<owner>/deckle'
    $remoteUrl = & git -C $RepoRoot remote get-url github 2>$null
    if ($LASTEXITCODE -eq 0 -and $remoteUrl -match 'github\.com[:/]([^/]+/[^/.]+)') { $OwnerRepo = $Matches[1] }

    if ($Publish) {
        Write-WorkflowStep -Output $WorkflowOutput -Message 'Fetch and validate release source'
        & git -C $RepoRoot fetch origin main --tags --prune
        if ($LASTEXITCODE -ne 0) { throw "git fetch origin main --tags failed (code $LASTEXITCODE)" }
        $source = Assert-DeckleReleaseRepositorySource -RepoRoot $RepoRoot
        $OwnerRepo = $source.OwnerRepo
        $HeadSha = $source.HeadSha
        & gh auth status --hostname github.com *> $null
        if ($LASTEXITCODE -ne 0) { throw 'GitHub CLI is not authenticated for github.com' }
        $resolvedRepo = (& gh repo view $OwnerRepo --json nameWithOwner --jq '.nameWithOwner').Trim()
        if ($LASTEXITCODE -ne 0 -or $resolvedRepo -cne $OwnerRepo) {
            throw "GitHub repository preflight failed for $OwnerRepo"
        }
        & gh release view $AppRelease.Tag --repo $OwnerRepo *> $null
        if ($LASTEXITCODE -eq 0) {
            throw "A GitHub release $($AppRelease.Tag) already exists in $OwnerRepo; look at it on GitHub, this script never replaces one"
        }
        Write-WorkflowMessage -Output $WorkflowOutput -Message "clean main at $($HeadSha.Substring(0, 12)), GitHub access verified for $OwnerRepo"
    }

    if (-not $OutDir) { $OutDir = Join-Path $RepoRoot "artifacts\$($AppRelease.DirName)" }
    if (Test-Path $OutDir) {
        Write-WorkflowMessage -Output $WorkflowOutput -Message "OutDir exists, cleaning: $OutDir" -Role Warning
        Remove-Item $OutDir -Recurse -Force
    }
    $null = New-Item -ItemType Directory -Path $OutDir
    $PublishDir = Join-Path $OutDir 'publish'
    $ZipPath = Join-Path $OutDir $AppRelease.ZipName
    $ShaPath = Join-Path $OutDir $AppRelease.ShaName

    Write-WorkflowStep -Output $WorkflowOutput -Message 'Publish (Release, win-x64, self-contained folder) through build-locked.ps1'
    $buildArguments = @(
        '-NoProfile', '-File', (Join-Path $ScriptsDir 'build-locked.ps1'),
        '-Project', $AppRelease.Csproj,
        '-Configuration', 'Release'
    ) + @(Get-StandaloneAppPublishArguments -PublishDir $PublishDir)
    $buildExitCode = Invoke-CapturedProcess -FilePath 'pwsh' -ArgumentList $buildArguments
    if ($buildExitCode -ne 0) { throw "build-locked.ps1 publish of $($AppRelease.Title) failed (code $buildExitCode)" }
    foreach ($required in @($AppRelease.ExeName, $AppRelease.PriName)) {
        if (-not (Test-Path -LiteralPath (Join-Path $PublishDir $required))) {
            throw "$required missing from publish output $PublishDir"
        }
    }
    $fileCount = (Get-ChildItem $PublishDir -Recurse -File).Count
    Write-WorkflowMessage -Output $WorkflowOutput -Message "publish folder OK: $fileCount files ($($AppRelease.ExeName) + $($AppRelease.PriName) present)"

    Write-WorkflowStep -Output $WorkflowOutput -Message "Compress to $($AppRelease.ZipName)"
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [System.IO.Compression.ZipFile]::CreateFromDirectory(
        $PublishDir, $ZipPath,
        [System.IO.Compression.CompressionLevel]::Optimal, $false)
    Assert-DeckleReleaseArchive -PublishDir $PublishDir -ZipPath $ZipPath -RequiredEntries @($AppRelease.ExeName, $AppRelease.PriName)
    $ZipSha256 = (Get-FileHash $ZipPath -Algorithm SHA256).Hash.ToLower()
    $ZipBytes = (Get-Item $ZipPath).Length
    Set-Content -Path $ShaPath -Value ('{0} *{1}' -f $ZipSha256, $AppRelease.ZipName) -Encoding ascii
    Write-WorkflowMessage -Output $WorkflowOutput -Message "$($AppRelease.ZipName) ($([math]::Round($ZipBytes / 1MB, 2)) MB) sha256=$ZipSha256, $($AppRelease.ShaName) written"

    if (-not $Notes) {
        $Notes = Join-Path $OutDir 'release-notes.md'
        Set-Content -LiteralPath $Notes -Value (Get-StandaloneAppDraftNotes -Release $AppRelease -HeadSha $HeadSha) -Encoding utf8
    } elseif (-not (Test-Path -LiteralPath $Notes -PathType Leaf)) {
        throw "Release notes file not found: $Notes"
    }
    $ghArgs = Get-StandaloneAppDraftArguments -Release $AppRelease -OwnerRepo $OwnerRepo -HeadSha $HeadSha -ZipPath $ZipPath -ShaPath $ShaPath -NotesPath $Notes

    $DraftUrl = $null
    if ($Publish) {
        Write-WorkflowStep -Output $WorkflowOutput -Message "Upload draft release $($AppRelease.Tag)"
        & gh @ghArgs
        if ($LASTEXITCODE -ne 0) { throw "gh release create failed (code $LASTEXITCODE)" }
        $draftJson = (& gh release view $AppRelease.Tag --repo $OwnerRepo --json isDraft,assets,tagName,targetCommitish,url) -join "`n"
        if ($LASTEXITCODE -ne 0) { throw "GitHub draft $($AppRelease.Tag) could not be read after upload" }
        $draft = $draftJson | ConvertFrom-Json
        Assert-DeckleReleaseDraft -Release $draft -Tag $AppRelease.Tag -HeadSha $HeadSha -ExpectedAssets @{
            $AppRelease.ZipName = $ZipBytes
            $AppRelease.ShaName = (Get-Item $ShaPath).Length
        }
        $DraftUrl = $draft.url
        $Published = $true
        Write-WorkflowMessage -Output $WorkflowOutput -Message "Draft $($AppRelease.Tag) uploaded and verified by name and byte size; it stays private"
    }

    $ghDisplay = ($ghArgs | ForEach-Object { if ($_ -match '\s') { "`"$_`"" } else { $_ } }) -join ' '
    Write-ActionSummary `
        -Workflow $Workflow `
        -Result Success `
        -Sentence $(if ($Published) { "$($AppRelease.Title) v$Version was uploaded as a private draft release." } else { "$($AppRelease.Title) v$Version was packaged locally; nothing was sent." }) `
        -Details ([ordered]@{
            Worktree    = $RepoRoot
            Version     = "v$Version"
            Tag         = $AppRelease.Tag
            OutDir      = $OutDir
            Payload     = $ZipPath
            Files       = $fileCount
            SHA256      = $ZipSha256
            Notes       = $Notes
            Published   = $(if ($Published) { 'Draft' } else { 'No' })
            'Draft URL' = $DraftUrl
        }) `
        -Next $(if ($Published) {
            @('Look at the draft on GitHub; publishing it stays a separate act.')
        } else {
            @(
                "To upload it as a private draft (maintainer act): pwsh scripts/release/publish-app.ps1 -App $App -Target `"$RepoRoot`" -Publish",
                "which runs: gh $ghDisplay"
            )
        })
    return
}

function Register-PublishedRelease {
    param([Parameter(Mandatory)][string]$ReleaseSha)

    Publish-DeckleReleaseTag -RepoRoot $RepoRoot -Tag "release/$tag" -HeadSha $ReleaseSha -Message "Release $Version"
    Write-WorkflowMessage -Output $WorkflowOutput -Message "release/$tag marked at $($ReleaseSha.Substring(0, 12)) and pushed"

    & (Join-Path $GitDir 'changelog.ps1') -Target $RepoRoot -Apply
    if ($LASTEXITCODE -ne 0) { throw "changelog.ps1 failed after GitHub publication (code $LASTEXITCODE)" }
    $changed = @(& git -C $RepoRoot status --porcelain -- CHANGELOG.md)
    if ($changed.Count -eq 0) {
        Write-WorkflowMessage -Output $WorkflowOutput -Message 'CHANGELOG.md already carried the release' -Role Muted
    } else {
        & git -C $RepoRoot add -- CHANGELOG.md
        if ($LASTEXITCODE -ne 0) { throw 'git add CHANGELOG.md failed after GitHub publication' }
        & git -C $RepoRoot commit -q -m "docs(changelog): record $tag"
        if ($LASTEXITCODE -ne 0) { throw 'git commit of CHANGELOG.md failed after GitHub publication' }
    }

    $pulseScript = Join-Path $ScriptsDir 'update-readme-stats.ps1'
    try {
        & $pulseScript -Target $RepoRoot -Commit
        if ($LASTEXITCODE -ne 0) { throw "update-readme-stats.ps1 failed (code $LASTEXITCODE)" }
        Write-WorkflowMessage -Output $WorkflowOutput -Message 'README pulse and its chart refreshed'
    } catch {
        Write-WorkflowMessage -Output $WorkflowOutput -Message "README pulse not refreshed: $($_.Exception.Message). Run scripts/update-readme-stats.ps1 -Commit by hand." -Role Warning
    }

    $ahead = @(& git -C $RepoRoot rev-list '@{upstream}..HEAD')
    if ($ahead.Count -eq 0) { return }
    & git -C $RepoRoot push origin main
    if ($LASTEXITCODE -ne 0) { throw 'git push of the changelog and pulse commits failed after GitHub publication' }
    & git -C $RepoRoot push github main
    if ($LASTEXITCODE -ne 0) { throw 'git push of the changelog and pulse commits to github failed after GitHub publication' }
    Write-WorkflowMessage -Output $WorkflowOutput -Message 'CHANGELOG.md and the README pulse committed and pushed'
}

Write-OutputText -Text "Repo: $RepoRoot" -Role Muted

$ProjectDir = Join-Path $RepoRoot 'src\Deckle.App'
$Csproj     = Join-Path $ProjectDir 'Deckle.App.csproj'
if (-not (Test-Path $Csproj)) { throw "csproj not found at $Csproj — is '$RepoRoot' a Deckle repo?" }

$Version = Get-RepositoryVersion -Path $RepoRoot
Write-WorkflowStep -Output $WorkflowOutput -Message "Deckle v$Version"
$tag       = "v$Version"
$ZipName   = "Deckle-v$Version.zip"
$ShaName   = "$ZipName.sha256"
$SetupName = "Deckle-Setup-v$Version-win-x64.exe"

$OwnerRepo = '<owner>/deckle'
$remoteUrl = & git -C $RepoRoot remote get-url github 2>$null
if ($LASTEXITCODE -eq 0 -and $remoteUrl) {
    if ($remoteUrl -match 'github\.com[:/]([^/]+/[^/.]+)') { $OwnerRepo = $Matches[1] }
}

if ($Publish) {
    Write-WorkflowStep -Output $WorkflowOutput -Message 'Fetch and validate release source'
    & git -C $RepoRoot fetch origin main --tags --prune
    if ($LASTEXITCODE -ne 0) { throw "git fetch origin main --tags failed (code $LASTEXITCODE)" }

    $publishedTags = @(Get-DeckleReleaseTags -RepoRoot $RepoRoot)
    if (-not $publishedTags.Count) { throw 'No release/vX.Y.Z tag marks a public release' }
    $releaseRecorded = $publishedTags -contains $tag

    $source = if ($releaseRecorded) {
        Assert-DeckleReleaseRepositorySource -RepoRoot $RepoRoot -AllowAhead
    } else {
        Assert-DeckleReleaseSource `
            -RepoRoot $RepoRoot `
            -Version $Version `
            -LatestPublishedTag $publishedTags[-1]
    }
    $OwnerRepo = $source.OwnerRepo
    Write-WorkflowMessage -Output $WorkflowOutput -Message "clean main at $($source.HeadSha.Substring(0, 12)), synchronized with origin/main"

    & gh auth status --hostname github.com *> $null
    if ($LASTEXITCODE -ne 0) { throw 'GitHub CLI is not authenticated for github.com' }
    $resolvedRepo = (& gh repo view $OwnerRepo --json nameWithOwner --jq '.nameWithOwner').Trim()
    if ($LASTEXITCODE -ne 0 -or $resolvedRepo -cne $OwnerRepo) {
        throw "GitHub repository preflight failed for $OwnerRepo"
    }
    Write-WorkflowMessage -Output $WorkflowOutput -Message "GitHub access verified for $OwnerRepo"

    $remoteReleaseJson = (& gh release view $tag --repo $OwnerRepo --json isDraft,assets,tagName,targetCommitish 2>$null) -join "`n"
    $remoteRelease = if ($LASTEXITCODE -eq 0) { $remoteReleaseJson | ConvertFrom-Json } else { $null }
    $recoveryPlan = Get-DeckleReleaseRecoveryPlan -Recorded $releaseRecorded -Release $remoteRelease
    if ($recoveryPlan -ceq 'Inconsistent') {
        throw "$tag is recorded locally but no matching GitHub release exists"
    }
    if ($recoveryPlan -cne 'Build') {
        Write-WorkflowStep -Output $WorkflowOutput -Message "Reconcile existing GitHub release $tag"
        $releaseHeadSha = (& git -C $RepoRoot rev-parse "$($remoteRelease.targetCommitish)^{commit}").Trim()
        if ($LASTEXITCODE -ne 0) { throw "GitHub release target could not be resolved locally" }
        & git -C $RepoRoot merge-base --is-ancestor $releaseHeadSha $source.HeadSha
        if ($LASTEXITCODE -ne 0) {
            throw "GitHub release target $releaseHeadSha is not an ancestor of current main $($source.HeadSha)"
        }
        Assert-DeckleReleaseAssets `
            -Release $remoteRelease `
            -Tag $tag `
            -HeadSha $releaseHeadSha `
            -ExpectedNames @($SetupName, $ZipName, $ShaName)

        $recoveryDir = Join-Path ([IO.Path]::GetTempPath()) "deckle-release-recovery-$([guid]::NewGuid())"
        try {
            $null = New-Item -ItemType Directory -Path $recoveryDir
            foreach ($assetName in @($SetupName, $ZipName, $ShaName)) {
                & gh release download $tag --repo $OwnerRepo --dir $recoveryDir --pattern $assetName
                if ($LASTEXITCODE -ne 0) { throw "GitHub asset download failed for $assetName" }
            }
            $recoveredZip = Join-Path $recoveryDir $ZipName
            $recoveredSha = Join-Path $recoveryDir $ShaName
            $recoveredSetup = Join-Path $recoveryDir $SetupName
            Assert-DeckleReleaseArchive -ZipPath $recoveredZip
            if (-not (Test-Path -LiteralPath $recoveredSetup -PathType Leaf) -or
                (Get-Item -LiteralPath $recoveredSetup).Length -le 0) {
                throw "Recovered installer is missing or empty: $SetupName"
            }
            $sidecar = (Get-Content -LiteralPath $recoveredSha -Raw).Trim()
            $actualHash = (Get-FileHash -LiteralPath $recoveredZip -Algorithm SHA256).Hash.ToLowerInvariant()
            if ($sidecar -cne "$actualHash *$ZipName") {
                throw "Recovered payload checksum does not match $ShaName"
            }
            Write-WorkflowMessage -Output $WorkflowOutput -Message 'Existing installer, payload archive, and checksum verified'
        } finally {
            if (Test-Path -LiteralPath $recoveryDir) {
                Remove-Item -LiteralPath $recoveryDir -Recurse -Force
            }
        }

        Publish-DeckleReleaseTag -RepoRoot $RepoRoot -Tag $tag -HeadSha $releaseHeadSha
        if ($remoteRelease.isDraft) {
            & gh release edit $tag --repo $OwnerRepo --draft=false
            if ($LASTEXITCODE -ne 0) {
                throw "GitHub draft finalization failed (code $LASTEXITCODE); the verified draft remains hidden"
            }
            Write-WorkflowMessage -Output $WorkflowOutput -Message "GitHub release $tag made public"
        }
        Register-PublishedRelease -ReleaseSha $releaseHeadSha
        Write-WorkflowMessage -Output $WorkflowOutput -Message "$tag marked as released and synchronized"
        $Published = $true
        Write-ActionSummary `
            -Workflow $Workflow `
            -Result Success `
            -Sentence "Deckle $tag was reconciled without rebuilding or reuploading artifacts." `
            -Details ([ordered]@{
                Worktree = $RepoRoot
                Version = $tag
                Published = 'Yes'
                'Release URL' = "https://github.com/$OwnerRepo/releases/tag/$tag"
            }) `
            -Next @('No release repair remains.')
        return
    }
}

if (-not $OutDir) {
    $OutDir = Join-Path $RepoRoot "artifacts\Deckle-v$Version"
}
if (Test-Path $OutDir) {
    Write-WorkflowMessage -Output $WorkflowOutput -Message "OutDir exists, cleaning: $OutDir" -Role Warning
    Remove-Item $OutDir -Recurse -Force
}
$null = New-Item -ItemType Directory -Path $OutDir

$PublishDir = Join-Path $OutDir 'publish'
$ZipPath    = Join-Path $OutDir $ZipName
$ShaPath    = Join-Path $OutDir $ShaName

$SetupPath       = Join-Path $OutDir $SetupName
$InstallerCsproj = Join-Path $RepoRoot 'src\Deckle.Installer\Deckle.Installer.csproj'
$InstallerPubDir = Join-Path $OutDir 'installer'

if ($Publish) {
    if (-not $Notes) {
        $Notes = Join-Path $OutDir 'release-notes.md'
        & (Join-Path $GitDir 'changelog.ps1') -Target $RepoRoot -NotesFor $Version -OutFile $Notes -Apply
        if ($LASTEXITCODE -ne 0) { throw "changelog.ps1 notes generation failed (code $LASTEXITCODE)" }
        Write-WorkflowMessage -Output $WorkflowOutput -Message "Release notes generated from history: $Notes"
    } elseif (-not (Test-Path -LiteralPath $Notes -PathType Leaf)) {
        throw "Release notes file not found: $Notes"
    }
}

# Use RuntimeIdentifierOverride, not -r win-x64: a plain RID breaks the PRI merge with PRI252 (WindowsAppSDK#3337)
Write-WorkflowStep -Output $WorkflowOutput -Message 'dotnet publish (Release, win-x64, self-contained folder)'
$publishExitCode = Invoke-CapturedProcess -FilePath 'dotnet' -ArgumentList @(
    'publish', $Csproj,
    '-c:Release',
    '-p:RuntimeIdentifierOverride=win-x64',
    '-p:SelfContained=true',
    '-p:Platform=x64',
    '-o', $PublishDir,
    '-v:m', '-nologo',
    '/m:4'
)
if ($publishExitCode -ne 0) { throw "dotnet publish failed (code $publishExitCode)" }

$exe = Join-Path $PublishDir 'Deckle.exe'
$pri = Join-Path $PublishDir 'Deckle.pri'
if (-not (Test-Path $exe)) { throw "Deckle.exe missing from publish output — $exe" }
if (-not (Test-Path $pri)) { throw "Deckle.pri missing — windowless app. Check EnableMsixTooling in the csproj." }
Write-WorkflowStep -Output $WorkflowOutput -Message 'dotnet publish Anytype gateway (Release, win-x64, self-contained)'
$gatewayCsproj = Join-Path (Split-Path (Split-Path $Csproj)) 'Deckle.Anytype.Gateway\Deckle.Anytype.Gateway.csproj'
$gatewayDir = Join-Path $PublishDir 'Gateway'
if (Test-Path $gatewayDir) { Remove-Item $gatewayDir -Recurse -Force }
$gatewayExitCode = Invoke-CapturedProcess -FilePath 'dotnet' -ArgumentList @(
    'publish', $gatewayCsproj,
    '-c:Release',
    '-r', 'win-x64',
    '--self-contained',
    '-p:Platform=x64',
    '-o', $gatewayDir,
    '-v:m', '-nologo',
    '/m:4'
)
if ($gatewayExitCode -ne 0) { throw "dotnet publish (gateway) failed (code $gatewayExitCode)" }
Get-ChildItem $gatewayDir -Recurse -Filter '*.pdb' | Remove-Item -Force
if (-not (Test-Path (Join-Path $gatewayDir 'Deckle.Anytype.Gateway.exe'))) { throw "Deckle.Anytype.Gateway.exe missing from $gatewayDir" }

$fileCount = (Get-ChildItem $PublishDir -Recurse -File).Count
Write-WorkflowMessage -Output $WorkflowOutput -Message "publish folder OK — $fileCount files (Deckle.exe + Deckle.pri present)"

Write-WorkflowStep -Output $WorkflowOutput -Message "Compress to $ZipName"
Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::CreateFromDirectory(
    $PublishDir, $ZipPath,
    [System.IO.Compression.CompressionLevel]::Optimal, $false)

Assert-DeckleReleaseArchive -PublishDir $PublishDir -ZipPath $ZipPath
Write-WorkflowMessage -Output $WorkflowOutput -Message 'release archive reopened and its payload contract verified'

$ZipSha256 = (Get-FileHash $ZipPath -Algorithm SHA256).Hash.ToLower()
$ZipBytes  = (Get-Item $ZipPath).Length
$ZipSize   = [math]::Round($ZipBytes / 1MB, 2)
Write-WorkflowMessage -Output $WorkflowOutput -Message "$ZipName ($ZipSize MB) sha256=$ZipSha256"

Set-Content -Path $ShaPath -Value ('{0} *{1}' -f $ZipSha256, $ZipName) -Encoding ascii
Write-WorkflowMessage -Output $WorkflowOutput -Message "$ShaName written"

# NativeAOT publish needs the VC++ linker on the machine; a plain dotnet build only validates the IL
Write-WorkflowStep -Output $WorkflowOutput -Message 'dotnet publish installer (Release, win-x64, NativeAOT)'
if (-not (Test-Path $InstallerCsproj)) { throw "Installer csproj not found at $InstallerCsproj" }
$VsWhere = Add-VsWhereToProcessPath
Write-WorkflowMessage -Output $WorkflowOutput -Message "vswhere: $VsWhere"
$installerExitCode = Invoke-CapturedProcess -FilePath 'dotnet' -ArgumentList @(
    'publish', $InstallerCsproj,
    '-c:Release',
    '-r', 'win-x64',
    '-o', $InstallerPubDir,
    '-v:m', '-nologo',
    '/m:4'
)
if ($installerExitCode -ne 0) { throw "dotnet publish (installer) failed (code $installerExitCode)" }

$InstallerBuilt = Join-Path $InstallerPubDir 'Deckle-Installer.exe'
if (-not (Test-Path $InstallerBuilt)) { throw "Installer exe missing from publish output — $InstallerBuilt" }
Copy-Item $InstallerBuilt $SetupPath -Force
$SetupBytes = (Get-Item $SetupPath).Length
$SetupSize  = [math]::Round($SetupBytes / 1MB, 2)
$SetupSha256 = (Get-FileHash $SetupPath -Algorithm SHA256).Hash.ToLower()
Write-WorkflowMessage -Output $WorkflowOutput -Message "$SetupName ($SetupSize MB) sha256=$SetupSha256"

Write-WorkflowStep -Output $WorkflowOutput -Message 'Done'
Write-Host @"

  Installer : $SetupPath ($SetupSize MB)   <- the user-facing download
              sha256=$SetupSha256
  Payload   : $ZipPath ($ZipSize MB)
  SHA256    : $ZipSha256

  Release convention (asset URLs the installer resolves):
    https://github.com/$OwnerRepo/releases/download/v$Version/$ZipName
    https://github.com/$OwnerRepo/releases/download/v$Version/$ShaName

  To publish (maintainer act):
    pwsh scripts/release/publish-app.ps1 -Target "$RepoRoot" -Publish

"@ -ForegroundColor Green

if ($Publish) {
    Write-WorkflowStep -Output $WorkflowOutput -Message "Publish GitHub Release v$Version"
    $tag    = "v$Version"
    $title  = "Deckle $tag"
    $headSha = (& git -C $RepoRoot rev-parse HEAD).Trim()
    if ($LASTEXITCODE -ne 0) { throw "git rev-parse HEAD failed (code $LASTEXITCODE)" }
    $ghArgs = @(
        'release', 'create', $tag, $SetupPath, $ZipPath, $ShaPath,
        '--repo', $OwnerRepo,
        '--title', $title,
        '--target', $headSha,
        '--draft',
        '--notes-file', $Notes)
    $remoteReleaseJson = (& gh release view $tag --repo $OwnerRepo --json isDraft,assets,tagName,targetCommitish 2>$null) -join "`n"
    $releaseExists = $LASTEXITCODE -eq 0
    if (-not $releaseExists) {
        & gh @ghArgs
        if ($LASTEXITCODE -ne 0) { throw "gh release create failed (code $LASTEXITCODE)" }
        Write-WorkflowMessage -Output $WorkflowOutput -Message "Draft release $tag uploaded"

        $remoteReleaseJson = (& gh release view $tag --repo $OwnerRepo --json isDraft,assets,tagName,targetCommitish) -join "`n"
        if ($LASTEXITCODE -ne 0) { throw "GitHub draft $tag could not be read after upload" }
    } else {
        Write-WorkflowMessage -Output $WorkflowOutput -Message "Existing draft release $tag found; validating it for resume"
    }

    $remoteRelease = $remoteReleaseJson | ConvertFrom-Json
    $expectedAssets = @{
        $SetupName = $SetupBytes
        $ZipName   = $ZipBytes
        $ShaName   = (Get-Item $ShaPath).Length
    }
    Assert-DeckleReleaseDraft `
        -Release $remoteRelease `
        -Tag $tag `
        -HeadSha $headSha `
        -ExpectedAssets $expectedAssets
    Write-WorkflowMessage -Output $WorkflowOutput -Message 'GitHub draft assets verified by name and byte size'

    Publish-DeckleReleaseTag -RepoRoot $RepoRoot -Tag $tag -HeadSha $headSha
    Write-WorkflowMessage -Output $WorkflowOutput -Message "GitHub tag $tag published at release HEAD"

    Write-WorkflowStep -Output $WorkflowOutput -Message 'Make the verified GitHub release public'
    & gh release edit $tag --repo $OwnerRepo --draft=false --latest
    if ($LASTEXITCODE -ne 0) {
        throw "GitHub draft finalization failed (code $LASTEXITCODE); the verified draft remains hidden"
    }
    $publicReleaseJson = (& gh release view $tag --repo $OwnerRepo --json isDraft,assets,tagName,targetCommitish) -join "`n"
    if ($LASTEXITCODE -ne 0) { throw "Published GitHub release $tag could not be read back" }
    $publicRelease = $publicReleaseJson | ConvertFrom-Json
    if ($publicRelease.isDraft) { throw "GitHub release $tag is still a draft after finalization" }
    Assert-DeckleReleaseAssets `
        -Release $publicRelease `
        -Tag $tag `
        -HeadSha $headSha `
        -ExpectedNames @($SetupName, $ZipName, $ShaName) `
        -ExpectedSizes $expectedAssets

    Write-WorkflowStep -Output $WorkflowOutput -Message 'Mark the release and freeze it into CHANGELOG.md'
    Register-PublishedRelease -ReleaseSha $headSha
    $Published = $true
    Write-WorkflowMessage -Output $WorkflowOutput -Message "Released as $tag"
}

$releaseTag = if ($Version) { "v$Version" } else { $null }
$releaseUrl = if ($Published) { "https://github.com/$OwnerRepo/releases/tag/$releaseTag" } else { $null }
$sentence = if ($Published) {
    "Deckle $releaseTag was built and published as a GitHub Release."
} else {
    "Deckle $releaseTag release artifacts were built locally for inspection."
}

Write-ActionSummary `
    -Workflow $Workflow `
    -Result Success `
    -Sentence $sentence `
    -Details ([ordered]@{
        Worktree      = $RepoRoot
        Version       = $releaseTag
        OutDir        = $OutDir
        Installer     = $SetupPath
        Payload       = $ZipPath
        SHA256        = $ZipSha256
        'Installer SHA256' = $SetupSha256
        Published     = $(if ($Published) { 'Yes' } else { 'No' })
        'Release URL' = $releaseUrl
    }) `
    -Next $(if (-not $Published) { @("Run with -Publish, or use the menu: Release > Publish app release.") } else { @("Verify the GitHub release page and downloaded installer asset.") })
