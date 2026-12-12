# The decisions of the merge gate (scripts/merge-branch.ps1), kept apart from
# the runs so its tests can feed them plain values: which apps and which Rust
# crates a change reaches, how a crate's cargo test went, which checks proved
# unstable on the same tree, whether a self-check measured anything, and the
# table that ends every gate run.

# The six executables of the suite, as scripts/self-check.ps1 names them.
$script:GateApps = [ordered]@{
    deckle   = 'Deckle.App'
    folders  = 'Deckle.Folders.App'
    mail     = 'Deckle.Mail.App'
    movies   = 'Deckle.Movies.App'
    projects = 'Deckle.Projects.App'
    browser  = 'Deckle.Browser.App'
}

# The project names an app compiles in: its own and every project its
# ProjectReference items reach, followed transitively.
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

# Which apps the changed paths reach, each with the first path that reached it.
# A file under src/<Project>/ reaches every app whose closure holds <Project>;
# a project no app references reaches the published Deckle, the host that
# composes the modules. A build file at the root of the repository or of src/
# reaches all six. A Rust crate of the playback core reaches Movies alone (see
# below). Anything else (tests, scripts, docs) reaches none: the
# suites cover it, and no window changes.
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
            # Deckle.Movies builds these crates through cargo, not through a
            # ProjectReference: the closure above cannot see them.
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

# Which Rust crates the changed paths reach, each with the first path that
# reached it. A crate is a folder of native/ that holds a Cargo.toml; a path
# under it reaches that crate and, through the `path` dependencies the
# manifests declare, every crate that depends on it, so a change in the core
# also runs the tests of the C door built on it.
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

# Runs `cargo test` on one crate and says how it went: the table row, whether
# a test result exists (Ran), the tests that failed, and the lines that explain
# a red. Cargo is passed in, so that its absence is a red the gate states,
# never a skip; a missing tool is not a test result, so that run counts as
# neither passed nor failed for the instability record.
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
    # A crate that does not compile names no test: it is named by its run.
    if ($failed.Count -eq 0) {
        $failed = @('the test run')
        $details = @($lines | Where-Object { $_ -match '^error' } | Select-Object -First 5 | ForEach-Object { "  $($_.Trim())" })
    }
    return [pscustomobject]@{ Check = $check; Proof = "$proof, log $Log"; State = 'red'; Ran = $true; Failed = $failed; Details = $details }
}

# What a self-check run says, from its exit code and its log: green, red, or
# not measured. self-check.ps1 ends a run whose system captures are one colour
# with the line "self-check: VOID" (exit 1): the app could not see its windows,
# as when the screen is off or the session is locked (2026-11-30, 15:43 to
# 17:16, every capture plain white). Such a run says nothing of the code, so it
# is neither red nor green: it must not count in the stability record, and it
# still refuses the merge, since nothing was seen.
# A locked session can do worse than blank captures: on 2026-12-06 the app
# crashed with 0xC0000602 before its first capture, with the lock screen up
# (LogonUI running, no foreground window), and an old build of main crashed the
# same way. A run that fails while the session is locked is therefore not
# measured either, whatever its exit code.
function Get-GateSelfCheckState {
    param([Parameter(Mandatory)][int]$ExitCode, [string[]]$Log = @(), [switch]$DesktopHidden)

    if ($ExitCode -eq 0) { return 'green' }
    if ($DesktopHidden) { return 'not measured' }
    $last = @($Log | Where-Object { $_.Trim() } | Select-Object -Last 1)
    if ($ExitCode -eq 1 -and $last.Count -eq 1 -and $last[0].Trim() -eq 'self-check: VOID') { return 'not measured' }
    return 'red'
}

# Whether the app the gate starts cannot show a window a person would see:
# the session this process runs in shows the lock screen (LogonUI runs in it
# only while it is locked), or it is session 0, the services' session, which
# has no desktop at all (an agent started through a service lands there).
function Test-GateDesktopHidden {
    $session = (Get-Process -Id $PID).SessionId
    if ($session -eq 0) { return $true }
    return @(Get-Process -Name LogonUI -ErrorAction SilentlyContinue | Where-Object { $_.SessionId -eq $session }).Count -gt 0
}

# The checks that proved unstable on this tree: a check is unstable when it
# failed in one run of the tree and passed in another. A run records the steps
# it reached (Ran) and the checks that failed (Failed, each "<step>: <name>"),
# so a step a run never reached counts as neither passed nor failed there.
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

# The table that ends a gate run, in Markdown so an agent pastes it as is into
# its report. Each row is a check with its proof and one of three states:
# green, red, not measured, never seen.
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
