# build-locked.ps1 - Run one dotnet build or test under the machine-wide Deckle build lock.

[CmdletBinding(PositionalBinding = $false)]
param(
    [Parameter(Mandatory)]
    [string]$Project,
    [switch]$Test,
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Debug',
    [Parameter(ValueFromRemainingArguments)]
    [string[]]$DotnetArgs
)

$ErrorActionPreference = 'Stop'

$resolved = Resolve-Path -LiteralPath $Project
$verb = if ($Test) { 'test' } else { 'build' }
$arguments = @($verb, "$resolved", '-c', $Configuration, '-p:Platform=x64', '/m:4') + @($DotnetArgs)

$slotNames = 'Global\Deckle.Build', 'Global\Deckle.Build.2', 'Global\Deckle.Build.3'
$slots = [System.Threading.Mutex[]]@($slotNames | ForEach-Object { [System.Threading.Mutex]::new($false, $_) })
$held = [System.Threading.WaitHandle]::WaitTimeout
try {
    while ($held -eq [System.Threading.WaitHandle]::WaitTimeout) {
        try {
            $held = [System.Threading.WaitHandle]::WaitAny($slots, [TimeSpan]::FromSeconds(30))
        } catch [System.Threading.AbandonedMutexException] {
            $abandoned = $_.Exception
            if ($abandoned -isnot [System.Threading.AbandonedMutexException]) { $abandoned = $abandoned.InnerException }
            $held = $abandoned.MutexIndex
        }
        if ($held -eq [System.Threading.WaitHandle]::WaitTimeout) {
            Write-Host "build-locked: $($slots.Count) dotnet builds are running, waiting..." -ForegroundColor DarkGray
        }
    }

    Write-Host "build-locked: slot $($held + 1)/$($slots.Count), dotnet $($arguments -join ' ')" -ForegroundColor DarkGray
    & dotnet @arguments
    exit $LASTEXITCODE
} finally {
    if ($held -ne [System.Threading.WaitHandle]::WaitTimeout) { $slots[$held].ReleaseMutex() }
    foreach ($slot in $slots) { $slot.Dispose() }
}
