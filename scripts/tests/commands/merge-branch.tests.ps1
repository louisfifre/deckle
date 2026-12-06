$ErrorActionPreference = 'Stop'
$ScriptsDir = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$Script = Join-Path $ScriptsDir 'merge-branch.ps1'
Import-Module (Join-Path $ScriptsDir 'lib\merge-gate.psm1') -Force

function Assert-True([bool]$Condition, [string]$Case) {
    if (-not $Condition) { throw "${Case}: condition was false" }
}

$root = Join-Path ([IO.Path]::GetTempPath()) "deckle-merge-gate-$([guid]::NewGuid())"
# The fixture repositories read neither the machine's global nor its system git
# configuration, whose hooks may refuse a commit by another author.
$savedEnv = @{}
foreach ($pair in @{ GIT_CONFIG_GLOBAL = 'NUL'; GIT_CONFIG_NOSYSTEM = '1'; GIT_AUTHOR_NAME = 'Someone'; GIT_AUTHOR_EMAIL = 'someone@example.com';
        GIT_COMMITTER_NAME = 'Someone'; GIT_COMMITTER_EMAIL = 'someone@example.com' }.GetEnumerator()) {
    $savedEnv[$pair.Key] = [Environment]::GetEnvironmentVariable($pair.Key)
    [Environment]::SetEnvironmentVariable($pair.Key, $pair.Value)
}
try {
    # --- Which apps a change reaches ----------------------------------------
    # A small src/ tree: Core under every app, Views under Folders only, and a
    # Lone project no app references.
    $repo = Join-Path $root 'apps'
    function New-Project([string]$Name, [string[]]$References = @()) {
        $dir = Join-Path $repo "src\$Name"
        New-Item -ItemType Directory -Force -Path $dir | Out-Null
        $items = ($References | ForEach-Object { "    <ProjectReference Include=`"..\$_\$_.csproj`" />" }) -join "`n"
        Set-Content -LiteralPath (Join-Path $dir "$Name.csproj") -Value "<Project>`n  <ItemGroup>`n$items`n  </ItemGroup>`n</Project>"
    }
    New-Project 'Deckle.Core'
    New-Project 'Deckle.Folders.Views' @('Deckle.Core')
    New-Project 'Deckle.Lone'
    New-Project 'Deckle.App' @('Deckle.Core')
    New-Project 'Deckle.Folders.App' @('Deckle.Folders.Views')
    New-Project 'Deckle.Mail.App' @('Deckle.Core')
    New-Project 'Deckle.Movies.App' @('Deckle.Core')
    New-Project 'Deckle.Projects.App' @('Deckle.Core')
    New-Project 'Deckle.Browser.App' @('Deckle.Core')

    $apps = @(Get-GateTouchedApps -RepoRoot $repo -ChangedPaths @('src/Deckle.Folders.Views/Groups.cs'))
    Assert-True ($apps.Count -eq 1 -and $apps[0].App -eq 'folders') 'a views project reaches the one app that references it, through a project between'
    Assert-True ($apps[0].Because -eq 'src/Deckle.Folders.Views/Groups.cs') 'the app names the path that reached it'

    $apps = @(Get-GateTouchedApps -RepoRoot $repo -ChangedPaths @('src\Deckle.Core\Clock.cs'))
    Assert-True (($apps.App -join ',') -eq 'deckle,folders,mail,movies,projects,browser') 'a project under every app reaches all six, read with either slash'

    $apps = @(Get-GateTouchedApps -RepoRoot $repo -ChangedPaths @('src/Deckle.Lone/Thing.cs'))
    Assert-True (($apps.App -join ',') -eq 'deckle') 'a project no app references reaches the published Deckle'

    $apps = @(Get-GateTouchedApps -RepoRoot $repo -ChangedPaths @('Directory.Packages.props'))
    Assert-True ($apps.Count -eq 6) 'a build file at the root reaches all six apps'

    # The Rust crates Movies builds through cargo have no ProjectReference: a path under them still reaches Movies.
    foreach ($crate in 'native/deckle-playback-ffi/src/lib.rs', 'native/deckle-playback/src/matroska.rs') {
        $apps = @(Get-GateTouchedApps -RepoRoot $repo -ChangedPaths @($crate))
        Assert-True (($apps.App -join ',') -eq 'movies' -and $apps[0].Because -eq $crate) "$crate reaches movies alone"
    }

    $apps = @(Get-GateTouchedApps -RepoRoot $repo -ChangedPaths @('scripts/self-check.ps1', 'tests/Deckle.Core.Tests/ClockTests.cs', 'AGENTS.md'))
    Assert-True ($apps.Count -eq 0) 'scripts, tests and docs reach no app'

    $apps = @(Get-GateTouchedApps -RepoRoot $repo -ChangedPaths @('src/Deckle.Folders.Views/A.cs', 'src/Deckle.Core/B.cs'))
    Assert-True ((($apps | Where-Object App -eq 'folders').Because) -eq 'src/Deckle.Folders.Views/A.cs') 'an app keeps the first path that reached it'

    # --- Which Rust crates a change reaches ----------------------------------
    # A core with no dependency, a door that depends on it by path, a crate
    # apart, and a C++ project that is no crate.
    function New-Crate([string]$Name, [string]$Dependencies = '') {
        $dir = Join-Path $repo "native\$Name"
        New-Item -ItemType Directory -Force -Path $dir | Out-Null
        Set-Content -LiteralPath (Join-Path $dir 'Cargo.toml') -Value "[package]`nname = `"$Name`"`n`n[dependencies]`n$Dependencies"
    }
    New-Crate 'core'
    New-Crate 'door' 'core = { path = "../core" }'
    New-Crate 'apart'
    New-Item -ItemType Directory -Force -Path (Join-Path $repo 'native\Shell.Native') | Out-Null

    $crates = @(Get-GateTouchedCrates -RepoRoot $repo -ChangedPaths @('native/core/src/lib.rs'))
    Assert-True (($crates.Crate -join ',') -eq 'core,door') 'a change in a crate reaches the crates that depend on it by path'
    Assert-True (@($crates | Where-Object Because -ne 'native/core/src/lib.rs').Count -eq 0) 'a crate reached through a dependency names the path that reached it'

    $crates = @(Get-GateTouchedCrates -RepoRoot $repo -ChangedPaths @('native\door\src\lib.rs'))
    Assert-True (($crates.Crate -join ',') -eq 'door') 'a change in the door does not reach the core it depends on, read with either slash'

    $crates = @(Get-GateTouchedCrates -RepoRoot $repo -ChangedPaths @('src/Deckle.Core/Clock.cs', 'native/Shell.Native/engine.cpp', 'scripts/merge-branch.ps1'))
    Assert-True ($crates.Count -eq 0) 'a branch that changes no crate reaches none, so the gate runs no cargo'

    # --- How a crate's cargo test went ---------------------------------------
    # Fake cargo executables stand in for the toolchain: each prints what cargo
    # test prints and exits as cargo would.
    $bin = Join-Path $root 'bin'
    New-Item -ItemType Directory -Force -Path $bin | Out-Null
    $greenCargo = Join-Path $bin 'cargo-green.cmd'
    Set-Content -LiteralPath $greenCargo -Value "@echo off`r`necho test reads_a_header ... ok`r`necho test result: ok. 3 passed; 0 failed; 1 ignored; 0 measured; 0 filtered out`r`necho test result: ok. 2 passed; 0 failed; 0 ignored; 0 measured; 0 filtered out`r`nexit /b 0"
    $redCargo = Join-Path $bin 'cargo-red.cmd'
    Set-Content -LiteralPath $redCargo -Value "@echo off`r`necho test reads_a_header ... ok`r`necho test matroska::reads_a_cluster ... FAILED`r`necho test result: FAILED. 1 passed; 1 failed; 0 ignored; 0 measured; 0 filtered out`r`nexit /b 101"
    $crate = [pscustomobject]@{ Crate = 'core'; Because = 'native/core/src/lib.rs' }

    $result = Invoke-GateCrateTests -RepoRoot $repo -Crate $crate -Cargo $greenCargo -Log (Join-Path $root 'green.log')
    Assert-True ($result.State -eq 'green' -and $result.Ran -and $result.Failed.Count -eq 0) 'a crate whose tests pass is green'
    Assert-True ($result.Proof -match '^cargo test, 5 passed, 1 ignored, 0 failed') 'the proof adds up every test binary cargo ran'
    Assert-True ($result.Check -eq 'Rust tests of core (reached by native/core/src/lib.rs)') 'the row names the crate and the path that reached it'
    Assert-True (@(Format-GateTable -Rows @($result))[2] -match '^\| Rust tests of core .* \| green \|$') 'the result is a line of the gate table'

    $result = Invoke-GateCrateTests -RepoRoot $repo -Crate $crate -Cargo $redCargo -Log (Join-Path $root 'red.log')
    Assert-True ($result.State -eq 'red' -and $result.Ran) 'a red Rust test makes the crate red, which refuses the merge'
    Assert-True (($result.Failed -join ',') -eq 'matroska::reads_a_cluster') 'a red crate names the test that failed, for the instability record'

    $result = Invoke-GateCrateTests -RepoRoot $repo -Crate $crate -Cargo $null -Log (Join-Path $root 'none.log')
    Assert-True ($result.State -eq 'red' -and $result.Proof -match 'cargo was not found') 'a missing cargo makes the crate red and says what is missing, never a skip'
    Assert-True (-not $result.Ran -and $result.Failed.Count -eq 0) 'a missing cargo is no test result, so it cannot make a test look unstable'

    # --- Unstable checks -----------------------------------------------------
    $redRun = [pscustomobject]@{ tree = 't1'; ran = @('tests'); failed = @('tests: Suite.Flaky') }
    $greenRun = [pscustomobject]@{ tree = 't1'; ran = @('tests', 'scripts', 'self-check projects'); failed = @() }
    $unstable = @(Get-GateUnstableChecks -Tree 't1' -History @($redRun) -Current $greenRun)
    Assert-True (($unstable -join ',') -eq 'tests: Suite.Flaky') 'a test red before and green now on the same tree is unstable'

    $unstable = @(Get-GateUnstableChecks -Tree 't1' -History @($greenRun) -Current $redRun)
    Assert-True (($unstable -join ',') -eq 'tests: Suite.Flaky') 'a test green before and red now on the same tree is unstable'

    $unstable = @(Get-GateUnstableChecks -Tree 't1' -History @($redRun) -Current $redRun)
    Assert-True ($unstable.Count -eq 0) 'a test red twice is red, not unstable'

    $otherTree = [pscustomobject]@{ tree = 't0'; ran = @('tests'); failed = @('tests: Suite.Flaky') }
    $unstable = @(Get-GateUnstableChecks -Tree 't1' -History @($otherTree) -Current $greenRun)
    Assert-True ($unstable.Count -eq 0) 'a red on another tree is history, not instability: the tree changed'

    $stoppedEarly = [pscustomobject]@{ tree = 't1'; ran = @('tests'); failed = @('tests: Suite.A') }
    $reachedFurther = [pscustomobject]@{ tree = 't1'; ran = @('tests', 'self-check projects'); failed = @('tests: Suite.A', 'self-check projects: the walk') }
    $unstable = @(Get-GateUnstableChecks -Tree 't1' -History @($stoppedEarly) -Current $reachedFurther)
    Assert-True ($unstable.Count -eq 0) 'a step a run never reached counts as neither passed nor failed there'

    # --- A self-check that saw nothing ----------------------------------------
    Assert-True ((Get-GateSelfCheckState -ExitCode 0 -Log @('self-check: passed')) -eq 'green') 'a passed self-check is green'
    Assert-True ((Get-GateSelfCheckState -ExitCode 1 -Log @('FAILED: movies: did not load', 'self-check: FAILED')) -eq 'red') 'a failed self-check is red'
    $blank = @('FAILED: movies/library: the system''s capture is one colour (#FFFFFF) on 100.00 % of its interior, a value that cannot be true', 'report: x', 'self-check: VOID', '')
    Assert-True ((Get-GateSelfCheckState -ExitCode 1 -Log $blank) -eq 'not measured') 'a self-check whose captures were blank is not measured, not red'
    Assert-True ((Get-GateSelfCheckState -ExitCode -1073741571 -Log @('self-check: VOID')) -eq 'red') 'a crash is red whatever the log says'
    Assert-True ((Get-GateSelfCheckState -ExitCode 1 -Log @('self-check: VOID', 'self-check: FAILED')) -eq 'red') 'only the last line of the run gives its verdict'
    Assert-True ((Get-GateSelfCheckState -ExitCode 1) -eq 'red') 'a run with no log is red'
    # 2026-12-06: the app crashed with 0xC0000602 before its first capture, the lock screen up.
    Assert-True ((Get-GateSelfCheckState -ExitCode -1073740286 -Log @('self-check: FAILED') -DesktopHidden) -eq 'not measured') 'a self-check that fails while the session is locked is not measured, not red'
    Assert-True ((Get-GateSelfCheckState -ExitCode 0 -DesktopHidden) -eq 'green') 'a self-check that passes while the session is locked is still green'

    # A not-measured self-check leaves the record as a step never reached: the
    # 15:49 run of 2026-11-30 (screen off) beside a green run of the same tree.
    $screenOff = [pscustomobject]@{ tree = 't1'; ran = @('tests'); failed = @() }
    $screenOn = [pscustomobject]@{ tree = 't1'; ran = @('tests', 'self-check movies'); failed = @() }
    $unstable = @(Get-GateUnstableChecks -Tree 't1' -History @($screenOff) -Current $screenOn)
    Assert-True ($unstable.Count -eq 0) 'a self-check not measured once and green once on the same tree is not unstable'

    # --- The table -----------------------------------------------------------
    $table = @(Format-GateTable -Rows @(
            [pscustomobject]@{ Check = 'Build'; Proof = '12 s'; State = 'green' },
            [pscustomobject]@{ Check = 'Tests'; Proof = 'a | b'; State = 'red' },
            [pscustomobject]@{ Check = 'Self-check'; Proof = 'not run'; State = 'never seen' },
            [pscustomobject]@{ Check = 'Self-check of movies'; Proof = 'blank'; State = 'not measured' }))
    Assert-True ($table[0] -eq '| Check | How it was checked | State |') 'the table has its three columns'
    Assert-True ($table.Count -eq 6 -and $table[4] -eq '| Self-check | not run | never seen |' -and $table[5] -eq '| Self-check of movies | blank | not measured |') 'one line per check, after the header'
    Assert-True ($table[3] -eq '| Tests | a / b | red |') 'a pipe in a proof does not break the table'
    $threw = $false
    try { Format-GateTable -Rows @([pscustomobject]@{ Check = 'x'; Proof = 'y'; State = 'flaky' }) | Out-Null } catch { $threw = $true }
    Assert-True $threw 'a state other than green, red, not measured or never seen is refused'

    # --- Refusals before anything is built -----------------------------------
    # A repository with origin, its main checkout and a branch in a worktree of
    # its own, the scripts copied in: every refusal below happens before a build.
    $origin = Join-Path $root 'origin.git'
    $main = Join-Path $root 'main'
    $work = Join-Path $root 'work'
    & git init --quiet --bare --initial-branch=main $origin
    & git clone --quiet $origin $main 2>$null
    & git -C $main checkout --quiet -b main 2>$null
    New-Item -ItemType Directory -Force -Path (Join-Path $main 'scripts\lib') | Out-Null
    Copy-Item -LiteralPath $Script -Destination (Join-Path $main 'scripts')
    Copy-Item -LiteralPath (Join-Path $ScriptsDir 'lib\merge-gate.psm1') -Destination (Join-Path $main 'scripts\lib')
    & git -C $main add -A
    & git -C $main commit --quiet -m 'start'
    & git -C $main push --quiet origin main 2>$null
    & git -C $main worktree add --quiet -b feat/thing $work 2>$null
    $gate = Join-Path $work 'scripts\merge-branch.ps1'
    function Invoke-Gate([string[]]$Arguments) {
        $text = @(& pwsh -NoProfile -File $gate @Arguments 2>&1 6>&1) -join "`n"
        return [pscustomobject]@{ ExitCode = $LASTEXITCODE; Text = $text }
    }

    $result = Invoke-Gate @('-Target', $main, '-NoMerge')
    Assert-True ($result.ExitCode -eq 2 -and $result.Text -match 'main is where branches land') 'main itself is not a branch to merge'

    $result = Invoke-Gate @('-MainCheckout', $main)
    Assert-True ($result.ExitCode -eq 2 -and $result.Text -match '-Summary') 'a merge without its summary is refused before any build'

    Set-Content -LiteralPath (Join-Path $work 'note.txt') -Value 'draft'
    $result = Invoke-Gate @('-NoMerge')
    Assert-True ($result.ExitCode -eq 2 -and $result.Text -match 'uncommitted') 'a worktree with uncommitted changes is refused: the gate judges a commit'
    & git -C $work add -A
    & git -C $work commit --quiet -m 'work'

    # origin's main moves on: the branch no longer holds it.
    Set-Content -LiteralPath (Join-Path $main 'other.txt') -Value 'other'
    & git -C $main add -A
    & git -C $main commit --quiet -m 'other'
    & git -C $main push --quiet origin main 2>$null
    $result = Invoke-Gate @('-MainCheckout', $main, '-Summary', 'a thing')
    Assert-True ($result.ExitCode -eq 2 -and $result.Text -match 'does not contain origin/main') 'a branch that misses origin''s main is refused before any build'
    Assert-True ($result.Text -notmatch 'building') 'the refusal comes before the build'

    $result = Invoke-Gate @('-Branch', 'feat/none', '-NoMerge')
    Assert-True ($result.ExitCode -eq 2 -and $result.Text -match 'No worktree holds feat/none') 'a branch no worktree holds is refused'

    Write-Host 'merge-branch.tests.ps1: PASS' -ForegroundColor Green
}
finally {
    foreach ($key in $savedEnv.Keys) { [Environment]::SetEnvironmentVariable($key, $savedEnv[$key]) }
    if (Test-Path -LiteralPath $root) {
        & git -C (Join-Path $root 'main') worktree remove --force (Join-Path $root 'work') 2>$null
        Remove-Item -LiteralPath $root -Recurse -Force -ErrorAction SilentlyContinue
    }
}
