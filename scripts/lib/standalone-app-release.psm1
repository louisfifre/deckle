$ErrorActionPreference = 'Stop'

$script:StandaloneApps = [ordered]@{
    folders = [pscustomobject]@{ Project = 'Deckle.Folders.App'; Assembly = 'DeckleFolders'; Title = 'Deckle Folders' }
    mail    = [pscustomobject]@{ Project = 'Deckle.Mail.App';    Assembly = 'DeckleMail';    Title = 'Deckle Mail' }
}

function Get-StandaloneAppNames {
    return [string[]]@($script:StandaloneApps.Keys)
}

function Get-StandaloneAppRelease {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$App,
        [Parameter(Mandatory)][string]$RepoRoot,
        [Parameter(Mandatory)][string]$Version
    )

    if (-not $script:StandaloneApps.Contains($App)) {
        throw "-App is deckle, $((Get-StandaloneAppNames) -join ' or '), not '$App'."
    }
    if ($Version -cnotmatch '^\d+\.\d+\.\d+$') {
        throw "Version '$Version' is not MAJOR.MINOR.PATCH"
    }
    $entry = $script:StandaloneApps[$App]
    $zipName = "$($entry.Assembly)-v$Version.zip"
    return [pscustomobject]@{
        App      = $App
        Title    = $entry.Title
        Csproj   = Join-Path $RepoRoot "src\$($entry.Project)\$($entry.Project).csproj"
        ExeName  = "$($entry.Assembly).exe"
        PriName  = "$($entry.Assembly).pri"
        Version  = $Version
        Tag      = "$App-v$Version"
        ZipName  = $zipName
        ShaName  = "$zipName.sha256"
        DirName  = "$($entry.Assembly)-v$Version"
    }
}

function Get-StandaloneAppPublishArguments {
    [CmdletBinding()]
    param([Parameter(Mandatory)][string]$PublishDir)

    $dir = $PublishDir.TrimEnd('\') + '\'
    return [string[]]@(
        '/t:Publish',
        '/p:_IsPublishing=true',
        '/p:RuntimeIdentifierOverride=win-x64',
        '/p:SelfContained=true',
        "/p:PublishDir=$dir",
        '/v:m'
    )
}

function Get-StandaloneAppDraftArguments {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][psobject]$Release,
        [Parameter(Mandatory)][string]$OwnerRepo,
        [Parameter(Mandatory)][string]$HeadSha,
        [Parameter(Mandatory)][string]$ZipPath,
        [Parameter(Mandatory)][string]$ShaPath,
        [Parameter(Mandatory)][string]$NotesPath
    )

    return [string[]]@(
        'release', 'create', $Release.Tag, $ZipPath, $ShaPath,
        '--repo', $OwnerRepo,
        '--title', "$($Release.Title) v$($Release.Version)",
        '--target', $HeadSha,
        '--draft',
        '--notes-file', $NotesPath
    )
}

function Get-StandaloneAppDraftNotes {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][psobject]$Release,
        [Parameter(Mandatory)][string]$HeadSha
    )

    return @"
$($Release.Title), private preview built from Deckle v$($Release.Version) (commit $($HeadSha.Substring(0, 12))).

A portable folder, no installer: unzip $($Release.ZipName) anywhere and run $($Release.ExeName). It carries its own .NET and Windows App SDK runtimes. $($Release.ShaName) holds the archive's sha256.
"@
}

Export-ModuleMember -Function Get-StandaloneAppNames, Get-StandaloneAppRelease, Get-StandaloneAppPublishArguments, Get-StandaloneAppDraftArguments, Get-StandaloneAppDraftNotes
