$script:GateApps = [ordered]@{
    deckle   = 'Deckle.App'
    folders  = 'Deckle.Folders.App'
    mail     = 'Deckle.Mail.App'
    movies   = 'Deckle.Movies.App'
    projects = 'Deckle.Projects.App'
    browser  = 'Deckle.Browser.App'
}

function Get-GateProjectClosure {
    param([Parameter(Mandatory)][string]$RepoRoot, [Parameter(Mandatory)][string]$Project)

    $seen = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    $queue = [System.Collections.Generic.Queue[string]]::new()
    $queue.Enqueue((Join-Path $RepoRoot "src\$Project\$Project.csproj"))
    while ($queue.Count -gt 0) {
        $path = [IO.Path]::GetFullPath($queue.Dequeue())
        $name = [IO.Path]::GetFileNameWithoutExtension($path)
        if (-not $seen.Add($name) -or -not (Test-Path -LiteralPath $path)) { continue }
        $text = Get-Content -Raw -LiteralPath $path
        foreach ($match in [regex]::Matches($text, '<ProjectReference\s+Include="([^"]+)"')) {
            $queue.Enqueue((Join-Path (Split-Path -Parent $path) $match.Groups[1].Value))
        }
    }
    return $seen
}

function Get-GateTouchedApps {
    param([Parameter(Mandatory)][string]$RepoRoot, [string[]]$ChangedPaths = @())

    $closures = [ordered]@{}
    foreach ($app in $script:GateApps.Keys) {
        $closures[$app] = Get-GateProjectClosure -RepoRoot $RepoRoot -Project $script:GateApps[$app]
    }
    $touched = [ordered]@{}
    foreach ($raw in $ChangedPaths) {
        $path = $raw -replace '\\', '/'
        $reached = @()
        if ($path -match '^(src/)?[^/]+\.(props|targets)$' -or $path -match '^(global\.json|nuget\.config)$') {
            $reached = @($script:GateApps.Keys)
        }
        elseif ($path -match '^native/deckle-playback(-ffi)?/') {
            $reached = @('movies')
        }
        elseif ($path -match '^src/([^/]+)/') {
            $project = $Matches[1]
            $reached = @($closures.Keys | Where-Object { $closures[$_].Contains($project) })
            if ($reached.Count -eq 0) { $reached = @('deckle') }
        }
        foreach ($app in $reached) {
            if (-not $touched.Contains($app)) { $touched[$app] = $path }
        }
    }
    return @($script:GateApps.Keys | Where-Object { $touched.Contains($_) } | ForEach-Object {
            [pscustomobject]@{ App = $_; Because = $touched[$_] }
        })
}

function Get-GateTouchedCrates {
    param([Parameter(Mandatory)][string]$RepoRoot, [string[]]$ChangedPaths = @())

    $native = Join-Path $RepoRoot 'native'
    $dependencies = [ordered]@{}
    foreach ($dir in @(Get-ChildItem -LiteralPath $native -Directory -ErrorAction SilentlyContinue | Sort-Object Name)) {
        $manifest = Join-Path $dir.FullName 'Cargo.toml'
        if (-not (Test-Path -LiteralPath $manifest)) { continue }
        $dependencies[$dir.Name] = @([regex]::Matches((Get-Content -Raw -LiteralPath $manifest), 'path\s*=\s*"([^"]+)"') | ForEach-Object {
                Split-Path -Leaf ([IO.Path]::GetFullPath((Join-Path $dir.FullName $_.Groups[1].Value)))
            })
    }
    $touched = [ordered]@{}
    foreach ($raw in $ChangedPaths) {
        $path = $raw -replace '\\', '/'
        if ($path -match '^native/([^/]+)/' -and $dependencies.Contains($Matches[1]) -and -not $touched.Contains($Matches[1])) {
            $touched[$Matches[1]] = $path
        }
    }
    do {
        $grew = $false
        foreach ($crate in $dependencies.Keys) {
            if ($touched.Contains($crate)) { continue }
            $reachedBy = @($dependencies[$crate] | Where-Object { $touched.Contains($_) } | Select-Object -First 1)
            if ($reachedBy.Count -gt 0) { $touched[$crate] = $touched[$reachedBy[0]]; $grew = $true }
        }
    } while ($grew)
    return @($dependencies.Keys | Where-Object { $touched.Contains($_) } | ForEach-Object {
            [pscustomobject]@{ Crate = $_; Because = $touched[$_] }
        })
}

function Invoke-GateCrateTests {
    param(
        [Parameter(Mandatory)][string]$RepoRoot,
        [Parameter(Mandatory)][object]$Crate,
        [string]$Cargo,
        [Parameter(Mandatory)][string]$Log
    )

    $check = "Rust tests of $($Crate.Crate) (reached by $($Crate.Because))"
    if (-not $Cargo) {
        $why = 'cargo was not found on PATH: the Rust tests need the Rust toolchain (rust-gnu, through Scoop)'
        return [pscustomobject]@{ Check = $check; Proof = $why; State = 'red'; Ran = $false; Failed = @(); Details = @("  $why") }
    }
    $started = Get-Date
    $manifest = Join-Path $RepoRoot "native\$($Crate.Crate)\Cargo.toml"
    & $Cargo test --color never --manifest-path $manifest *> $Log
    $code = $LASTEXITCODE
    $lines = @(Get-Content -LiteralPath $Log -ErrorAction SilentlyContinue)
    $passed = 0; $failedCount = 0; $ignored = 0
    foreach ($m in @($lines | Select-String -Pattern 'test result: \w+\. (\d+) passed; (\d+) failed; (\d+) ignored')) {
        $passed += [int]$m.Matches[0].Groups[1].Value
        $failedCount += [int]$m.Matches[0].Groups[2].Value
        $ignored += [int]$m.Matches[0].Groups[3].Value
    }
    $failed = @($lines | Select-String -Pattern '^test (\S+) \.\.\. FAILED' | ForEach-Object { $_.Matches[0].Groups[1].Value } | Select-Object -Unique)
    $proof = "cargo test, $passed passed, $ignored ignored, $failedCount failed, $([int]((Get-Date) - $started).TotalSeconds) s"
    if ($code -eq 0 -and $failedCount -eq 0) {
        return [pscustomobject]@{ Check = $check; Proof = $proof; State = 'green'; Ran = $true; Failed = @(); Details = @() }
    }
    $details = @($failed | ForEach-Object { "  FAIL $($Crate.Crate): $_" })
    if ($failed.Count -eq 0) {
        $failed = @('the test run')
        $details = @($lines | Where-Object { $_ -match '^error' } | Select-Object -First 5 | ForEach-Object { "  $($_.Trim())" })
    }
    return [pscustomobject]@{ Check = $check; Proof = "$proof, log $Log"; State = 'red'; Ran = $true; Failed = $failed; Details = $details }
}

function Get-GateSelfCheckState {
    param([Parameter(Mandatory)][int]$ExitCode, [string[]]$Log = @(), [switch]$DesktopHidden)

    if ($ExitCode -eq 0) { return 'green' }
    if ($DesktopHidden) { return 'not measured' }
    $last = @($Log | Where-Object { $_.Trim() } | Select-Object -Last 1)
    if ($ExitCode -eq 1 -and $last.Count -eq 1 -and $last[0].Trim() -eq 'self-check: VOID') { return 'not measured' }
    return 'red'
}

function Test-GateDesktopHidden {
    $session = (Get-Process -Id $PID).SessionId
    if ($session -eq 0) { return $true }
    return @(Get-Process -Name LogonUI -ErrorAction SilentlyContinue | Where-Object { $_.SessionId -eq $session }).Count -gt 0
}

function Get-GateUnstableChecks {
    param(
        [Parameter(Mandatory)][string]$Tree,
        [object[]]$History = @(),
        [Parameter(Mandatory)][object]$Current
    )

    $runs = @(@($History | Where-Object { $_ -and $_.tree -eq $Tree }) + $Current)
    $unstable = [System.Collections.Generic.List[string]]::new()
    $names = @($runs | ForEach-Object { @($_.failed) } | Where-Object { $_ } | Sort-Object -Unique)
    foreach ($name in $names) {
        $step = ($name -split ': ', 2)[0]
        $passedSomewhere = @($runs | Where-Object { @($_.ran) -contains $step -and @($_.failed) -notcontains $name }).Count -gt 0
        if ($passedSomewhere) { $unstable.Add($name) }
    }
    return @($unstable)
}

function Format-GateTable {
    param([Parameter(Mandatory)][object[]]$Rows)

    $lines = [System.Collections.Generic.List[string]]::new()
    $lines.Add('| Check | How it was checked | State |')
    $lines.Add('| --- | --- | --- |')
    foreach ($row in $Rows) {
        if ($row.State -notin 'green', 'red', 'not measured', 'never seen') { throw "A gate row's state is green, red, not measured or never seen, not '$($row.State)'." }
        $lines.Add("| $($row.Check) | $($row.Proof -replace '\|', '/') | $($row.State) |")
    }
    return @($lines)
}

Export-ModuleMember -Function Get-GateTouchedApps, Get-GateTouchedCrates, Invoke-GateCrateTests, Get-GateUnstableChecks, Get-GateSelfCheckState, Test-GateDesktopHidden, Format-GateTable
