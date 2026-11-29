# Scripts

_Generated from the scripts' Headers by `scripts/setup/update-inventory.ps1` at each commit — do not edit by hand._

Run one with `pwsh -NoProfile -File scripts/<path> [arguments]`. An action names the arguments the menu passes; one marked danger changes or deletes something, so read its script first. When no script fits, use your own command.

## `scripts/`

- `build-locked.ps1` — Run one dotnet build or test under the machine-wide Deckle build lock. (not in the menu)
  - Parameters: -Project <string> (required), -Test, -Configuration <string>, -DotnetArgs <string[]>
- `build-run.ps1` — **Build the app.** Build Deckle for the chosen configuration (x64) and, unless told not to, launch the fresh build.
  - Actions: Build & run · Build (no run) `-NoRun` · Build & run Mail `-App mail` · Build & run Folders `-App folders` · Build & run Movies `-App movies` · Build & run Projects `-App projects` · Build & run Browser `-App browser`
  - Parameters: -App <string>, -NoRun, -Wait, -Configuration Release|Debug, -Target <string>, -NoAutoRestart, -HudZOrderSelfTest
- `build-server-watchdog.ps1` — Shut the .NET build servers down after five idle minutes. (not in the menu)
  - Parameters: -StateDir <string>, -Arm, -Run, -IdleMinutes <int>, -TickSeconds <int>
- `deploy-prod.ps1` — **Update the prod copy.** Build main in Release in a build worktree of its own, check it with the self-check, and stage it in the prod copy, the Deckle the maintainer runs every day.
  - Actions: Update prod · Roll back prod `-Rollback`
  - Parameters: -Ref <string>, -Root <string>, -Rollback, -Force, -SkipSelfCheck, -AppsRoot <string>, -StartMenu <string>, -App <string[]>
- `fetch-autocorrect-data.ps1` — Downloads the raw lexical sources for the French diacritics autocorrect into <OutputRoot>\raw\. (not in the menu)
  - Parameters: -OutputRoot <string>, -TrainMB <double>, -EvalMB <double>, -IncludeKaikki, -Force
- `inspect-context.ps1` — **Context inventory.** Inventory the repository's tracked Markdown context, grouped by loading mode, with line counts and recent additions.
  - Actions: Statistics / context
  - Parameters: -Target <string>, -RelativePath <string>, -LoadingMode <string[]>, -DocumentType <string[]>, -SkipActivity, -Json <string>, -PassThru
- `inspect-processes.ps1` — **Show running builds and Deckle instances.** Lists, read-only, the Deckle instances running on this machine with the folder each runs from, then the dotnet builds and tests in progress with their project and age, the build scripts waiting for a slot, and the .NET build servers left behind.
  - Actions: Inspect / processes
- `launch-app.ps1` — **Launch the freshest built app.** Replace the running Deckle instance with the freshest already-built executable of the chosen configuration.
  - Actions: Launch · Launch Mail `-App mail` · Launch Folders `-App folders` · Launch Movies `-App movies` · Launch Browser `-App browser`
  - Parameters: -App <string>, -Configuration Release|Debug, -Target <string>, -Wait
- `menu.ps1` — Entry of the repository's terminal menu. (not in the menu)
- `merge-branch.ps1` — **Merge a branch into main behind the merge gate.** The one way a branch enters main.
  - Actions: Merge a branch into main behind the merge gate
  - Parameters: -Branch <string>, -Target <string>, -Summary <string>, -NoMerge, -MainCheckout <string>
- `read-log.ps1` — **Read Deckle's log.** Prints the latest entries of Deckle's diagnostics log, one line each: time, level, provider and event, message.
  - Actions: Inspect / log · Inspect / trace `-Trace`
  - Parameters: -Trace, -Last <int>, -Level <string>, -SinceMinutes <int>, -Match <string>, -Payload, -DataRoot <string>
- `self-check.ps1` — **Self-check the built app.** Runs a built app of the suite once in its self-check mode and judges its report.
  - Actions: Self-check · Self-check Mail `-App mail` · Self-check Folders `-App folders` · Self-check Movies `-App movies` · Self-check Projects `-App projects` · Self-check Browser `-App browser`
  - Parameters: -App <string>, -Only <string>, -Capture <string>, -Configuration Debug|Release, -Target <string>, -TimeoutSeconds <int>, -OutputFolder <string>, -LinkModels, -KeepData, -DataRoot <string>
- `stats.ps1` — **Repository statistics.** Walk every project under src\ and build one file inventory per Deckle module, with line counts.
  - Actions: Statistics / repository
  - Parameters: -Target <string>, -WatchThreshold <int>, -TooLargeThreshold <int>, -CSharpWatchThreshold <int>, -CSharpTooLargeThreshold <int>, -ResourceWatchThreshold <int>, -ResourceTooLargeThreshold <int>, -Json <string>, -PassThru
- `update-readme-stats.ps1` — **Update the README pulse.** Regenerate the small "Development pulse" section in README.md from the local Git history.
  - Actions: README pulse / update `-Commit`
  - Parameters: -Target <string>, -ReadmePath <string>, -Commit
- `verify-branch-server.ps1` — The half of verify-branch.ps1 that runs on the verification machine. (not in the menu)
  - Parameters: -Sha <string> (required), -Branch <string>, -Root <string>, -KeepRuns <int>
- `verify-branch.ps1` — **Verify a branch on win-serv.** Sends a committed branch to the verification machine, win-serv, which builds it, runs every automatic test and answers green or red for that exact commit.
  - Actions: Verify branch
  - Parameters: -Branch <string>, -Target <string>, -Server <string>

## `scripts/bench/`

- `bench/browser-line-score.ps1` — **Score a run of the browser thin line.** Reads one run folder made by browser-line.ps1 and writes scores.json and scores.md in it, one line per rule of the table at the top of this script: D1.2 to D1.7 (timed measures from timed\d1.2.json to timed\d1.7.json; D1.2 is the worst of its gestures), D1.1 (the launch's measure, launch\d1.1.json), D3.8, D6.5 and D6.7 (gates from the checks of the real launch, launch\checks.jsonl), D2.1 to D2.3 (the interface thread's stalls over 50 ms of the probe, from the stalls.jsonl of the smoke, the walks and the timed walk, the instrument's own work set apart), the gates decided by the checks of the walks (walks\checks.jsonl: D7.7, D5.7, D5.6, D5.4, D9.7, D7.9), D3.1, D3.3, D3.6 and D3.10 (measures of the rest step, each the worst of three readings: rest\d3.1.json, rest\d3.3.json, rest\d3.6.json, rest\d3.10.json), D3.7 (a gate from the rest target's check of a suspended site's processor time and the timed target's presses on a site that plays sound, none found asleep) and D7.11 (a gate from the walks' check that nothing typed in the address field left before Enter), D9.3 (a measure from one check, blocked: the rule needs real keys), D7.2 (a gate from the unit tests, tests\tests.json), D6.3, D7.12 and D10.2 (gates from the logs of the run and the scan of the product's code), D10.4 and D10.9 (measures read in the log) and D4.1 (judged, from the judges' replies when they are given).
  - Actions: Score a run of the browser thin line
  - Parameters: -Run <string> (required), -Judges <string>
- `bench/browser-line.ps1` — **Run the thin line of the browser quality rubric.** One run of the Deckle Browser quality rubric's instrument on the built DeckleBrowser.exe of this checkout (it never builds the app): the smoke (point 20); one launch of every walk (point 30: a full self-check, whose checks.jsonl, measures.txt, captures and the app's own log decide the gates, the log rules and the measures that those walks give); the timed gestures of D1 (D1.2 to D1.7: every press of the timed target, read on the rendering clock, in one launch); the real launch of D1.1, D3.8, D6.5 and D6.7 (a seed launch on a data root of the run's own, then 20 launches of that root, each started once no process of the browser or of its engine is left from it, then a launch after its session file is damaged; the checks go to launch\checks.jsonl, the times to launch\d1.1.json); the unit tests that decide gates (the classes named in the table at the top of the script, through build-locked.ps1); the scan of the product's code for the names the walks use (point 17); and the captures and input folder of the D4.1 judges.
  - Actions: Run the thin line of the browser quality rubric
  - Parameters: -EvidenceRoot <string> (required), -Label <string>, -Configuration Release|Debug, -Steps <string[]>, -MaxRestWaitSec <int>, -RubricPath <string> (required), -ZenCaptures <string> (required)
- `bench/browser-log-scan.ps1` — **Scan the browser's product code for its timers, its frequent events and its log vocabulary.** The three code scans of the Deckle Browser quality rubric about time and the log, each a gate that holds when the scan finds nothing, the findings being its evidence: D3.9 at rest the shell does no periodic work more often than once a second.
  - Actions: Scan the browser's product code for its timers, its frequent events and its log vocabulary
  - Parameters: -Root <string>, -OutFile <string>
- `bench/browser-speed-reference.ps1` — **Measure page load speed in the reference browsers (Edge and Zen).** Loads the pages of a list, one after the other, in Microsoft Edge (Chrome DevTools Protocol) and in Zen (WebDriver BiDi), cold cache then warm cache, in rounds (round 0 is a warm-up round that is kept in the output but flagged), and appends one JSON line per load to speed.jsonl in the same shape as the rows that the Deckle self-check walk writes: the host time from the navigation command to the load event, then ttfb, fcp, dcl, load, lcp and the cosmetic sheet count read from the page itself.
  - Actions: Measure page load speed in the reference browsers (Edge and Zen)
  - Parameters: -PagesFile <string> (required), -OutputFolder <string> (required), -Browsers <string[]>, -Runs <int>, -ZenPath <string>
- `bench/browser-speed-summary.ps1` — **Summarize the navigation speed measures of Deckle Browser and its references.** Reads one or more speed.jsonl files (the rows that NavigationSpeedWalk writes for Deckle Browser in its three modes of the blocker, and that browser-speed-reference.ps1 writes for Edge and Zen), leaves out the warm-up round and the failed loads (no load event, or a document answered with an HTTP status of 400 or more: a page not found or a site's wall against robots still loads and paints, so it is not a measure of the page), then lists the loads left out by page, browser and status, and prints two tables in Markdown: for each page, browser and mode, cold and warm, the median of the first byte (ttfb), the first contentful paint (fcp), the load event (load) and the largest contentful paint (lcp), with the spread of fcp and load (25th to 75th percentile) and the number of loads (a headless Zen paints nothing, so it has no fcp nor lcp); then, for each browser and mode, the mean over the pages of those medians, and for Deckle the handler's cost on the interface thread.
  - Actions: Summarize the navigation speed measures of Deckle Browser and its references
  - Parameters: -Path <string[]> (required), -Output <string>
- `bench/browser-test-names-scan.ps1` — **Scan the browser's product code for the names its walks use.** The scan of point 17 of the Deckle Browser quality rubric: outside its walks, the product's code names no test page and no test host.
  - Actions: Scan the browser's product code for the names its walks use
  - Parameters: -Root <string>, -OutFile <string>
- `bench/browser-ui-scan.ps1` — **Scan the browser shell's code for animations and texts and icons outside their catalogues.** The scans of D2.6 and D4.8 of the Deckle Browser quality rubric, over every *.xaml and *.cs of src/Deckle.Browser.Views, src/Deckle.Browser and src/Deckle.Browser.App (this last without the walk and self-check files the scan of point 17 leaves out).
  - Actions: Scan the browser shell's code for animations and texts and icons outside their catalogues
  - Parameters: -Root <string>, -OutFile <string>
- `bench/browser-uia-client.ps1` — **Find the heading, link and button of a page in a window, as a screen reader's client would.** The UI Automation client of D9.10 of the Deckle Browser quality rubric: a process outside the browser's own, as NVDA or Narrator is.
  - Actions: Find the heading, link and button of a page in a window, as a screen reader's client would
  - Parameters: -ProcessId <int> (required), -WindowHandle <string> (required), -TimeoutSeconds <int>, -OutlineFile <string>
- `bench/perf-bench.ps1` — **Take a performance pass.** Measures the built Deckle on a separate instance with its own data root, as the self-check runs it, and writes one dated JSON file of named metrics: the time to the self-check's ready state, the first-open cost of each window, the load time of each page the self-check walks, the memory and handle count of the warm app, and a dictation take on a test audio file, phase by phase as the engine logs them (PipelineTimings).
  - Actions: Take a pass
  - Parameters: -Configuration Debug|Release, -Target <string>, -Label <string>, -OutputFolder <string>, -AudioFile <string>, -Repeat <int>, -SkipDictation, -Only <string>, -TimeoutSeconds <int>
- `bench/perf-compare.ps1` — **Compare two performance passes.** Reads two files written by perf-bench.ps1 and lists every metric with its change, flagging as a regression each one that got worse by more than the threshold.
  - Actions: Compare passes
  - Parameters: -Before <string>, -After <string>, -ThresholdPercent <double>, -Folder <string>

## `scripts/git/`

- `git/changelog.ps1` — **Update the changelog.** Generates CHANGELOG.md in the Keep a Changelog format from the Conventional Commits history, one section per published version.
  - Actions: Changelog / preview · Changelog / write `-Apply`
  - Parameters: -Target <string>, -Apply, -NotesFor <string>, -OutFile <string>, -Floor <string>
- `git/git-common.ps1` — Steps shared by the scripts of the git pack, dot-sourced by each of them. (not in the menu)
- `git/mark-release.ps1` — Mark a release. (not in the menu)
  - Parameters: -Target <string>, -Apply, -Push
- `git/record-version.ps1` — **Record a version.** Records the next version as an annotated tag vX.Y.Z on HEAD, bumping the latest version tag of the repository.
  - Actions: Record version `-Apply`
  - Parameters: -Bump patch|minor|major, -Target <string>, -Apply, -Push

## `scripts/maintenance/`

- `maintenance/apply-anytype-schema.ps1` — **Apply a schema manifest or a space plan to an Anytype space, or read a space into a plan.** With -Plan, builds a whole space from one plan file, in creation order: properties and options, types with their panel and default template, collections, queries, templates with their in-body views, type views, pages and, when asked for, objects and the sidebar.
  - Actions: Apply a schema manifest or a space plan to an Anytype space, or read a space into a plan
  - Parameters: -Space <string> (required), -Manifest <string>, -Plan <string>, -Terms <string>, -Stages <string[]>, -Check, -RecheckAfterMinutes <int>, -ReadTo <string>, -Pages <string[]>, -InviteLink <string>, -Pilot, -AcceptTimeoutMinutes <int>, -DataRoot <string>
- `maintenance/clean.ps1` — **Clean build outputs.** Removes the build output folders of every language present in the repository, each only when it passes three locks: it is a known output folder of a language the repository uses, git ignores it, and it holds no tracked file.
  - Actions: Preview / build outputs · Clean / build outputs `-Apply` (danger)
  - Parameters: -Target <string>, -Apply
- `maintenance/reset-agent-state.ps1` — **Inspect or reset local AI sessions.** Builds a cleanup plan for the local Claude Code session data of the current account, which belongs to the user and not to a repository.
  - Actions: Preview / AI sessions · Clean / AI sessions `-Apply -Confirmation 'RESET LOCAL AI SESSIONS'` (danger)
  - Parameters: -Scope <string[]>, -Apply, -Confirmation <string>
- `maintenance/stop-build-servers.ps1` — **Stop .NET build servers.** Stops the MSBuild and Roslyn build servers left behind by dotnet builds, which Task Manager lists as ".NET Host" and "VBCSCompiler".
  - Actions: Clean / .NET build servers (danger)
- `maintenance/sweep-exposables.ps1` — **Sweep exposable source values.** Text sweep of the exposables carried by the source tree.
  - Actions: Check / exposable values
  - Parameters: -RepoRoot <string>, -OutputPath <string>, -Quiet
- `maintenance/switch-anytype-backend.ps1` — **Switch the Anytype backend.** Points the Anytype backend at the version the app pins, once that version is staged under versions in the provider folder.
  - Actions: Preview / Anytype backend · Switch / Anytype backend `-Apply` (danger)
  - Parameters: -Version <string>, -Apply, -ProviderDirectory <string>
- `maintenance/validate-resources.ps1` — **Validate WinUI resources.** Read-only audit of the WinUI resource inventories.
  - Actions: Check / WinUI resources
  - Parameters: -Target <string>, -Allowlist <string>, -Json <string>, -MaxItems <int>, -FailOnFindings

## `scripts/release/`

- `release/build-anytype-backend.ps1` — **Build the Anytype backend.** Rebuilds one anytype-cli release tag from source for Windows with the tantivy-go cross-allocator free fixed, then packages it in the layout of the official asset.
  - Actions: Anytype backend / build
  - Parameters: -Version <string>, -OutDir <string>, -Force
- `release/draft-release-notes.ps1` — **Draft the public release notes.** Writes a draft of the public release notes of a version to artifacts/release-notes-<version>.md and prints its path.
  - Actions: Draft the public release notes
  - Parameters: -Version <string>, -Since <string>, -AlsoSay <string>, -Model <string>, -Target <string>, -ClaudeCommand <string>
- `release/publish-app.ps1` — **Prepare or publish the app release.** Builds the two artifacts a Deckle GitHub Release carries: the installer stub and the self-contained app ZIP with its sha256 sidecar.
  - Actions: App release / prepare · App release / publish `-Publish` (danger) · Folders release / prepare `-App folders` · Folders release / publish draft `-App folders -Publish` (danger) · Mail release / prepare `-App mail` · Mail release / publish draft `-App mail -Publish` (danger)
  - Parameters: -App <string>, -Target <string>, -OutDir <string>, -Publish, -Notes <string>

## `scripts/settings/`

- `settings/check-scripts.ps1` — **Check scripts.** Reads every script the menu could offer and reports the ones it would hide or that break the conventions: a voided, invalid or unparsable Header (PowerShell drops such a Header without any error), a -Pick parameter (the menu asks the questions), a -Target parameter that is not a string, or a file encoded with a byte order mark.
  - Actions: Scripts / check
  - Parameters: -Target <string>
- `settings/update.ps1` — **Update Deckle Scripts.** Installs or updates the launcher, its library and the chosen packs from a source repository at a version tag.
  - Actions: Deckle Scripts / check updates · Deckle Scripts / update `-Apply`
  - Parameters: -Target <string>, -Source <string>, -Version <string>, -Packs <string[]>, -Apply, -Force

## `scripts/setup/`

- `setup/bootstrap-dev-env.ps1` — **Bootstrap the dev environment.** Brings a fresh Windows 11 machine up to speed for building and running Deckle.
  - Actions: Dev environment / plan `-DryRun` · Dev environment / bootstrap `-Yes` (danger)
  - Parameters: -DryRun, -Full, -IncludeAssets, -SkipAssets, -Yes
- `setup/build-portaudio.ps1` — **Build PortAudio.** Rebuilds the portaudio.dll that Deckle.Audio ships, from the pinned PortAudio commit, with the WASAPI host API only, and writes it with its license and provenance into src/Deckle.Audio/Native/win-x64.
  - Actions: PortAudio / build
  - Parameters: -WorkDir <string>
- `setup/install-hooks.ps1` — **Install git hooks.** Installs the repository's git hooks from their versioned sources and registers the TREE.md merge driver.
  - Actions: Git hooks / preview · Git hooks / install `-Apply`
  - Parameters: -Target <string>, -Apply, -Hooks <string[]>
- `setup/scaffold.ps1` — **Scaffold repository files.** Creates the standard folders and files a repository starts with, and never overwrites what exists: whatever is already there is kept as it is.
  - Actions: Scaffold / preview · Scaffold / apply `-Apply`
  - Parameters: -Target <string>, -Apply, -Folders <string[]>, -License <string>, -Name <string>, -Holder <string>
- `setup/setup-assets.ps1` — **Set up runtime assets.** Populates the models folder under the user data root with the Parakeet speech model (FP32, into parakeet-tdt-0.6b-v3-ultra, about 2.4 GB) and the Silero VAD model the app needs at runtime.
  - Actions: Runtime assets / set up
  - Parameters: -DataRoot <string>, -Force
- `setup/update-inventory.ps1` — Regenerate scripts/INVENTORY.md. (not in the menu)
  - Parameters: -Target <string>, -Apply
- `setup/update-tree.ps1` — Regenerate TREE.md. (not in the menu)
  - Parameters: -Target <string>, -Apply
