function New-LauncherContext {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][PSTypeName('DeckleScripts.ScriptDiscovery.Level')][object]$Catalog,
        [Parameter(Mandatory)][string]$Banner,
        [Parameter(Mandatory)][string]$RepositoryRoot,
        [Parameter(Mandatory)][string]$ScriptsRoot
    )

    return [pscustomobject]@{
        PSTypeName = 'DeckleScripts.Launcher.Context'
        Catalog = $Catalog
        Banner = $Banner
        RepositoryRoot = $RepositoryRoot
        ScriptsRoot = $ScriptsRoot
        Logs = New-LauncherLogsRegister
        NextSequence = 1
    }
}

function Get-LauncherRootView {
    param([Parameter(Mandatory)][PSTypeName('DeckleScripts.Launcher.Context')][object]$Context)

    return ConvertTo-LauncherDiscoveredView -Level $Context.Catalog -Banner $Context.Banner -IsRoot
}

function New-LauncherExecuteDecision {
    param(
        [Parameter(Mandatory)][PSTypeName('DeckleScripts.Launcher.Context')][object]$Context,
        [Parameter(Mandatory)][object]$Action,
        [Parameter(Mandatory)][string]$OwnerActionMenuId,
        [Parameter(Mandatory)][ValidateSet('Open', 'Replace')][string]$Mode
    )

    $record = New-LauncherExecutionRecord -Action $Action -OwnerActionMenuId $OwnerActionMenuId -Sequence $Context.NextSequence
    $Context.NextSequence++
    Add-LauncherLogsRecord -Register $Context.Logs -Record $record
    $banner = $Context.Banner
    $scriptsRoot = $Context.ScriptsRoot
    $repositoryRoot = $Context.RepositoryRoot
    # GetNewClosure binds the runner to a new dynamic module that sees only the global scope, while menu.ps1 loads these functions in a script scope below it: the runner carries the ones it calls as variables.
    $invokeExecution = ${function:Invoke-LauncherExecution}
    $toExecutionView = ${function:ConvertTo-LauncherExecutionView}
    return [pscustomobject]@{
        Kind = 'Execute'
        Mode = $Mode
        View = ConvertTo-LauncherExecutionView -Record $record -Banner $banner
        Runner = {
            param([scriptblock]$Paint)
            $paintBanner = $banner
            $paintView = $toExecutionView
            $publish = { param($current) & $Paint (& $paintView -Record $current -Banner $paintBanner) }.GetNewClosure()
            $final = & $invokeExecution -Record $record -ScriptsRoot $scriptsRoot -RepositoryRoot $repositoryRoot -Publish $publish
            return & $toExecutionView -Record $final -Banner $banner
        }.GetNewClosure()
    }
}

function Resolve-LauncherIntent {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][object]$Request,
        [Parameter(Mandatory)][object]$SourceView,
        [Parameter(Mandatory)][PSTypeName('DeckleScripts.Launcher.Context')][object]$Context
    )

    if ($Request.IntentKind -eq 'Command' -and $Request.TargetId -eq 'command.quit') {
        return [pscustomobject]@{ Kind = 'Exit' }
    }

    if ($Request.IntentKind -eq 'Access') {
        $accessId = [string]$Request.Payload.AccessId
        if ($accessId -eq 'logs') {
            $sequenceProperty = $Request.Payload.PSObject.Properties['Sequence']
            if ($null -eq $sequenceProperty) {
                return [pscustomobject]@{
                    Kind = 'OpenView'
                    View = ConvertTo-LauncherLogsView -Register $Context.Logs -Banner $Context.Banner -OwnerActionMenuId $SourceView.ViewId
                }
            }
            $record = Get-LauncherLogsRecord -Register $Context.Logs -Sequence ([int]$sequenceProperty.Value)
            return [pscustomobject]@{
                Kind = 'OpenView'
                View = ConvertTo-LauncherExecutionView -Record $record -Banner $Context.Banner -OwnerActionMenuId $SourceView.OwnerActionMenuId
            }
        }
        $level = Resolve-LauncherDiscoveredAccess -Catalog $Context.Catalog -AccessId $accessId
        if ($null -eq $level) { throw "Unknown Access '$accessId'." }
        return [pscustomobject]@{
            Kind = 'OpenView'
            View = ConvertTo-LauncherDiscoveredView -Level $level -Banner $Context.Banner
        }
    }

    if ($Request.IntentKind -eq 'Action') {
        if ($SourceView.Kind -eq 'ActionMenu') {
            if ($Request.Payload.Confirmation) {
                return [pscustomobject]@{
                    Kind = 'OpenView'
                    View = New-LauncherConfirmationView -Action $Request.Payload -Banner $Context.Banner -OwnerActionMenuId $SourceView.ViewId
                }
            }
            return New-LauncherExecuteDecision -Context $Context -Action $Request.Payload -OwnerActionMenuId $SourceView.ViewId -Mode Open
        }
        if (Test-LauncherConfirmationView -View $SourceView) {
            return New-LauncherExecuteDecision -Context $Context -Action $Request.Payload -OwnerActionMenuId $SourceView.OwnerActionMenuId -Mode Replace
        }
    }

    return [pscustomobject]@{ Kind = 'Stay' }
}
