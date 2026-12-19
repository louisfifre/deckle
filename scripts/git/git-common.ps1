# Steps shared by the scripts of the git pack, dot-sourced by each of them.

function Get-TargetRoot {
    [CmdletBinding()]
    param(
        [string]$Target,
        [Parameter(Mandatory)][string]$FallbackPath
    )

    $from = $FallbackPath
    if ($Target) {
        # Resolved here because git -C reads the process directory, which can differ from the PowerShell location a relative -Target refers to.
        if (-not (Test-Path -LiteralPath $Target -PathType Container)) {
            throw "Target not found: $Target"
        }
        $from = (Resolve-Path -LiteralPath $Target).Path
    }
    $lines = @(& git -C $from rev-parse --show-toplevel 2>&1 | ForEach-Object { [string]$_ })
    if ($LASTEXITCODE -ne 0) {
        throw "'$from' is not inside a git repository. Pass -Target with the root of one. git said: $($lines -join ' ')"
    }
    return $lines[0].Trim()
}

function Invoke-Git {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$Root,
        [Parameter(Mandatory)][string[]]$Arguments,
        [Parameter(Mandatory)][string]$Failure
    )

    $lines = @(& git -C $Root @Arguments 2>&1 | ForEach-Object { [string]$_ })
    if ($LASTEXITCODE -ne 0) {
        $detail = if ($lines.Count -gt 0) { " git said: $($lines -join ' ')" } else { '' }
        throw "$Failure$detail"
    }
    return $lines
}

function Test-GitReference {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$Root,
        [Parameter(Mandatory)][string]$Reference
    )

    & git -C $Root rev-parse --verify --quiet $Reference *> $null
    return ($LASTEXITCODE -eq 0)
}
