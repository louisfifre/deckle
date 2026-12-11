# Tree — deckle
_Generated from `git ls-files` — do not edit by hand._

```
├── .agents/
│   └── skills/
│       ├── deckle-bug-note/
│       │   └── SKILL.md  — deckle-bug-note Use when a confirmed bug has its cause established and its workstream is still…
│       ├── deckle-commits/
│       │   └── SKILL.md  — deckle-commits Use when you commit in Deckle, split a workstream into commits or read its hist…
│       ├── deckle-interface/
│       │   └── SKILL.md  — deckle-interface Use when you build or change anything a person sees in a Deckle window, from a…
│       ├── deckle-logging/
│       │   └── SKILL.md  — deckle-logging Use when you add or change an observation point in Deckle code, or write code t…
│       ├── deckle-modularity/
│       │   └── SKILL.md  — deckle-modularity Use when code is about to grow a module, add a new one, or split a file or a su…
│       ├── deckle-nomenclature/
│       │   └── SKILL.md  — deckle-nomenclature Use when you give a name to anything in the Deckle repository or change one, a…
│       ├── deckle-settings-ux/
│       │   ├── references/
│       │   │   └── controls-and-behaviour.md  — the control for each nature of value and the finer magnitude, path, fold, reset…
│       │   └── SKILL.md  — deckle-settings-ux Use when you add a setting, place one on a page or rework a settings surface, s…
│       ├── deckle-testing/
│       │   └── SKILL.md  — deckle-testing Use when you write a Deckle test or extend coverage, whatever its category, to…
│       ├── deckle-versioning/
│       │   └── SKILL.md  — deckle-versioning Use when you record a Deckle version, touch CHANGELOG.md or prepare release not…
│       ├── microsoft-docs/
│       │   └── SKILL.md  — microsoft-docs Find official Microsoft documentation and code samples. Use for Microsoft techn…
│       └── winui-app/
│           ├── agents/
│           │   └── openai.yaml
│           ├── assets/
│           │   └── winui.png
│           ├── references/
│           │   ├── accessibility-input-and-localization.md
│           │   ├── build-run-and-launch-verification.md
│           │   ├── community-toolkit-controls-and-helpers.md
│           │   ├── controls-layout-and-adaptive-ui.md
│           │   ├── foundation-environment-audit-and-remediation.md
│           │   ├── foundation-setup-and-project-selection.md
│           │   ├── foundation-template-first-recovery.md
│           │   ├── foundation-winui-app-structure.md
│           │   ├── motion-animations-and-polish.md
│           │   ├── performance-diagnostics-and-responsiveness.md
│           │   ├── sample-source-map.md
│           │   ├── shell-navigation-and-windowing.md
│           │   ├── styling-theming-materials-and-icons.md
│           │   ├── testing-debugging-and-review-checklists.md
│           │   ├── windows-app-sdk-lifecycle-notifications-and-deployment.md
│           │   └── _sections.md
│           ├── config.yaml
│           ├── LICENSE.txt
│           └── SKILL.md  — winui-app Develop, review, troubleshoot, or bootstrap WinUI 3 and Windows App SDK C# apps…
├── .claude/
│   ├── settings.json
│   └── skills
├── docs/
│   ├── adr/
│   │   ├── 0000-template.md  — Fill-in template for a Deckle ADR — copy it to start one, record no decision he…
│   │   ├── 0001-anytype-headless-service-single-http-mcp-host.md  — Anytype runs as a Deckle-orchestrated headless service behind one HTTP MCP host…
│   │   ├── 0002-anytype-app-supervised-headless-backend.md  — Deckle supervises Anytype's headless backend from the resident app, in the inte…
│   │   ├── 0003-anytype-specialized-spaces-versioned-plans.md  — Deckle provisions specialized Anytype spaces from versioned composed plans and…
│   │   ├── 0004-reconcile-anytype-backend-by-listener-owner.md  — Deckle reconciles one externally versioned Anytype provider by proving which tr…
│   │   ├── 0005-serve-anytype-mcp-stateless-with-explicit-recovery.md  — The Anytype gateway uses stateless MCP requests and advertises an explicit ambi…
│   │   ├── 0006-signal-user-incidents-as-tray-state.md  — A degraded state the person can fix is declared in a registry and shown as tray…
│   │   ├── 0007-write-message-shape-per-level-in-the-template.md  — Every event's message template carries the shape its level calls for, a sentenc…
│   │   ├── 0008-run-anytype-mcp-in-a-supervised-gateway-process.md  — The Anytype MCP host runs in its own gateway process that Deckle stages by cont…
│   │   ├── 0009-own-animation-setting-defaulting-to-windows.md  — Deckle's own animations follow a Deckle setting, Same as Windows by default, be…
│   │   └── 0010-put-templates-views-and-one-language-names-in-space-plans.md  — Space plans carry templates, views, collections, queries and pages, and write t…
│   ├── media/
│   │   ├── board-ambient.png
│   │   ├── board-autocorrect.png
│   │   ├── board-dictation.png
│   │   ├── board-hero.png
│   │   ├── board-rewrite.png
│   │   ├── pulse-commits-dark.svg
│   │   ├── pulse-commits-light.svg
│   │   ├── pulse-label-end-dark.svg
│   │   ├── pulse-label-end-light.svg
│   │   ├── pulse-label-peak-dark.svg
│   │   ├── pulse-label-peak-light.svg
│   │   ├── pulse-label-start-dark.svg
│   │   └── pulse-label-start-light.svg
│   ├── research/
│   │   ├── taskbar-briefs-2026-10-18/
│   │   │   ├── brief-csharp-socle.md
│   │   │   └── taskbar-research-2026-10-17.md
│   │   ├── benchmark-conclusions.md
│   │   ├── research--courbe-manipulation-directe--2026-11-07.md  — Note de conception du changement 7 de la revue de cohérence des pages audio (20…
│   │   ├── research--cout-de-capture--2026-11-07.md  — Mesure (2026-11-07) : ce que coûte la capture Ambient à 60 Hz et au-delà sur l'…
│   │   ├── research--fin-de-prise--2026-11-21.md  — Mesure (2026-11-21) du délai de fin de prise de 400 ms : Whisper rejoué sur 196…
│   │   └── research--installation-portability--2026-11-22.md
│   ├── anytype-space-plan-coverage.md  — Everything an Anytype space is made of, one row per element, with what Deckle's…
│   ├── hud-tuning-reference.md  — Every HUD tunable the Playground exposed until its removal on 2026-11-13, group…
│   ├── playback-decoded-picture.md  — Explains, in French, the second brick of Deckle's playback core — decoding one…
│   ├── playback-key-frame.md  — Explains, in French, the first brick of Deckle's playback core (crate deckle-pl…
│   └── transcription-audio-chain.md  — How a dictation travels from the hotkey to the clipboard — vocabulary, three di…
├── logo/
│   ├── deckle-recording.svg
│   ├── deckle-rewriting.svg
│   ├── deckle.svg
│   ├── generate.mjs
│   ├── palettes.md
│   ├── primary.png
│   ├── primary.svg
│   ├── secondary.png
│   └── sheet.html
├── native/
│   ├── deckle-playback/
│   │   ├── src/
│   │   │   ├── bin/
│   │   │   │   ├── describe.rs
│   │   │   │   └── key_frame.rs
│   │   │   ├── ebml/
│   │   │   │   ├── element.rs
│   │   │   │   ├── mod.rs
│   │   │   │   └── vint.rs
│   │   │   ├── heif/
│   │   │   │   └── reader.rs
│   │   │   ├── matroska/
│   │   │   │   ├── description.rs
│   │   │   │   ├── ids.rs
│   │   │   │   ├── key_frame.rs
│   │   │   │   ├── mod.rs
│   │   │   │   └── track.rs
│   │   │   ├── error.rs
│   │   │   ├── heif.rs
│   │   │   ├── hevc.rs
│   │   │   ├── key_frame.rs
│   │   │   ├── lib.rs
│   │   │   └── picture.rs
│   │   ├── tests/
│   │   │   ├── fixtures/
│   │   │   │   ├── avc.key-frame.bin
│   │   │   │   ├── avc.mkv
│   │   │   │   ├── hevc-10bit.key-frame.bin
│   │   │   │   ├── hevc-10bit.mkv
│   │   │   │   └── three-tracks.mkv
│   │   │   ├── support/
│   │   │   │   └── mod.rs
│   │   │   ├── describe.rs
│   │   │   ├── heif.rs
│   │   │   └── key_frame.rs
│   │   ├── .gitignore
│   │   ├── Cargo.lock
│   │   └── Cargo.toml
│   ├── deckle-playback-ffi/
│   │   ├── src/
│   │   │   ├── json.rs
│   │   │   └── lib.rs
│   │   ├── tests/
│   │   │   ├── support/
│   │   │   │   └── mod.rs
│   │   │   └── describe.rs
│   │   ├── .gitignore
│   │   ├── Cargo.lock
│   │   └── Cargo.toml
│   ├── deckle-playback-ffmpeg/
│   │   ├── src/
│   │   │   ├── bin/
│   │   │   │   └── picture.rs
│   │   │   ├── annex_b.rs
│   │   │   ├── lib.rs
│   │   │   └── y4m.rs
│   │   ├── tests/
│   │   │   └── decode.rs
│   │   ├── .gitignore
│   │   ├── Cargo.lock
│   │   └── Cargo.toml
│   ├── Deckle.Browser.Adblock/
│   │   ├── src/
│   │   │   └── lib.rs
│   │   ├── tests/
│   │   │   └── engine.rs
│   │   ├── .gitignore
│   │   ├── Cargo.lock
│   │   └── Cargo.toml
│   ├── Deckle.Shell.Taskbar.Native/
│   │   ├── patches/
│   │   │   ├── code_write.cpp
│   │   │   ├── code_write.h
│   │   │   ├── constant_return.cpp
│   │   │   ├── constant_return.h
│   │   │   ├── function_site.cpp
│   │   │   ├── function_site.h
│   │   │   ├── thumbnail_box.cpp
│   │   │   └── thumbnail_box.h
│   │   ├── xamldiag/
│   │   │   ├── behaviors/
│   │   │   │   ├── clock.cpp
│   │   │   │   ├── clock.h
│   │   │   │   ├── start_menu_height.cpp
│   │   │   │   ├── start_menu_height.h
│   │   │   │   ├── start_menu_width.cpp
│   │   │   │   └── start_menu_width.h
│   │   │   ├── rules/
│   │   │   │   ├── element_matcher.cpp
│   │   │   │   ├── element_matcher.h
│   │   │   │   ├── property_override.cpp
│   │   │   │   ├── property_override.h
│   │   │   │   ├── rule_document.cpp
│   │   │   │   ├── rule_document.h
│   │   │   │   ├── rule_engine.cpp
│   │   │   │   ├── rule_engine.h
│   │   │   │   ├── selector.cpp
│   │   │   │   ├── selector.h
│   │   │   │   ├── style_resolver.cpp
│   │   │   │   └── style_resolver.h
│   │   │   ├── composition_diag_guard.cpp
│   │   │   ├── composition_diag_guard.h
│   │   │   ├── element_properties.cpp
│   │   │   ├── element_properties.h
│   │   │   ├── tap_connection.cpp
│   │   │   ├── tap_connection.h
│   │   │   ├── tap_site.cpp
│   │   │   ├── tap_site.h
│   │   │   ├── visual_tree_watcher.cpp
│   │   │   └── visual_tree_watcher.h
│   │   ├── channel.cpp
│   │   ├── channel.h
│   │   ├── Deckle.Shell.Taskbar.Native.def
│   │   ├── Deckle.Shell.Taskbar.Native.vcxproj
│   │   ├── dllmain.cpp
│   │   ├── engine.cpp
│   │   ├── engine.h
│   │   ├── hook_entry.cpp
│   │   ├── log.cpp
│   │   ├── log.h
│   │   ├── pch.cpp
│   │   ├── pch.h
│   │   ├── residency.cpp
│   │   ├── residency.h
│   │   ├── util.cpp
│   │   ├── util.h
│   │   └── version.rc
│   ├── Directory.Build.props
│   └── Directory.Build.targets
├── scripts/
│   ├── .deckle-scripts/
│   │   └── manifest.json
│   ├── bench/
│   │   ├── browser-judge/
│   │   │   ├── d4.1-part.md
│   │   │   ├── d4.1.schema.json
│   │   │   └── system-prompt.md
│   │   ├── browser-line-score.ps1  — Score a run of the browser thin line Reads one run folder made by browser-line.ps1 and writes scores.json and scores…
│   │   ├── browser-line.ps1  — Run the thin line of the browser quality rubric One run of the Deckle Browser quality rubric's instrument on the built DeckleBr…
│   │   ├── browser-line.psm1
│   │   ├── browser-log-scan.ps1  — Scan the browser's product code for its timers, its frequent events and its log vocabulary The three code scans of the Deckle Browser quality rubric about time and the lo…
│   │   ├── browser-speed-reference.ps1  — Measure page load speed in the reference browsers (Edge and Zen) Loads the pages of a list, one after the other, in Microsoft Edge (Chrome DevTo…
│   │   ├── browser-speed-summary.ps1  — Summarize the navigation speed measures of Deckle Browser and its references Reads one or more speed.jsonl files (the rows that NavigationSpeedWalk writes f…
│   │   ├── browser-test-names-scan.ps1  — Scan the browser's product code for the names its walks use The scan of point 17 of the Deckle Browser quality rubric: outside its walks, t…
│   │   ├── browser-ui-scan.ps1  — Scan the browser shell's code for animations and texts and icons outside their catalogues The scans of D2.6 and D4.8 of the Deckle Browser quality rubric, over every *.x…
│   │   ├── browser-uia-client.ps1  — Find the heading, link and button of a page in a window, as a screen reader's client would The UI Automation client of D9.10 of the Deckle Browser quality rubric: a proce…
│   │   ├── machine-sample.psm1
│   │   ├── perf-bench.ps1  — Take a performance pass Measures the built Deckle on a separate instance with its own data root, as the…
│   │   ├── perf-compare.ps1  — Compare two performance passes Reads two files written by perf-bench.ps1 and lists every metric with its chang…
│   │   ├── README.md  — Bench Takes a dated measurement pass of Deckle on a separate instance and compares tw…
│   │   └── rubric-score.psm1
│   ├── git/
│   │   ├── changelog.ps1  — Update the changelog Generates CHANGELOG.md in the Keep a Changelog format from the Conventional Com…
│   │   ├── git-common.ps1
│   │   ├── mark-release.ps1
│   │   ├── README.md  — Versions Versions as tags and the changelog.
│   │   └── record-version.ps1  — Record a version Records the next version as an annotated tag vX.Y.Z on HEAD, bumping the latest…
│   ├── lib/
│   │   ├── agent-state-maintenance/
│   │   │   └── sanitization.ps1
│   │   ├── hooks/
│   │   │   ├── commit-msg
│   │   │   ├── pre-commit
│   │   │   └── validate-commit-attribution.ps1  — Enforce the repository's sole identity and reject agent attribution markers Run by the commit-msg hook. Author and committer must both be the identity git…
│   │   ├── launcher/
│   │   │   ├── action-log.ps1
│   │   │   ├── discovered-catalog.ps1
│   │   │   ├── execution.ps1
│   │   │   ├── flows.ps1
│   │   │   ├── launcher.ps1
│   │   │   ├── logo.ps1
│   │   │   └── logs.ps1
│   │   ├── script-discovery/
│   │   │   ├── catalog.ps1
│   │   │   ├── front-matter.ps1
│   │   │   ├── header.ps1
│   │   │   └── key-value-lines.ps1
│   │   ├── templates/
│   │   │   ├── AGENTS.md
│   │   │   ├── CLAUDE.md
│   │   │   ├── CONTRIBUTING.md
│   │   │   ├── gitattributes.template
│   │   │   ├── gitignore.template
│   │   │   ├── LICENSE-GPL-3.0
│   │   │   └── LICENSE-MIT
│   │   ├── terminal-interaction/
│   │   │   ├── contracts.ps1
│   │   │   ├── execution-layout.ps1
│   │   │   ├── header-layout.ps1
│   │   │   ├── host.ps1
│   │   │   ├── interaction.ps1
│   │   │   ├── layout.ps1
│   │   │   ├── navigation-layout.ps1
│   │   │   ├── navigation.ps1
│   │   │   ├── preparation-layout.ps1
│   │   │   ├── preparation.ps1
│   │   │   ├── rendering.ps1
│   │   │   └── theme.ps1
│   │   ├── action-summary.ps1
│   │   ├── agent-state-maintenance.psm1
│   │   ├── agent-state-maintenance.strings.psd1
│   │   ├── anytype-backend.psm1
│   │   ├── build-outputs.ps1
│   │   ├── build-server-cleanup.ps1
│   │   ├── context-inventory.psm1
│   │   ├── deckle-process.ps1
│   │   ├── download-integrity.psm1
│   │   ├── manifest.ps1
│   │   ├── merge-gate.psm1
│   │   ├── native-console.ps1
│   │   ├── release-validation.psm1
│   │   ├── repository-inventory.psm1
│   │   ├── resource-inventory.psm1
│   │   ├── script-discovery.psm1
│   │   ├── script-output.ps1
│   │   ├── source-metrics.psm1
│   │   ├── standalone-app-release.psm1
│   │   ├── suite-install.psm1
│   │   ├── terminal-interaction.psm1
│   │   └── version.ps1
│   ├── maintenance/
│   │   ├── apply-anytype-schema.ps1  — Apply a schema manifest or a space plan to an Anytype space, or read a space into a plan With -Plan, builds a whole space from one plan file, in creation order: propert…
│   │   ├── clean.ps1  — Clean build outputs Removes the build output folders of every language present in the repository, e…
│   │   ├── README.md  — Maintenance Previews and cleanups of the build outputs, the machine's .NET build servers an…
│   │   ├── reset-agent-state.ps1  — Inspect or reset local AI sessions Builds a cleanup plan for the local Claude Code session data of the current acc…
│   │   ├── stop-build-servers.ps1  — Stop .NET build servers Stops the MSBuild and Roslyn build servers left behind by dotnet builds, which…
│   │   ├── sweep-exposables.ps1  — Sweep exposable source values Text sweep of the exposables carried by the source tree. An exposable is a code…
│   │   ├── switch-anytype-backend.ps1  — Switch the Anytype backend Points the Anytype backend at the version the app pins, once that version is st…
│   │   └── validate-resources.ps1  — Validate WinUI resources Read-only audit of the WinUI resource inventories. Reports missing resource key…
│   ├── release/
│   │   ├── build-anytype-backend.ps1  — Build the Anytype backend Rebuilds one anytype-cli release tag from source for Windows with the tantivy-g…
│   │   ├── draft-release-notes.ps1  — Draft the public release notes Writes a draft of the public release notes of a version to artifacts/release-no…
│   │   ├── publish-app.ps1  — Prepare or publish the app release Builds the two artifacts a Deckle GitHub Release carries: the installer stub an…
│   │   └── README.md  — Release Prepare and publish the app.
│   ├── settings/
│   │   ├── check-scripts.ps1  — Check scripts Reads every script the menu could offer and reports the ones it would hide or t…
│   │   ├── README.md  — Settings The launcher's own folder, installed with it: its update and its script check.
│   │   └── update.ps1  — Update Deckle Scripts Installs or updates the launcher, its library and the chosen packs from a sourc…
│   ├── setup/
│   │   ├── bootstrap-dev-env.ps1  — Bootstrap the dev environment Brings a fresh Windows 11 machine up to speed for building and running Deckle.…
│   │   ├── build-portaudio.ps1  — Build PortAudio Rebuilds the portaudio.dll that Deckle.Audio ships, from the pinned PortAudio c…
│   │   ├── install-hooks.ps1  — Install git hooks Installs the repository's git hooks from their versioned sources and registers…
│   │   ├── README.md  — Setup Standard files and hooks of a repository.
│   │   ├── scaffold.ps1  — Scaffold repository files Creates the standard folders and files a repository starts with, and never over…
│   │   ├── setup-assets.ps1  — Set up runtime assets Populates the models folder under the user data root with the Parakeet speech m…
│   │   ├── update-inventory.ps1
│   │   └── update-tree.ps1
│   ├── tests/
│   │   ├── BugExamples/
│   │   │   ├── build-locked-positional-dotnet-args.json
│   │   │   ├── build-only-stops-resident.json
│   │   │   ├── dotnet-max-node-response-precedence.json
│   │   │   └── roslyn-server-escapes-low-priority.json
│   │   ├── commands/
│   │   │   ├── browser-line-score.tests.ps1
│   │   │   ├── browser-log-scan.tests.ps1
│   │   │   ├── browser-speed-summary.tests.ps1
│   │   │   ├── browser-test-names-scan.tests.ps1
│   │   │   ├── browser-ui-scan.tests.ps1
│   │   │   ├── build-locked.tests.ps1
│   │   │   ├── build-server-watchdog.tests.ps1
│   │   │   ├── BuildServerWatchdogBugNotes.md
│   │   │   ├── deploy-prod.tests.ps1
│   │   │   ├── DeployProdBugNotes.md
│   │   │   ├── draft-release-notes.tests.ps1
│   │   │   ├── fetch-autocorrect-data.tests.ps1
│   │   │   ├── inspect-context.tests.ps1
│   │   │   ├── InspectContextBugNotes.md
│   │   │   ├── launch-app.tests.ps1
│   │   │   ├── machine-sample.tests.ps1
│   │   │   ├── merge-branch.tests.ps1
│   │   │   ├── perf-compare.tests.ps1
│   │   │   ├── read-log.tests.ps1
│   │   │   ├── rubric-score.tests.ps1
│   │   │   ├── self-check.tests.ps1
│   │   │   ├── suite-install.tests.ps1
│   │   │   └── update-readme-stats.tests.ps1
│   │   └── lib/
│   │       ├── agent-skills-layout.tests.ps1
│   │       ├── anytype-backend.tests.ps1
│   │       ├── context-inventory.tests.ps1
│   │       ├── deckle-process.tests.ps1
│   │       ├── download-integrity.tests.ps1
│   │       ├── release-validation.tests.ps1
│   │       ├── repository-inventory.tests.ps1
│   │       ├── resource-inventory.tests.ps1
│   │       ├── script-inventory.tests.ps1
│   │       ├── script-layout.tests.ps1
│   │       ├── source-metrics.tests.ps1
│   │       └── standalone-app-release.tests.ps1
│   ├── build-locked.ps1
│   ├── build-run.ps1  — Build the app Build Deckle for the chosen configuration (x64) and, unless told not to, launch…
│   ├── build-server-watchdog.ps1
│   ├── deploy-prod.ps1  — Update the prod copy Build main in Release in a build worktree of its own, check it with the self-ch…
│   ├── fetch-autocorrect-data.ps1
│   ├── inspect-context.ps1  — Context inventory Inventory the repository's tracked Markdown context, grouped by loading mode, w…
│   ├── inspect-processes.ps1  — Show running builds and Deckle instances Lists, read-only, the Deckle instances running on this machine with the folder…
│   ├── INVENTORY.md
│   ├── launch-app.ps1  — Launch the freshest built app Replace the running Deckle instance with the freshest already-built executable…
│   ├── menu.ps1
│   ├── merge-branch.ps1  — Merge a branch into main behind the merge gate The one way a branch enters main. Runs the merge gate on the branch's last comm…
│   ├── read-log.ps1  — Read Deckle's log Prints the latest entries of Deckle's diagnostics log, one line each: time, lev…
│   ├── README.md  — readme-scripts Dev workflows entry point for Deckle: the menu.ps1 launcher installed from Deck…
│   ├── resource-validation.allowlist.json
│   ├── self-check.ps1  — Self-check the built app Runs a built app of the suite once in its self-check mode and judges its report…
│   ├── stats.ps1  — Repository statistics Walk every project under src\ and build one file inventory per Deckle module, w…
│   ├── update-readme-stats.ps1  — Update the README pulse Regenerate the small "Development pulse" section in README.md from the local Gi…
│   ├── verify-branch-server.ps1
│   └── verify-branch.ps1  — Verify a branch on win-serv Sends a committed branch to the verification machine, win-serv, which builds it…
├── specs/
│   ├── ambient-lighting/
│   │   ├── deckle-ambient-lighting.md
│   │   └── GLOSSARY.md
│   ├── browser/
│   │   ├── deckle-browser.md
│   │   └── GLOSSARY.md
│   ├── dictation/
│   │   ├── deckle-dictation.md
│   │   └── GLOSSARY.md
│   ├── folders/
│   │   ├── deckle-folders.md
│   │   └── GLOSSARY.md
│   ├── home-inventory/
│   │   ├── deckle-home-inventory.md
│   │   └── GLOSSARY.md
│   ├── mail/
│   │   ├── deckle-mail.md
│   │   └── GLOSSARY.md
│   ├── movies/
│   │   ├── deckle-movies.md
│   │   └── GLOSSARY.md
│   ├── navigation-pane/
│   │   ├── deckle-navigation-pane.md
│   │   └── GLOSSARY.md
│   ├── paste-to-folder/
│   │   ├── deckle-paste-to-folder.md
│   │   └── GLOSSARY.md
│   ├── projects/
│   │   ├── deckle-projects.md
│   │   └── GLOSSARY.md
│   ├── transcribe-and-rewrite/
│   │   ├── deckle-transcribe-and-rewrite.md
│   │   └── GLOSSARY.md
│   ├── deckle.md
│   ├── deckle.rules.md
│   └── GLOSSARY.md
├── src/
│   ├── Deckle.Anytype/
│   │   ├── Api/
│   │   │   ├── V2/
│   │   │   │   ├── Ops/
│   │   │   │   │   ├── AnytypeV2Block.cs
│   │   │   │   │   ├── AnytypeV2BlockOps.cs
│   │   │   │   │   ├── AnytypeV2BlockRef.cs
│   │   │   │   │   ├── AnytypeV2ObjectOps.cs
│   │   │   │   │   ├── AnytypeV2Op.cs
│   │   │   │   │   ├── AnytypeV2OpBatch.cs
│   │   │   │   │   ├── AnytypeV2Placement.cs
│   │   │   │   │   ├── AnytypeV2PropertyChanges.cs
│   │   │   │   │   ├── AnytypeV2PropertyFormat.cs
│   │   │   │   │   └── AnytypeV2TypeOps.cs
│   │   │   │   ├── AnytypeV2Client.cs
│   │   │   │   ├── AnytypeV2Exception.cs
│   │   │   │   ├── AnytypeV2Issue.cs
│   │   │   │   ├── AnytypeV2ObjectDocument.cs
│   │   │   │   ├── AnytypeV2ObjectReader.cs
│   │   │   │   ├── AnytypeV2ObjectReadOptions.cs
│   │   │   │   ├── AnytypeV2PropertyMap.cs
│   │   │   │   ├── AnytypeV2Request.cs
│   │   │   │   ├── AnytypeV2Response.cs
│   │   │   │   ├── AnytypeV2Searcher.cs
│   │   │   │   ├── AnytypeV2WriteOptions.cs
│   │   │   │   ├── AnytypeV2Writer.cs
│   │   │   │   └── AnytypeV2WriteReceipt.cs
│   │   │   ├── AnytypeApiClient.Chats.cs
│   │   │   ├── AnytypeApiClient.cs
│   │   │   ├── AnytypeApiClient.Files.cs
│   │   │   ├── AnytypeApiClient.Schema.cs
│   │   │   ├── AnytypeCredentials.cs
│   │   │   ├── AnytypeRequestGate.cs
│   │   │   ├── ApiFailureIncidents.cs
│   │   │   └── SpaceWriteLock.cs
│   │   ├── Backend/
│   │   │   ├── BackendEndpointTrust.cs
│   │   │   ├── BackendHealthProbe.cs
│   │   │   ├── BackendInstallation.cs
│   │   │   ├── BackendListenerOwner.cs
│   │   │   ├── BackendProcess.cs
│   │   │   ├── BackendProcessSpec.cs
│   │   │   ├── BackendProviderPublicationLease.cs
│   │   │   ├── BackendProviderStore.cs
│   │   │   ├── BackendReconciler.cs
│   │   │   ├── BackendReconciliationLease.cs
│   │   │   ├── BackendSupervisor.cs
│   │   │   └── BackendTime.cs
│   │   ├── Gateway/
│   │   │   ├── GatewayContract.cs
│   │   │   ├── GatewayKeyFingerprint.cs
│   │   │   ├── GatewayPayload.cs
│   │   │   ├── GatewayProcesses.cs
│   │   │   ├── GatewayReconciliation.cs
│   │   │   └── GatewaySupervisor.cs
│   │   ├── Gestures/
│   │   │   ├── BlockSections.cs
│   │   │   ├── CollectionMembershipGestures.cs
│   │   │   ├── ContactGestures.cs
│   │   │   ├── DeleteRefusalReasons.cs
│   │   │   ├── DeletionApproval.cs
│   │   │   ├── DeletionApprovalRelay.cs
│   │   │   ├── DocumentGestures.cs
│   │   │   ├── LinkedNames.cs
│   │   │   ├── LiveSelect.cs
│   │   │   ├── LiveTagResolver.cs
│   │   │   ├── ManagementGestures.cs
│   │   │   ├── MarkdownBody.cs
│   │   │   ├── ObjectListing.cs
│   │   │   ├── PagedRead.cs
│   │   │   ├── ProjectGestures.cs
│   │   │   ├── QueryGestures.cs
│   │   │   ├── ReadGestures.cs
│   │   │   ├── ReportLines.cs
│   │   │   ├── ReportTime.cs
│   │   │   ├── Resolution.cs
│   │   │   ├── SchemaAdminGestures.cs
│   │   │   ├── SchemaAdminGestures.Inspect.cs
│   │   │   ├── SchemaApiJson.cs
│   │   │   ├── SchemaIcons.cs
│   │   │   ├── SchemaManifest.cs
│   │   │   ├── SchemaModels.cs
│   │   │   ├── SchemaPlanner.cs
│   │   │   ├── SchemaSnapshotReader.cs
│   │   │   ├── SchemaViewReader.cs
│   │   │   ├── SelectValueGestures.cs
│   │   │   ├── SessionGestures.cs
│   │   │   └── TaskGestures.cs
│   │   ├── Plan/
│   │   │   ├── EditRefusal.cs
│   │   │   ├── example.space-plan.json
│   │   │   ├── PlanApi.cs
│   │   │   ├── PlanJson.cs
│   │   │   ├── PlanLocalizer.cs
│   │   │   ├── PlanViews.cs
│   │   │   ├── PlanViewsDiff.cs
│   │   │   ├── pm.space-plan.json
│   │   │   ├── SpaceCleanGestures.cs
│   │   │   ├── SpacePlan.cs
│   │   │   ├── SpacePlanExecutor.cs
│   │   │   ├── SpacePlanFragments.cs
│   │   │   ├── SpacePlanGestures.cs
│   │   │   ├── SpacePlanPlanner.cs
│   │   │   ├── SpacePlanReader.cs
│   │   │   └── SpacePlanValidator.cs
│   │   ├── Schema/
│   │   │   ├── AnytypeSpaceAliases.cs
│   │   │   ├── DevSpace.cs
│   │   │   └── pm-schema-manifest.json
│   │   ├── Terms/
│   │   │   ├── pm.en.json
│   │   │   ├── pm.fr.json
│   │   │   ├── PmTerms.cs
│   │   │   └── SpaceTerms.cs
│   │   ├── Deckle.Anytype.csproj
│   │   ├── DeckleAnytypeSource.cs
│   │   └── GLOSSARY.md  — glossary-deckle-anytype Anytype integration vocabulary, Deckle.Anytype.Mcp included. It separates the b…
│   ├── Deckle.Anytype.Gateway/
│   │   ├── Deckle.Anytype.Gateway.csproj
│   │   ├── GatewayDiagnostics.cs
│   │   ├── GatewayRuntime.cs
│   │   └── Program.cs
│   ├── Deckle.Anytype.Mcp/
│   │   ├── Http/
│   │   │   ├── McpClients.cs
│   │   │   ├── McpClientTokens.cs
│   │   │   ├── McpHostLogBridge.cs
│   │   │   ├── McpHttpHost.cs
│   │   │   ├── McpJsonSchemaContract.cs
│   │   │   ├── McpRequestRateLimit.cs
│   │   │   └── McpSurfaceProtocolAdapter.cs
│   │   ├── Tools/
│   │   │   ├── AnytypeUtilityToolCatalog.cs
│   │   │   ├── ManagementToolCatalog.cs
│   │   │   ├── SchemaAdminToolCatalog.cs
│   │   │   ├── SpacePlanToolCatalog.cs
│   │   │   ├── ToolCatalog.cs
│   │   │   ├── ToolDescriptor.cs
│   │   │   └── ToolExecutionContract.cs
│   │   ├── Deckle.Anytype.Mcp.csproj
│   │   ├── DeckleAnytypeMcpSource.cs
│   │   ├── McpSurface.cs
│   │   ├── McpToolset.cs
│   │   └── ToolProfile.cs
│   ├── Deckle.App/
│   │   ├── Assets/
│   │   │   ├── Fonts/
│   │   │   │   └── BitcountSingle.ttf
│   │   │   ├── Icons/
│   │   │   │   ├── deckle--state--recording--32px.png
│   │   │   │   ├── deckle--state--recording--incident--true.ico
│   │   │   │   ├── deckle--state--recording.ico
│   │   │   │   ├── deckle--state--rest--32px.png
│   │   │   │   ├── deckle--state--rest--incident--true.ico
│   │   │   │   ├── deckle--state--rest.ico
│   │   │   │   ├── deckle--state--rewriting--32px.png
│   │   │   │   ├── deckle--state--rewriting--incident--true.ico
│   │   │   │   └── deckle--state--rewriting.ico
│   │   │   └── Sounds/
│   │   │       └── speech.wav
│   │   ├── Diagnostics/
│   │   │   ├── AppDiagnosticsBootstrap.cs
│   │   │   ├── AppHudFeedbackSink.cs
│   │   │   ├── DeckleAppSource.Ambient.cs
│   │   │   ├── DeckleAppSource.Anytype.cs
│   │   │   ├── DeckleAppSource.Autocorrect.cs
│   │   │   ├── DeckleAppSource.BootAndStatus.cs
│   │   │   ├── DeckleAppSource.CommandLine.cs
│   │   │   ├── DeckleAppSource.Crash.cs
│   │   │   ├── DeckleAppSource.CrashDumps.cs
│   │   │   ├── DeckleAppSource.cs
│   │   │   ├── DeckleAppSource.DictationRecovery.cs
│   │   │   ├── DeckleAppSource.Hotkeys.cs
│   │   │   ├── DeckleAppSource.Input.cs
│   │   │   ├── DeckleAppSource.Lifecycle.cs
│   │   │   ├── DeckleAppSource.Modules.cs
│   │   │   ├── DeckleAppSource.Setup.cs
│   │   │   ├── DeckleAppSource.Shutdown.cs
│   │   │   ├── DeckleAppSource.Surfaces.cs
│   │   │   ├── HudFeedbackSink.cs
│   │   │   ├── IHudFeedbackSink.cs
│   │   │   ├── LaunchContextProbe.cs
│   │   │   ├── LogEntry.cs
│   │   │   ├── LogEntryRow.xaml
│   │   │   ├── LogEntryRow.xaml.cs
│   │   │   ├── LogEntryTemplateSelector.cs
│   │   │   ├── NetworkStatusEmitter.cs
│   │   │   └── SurvivedExceptionReporter.cs
│   │   ├── Engine/
│   │   │   ├── AppAmbientEngineHost.cs
│   │   │   └── AppTranscriptionEngineHost.cs
│   │   ├── Prod/
│   │   │   └── apply-update.ps1
│   │   ├── SelfCheck/
│   │   │   ├── IconImage.cs
│   │   │   ├── SelfCheckMicrophoneOutcome.cs
│   │   │   └── SelfCheckWindowCatalog.cs
│   │   ├── Strings/
│   │   │   └── en-US/
│   │   │       └── Resources.resw
│   │   ├── AnimationNotifications.cs
│   │   ├── AnytypeNotifications.cs
│   │   ├── App.Ambient.cs
│   │   ├── App.Animations.cs
│   │   ├── App.Anytype.cs
│   │   ├── App.Autocorrect.cs
│   │   ├── App.Autocorrect.Lifecycle.cs
│   │   ├── App.DeveloperAccess.cs
│   │   ├── App.Hotkeys.Actions.cs
│   │   ├── App.Hotkeys.cs
│   │   ├── App.Input.cs
│   │   ├── App.Install.cs
│   │   ├── App.InterfaceCapture.cs
│   │   ├── App.Lexicon.cs
│   │   ├── App.Lifetime.cs
│   │   ├── app.manifest
│   │   ├── App.Orchestration.cs
│   │   ├── App.ParagraphRewrite.cs
│   │   ├── App.Paste.cs
│   │   ├── App.PrecisionScroll.cs
│   │   ├── App.Relocate.cs
│   │   ├── App.SelfCheck.Autocorrect.cs
│   │   ├── App.SelfCheck.cs
│   │   ├── App.SelfCheck.Diagnostics.cs
│   │   ├── App.SelfCheck.Hud.cs
│   │   ├── App.SelfCheck.Icons.cs
│   │   ├── App.SelfCheck.Perf.cs
│   │   ├── App.SelfCheck.Rewriting.cs
│   │   ├── App.Startup.CommandLine.cs
│   │   ├── App.Startup.CrashDumps.cs
│   │   ├── App.Startup.DictationRecovery.cs
│   │   ├── App.Startup.Foundation.cs
│   │   ├── App.Startup.Modules.cs
│   │   ├── App.Startup.Settings.cs
│   │   ├── App.Startup.Shell.cs
│   │   ├── App.Taskbar.cs
│   │   ├── App.TaskbarCover.cs
│   │   ├── App.TaskbarWindowsKey.cs
│   │   ├── App.Theme.cs
│   │   ├── App.Trackpad.cs
│   │   ├── App.TranscribeRewrite.cs
│   │   ├── App.TranscriptPanel.cs
│   │   ├── App.TrayIncidents.cs
│   │   ├── App.TrayToggles.cs
│   │   ├── App.Update.cs
│   │   ├── App.Windows.cs
│   │   ├── App.xaml
│   │   ├── App.xaml.cs
│   │   ├── AppModules.cs
│   │   ├── AutocorrectNotifications.cs
│   │   ├── CrashSupervisor.cs
│   │   ├── Deckle.App.csproj
│   │   ├── DictationSettingsPages.cs
│   │   ├── FileTranscriptionRun.cs
│   │   ├── HudCompletionMessage.cs
│   │   ├── InterfaceCaptureGate.cs
│   │   ├── LogWindow.Chrome.cs
│   │   ├── LogWindow.Interaction.cs
│   │   ├── LogWindow.Model.cs
│   │   ├── LogWindow.Notices.cs
│   │   ├── LogWindow.xaml
│   │   ├── LogWindow.xaml.cs
│   │   ├── OpenFileAutoSave.cs
│   │   ├── ProdUpdate.cs
│   │   ├── Program.cs
│   │   ├── QuitSequence.cs
│   │   ├── SecondaryWindowPlacement.cs
│   │   ├── TranscribeRewriteHistory.cs
│   │   ├── TranscribeRewriteWindow.AutoSave.cs
│   │   ├── TranscribeRewriteWindow.Capture.cs
│   │   ├── TranscribeRewriteWindow.Commands.cs
│   │   ├── TranscribeRewriteWindow.Editor.cs
│   │   ├── TranscribeRewriteWindow.Feed.cs
│   │   ├── TranscribeRewriteWindow.Files.cs
│   │   ├── TranscribeRewriteWindow.Outline.cs
│   │   ├── TranscribeRewriteWindow.xaml
│   │   ├── TranscribeRewriteWindow.xaml.cs
│   │   ├── TrayDeveloperMenu.cs
│   │   └── TrayIncidentLines.cs
│   ├── Deckle.Audio/
│   │   ├── Internal/
│   │   │   ├── CaptureAnomalyEpisode.cs
│   │   │   ├── CaptureDataWatchdog.cs
│   │   │   ├── CaptureErrors.cs
│   │   │   ├── CaptureFormat.cs
│   │   │   ├── CaptureLoop.cs
│   │   │   ├── CapturePipeline.cs
│   │   │   ├── FloatTakeBuffer.cs
│   │   │   ├── ICaptureEndpoint.cs
│   │   │   ├── LowAudioTracker.cs
│   │   │   ├── MediaFoundationInterop.cs
│   │   │   ├── MicrophoneEndpointCatalog.cs
│   │   │   ├── MonoConverter.cs
│   │   │   ├── PcmBuffer.cs
│   │   │   ├── PcmConversion.cs
│   │   │   ├── PortAudioCaptureEndpoint.cs
│   │   │   ├── PortAudioEndpointProvider.cs
│   │   │   ├── PortAudioHost.cs
│   │   │   ├── PortAudioInterop.cs
│   │   │   ├── StreamingResampler.cs
│   │   │   ├── SubWindowAssembler.cs
│   │   │   └── WaveDeviceInterop.cs
│   │   ├── Native/
│   │   │   └── win-x64/
│   │   │       ├── portaudio.dll
│   │   │       ├── portaudio.LICENSE.txt
│   │   │       └── README.md
│   │   ├── Preprocessing/
│   │   │   ├── Compressor.cs
│   │   │   ├── HighPassFilter.cs
│   │   │   ├── Limiter.cs
│   │   │   ├── MicFrameLevels.cs
│   │   │   ├── MicLevelCheck.cs
│   │   │   ├── NoiseGate.cs
│   │   │   ├── PreprocessingSettings.cs
│   │   │   └── TranscriptionPreprocessor.cs
│   │   ├── AudioFileDecoder.cs
│   │   ├── AudioFileDecodeResult.cs
│   │   ├── AudioLevelMapper.cs
│   │   ├── CaptureFrame.cs
│   │   ├── CaptureLevel.cs
│   │   ├── CaptureResult.cs
│   │   ├── CaptureSettings.cs
│   │   ├── CaptureSettingsService.cs
│   │   ├── CaptureSource.cs
│   │   ├── Deckle.Audio.csproj
│   │   ├── DeckleAudioSource.cs
│   │   ├── GLOSSARY.md  — glossary-deckle-audio Audio vocabulary. It separates display level from transcription pre-processing,…
│   │   ├── IAudioRecordingHost.cs
│   │   ├── IMicrophoneCapture.cs
│   │   ├── ListeningTake.cs
│   │   ├── ListeningTester.cs
│   │   ├── MicLevelTester.cs
│   │   ├── MicrophoneCapture.cs
│   │   ├── MicrophoneLevelFeed.cs
│   │   ├── MicrophoneLevelFeedFailure.cs
│   │   ├── ProbeResult.cs
│   │   ├── RecordingLimit.cs
│   │   ├── RecordingTailCalculator.cs
│   │   ├── SpeakerOutput.cs
│   │   ├── VoiceDetector.cs
│   │   ├── VoiceLevelMeterHost.cs
│   │   └── VoiceLevelMeterScale.cs
│   ├── Deckle.Audio.Views/
│   │   ├── Strings/
│   │   │   └── en-US/
│   │   │       └── Resources.resw
│   │   ├── Deckle.Audio.Views.csproj
│   │   ├── RecordingPage.xaml
│   │   ├── RecordingPage.xaml.cs
│   │   ├── RecordingSettingsModule.cs
│   │   ├── RecordingViewModel.cs
│   │   ├── RecordingViewModel.ListeningTest.cs
│   │   ├── RecordingViewModel.Settings.cs
│   │   ├── SettingsSearch.cs
│   │   ├── VoiceLevelMeter.xaml
│   │   └── VoiceLevelMeter.xaml.cs
│   ├── Deckle.Autocorrect/
│   │   ├── Data/
│   │   │   ├── lexicon-en-globish.tsv.gz
│   │   │   ├── lexicon-en.tsv.gz
│   │   │   ├── lexicon-fr.tsv.gz
│   │   │   ├── pack-en-it.manifest.json
│   │   │   ├── pack-en-it.tsv.gz
│   │   │   ├── pack-fr-it.manifest.json
│   │   │   ├── pack-fr-it.tsv.gz
│   │   │   └── pair-bigrams-fr.tsv.gz
│   │   ├── Engine/
│   │   │   ├── AutocorrectEngine.Commit.cs
│   │   │   ├── AutocorrectEngine.cs
│   │   │   ├── AutocorrectEngine.Enrollment.cs
│   │   │   ├── AutocorrectEngine.Input.cs
│   │   │   ├── AutocorrectEngine.Lifecycle.cs
│   │   │   ├── AutocorrectEngine.Rollup.cs
│   │   │   ├── AutocorrectPolicySet.cs
│   │   │   ├── BigramPairDisambiguator.cs
│   │   │   ├── CasePattern.cs
│   │   │   ├── CompositeCorrectionPolicy.cs
│   │   │   ├── ConservativeTypoCorrector.cs
│   │   │   ├── CorrectionDecision.cs
│   │   │   ├── CorrectionTrace.cs
│   │   │   ├── DiacriticsRestorer.cs
│   │   │   ├── IPairDisambiguator.cs
│   │   │   ├── MistouchFamilyCorrector.cs
│   │   │   ├── QwertyAdjacency.cs
│   │   │   ├── TrainerReport.cs
│   │   │   └── WordShape.cs
│   │   ├── Injection/
│   │   │   ├── InjectionPlan.cs
│   │   │   ├── ITextInjector.cs
│   │   │   ├── ParagraphReplacementPlan.cs
│   │   │   └── TextInjector.cs
│   │   ├── Interop/
│   │   │   └── KeyboardStateInterop.cs
│   │   ├── Learning/
│   │   │   ├── IPersonalLexicon.cs
│   │   │   ├── MistouchFamilyStore.cs
│   │   │   ├── PersonalDictionary.cs
│   │   │   ├── PersonalDictionaryData.cs
│   │   │   ├── PersonalLexiconWithTerms.cs
│   │   │   ├── PersonalWordAdmission.cs
│   │   │   └── SurfaceProfileStore.cs
│   │   ├── Lexicon/
│   │   │   ├── AccentFolding.cs
│   │   │   ├── AccentIndex.cs
│   │   │   ├── AccentVariant.cs
│   │   │   ├── AutocorrectLexiconArtifacts.cs
│   │   │   ├── DomainActivation.cs
│   │   │   ├── DomainPack.cs
│   │   │   ├── DomainPackManifest.cs
│   │   │   ├── EffectiveLexicon.cs
│   │   │   ├── FrequencyLexicon.cs
│   │   │   ├── GlobalEnglishLexicon.cs
│   │   │   ├── IFrequencyLexicon.cs
│   │   │   ├── LexicalDomain.cs
│   │   │   └── SystemLanguages.cs
│   │   ├── Recovery/
│   │   │   ├── CaretParagraphContext.cs
│   │   │   └── CaretTextReader.cs
│   │   ├── Surfaces/
│   │   │   ├── FocusedSurface.cs
│   │   │   ├── ISurfaceProber.cs
│   │   │   ├── ParagraphCorrectionGate.cs
│   │   │   └── SurfaceProber.cs
│   │   ├── Tracking/
│   │   │   ├── KeyDecoder.cs
│   │   │   ├── Keystroke.cs
│   │   │   ├── TypedWordTracker.cs
│   │   │   ├── WordBoundaries.cs
│   │   │   └── WordCommit.cs
│   │   ├── AutocorrectSettings.cs
│   │   ├── AutocorrectSettingsService.cs
│   │   ├── Deckle.Autocorrect.csproj
│   │   ├── DeckleAutocorrectSource.cs
│   │   └── GLOSSARY.md  — glossary-deckle-autocorrect Autocorrect vocabulary. It covers where correction may act (surfaces, enrollmen…
│   ├── Deckle.Autocorrect.Lab/
│   │   ├── Mining/
│   │   │   ├── MistouchFamilyReport.cs
│   │   │   └── MistouchMiner.cs
│   │   ├── PackReports/
│   │   │   ├── pack-en-it.judgments.tsv
│   │   │   ├── pack-en-it.md
│   │   │   ├── pack-fr-it.frequencies.tsv
│   │   │   ├── pack-fr-it.judgments.tsv
│   │   │   └── pack-fr-it.md
│   │   ├── Profiling/
│   │   │   ├── SurfaceProfiler.cs
│   │   │   └── SurfaceProfileReport.cs
│   │   ├── Replay/
│   │   │   ├── CorpusReader.cs
│   │   │   └── SentenceRecord.cs
│   │   ├── DataSet.cs
│   │   ├── Deckle.Autocorrect.Lab.csproj
│   │   ├── DomainPackBuilder.cs
│   │   ├── HarvestData.cs
│   │   ├── HarvestFilter.cs
│   │   ├── HarvestStore.cs
│   │   ├── LexiconBuilder.Artifacts.cs
│   │   ├── LexiconBuilder.cs
│   │   ├── LexiconBuilder.English.cs
│   │   ├── LexiconBuilder.French.cs
│   │   ├── LexiconBuilder.Globish.cs
│   │   ├── MorphalouReader.cs
│   │   ├── PairModelTrainer.cs
│   │   ├── RestorationEvaluator.cs
│   │   └── RestorationReport.cs
│   ├── Deckle.Autocorrect.Views/
│   │   ├── Strings/
│   │   │   └── en-US/
│   │   │       └── Resources.resw
│   │   ├── ViewModels/
│   │   │   ├── AppsEnrolledViewModel.cs
│   │   │   ├── AutocorrectAppRow.cs
│   │   │   ├── AutocorrectExcludedWordRow.cs
│   │   │   ├── AutocorrectViewModel.cs
│   │   │   ├── AutocorrectViewModel.Settings.cs
│   │   │   ├── DomainLanguageRow.cs
│   │   │   ├── LexicalDomainsViewModel.cs
│   │   │   └── LexicalDomainTab.cs
│   │   ├── AppsEnrolledPage.xaml
│   │   ├── AppsEnrolledPage.xaml.cs
│   │   ├── AutocorrectPage.xaml
│   │   ├── AutocorrectPage.xaml.cs
│   │   ├── AutocorrectSettingsModule.cs
│   │   ├── Deckle.Autocorrect.Views.csproj
│   │   ├── LexicalDomainsPage.xaml
│   │   ├── LexicalDomainsPage.xaml.cs
│   │   ├── ParagraphCorrectionSection.cs
│   │   └── SettingsSearch.cs
│   ├── Deckle.Browser/
│   │   ├── Data/
│   │   │   └── public_suffix_list.dat
│   │   ├── AddressInput.cs
│   │   ├── AutoPictureInPicture.cs
│   │   ├── BlockerOffSites.cs
│   │   ├── Bookmarks.cs
│   │   ├── BrowserItem.cs
│   │   ├── BrowserSession.cs
│   │   ├── BrowserSettings.cs
│   │   ├── CaptionContrast.cs
│   │   ├── Deckle.Browser.csproj
│   │   ├── DownloadSafety.cs
│   │   ├── ExternalLaunchRule.cs
│   │   ├── FaviconCache.cs
│   │   ├── FilterDownload.cs
│   │   ├── FilterLists.cs
│   │   ├── History.cs
│   │   ├── HistoryGroups.cs
│   │   ├── HttpsFirst.cs
│   │   ├── InstalledApps.cs
│   │   ├── MediaReading.cs
│   │   ├── PageCapture.cs
│   │   ├── PageMenu.cs
│   │   ├── PanelWidth.cs
│   │   ├── PinnedClose.cs
│   │   ├── ReaderDocument.cs
│   │   ├── RedoKey.cs
│   │   ├── RegistrableDomain.cs
│   │   ├── RequestKind.cs
│   │   ├── ResourceMerge.cs
│   │   ├── SearchEngines.cs
│   │   ├── SessionStore.cs
│   │   ├── ShortcutGroups.cs
│   │   ├── Shortcuts.cs
│   │   ├── SiteName.cs
│   │   ├── SitePermissions.cs
│   │   ├── SmoothScrollRule.cs
│   │   ├── SplitRatio.cs
│   │   ├── UboRelease.cs
│   │   ├── VideoFrame.cs
│   │   ├── WebApps.cs
│   │   └── WebEngine.cs
│   ├── Deckle.Browser.Adblock/
│   │   ├── AdblockEngine.cs
│   │   ├── Deckle.Browser.Adblock.csproj
│   │   └── NativeAdblock.cs
│   ├── Deckle.Browser.App/
│   │   ├── Strings/
│   │   │   └── en-US/
│   │   │       └── Resources.resw
│   │   ├── AccessibilityWalk.cs
│   │   ├── AdblockProbe.cs
│   │   ├── AdblockWalk.cs
│   │   ├── app.manifest
│   │   ├── App.SelfCheck.cs
│   │   ├── App.xaml
│   │   ├── App.xaml.cs
│   │   ├── AppWindowWalk.cs
│   │   ├── BrowserContribution.cs
│   │   ├── BrowserSelfCheck.cs
│   │   ├── CaptureWalk.cs
│   │   ├── ComfortWalk.cs
│   │   ├── Composition.cs
│   │   ├── CosmeticRaceWalk.cs
│   │   ├── Deckle.Browser.App.csproj
│   │   ├── DeckleBrowserAppSource.cs
│   │   ├── EngineKeys.cs
│   │   ├── GenericCosmeticWalk.cs
│   │   ├── GesturesWalk.cs
│   │   ├── HistoryWalk.cs
│   │   ├── LaunchWalk.cs
│   │   ├── NavigationSpeedWalk.cs
│   │   ├── OpenRequests.cs
│   │   ├── PinnedReturnWalk.cs
│   │   ├── Program.cs
│   │   ├── RedirectWalk.cs
│   │   ├── RenderedClock.cs
│   │   ├── RestWalk.cs
│   │   ├── SecurityWalk.cs
│   │   ├── SettingsWalk.cs
│   │   ├── SplitWalk.cs
│   │   ├── TabsWalk.cs
│   │   ├── TimedWalk.cs
│   │   ├── TypingWalk.cs
│   │   ├── UiStallProbe.cs
│   │   ├── WalkChecks.cs
│   │   ├── WalkClipboard.cs
│   │   ├── WalkMeasures.cs
│   │   ├── WindowRender.cs
│   │   └── WindowWalk.cs
│   ├── Deckle.Browser.Views/
│   │   ├── Reader/
│   │   │   ├── LICENSE
│   │   │   ├── Readability-readerable.js
│   │   │   └── Readability.js
│   │   ├── Strings/
│   │   │   └── en-US/
│   │   │       └── Resources.resw
│   │   ├── Themes/
│   │   │   └── Generic.xaml
│   │   ├── Views/
│   │   │   ├── Settings/
│   │   │   │   ├── AppsSettings.xaml
│   │   │   │   ├── AppsSettings.xaml.cs
│   │   │   │   ├── BrowserSettingsContext.cs
│   │   │   │   ├── BrowserSettingsPage.xaml
│   │   │   │   ├── BrowserSettingsPage.xaml.cs
│   │   │   │   ├── HistorySettings.xaml
│   │   │   │   ├── HistorySettings.xaml.cs
│   │   │   │   ├── PermissionsSettings.xaml
│   │   │   │   ├── PermissionsSettings.xaml.cs
│   │   │   │   ├── PrivacySettings.xaml
│   │   │   │   ├── PrivacySettings.xaml.cs
│   │   │   │   ├── ResetWheel.cs
│   │   │   │   ├── SearchSettings.xaml
│   │   │   │   ├── SearchSettings.xaml.cs
│   │   │   │   ├── ShortcutsSettings.xaml
│   │   │   │   ├── ShortcutsSettings.xaml.cs
│   │   │   │   ├── SitesSettings.xaml
│   │   │   │   └── SitesSettings.xaml.cs
│   │   │   ├── BookmarkLine.cs
│   │   │   ├── BrowserActivity.cs
│   │   │   ├── BrowserAdblock.cs
│   │   │   ├── BrowserText.cs
│   │   │   ├── BrowserWindow.Adblock.cs
│   │   │   ├── BrowserWindow.AppTitleBar.cs
│   │   │   ├── BrowserWindow.Bookmarks.cs
│   │   │   ├── BrowserWindow.Caption.cs
│   │   │   ├── BrowserWindow.Capture.cs
│   │   │   ├── BrowserWindow.ComfortReview.cs
│   │   │   ├── BrowserWindow.Find.cs
│   │   │   ├── BrowserWindow.FullScreen.cs
│   │   │   ├── BrowserWindow.Gestures.cs
│   │   │   ├── BrowserWindow.History.cs
│   │   │   ├── BrowserWindow.Media.cs
│   │   │   ├── BrowserWindow.PageMenu.cs
│   │   │   ├── BrowserWindow.PageMenuVideo.cs
│   │   │   ├── BrowserWindow.PageRules.cs
│   │   │   ├── BrowserWindow.PanelWidth.cs
│   │   │   ├── BrowserWindow.Reader.cs
│   │   │   ├── BrowserWindow.RestReview.cs
│   │   │   ├── BrowserWindow.Security.cs
│   │   │   ├── BrowserWindow.Settings.cs
│   │   │   ├── BrowserWindow.SettingsReview.cs
│   │   │   ├── BrowserWindow.Shortcuts.cs
│   │   │   ├── BrowserWindow.SmoothScroll.cs
│   │   │   ├── BrowserWindow.Split.cs
│   │   │   ├── BrowserWindow.TimedReview.cs
│   │   │   ├── BrowserWindow.TypeToFind.cs
│   │   │   ├── BrowserWindow.Ubo.cs
│   │   │   ├── BrowserWindow.WebApp.cs
│   │   │   ├── BrowserWindow.xaml
│   │   │   ├── BrowserWindow.xaml.cs
│   │   │   ├── EngineZoomKeys.cs
│   │   │   ├── FlyoutButton.cs
│   │   │   ├── HistoryLine.cs
│   │   │   ├── PanelItem.cs
│   │   │   ├── PanelResizeGrip.cs
│   │   │   ├── RoundedClip.cs
│   │   │   ├── SplitDivider.cs
│   │   │   ├── SuggestionLine.cs
│   │   │   ├── SwitchMenuItem.cs
│   │   │   ├── ubo-converter.js
│   │   │   ├── WebAppShell.cs
│   │   │   └── WebViewSettings.cs
│   │   ├── Deckle.Browser.Views.csproj
│   │   └── DeckleBrowserViewsSource.cs
│   ├── Deckle.Catalog/
│   │   ├── Composer/
│   │   │   ├── AxisTicks.cs
│   │   │   ├── CubicBezier.cs
│   │   │   ├── CurveEditor.cs
│   │   │   ├── CurveEditor.Endpoints.cs
│   │   │   ├── CurveEndpointLimits.cs
│   │   │   ├── DefaultValueText.cs
│   │   │   ├── GestureHold.cs
│   │   │   ├── HotkeyChordText.cs
│   │   │   ├── HotkeyKeyNames.cs
│   │   │   ├── InfoBarLayout.cs
│   │   │   ├── IPathControl.cs
│   │   │   ├── MagnitudeGrain.cs
│   │   │   ├── PauseScale.cs
│   │   │   ├── PauseStrip.cs
│   │   │   ├── PreviewBlock.cs
│   │   │   ├── Readout.cs
│   │   │   ├── ResetAllWording.cs
│   │   │   ├── SentinelNumberFormatter.cs
│   │   │   ├── Setting.cs
│   │   │   ├── SettingArgs.cs
│   │   │   ├── SettingDescriptor.cs
│   │   │   ├── SettingKind.cs
│   │   │   ├── SettingsComposer.Chrome.cs
│   │   │   ├── SettingsComposer.cs
│   │   │   ├── SettingsComposer.Curve.cs
│   │   │   ├── SettingsComposer.Folds.cs
│   │   │   ├── SettingsComposer.Hotkey.cs
│   │   │   ├── SettingsComposer.Inputs.cs
│   │   │   ├── SettingsComposer.Log.cs
│   │   │   ├── SettingsComposer.Numeric.cs
│   │   │   ├── SettingsPageHeader.cs
│   │   │   └── SettingsSection.cs
│   │   ├── IconPicker/
│   │   │   ├── IconChoiceView.cs
│   │   │   ├── IconPicker.cs
│   │   │   ├── IconSymbolGlyphs.cs
│   │   │   ├── IconTintPalette.cs
│   │   │   └── IconTintSwatch.cs
│   │   ├── ConfirmationService.cs
│   │   ├── ConsentService.cs
│   │   ├── Deckle.Catalog.csproj
│   │   ├── DiagnosticsRegistry.cs
│   │   ├── Glyphs.cs
│   │   ├── SettingSearchEntry.cs
│   │   ├── SettingsModuleDescriptor.cs
│   │   ├── SettingsNavigation.cs
│   │   └── TelemetryConsent.cs
│   ├── Deckle.Catalog.Themes/
│   │   ├── Deckle.Catalog.Themes.csproj
│   │   ├── Icons.xaml
│   │   └── SettingsPageHeaderBrushes.xaml
│   ├── Deckle.Composition/
│   │   ├── Core/
│   │   │   ├── HudComposition.Animations.cs
│   │   │   ├── HudComposition.Config.cs
│   │   │   ├── HudComposition.cs
│   │   │   ├── HudComposition.DigitReveal.cs
│   │   │   ├── HudComposition.Factories.cs
│   │   │   ├── HudComposition.Painting.cs
│   │   │   ├── HudComposition.ProcessingStroke.cs
│   │   │   ├── HudComposition.UtteranceCountdownVisual.cs
│   │   │   ├── HudMaterial.cs
│   │   │   ├── ProcessingVariant.cs
│   │   │   ├── UtteranceCountdownConfig.cs
│   │   │   └── UtteranceCountdownCourse.cs
│   │   ├── Primitives/
│   │   │   └── ColorSpace.cs
│   │   └── Deckle.Composition.csproj
│   ├── Deckle.Contributions/
│   │   ├── ContributedWalk.cs
│   │   ├── ContributedWindow.cs
│   │   ├── ContributionHost.cs
│   │   ├── ContributionHost.Tray.cs
│   │   ├── ContributionHost.Windows.cs
│   │   ├── ContributionRegistrationException.cs
│   │   ├── ContributionTrayEntry.cs
│   │   ├── ContributionValidation.cs
│   │   ├── Deckle.Contributions.csproj
│   │   ├── DeckleContributionsSource.cs
│   │   ├── IContribution.cs
│   │   ├── IContributionContext.cs
│   │   └── IContributionHostServices.cs
│   ├── Deckle.Core/
│   │   ├── Design/
│   │   │   ├── Dpi.cs
│   │   │   └── Spacing.cs
│   │   ├── Hotkeys/
│   │   │   ├── HotkeyChord.cs
│   │   │   └── HotkeyModifiers.cs
│   │   ├── Icons/
│   │   │   ├── IconChoice.cs
│   │   │   ├── IconSymbol.cs
│   │   │   └── IconTint.cs
│   │   ├── Interop/
│   │   │   ├── NativeMethods.Audio.cs
│   │   │   ├── NativeMethods.cs
│   │   │   ├── NativeMethods.Input.cs
│   │   │   ├── NativeMethods.Shell.cs
│   │   │   ├── NativeMethods.WindowHost.cs
│   │   │   ├── NativeMethods.Windowing.cs
│   │   │   ├── Structs.cs
│   │   │   ├── UIAutomation.cs
│   │   │   ├── UIAutomation.Text.cs
│   │   │   └── Win32Clipboard.cs
│   │   ├── Io/
│   │   │   ├── Downloader.cs
│   │   │   ├── FolderNameOrder.cs
│   │   │   ├── FolderPaths.cs
│   │   │   └── ProvisioningResult.cs
│   │   ├── Navigation/
│   │   │   └── NavigationHistory.cs
│   │   ├── Paths/
│   │   │   ├── AppIdentity.cs
│   │   │   ├── AppPaths.cs
│   │   │   ├── AppRoots.cs
│   │   │   ├── DefaultDataRoot.cs
│   │   │   └── ModuleDirectoryName.cs
│   │   ├── CorpusPaths.cs
│   │   ├── Deckle.Core.csproj
│   │   └── JsonSettingsStore.cs
│   ├── Deckle.Diagnostics/
│   │   ├── Sinks/
│   │   │   ├── BoundedWriteQueue.cs
│   │   │   ├── JsonlAppendStream.cs
│   │   │   ├── JsonlLineSerializer.cs
│   │   │   ├── JsonlRotationPolicy.cs
│   │   │   ├── JsonlSchema.cs
│   │   │   ├── JsonlSink.cs
│   │   │   ├── LogWindowSink.cs
│   │   │   ├── OffWorkerReport.cs
│   │   │   └── RoutedJsonlSink.cs
│   │   ├── CommandLineSwitches.cs
│   │   ├── CrashDumpCapture.cs
│   │   ├── CrashRelaunchPolicy.cs
│   │   ├── Deckle.Diagnostics.csproj
│   │   ├── DeckleCancellationSource.cs
│   │   ├── DeckleDiagnosticsSource.cs
│   │   ├── DeckleEventSource.cs
│   │   ├── DeckleHotLoopSource.cs
│   │   ├── DeckleNetworkSource.cs
│   │   ├── DeckleResourceSource.cs
│   │   ├── DeckleSettingsUxSource.cs
│   │   ├── DeckleThemeSource.cs
│   │   ├── DeckleThreadingSource.cs
│   │   ├── DeckleWindowingSource.cs
│   │   ├── DiagnosticsFiles.cs
│   │   ├── DispatchEventListener.cs
│   │   ├── EventEntry.cs
│   │   ├── ExceptionTypeName.cs
│   │   ├── GLOSSARY.md  — glossary-deckle-diagnostics Observability vocabulary for the Diagnostics family, .Logging and .Telemetry in…
│   │   ├── IFlushableLogSink.cs
│   │   ├── ILogSink.cs
│   │   ├── ILogWindowSink.cs
│   │   ├── Keywords.cs
│   │   ├── LogLineFormatter.cs
│   │   ├── LoopPulse.cs
│   │   ├── NoteFile.cs
│   │   ├── ObservationKind.cs
│   │   ├── OperationalLogAdmission.cs
│   │   ├── PathRedaction.cs
│   │   ├── RunMarker.cs
│   │   ├── SurvivedExceptionLedger.cs
│   │   ├── UserIncidentRegistry.cs
│   │   ├── UserIncidents.cs
│   │   ├── WindowingProbe.cs
│   │   └── WorkId.cs
│   ├── Deckle.Diagnostics.Logging/
│   │   ├── Ui/
│   │   │   └── Collections/
│   │   │       └── RangeObservableCollection.cs
│   │   ├── AmbientCaptureGate.cs
│   │   ├── ApplicationLogSink.cs
│   │   ├── Deckle.Diagnostics.Logging.csproj
│   │   ├── LogAutoScroll.cs
│   │   ├── LogFilterDimension.cs
│   │   ├── LogFilterSelection.cs
│   │   ├── LogFilterToken.cs
│   │   ├── LoggingSettings.cs
│   │   ├── LoggingSettingsService.cs
│   │   ├── LogTransfer.cs
│   │   ├── LogWindowFilterSession.cs
│   │   └── TranscriptionActivityScope.cs
│   ├── Deckle.Diagnostics.Logging.Views/
│   │   ├── Controls/
│   │   │   ├── LogFilterBar.xaml
│   │   │   └── LogFilterBar.xaml.cs
│   │   ├── Strings/
│   │   │   └── en-US/
│   │   │       └── Resources.resw
│   │   ├── Deckle.Diagnostics.Logging.Views.csproj
│   │   ├── DiagnosticsPage.xaml
│   │   ├── DiagnosticsPage.xaml.cs
│   │   ├── DiagnosticsSettingsModule.cs
│   │   ├── DiagnosticsViewModel.cs
│   │   ├── DiagnosticsViewModel.Settings.cs
│   │   └── SettingsSearch.cs
│   ├── Deckle.Diagnostics.Telemetry/
│   │   ├── Deckle.Diagnostics.Telemetry.csproj
│   │   ├── TelemetryListenerBootstrap.cs
│   │   ├── TelemetrySettings.cs
│   │   └── TelemetrySettingsService.cs
│   ├── Deckle.FolderMap/
│   │   ├── Deckle.FolderMap.csproj
│   │   ├── DeckleFolderMapSource.cs
│   │   ├── FrontMatter.cs
│   │   ├── MapConventions.cs
│   │   ├── MapFileFacts.cs
│   │   ├── MapFileFamily.cs
│   │   ├── MapFileReader.cs
│   │   ├── MapFolderWalk.cs
│   │   ├── MapHeader.cs
│   │   ├── MapHeaderReader.cs
│   │   ├── MapInventory.cs
│   │   ├── MapInventoryBuilder.cs
│   │   ├── MapItem.cs
│   │   ├── MapItemKind.cs
│   │   ├── MapLink.cs
│   │   ├── MapLinkReader.cs
│   │   ├── MapListFilter.cs
│   │   ├── MapListOrder.cs
│   │   ├── MapNeighbourhood.cs
│   │   ├── MapSection.cs
│   │   ├── MapSkip.cs
│   │   ├── McpDeclarations.cs
│   │   └── TokenEstimate.cs
│   ├── Deckle.Folders/
│   │   ├── AddedFolders/
│   │   │   ├── AddedFolder.cs
│   │   │   ├── AddedFolderReach.cs
│   │   │   ├── AddedFolderStore.cs
│   │   │   ├── DeckleFoldersSource.AddedFolders.cs
│   │   │   ├── FolderGroup.cs
│   │   │   ├── FolderGrouping.cs
│   │   │   ├── FolderIconRule.cs
│   │   │   └── FolderTintPick.cs
│   │   ├── Browsing/
│   │   │   ├── AddressResolver.cs
│   │   │   ├── AddressShortForm.cs
│   │   │   ├── DeckleFoldersSource.FileRecycling.cs
│   │   │   ├── Destination.cs
│   │   │   ├── FolderArrangement.cs
│   │   │   ├── FolderListing.cs
│   │   │   ├── FolderPlace.cs
│   │   │   ├── FolderPoster.cs
│   │   │   ├── ItemLabels.cs
│   │   │   └── MapItemArrangement.cs
│   │   ├── Formatting/
│   │   │   ├── EntryFormat.cs
│   │   │   └── SelectionSummary.cs
│   │   ├── Icons/
│   │   │   ├── DeckleFoldersSource.Previews.cs
│   │   │   ├── FileContentPresence.cs
│   │   │   ├── FileIconKey.cs
│   │   │   ├── FileThumbnailProbe.cs
│   │   │   ├── MemoryBoundedCache.cs
│   │   │   ├── PdfFirstPageReader.cs
│   │   │   ├── ShellImage.cs
│   │   │   ├── ShellImageNativeMethods.cs
│   │   │   ├── ShellImagePixels.cs
│   │   │   ├── ShellImageReader.cs
│   │   │   ├── ShellWorkQueue.cs
│   │   │   └── TextPreviewReader.cs
│   │   ├── Launching/
│   │   │   ├── ClickSetting.cs
│   │   │   ├── DeckleFoldersSource.Launching.cs
│   │   │   ├── FileLauncher.cs
│   │   │   └── ShellFileLauncher.cs
│   │   ├── Marks/
│   │   │   └── FileMarkStore.cs
│   │   ├── Photos/
│   │   │   ├── ApplyFailure.cs
│   │   │   ├── CaptureData.cs
│   │   │   ├── CaptureDataFormat.cs
│   │   │   ├── CaptureDataReader.cs
│   │   │   ├── DeckleFoldersSource.PhotoDescriptions.cs
│   │   │   ├── DeckleFoldersSource.Photos.cs
│   │   │   ├── FolderDataKey.cs
│   │   │   ├── IPhotoDescriber.cs
│   │   │   ├── ItemDescriptionStore.cs
│   │   │   ├── MarksApplier.cs
│   │   │   ├── PhotoArrangement.cs
│   │   │   ├── PhotoDescriber.cs
│   │   │   ├── PhotoDescription.cs
│   │   │   ├── PhotoDescriptionModelChoice.cs
│   │   │   ├── PhotoDescriptionPrompt.cs
│   │   │   ├── PhotoDescriptionQueue.cs
│   │   │   ├── PhotoDescriptionRun.cs
│   │   │   ├── PhotoFolder.cs
│   │   │   ├── PhotoFormats.cs
│   │   │   ├── PhotoPictureReducer.cs
│   │   │   ├── PhotoRenamer.cs
│   │   │   ├── PhotoRenameRule.cs
│   │   │   ├── PhotoSidecars.cs
│   │   │   └── VideoDuration.cs
│   │   ├── Properties/
│   │   │   ├── DeckleFoldersSource.Agents.cs
│   │   │   ├── DeckleFoldersSource.Properties.cs
│   │   │   ├── DeckleFoldersSource.ViewProperties.cs
│   │   │   ├── ItemProperty.cs
│   │   │   ├── ItemPropertyStore.cs
│   │   │   └── ViewProperties.cs
│   │   ├── Recycling/
│   │   │   ├── DeckleFoldersSource.Recycling.cs
│   │   │   ├── RecycleBin.cs
│   │   │   ├── ShellFileOperationInterop.cs
│   │   │   └── ShellRecycleBin.cs
│   │   ├── Sample/
│   │   │   ├── MapSampleFolder.cs
│   │   │   ├── SampleFolder.cs
│   │   │   ├── SamplePdf.cs
│   │   │   ├── SamplePhotos.cs
│   │   │   └── SizesSample.cs
│   │   ├── Search/
│   │   │   ├── DeckleFoldersSource.Search.cs
│   │   │   ├── ICommandPaletteProbe.cs
│   │   │   ├── PackagedCommandPaletteProbe.cs
│   │   │   ├── PowerToysInstallPage.cs
│   │   │   └── SearchRouting.cs
│   │   ├── Sizes/
│   │   │   ├── FolderReader.cs
│   │   │   ├── HeaviestFiles.cs
│   │   │   ├── HeavyFile.cs
│   │   │   ├── ScanCounters.cs
│   │   │   ├── SizeAnalysisMoment.cs
│   │   │   ├── SizeNode.cs
│   │   │   ├── SizeProgress.cs
│   │   │   ├── SizeReport.cs
│   │   │   ├── SizeReportReuse.cs
│   │   │   ├── SizeScan.cs
│   │   │   ├── SizeScanGate.cs
│   │   │   └── SizeScanOptions.cs
│   │   ├── Songs/
│   │   │   ├── DeckleFoldersSource.Songs.cs
│   │   │   ├── ISongTagSource.cs
│   │   │   ├── SongFormats.cs
│   │   │   ├── SongReader.cs
│   │   │   ├── SongTags.cs
│   │   │   └── WindowsSongTagSource.cs
│   │   ├── Deckle.Folders.csproj
│   │   ├── DeckleFoldersSource.cs
│   │   └── DeckleFoldersSource.SilentFailures.cs
│   ├── Deckle.Folders.App/
│   │   ├── app.manifest
│   │   ├── App.SelfCheck.cs
│   │   ├── App.xaml
│   │   ├── App.xaml.cs
│   │   ├── Composition.cs
│   │   ├── Deckle.Folders.App.csproj
│   │   ├── DeckleFoldersAppSource.cs
│   │   ├── FoldersContribution.cs
│   │   ├── FoldersDataMigration.cs
│   │   ├── FoldersSelfCheck.AddedFolders.cs
│   │   ├── FoldersSelfCheck.AddressCompletion.cs
│   │   ├── FoldersSelfCheck.Chrome.cs
│   │   ├── FoldersSelfCheck.ContentBar.cs
│   │   ├── FoldersSelfCheck.cs
│   │   ├── FoldersSelfCheck.Details.cs
│   │   ├── FoldersSelfCheck.FileKeys.cs
│   │   ├── FoldersSelfCheck.FileSelection.cs
│   │   ├── FoldersSelfCheck.FolderIcons.cs
│   │   ├── FoldersSelfCheck.Groups.cs
│   │   ├── FoldersSelfCheck.Map.cs
│   │   ├── FoldersSelfCheck.Photos.cs
│   │   ├── FoldersSelfCheck.Posters.cs
│   │   ├── FoldersSelfCheck.Previews.cs
│   │   ├── FoldersSelfCheck.Properties.cs
│   │   ├── FoldersSelfCheck.Reading.cs
│   │   ├── FoldersSelfCheck.Search.cs
│   │   ├── FoldersSelfCheck.Sizes.cs
│   │   ├── FoldersSelfCheck.ViewProperties.cs
│   │   ├── FoldersSelfCheck.Widths.cs
│   │   ├── FoldersWalkContext.cs
│   │   ├── LlmPhotoDescriptionModel.cs
│   │   └── Program.cs
│   ├── Deckle.Folders.Cli/
│   │   ├── Strings/
│   │   │   └── Wording.resx
│   │   ├── AgentCommandHandler.cs
│   │   ├── AgentServices.cs
│   │   ├── CommandCatalog.cs
│   │   ├── CommandContext.cs
│   │   ├── CommandFailure.cs
│   │   ├── CommandLineParser.cs
│   │   ├── CommandSpec.cs
│   │   ├── Deckle.Folders.Cli.csproj
│   │   ├── DescribeCommands.cs
│   │   ├── HelpText.cs
│   │   ├── ItemPaths.cs
│   │   ├── JsonOutput.cs
│   │   ├── LabelsCommands.cs
│   │   ├── ListCommands.cs
│   │   ├── MapCommands.cs
│   │   ├── MarkCommands.cs
│   │   ├── Program.cs
│   │   ├── PropertyLookup.cs
│   │   ├── PropsCommands.cs
│   │   ├── RenameCommands.cs
│   │   ├── RenamePatternCommands.cs
│   │   ├── SizesCommands.cs
│   │   ├── SortCommands.cs
│   │   ├── SyncProgress.cs
│   │   └── Wording.cs
│   ├── Deckle.Folders.Views/
│   │   ├── Address/
│   │   │   ├── AddressBar.Icon.cs
│   │   │   ├── AddressBar.SegmentWidth.cs
│   │   │   ├── AddressBar.xaml
│   │   │   ├── AddressBar.xaml.cs
│   │   │   └── AddressCrumb.cs
│   │   ├── Details/
│   │   │   ├── DetailsSheet.cs
│   │   │   ├── FileDetailsSections.cs
│   │   │   ├── FileReading.cs
│   │   │   ├── FolderSizeCell.cs
│   │   │   ├── FolderSizes.cs
│   │   │   ├── LabelChips.cs
│   │   │   ├── LinkList.cs
│   │   │   ├── PropertiesEditor.cs
│   │   │   ├── PropertiesEditor.Render.cs
│   │   │   ├── PropertiesEditor.Review.cs
│   │   │   └── WrapLayout.cs
│   │   ├── Home/
│   │   │   ├── HomeView.xaml
│   │   │   └── HomeView.xaml.cs
│   │   ├── Icons/
│   │   │   ├── IFileIconProvider.cs
│   │   │   └── ShellFileIconProvider.cs
│   │   ├── Search/
│   │   │   └── FoldersWindow.Search.cs
│   │   ├── Strings/
│   │   │   └── en-US/
│   │   │       └── Resources.resw
│   │   ├── Themes/
│   │   │   └── Generic.xaml
│   │   ├── Tools/
│   │   │   ├── Files/
│   │   │   │   ├── FileDetails.cs
│   │   │   │   ├── FileGroup.cs
│   │   │   │   ├── FileListCells.cs
│   │   │   │   ├── FileRow.cs
│   │   │   │   ├── FileRowStored.cs
│   │   │   │   ├── FileRowTemplates.xaml
│   │   │   │   ├── FileRowTemplates.xaml.cs
│   │   │   │   ├── FilesReview.cs
│   │   │   │   ├── FilesTool.cs
│   │   │   │   ├── FilesView.Actions.cs
│   │   │   │   ├── FilesView.Columns.cs
│   │   │   │   ├── FilesView.Measure.cs
│   │   │   │   ├── FilesView.Menu.cs
│   │   │   │   ├── FilesView.Photo.cs
│   │   │   │   ├── FilesView.Properties.cs
│   │   │   │   ├── FilesView.Rename.cs
│   │   │   │   ├── FilesView.Review.cs
│   │   │   │   ├── FilesView.xaml
│   │   │   │   ├── FilesView.xaml.cs
│   │   │   │   ├── ListColumn.cs
│   │   │   │   ├── SelectionDetails.cs
│   │   │   │   └── TrimmedNameToolTip.cs
│   │   │   ├── Map/
│   │   │   │   ├── MapDetails.cs
│   │   │   │   ├── MapKindText.cs
│   │   │   │   ├── MapLinkGraph.cs
│   │   │   │   ├── MapLinkType.cs
│   │   │   │   ├── MapPanelSection.cs
│   │   │   │   ├── MapReview.cs
│   │   │   │   ├── MapRow.cs
│   │   │   │   ├── MapRowGroup.cs
│   │   │   │   ├── MapTool.cs
│   │   │   │   ├── MapView.Menu.cs
│   │   │   │   ├── MapView.Open.cs
│   │   │   │   ├── MapView.xaml
│   │   │   │   └── MapView.xaml.cs
│   │   │   ├── Photos/
│   │   │   │   ├── PhotoDescriptions.cs
│   │   │   │   ├── PhotoDescriptionSection.cs
│   │   │   │   ├── PhotoDetails.cs
│   │   │   │   ├── PhotoGlyphs.cs
│   │   │   │   ├── PhotosReview.cs
│   │   │   │   ├── PhotosTool.cs
│   │   │   │   ├── PhotosView.Describe.cs
│   │   │   │   ├── PhotosView.Large.cs
│   │   │   │   ├── PhotosView.Menu.cs
│   │   │   │   ├── PhotosView.Properties.cs
│   │   │   │   ├── PhotosView.Rename.cs
│   │   │   │   ├── PhotosView.Review.cs
│   │   │   │   ├── PhotosView.Rows.cs
│   │   │   │   ├── PhotosView.xaml
│   │   │   │   ├── PhotosView.xaml.cs
│   │   │   │   ├── PhotoText.cs
│   │   │   │   ├── PhotoTile.cs
│   │   │   │   └── PhotoTileGroup.cs
│   │   │   ├── Sizes/
│   │   │   │   ├── SizesFilesHost.cs
│   │   │   │   ├── SizesPanel.xaml
│   │   │   │   ├── SizesPanel.xaml.cs
│   │   │   │   ├── SizesReview.cs
│   │   │   │   ├── SizesTool.cs
│   │   │   │   └── SizesView.cs
│   │   │   ├── ApplySummary.cs
│   │   │   ├── ClickToOpen.cs
│   │   │   ├── ContentBar.xaml
│   │   │   ├── ContentBar.xaml.cs
│   │   │   ├── FileMarkQueue.cs
│   │   │   ├── FoldersToolCatalog.cs
│   │   │   ├── IFoldersTool.cs
│   │   │   ├── ItemMenu.cs
│   │   │   ├── ItemMenuButton.xaml
│   │   │   ├── ItemMenuButton.xaml.cs
│   │   │   ├── ReadingPlaceholder.xaml
│   │   │   ├── ReadingPlaceholder.xaml.cs
│   │   │   ├── RenameByDateDialog.cs
│   │   │   └── ToolPlaceholderView.cs
│   │   ├── Deckle.Folders.Views.csproj
│   │   ├── FolderGroupDialog.cs
│   │   ├── FoldersGlyphs.cs
│   │   ├── FoldersText.cs
│   │   ├── FoldersWindow.ApplyMarks.cs
│   │   ├── FoldersWindow.Chrome.Review.cs
│   │   ├── FoldersWindow.ContentBar.cs
│   │   ├── FoldersWindow.External.cs
│   │   ├── FoldersWindow.FolderIcon.cs
│   │   ├── FoldersWindow.Folders.cs
│   │   ├── FoldersWindow.FolderTree.cs
│   │   ├── FoldersWindow.Gestures.cs
│   │   ├── FoldersWindow.Groups.cs
│   │   ├── FoldersWindow.Home.cs
│   │   ├── FoldersWindow.Navigation.cs
│   │   ├── FoldersWindow.Review.cs
│   │   ├── FoldersWindow.Review.Properties.cs
│   │   ├── FoldersWindow.Tools.cs
│   │   ├── FoldersWindow.Widths.cs
│   │   ├── FoldersWindow.xaml
│   │   ├── FoldersWindow.xaml.cs
│   │   ├── FolderTreeEntry.cs
│   │   └── RadioChoiceMenuItem.cs
│   ├── Deckle.Home/
│   │   ├── Plan/
│   │   │   └── home.space-plan.json
│   │   ├── Schema/
│   │   │   ├── README.md
│   │   │   ├── schema-annotations.json
│   │   │   └── schema-manifest.json
│   │   ├── Terms/
│   │   │   ├── terms.en.json
│   │   │   └── terms.fr.json
│   │   ├── Deckle.Home.csproj
│   │   ├── DeckleHomeSource.cs
│   │   ├── GLOSSARY.md  — glossary-deckle-home Home inventory vocabulary. It defines the inventory code and the Home surface,…
│   │   ├── HomeBodyEditor.cs
│   │   ├── HomeCode.cs
│   │   ├── HomeCollectionWriter.cs
│   │   ├── HomeDeleteRefusalReasons.cs
│   │   ├── HomeGestures.cs
│   │   ├── HomeMcp.cs
│   │   ├── HomeObjects.cs
│   │   ├── HomePartialWriteException.cs
│   │   ├── HomePropertyWriter.cs
│   │   ├── HomeRelationEdits.cs
│   │   ├── HomeRequests.cs
│   │   ├── HomeRuntimeProvider.cs
│   │   ├── HomeSchema.cs
│   │   ├── HomeSchemaRuntime.cs
│   │   ├── HomeSchemaTargetData.cs
│   │   ├── HomeSearch.cs
│   │   ├── HomeTerms.cs
│   │   ├── HomeToolCatalog.cs
│   │   ├── HomeTypedToolCatalog.cs
│   │   └── OPERATIONS.md
│   ├── Deckle.Hosting/
│   │   ├── SelfCheck/
│   │   │   ├── CaptureFlatness.cs
│   │   │   ├── ElementImage.cs
│   │   │   ├── OffscreenWindow.cs
│   │   │   ├── SelfCheckCapture.cs
│   │   │   ├── SelfCheckDataRootGate.cs
│   │   │   ├── SelfCheckPerf.cs
│   │   │   ├── SelfCheckProcess.cs
│   │   │   ├── SelfCheckReport.cs
│   │   │   └── SelfCheckTarget.cs
│   │   ├── Deckle.Hosting.csproj
│   │   ├── DiagnosticsHost.cs
│   │   ├── ProcessVersion.cs
│   │   ├── ResidentInstance.cs
│   │   ├── StagedUpdate.cs
│   │   ├── WindowLifecycle.cs
│   │   ├── WindowPlacement.cs
│   │   └── WindowTheme.cs
│   ├── Deckle.Hud/
│   │   ├── Chrono/
│   │   │   ├── ChronoDigits.cs
│   │   │   ├── GLOSSARY.md  — glossary-deckle-hud-chrono Chrono HUD element vocabulary. It names the face's eight elements and the accen…
│   │   │   ├── HudChrono.Clock.cs
│   │   │   ├── HudChrono.Reveal.cs
│   │   │   ├── HudChrono.RevealMask.cs
│   │   │   ├── HudChrono.Stroke.cs
│   │   │   ├── HudChrono.UtteranceCountdown.cs
│   │   │   ├── HudChrono.xaml
│   │   │   ├── HudChrono.xaml.cs
│   │   │   └── UtteranceCountdownState.cs
│   │   ├── Model/
│   │   │   ├── HudHidePolicy.cs
│   │   │   ├── HudPalette.cs
│   │   │   ├── HudState.cs
│   │   │   └── MessageKind.cs
│   │   ├── Transcript/
│   │   │   ├── TranscriptPanelLayout.cs
│   │   │   ├── TranscriptPanelWindow.Proximity.cs
│   │   │   ├── TranscriptPanelWindow.Theme.cs
│   │   │   ├── TranscriptPanelWindow.xaml
│   │   │   ├── TranscriptPanelWindow.xaml.cs
│   │   │   └── TranscriptSubjectBreaks.cs
│   │   ├── Windows/
│   │   │   ├── ActiveMicaBackdrop.cs
│   │   │   ├── AnimationPreference.cs
│   │   │   ├── HudOverlayManager.cs
│   │   │   ├── HudOverlayWindow.xaml
│   │   │   ├── HudOverlayWindow.xaml.cs
│   │   │   ├── HudWindow.Fade.cs
│   │   │   ├── HudWindow.Proximity.cs
│   │   │   ├── HudWindow.State.cs
│   │   │   ├── HudWindow.Windowing.cs
│   │   │   ├── HudWindow.xaml
│   │   │   ├── HudWindow.xaml.cs
│   │   │   ├── ProximityFade.cs
│   │   │   └── WindowSlideAnimator.cs
│   │   ├── AnimationGate.cs
│   │   ├── Deckle.Hud.csproj
│   │   ├── DeckleHudSource.cs
│   │   ├── HudFirstFrameProbe.cs
│   │   ├── HudMessage.xaml
│   │   ├── HudMessage.xaml.cs
│   │   └── ProximityRollupAggregator.cs
│   ├── Deckle.Inference.Onnx/
│   │   ├── Deckle.Inference.Onnx.csproj
│   │   ├── HalfConversion.cs
│   │   ├── OnnxDeviceUnavailableException.cs
│   │   ├── OnnxExecutionTarget.cs
│   │   ├── OnnxModelSession.cs
│   │   ├── OnnxSessionOptions.cs
│   │   ├── OnnxTensorInfo.cs
│   │   ├── OnnxTensorInput.cs
│   │   └── OnnxTensorOutput.cs
│   ├── Deckle.Input/
│   │   ├── Injection/
│   │   │   ├── MouseInjector.cs
│   │   │   └── PrecisionTouchpadInjector.cs
│   │   ├── Interop/
│   │   │   ├── HidInterop.cs
│   │   │   ├── LowLevelMouseHookInterop.cs
│   │   │   ├── PrecisionTouchpadSystemParameters.cs
│   │   │   ├── RawInputInterop.cs
│   │   │   ├── SendInputInterop.cs
│   │   │   ├── SyntheticTouchpadInterop.cs
│   │   │   └── WinEventInterop.cs
│   │   ├── Keyboard/
│   │   │   ├── FocusEventCoalescer.cs
│   │   │   ├── IKeyboardInputHost.cs
│   │   │   ├── IWheelInterceptor.cs
│   │   │   ├── KeyboardInputHost.cs
│   │   │   ├── KeyboardInputHost.FocusHooks.cs
│   │   │   ├── KeyboardInputHost.Health.cs
│   │   │   ├── KeyboardInputHost.LifecycleAndWindow.cs
│   │   │   ├── KeyboardInputHost.MouseHook.cs
│   │   │   ├── KeyboardInputHost.RawInput.cs
│   │   │   ├── KeyboardInputHost.Rollup.cs
│   │   │   ├── KeyboardInputHost.WheelObservations.cs
│   │   │   ├── KeyboardKeyEvent.cs
│   │   │   ├── MouseInteractionRouter.cs
│   │   │   ├── MouseWheelEvent.cs
│   │   │   ├── RepeatingIncident.cs
│   │   │   ├── WheelEventQueue.cs
│   │   │   └── WheelObservationBuffer.cs
│   │   ├── Touchpad/
│   │   │   ├── ContactFrame.cs
│   │   │   ├── ContactFrameAssembler.cs
│   │   │   ├── TouchpadCapabilities.cs
│   │   │   ├── TouchpadContact.cs
│   │   │   ├── TouchpadParser.cs
│   │   │   └── TouchpadReport.cs
│   │   ├── Deckle.Input.csproj
│   │   ├── DeckleInputSource.cs
│   │   ├── GLOSSARY.md  — glossary-deckle-input Input-layer vocabulary. It defines the contact frame, the unit assembled from o…
│   │   └── RawInputHost.cs
│   ├── Deckle.Input.PrecisionScroll/
│   │   ├── Engine/
│   │   │   ├── IPrecisionScrollEngine.cs
│   │   │   ├── PrecisionScrollEngine.cs
│   │   │   ├── PrecisionScrollGesture.cs
│   │   │   └── WheelTickQueue.cs
│   │   ├── Strings/
│   │   │   └── en-US/
│   │   │       └── Resources.resw
│   │   ├── Ui/
│   │   │   ├── PrecisionScrollPage.xaml
│   │   │   └── PrecisionScrollPage.xaml.cs
│   │   ├── ViewModels/
│   │   │   ├── PrecisionScrollViewModel.cs
│   │   │   ├── PrecisionScrollViewModel.Settings.cs
│   │   │   └── PrecisionScrollViewModel.Tuning.cs
│   │   ├── Deckle.Input.PrecisionScroll.csproj
│   │   ├── DecklePrecisionScrollSource.cs
│   │   ├── PrecisionScrollRuntime.cs
│   │   ├── PrecisionScrollSettings.cs
│   │   ├── PrecisionScrollSettingsModule.cs
│   │   ├── PrecisionScrollSettingsService.cs
│   │   ├── PrecisionScrollTuning.cs
│   │   └── SettingsSearch.cs
│   ├── Deckle.Input.Trackpad/
│   │   ├── Acts/
│   │   │   └── WindowsGestureNeutralizer.cs
│   │   ├── Engine/
│   │   │   ├── ThreeFingerDragRecognizer.cs
│   │   │   └── TrackpadEngine.cs
│   │   ├── Strings/
│   │   │   └── en-US/
│   │   │       └── Resources.resw
│   │   ├── Ui/
│   │   │   ├── TrackpadPage.xaml
│   │   │   └── TrackpadPage.xaml.cs
│   │   ├── ViewModels/
│   │   │   ├── TrackpadViewModel.cs
│   │   │   └── TrackpadViewModel.Settings.cs
│   │   ├── Deckle.Input.Trackpad.csproj
│   │   ├── DeckleTrackpadSource.cs
│   │   ├── GLOSSARY.md  — glossary-deckle-input-trackpad Trackpad gesture vocabulary. It defines the recognizer, the state machine that…
│   │   ├── SettingsSearch.cs
│   │   ├── TrackpadSettings.cs
│   │   ├── TrackpadSettingsModule.cs
│   │   └── TrackpadSettingsService.cs
│   ├── Deckle.Install/
│   │   ├── Deckle.Install.csproj
│   │   ├── FolderSafety.cs
│   │   ├── InstallFailureText.cs
│   │   ├── InstallPaths.cs
│   │   ├── MachineRequirements.cs
│   │   ├── ReleaseResolver.cs
│   │   ├── RunningProcesses.cs
│   │   ├── Shortcut.cs
│   │   ├── UninstallEntry.cs
│   │   └── UserEnvironment.cs
│   ├── Deckle.Installer/
│   │   ├── Install/
│   │   │   ├── CliArgs.cs
│   │   │   ├── InstallFlow.cs
│   │   │   └── Uninstaller.cs
│   │   ├── Io/
│   │   │   └── Downloader.cs
│   │   ├── Ui/
│   │   │   ├── MessageDialog.cs
│   │   │   └── ProgressWindow.cs
│   │   ├── app.manifest
│   │   ├── Deckle.Installer.csproj
│   │   ├── InstallLog.cs
│   │   └── Program.cs
│   ├── Deckle.Lighting/
│   │   ├── Hue/
│   │   │   ├── HueBridge.cs
│   │   │   ├── HueBridgeClient.cs
│   │   │   ├── HueBridgeClient.Dtos.cs
│   │   │   ├── HueBridgeClient.Identity.cs
│   │   │   ├── HueBridgeClient.LightState.cs
│   │   │   ├── HueBridgeClient.Pairing.cs
│   │   │   ├── HueBridgeClient.V2.cs
│   │   │   ├── HueClientKeyStore.cs
│   │   │   ├── HueColorMath.cs
│   │   │   ├── HueCredentialVault.cs
│   │   │   ├── HueDiscovery.cs
│   │   │   ├── HueEntertainmentArea.cs
│   │   │   ├── HueEntertainmentFrameBuilder.cs
│   │   │   ├── HueEntertainmentLightOutput.cs
│   │   │   ├── HueEntertainmentTransport.cs
│   │   │   ├── HueGroup.cs
│   │   │   ├── HueLight.cs
│   │   │   ├── HueLightOutputFactory.cs
│   │   │   ├── HueLightState.cs
│   │   │   ├── HueLightStateRestorer.cs
│   │   │   ├── HueLocalDiscovery.cs
│   │   │   └── HueLocalDiscovery.Interop.cs
│   │   ├── Deckle.Lighting.csproj
│   │   ├── DeckleLightingSource.cs
│   │   ├── DeckleLightingSource.Discovery.cs
│   │   ├── DeckleLightingSource.Entertainment.cs
│   │   ├── DeckleLightingSource.GroupsAndColor.cs
│   │   ├── DeckleLightingSource.Inventory.cs
│   │   ├── DeckleLightingSource.Pairing.cs
│   │   ├── ILightOutput.cs
│   │   ├── LightColor.cs
│   │   └── LightDescriptor.cs
│   ├── Deckle.Lighting.Ambient/
│   │   ├── Engine/
│   │   │   ├── AmbientBlackLatch.cs
│   │   │   ├── AmbientBrightnessCurve.cs
│   │   │   ├── AmbientColorPipeline.cs
│   │   │   ├── AmbientColorSmoother.cs
│   │   │   ├── AmbientEngine.CaptureEvents.cs
│   │   │   ├── AmbientEngine.CaptureRate.cs
│   │   │   ├── AmbientEngine.cs
│   │   │   ├── AmbientEngine.FirstFrame.cs
│   │   │   ├── AmbientEngine.Heartbeat.cs
│   │   │   ├── AmbientEngine.Lifecycle.cs
│   │   │   ├── AmbientEngine.MultiLightPush.cs
│   │   │   ├── AmbientEngine.PreviewScan.cs
│   │   │   ├── AmbientEngine.PushHealth.cs
│   │   │   ├── AmbientEngine.PushLoop.cs
│   │   │   ├── AmbientEngineState.cs
│   │   │   ├── AmbientHeartbeatWindow.cs
│   │   │   ├── AmbientPreviewHealth.cs
│   │   │   ├── AmbientPushCadence.cs
│   │   │   ├── AmbientPushGate.cs
│   │   │   ├── AmbientStartFailure.cs
│   │   │   ├── AmbientZoneSampler.cs
│   │   │   ├── HueEndpointResolver.cs
│   │   │   ├── HueGroupSelection.cs
│   │   │   ├── HuePairingService.cs
│   │   │   ├── LightPlacementResolver.cs
│   │   │   ├── LightZone.cs
│   │   │   ├── LightZoneAssignment.cs
│   │   │   ├── LightZoneSuggester.cs
│   │   │   └── SrgbColor.cs
│   │   ├── AmbientCaptureCap.cs
│   │   ├── AmbientCaptureTarget.cs
│   │   ├── AmbientSettings.cs
│   │   ├── AmbientSettingsService.cs
│   │   ├── AmbientStartSettings.cs
│   │   ├── Deckle.Lighting.Ambient.csproj
│   │   ├── DeckleAmbientSource.CaptureAndSampling.cs
│   │   ├── DeckleAmbientSource.CaptureRate.cs
│   │   ├── DeckleAmbientSource.cs
│   │   ├── DeckleAmbientSource.Lifecycle.cs
│   │   ├── DeckleAmbientSource.LightPlacement.cs
│   │   ├── DeckleAmbientSource.Pairing.cs
│   │   ├── DeckleAmbientSource.PreviewScan.cs
│   │   ├── DeckleAmbientSource.Push.cs
│   │   ├── DeckleAmbientSource.UiAndSettings.cs
│   │   └── IAmbientEngineHost.cs
│   ├── Deckle.Lighting.Ambient.Views/
│   │   ├── Controls/
│   │   │   ├── AmbientPreviewCard.xaml
│   │   │   ├── AmbientPreviewCard.xaml.cs
│   │   │   ├── LightZonesCard.xaml
│   │   │   └── LightZonesCard.xaml.cs
│   │   ├── Strings/
│   │   │   └── en-US/
│   │   │       └── Resources.resw
│   │   ├── ViewModels/
│   │   │   ├── AmbientViewModel.cs
│   │   │   └── AmbientViewModel.Settings.cs
│   │   ├── AmbientPage.Hue.cs
│   │   ├── AmbientPage.xaml
│   │   ├── AmbientPage.xaml.cs
│   │   ├── AmbientSettingsModule.cs
│   │   ├── Deckle.Lighting.Ambient.Views.csproj
│   │   └── SettingsSearch.cs
│   ├── Deckle.Llm/
│   │   ├── Engines/
│   │   │   ├── ClaudeEngine.cs
│   │   │   ├── ImageRequestTransport.cs
│   │   │   ├── OllamaEngine.cs
│   │   │   ├── OllamaEngine.Images.cs
│   │   │   └── OpenAiCompatibleEngine.cs
│   │   ├── Generation/
│   │   │   ├── GenerationDeadline.cs
│   │   │   ├── GenerationImage.cs
│   │   │   ├── GenerationRequest.cs
│   │   │   ├── GenerationResult.cs
│   │   │   ├── IGenerationEngine.cs
│   │   │   ├── LocalEndpoint.cs
│   │   │   ├── PromptTemplates.cs
│   │   │   └── ReasoningLevel.cs
│   │   ├── Providers/
│   │   │   ├── IGenerationEngineResolver.cs
│   │   │   ├── LlmProvider.cs
│   │   │   ├── LlmProviderEngines.cs
│   │   │   ├── LlmProviderKind.cs
│   │   │   ├── LlmProviderSecrets.cs
│   │   │   └── ProviderModelCatalog.cs
│   │   ├── Deckle.Llm.csproj
│   │   ├── DeckleLlmSource.Batches.cs
│   │   ├── DeckleLlmSource.cs
│   │   ├── DeckleLlmSource.FeedbackAndUi.cs
│   │   ├── DeckleLlmSource.OllamaService.cs
│   │   ├── DeckleLlmSource.ParagraphAvailability.cs
│   │   ├── DeckleLlmSource.Persistence.cs
│   │   ├── DeckleLlmSource.Providers.cs
│   │   ├── DeckleLlmSource.Rewrite.cs
│   │   └── OllamaService.cs
│   ├── Deckle.Llm.Rewrite/
│   │   ├── Availability/
│   │   │   ├── OllamaParagraphRewriteProbe.cs
│   │   │   ├── ParagraphRewriteAvailability.cs
│   │   │   ├── ParagraphRewriteAvailabilityMonitor.cs
│   │   │   ├── ParagraphRewriteHostPlan.cs
│   │   │   └── ParagraphRewriteNotice.cs
│   │   ├── Batching/
│   │   │   ├── DictationBatch.cs
│   │   │   ├── DictationBatcher.cs
│   │   │   ├── DictationBatchResult.cs
│   │   │   ├── DictationBatchRewriter.cs
│   │   │   ├── DictationDocument.cs
│   │   │   └── SentenceBoundary.cs
│   │   ├── Engine/
│   │   │   ├── ParagraphRewrite.cs
│   │   │   ├── RewriteFailureMessage.cs
│   │   │   └── RewriteService.cs
│   │   ├── Gate/
│   │   │   ├── DiffAlignment.cs
│   │   │   ├── DiffGateVerdict.cs
│   │   │   ├── GateLexicon.cs
│   │   │   ├── GateToken.cs
│   │   │   └── RewriteDiffGate.cs
│   │   ├── Interaction/
│   │   │   ├── ParagraphDraft.cs
│   │   │   ├── ParagraphRewriteCoordinator.cs
│   │   │   └── ParagraphRewriteOffer.cs
│   │   ├── Settings/
│   │   │   ├── ProfileUsers.cs
│   │   │   ├── RewriteAvailability.cs
│   │   │   └── StepTimelineLayout.cs
│   │   ├── Deckle.Llm.Rewrite.csproj
│   │   ├── GLOSSARY.md  — glossary-deckle-llm-rewrite Rewrite vocabulary. It draws the Correction / Rewrite boundary, which decides w…
│   │   ├── LlmResetDefaults.cs
│   │   ├── LlmSettings.cs
│   │   ├── LlmSettingsNormalizer.cs
│   │   └── LlmSettingsService.cs
│   ├── Deckle.Llm.Rewrite.Views/
│   │   ├── Strings/
│   │   │   └── en-US/
│   │   │       └── Resources.resw
│   │   ├── ViewModels/
│   │   │   ├── LlmGeneralViewModel.cs
│   │   │   └── LlmGeneralViewModel.Settings.cs
│   │   ├── BoolToVisibilityConverter.cs
│   │   ├── Deckle.Llm.Rewrite.Views.csproj
│   │   ├── LlmDictationSection.xaml
│   │   ├── LlmDictationSection.xaml.cs
│   │   ├── LlmGeneralSection.xaml
│   │   ├── LlmGeneralSection.xaml.cs
│   │   ├── LlmModelsSection.xaml
│   │   ├── LlmModelsSection.xaml.cs
│   │   ├── LlmOllamaContext.cs
│   │   ├── LlmPage.xaml
│   │   ├── LlmPage.xaml.cs
│   │   ├── LlmPhotoDescriptionSection.xaml
│   │   ├── LlmPhotoDescriptionSection.xaml.cs
│   │   ├── LlmProfilePage.xaml
│   │   ├── LlmProfilePage.xaml.cs
│   │   ├── LlmProfilesSection.xaml
│   │   ├── LlmProfilesSection.xaml.cs
│   │   ├── LlmProvidersSection.xaml
│   │   ├── LlmProvidersSection.xaml.cs
│   │   ├── LlmSettingsModule.cs
│   │   ├── PhotoDescriptionModelSetting.cs
│   │   ├── ProfileViewModel.cs
│   │   ├── ProviderViewModel.cs
│   │   ├── RewriteChangeView.cs
│   │   ├── RewriteOfferWindow.xaml
│   │   ├── RewriteOfferWindow.xaml.cs
│   │   ├── RewriteStepTimeline.cs
│   │   └── SettingsSearch.cs
│   ├── Deckle.Localization/
│   │   ├── Deckle.Localization.csproj
│   │   └── Loc.cs
│   ├── Deckle.Mail/
│   │   ├── Domain/
│   │   │   ├── Deadline.cs
│   │   │   ├── Mail.cs
│   │   │   ├── Mailbox.cs
│   │   │   ├── MailJudgment.cs
│   │   │   └── MailPlace.cs
│   │   ├── Intents/
│   │   │   └── MailIntent.cs
│   │   ├── Strings/
│   │   │   ├── MailStrings.resx
│   │   │   └── MailWording.cs
│   │   ├── Subjects/
│   │   │   ├── MailPlacement.cs
│   │   │   ├── SortingCorrection.cs
│   │   │   ├── Subject.cs
│   │   │   └── SubjectJoining.cs
│   │   ├── Triage/
│   │   │   ├── MailScope.cs
│   │   │   ├── SortingRecord.cs
│   │   │   ├── Treatment.cs
│   │   │   ├── TriageChange.cs
│   │   │   ├── TriageOptions.cs
│   │   │   ├── TriageState.Corrections.cs
│   │   │   ├── TriageState.cs
│   │   │   ├── TriageState.Day.cs
│   │   │   ├── TriageState.Delivery.cs
│   │   │   ├── TriageState.Gestures.cs
│   │   │   └── TriageState.Sorting.cs
│   │   ├── Views/
│   │   │   ├── ActivityLog.cs
│   │   │   ├── DaySummary.cs
│   │   │   ├── MailboxNaming.cs
│   │   │   ├── MailCalendar.cs
│   │   │   ├── NavigationCounts.cs
│   │   │   ├── TaskDayProposal.cs
│   │   │   └── TriageList.cs
│   │   └── Deckle.Mail.csproj
│   ├── Deckle.Mail.App/
│   │   ├── app.manifest
│   │   ├── App.SelfCheck.cs
│   │   ├── App.xaml
│   │   ├── App.xaml.cs
│   │   ├── Composition.cs
│   │   ├── Deckle.Mail.App.csproj
│   │   ├── DeckleMailAppSource.cs
│   │   ├── MailContribution.cs
│   │   ├── MailRestWalk.cs
│   │   ├── MailSelfCheck.cs
│   │   └── Program.cs
│   ├── Deckle.Mail.Hub/
│   │   ├── Data/
│   │   │   ├── ActivityEntry.cs
│   │   │   ├── IMailHubSource.cs
│   │   │   ├── InfoLine.cs
│   │   │   ├── Mailbox.cs
│   │   │   └── MailSubject.cs
│   │   ├── Navigation/
│   │   │   ├── MailDestination.cs
│   │   │   ├── MailHistory.cs
│   │   │   └── MailRail.cs
│   │   ├── Sample/
│   │   │   ├── SampleMailHubSource.cs
│   │   │   ├── SampleScenario.cs
│   │   │   └── SampleWorld.cs
│   │   ├── Strings/
│   │   │   └── en-US/
│   │   │       └── Resources.resw
│   │   ├── Triage/
│   │   │   ├── MailDates.cs
│   │   │   ├── MailFilter.cs
│   │   │   ├── MailNames.cs
│   │   │   ├── MailProviders.cs
│   │   │   ├── MailSearch.cs
│   │   │   ├── TaskDays.cs
│   │   │   ├── TriageOrder.cs
│   │   │   ├── TriageRow.cs
│   │   │   ├── TriageSession.Activity.cs
│   │   │   ├── TriageSession.cs
│   │   │   ├── TriageSession.Gestures.cs
│   │   │   ├── TriageSession.Mailboxes.cs
│   │   │   └── TriageSession.Problems.cs
│   │   ├── Views/
│   │   │   ├── Pages/
│   │   │   │   ├── ActivityPage.xaml
│   │   │   │   ├── ActivityPage.xaml.cs
│   │   │   │   ├── AddMailboxPage.xaml
│   │   │   │   ├── AddMailboxPage.xaml.cs
│   │   │   │   ├── MailboxSettingsPage.xaml
│   │   │   │   ├── MailboxSettingsPage.xaml.cs
│   │   │   │   ├── MailSettingsPage.xaml
│   │   │   │   ├── MailSettingsPage.xaml.cs
│   │   │   │   ├── SubjectPage.xaml
│   │   │   │   ├── SubjectPage.xaml.cs
│   │   │   │   ├── TriagePage.xaml
│   │   │   │   └── TriagePage.xaml.cs
│   │   │   ├── Parts/
│   │   │   │   ├── ActivityLineView.xaml
│   │   │   │   ├── ActivityLineView.xaml.cs
│   │   │   │   ├── ConnectionStatus.xaml
│   │   │   │   ├── ConnectionStatus.xaml.cs
│   │   │   │   ├── DialogBody.xaml
│   │   │   │   ├── DialogBody.xaml.cs
│   │   │   │   ├── EnvelopePicture.xaml
│   │   │   │   ├── EnvelopePicture.xaml.cs
│   │   │   │   ├── FileTile.xaml
│   │   │   │   ├── FileTile.xaml.cs
│   │   │   │   ├── FramedLabel.xaml
│   │   │   │   ├── FramedLabel.xaml.cs
│   │   │   │   ├── InfoLineView.xaml
│   │   │   │   ├── InfoLineView.xaml.cs
│   │   │   │   ├── MailListItemView.xaml
│   │   │   │   ├── MailListItemView.xaml.cs
│   │   │   │   ├── MailPageHeader.xaml
│   │   │   │   ├── MailPageHeader.xaml.cs
│   │   │   │   ├── ProblemLineView.xaml
│   │   │   │   ├── ProblemLineView.xaml.cs
│   │   │   │   ├── SubjectRowView.xaml
│   │   │   │   ├── SubjectRowView.xaml.cs
│   │   │   │   ├── TaskColumn.xaml
│   │   │   │   ├── TaskColumn.xaml.cs
│   │   │   │   └── TrashNotice.cs
│   │   │   ├── ComponentMotion.cs
│   │   │   ├── IMailShell.cs
│   │   │   ├── MailText.cs
│   │   │   ├── MailWindow.Capture.cs
│   │   │   ├── MailWindow.Navigation.cs
│   │   │   ├── MailWindow.Problems.cs
│   │   │   ├── MailWindow.Rail.cs
│   │   │   ├── MailWindow.Search.cs
│   │   │   ├── MailWindow.xaml
│   │   │   └── MailWindow.xaml.cs
│   │   ├── Deckle.Mail.Hub.csproj
│   │   └── DeckleMailHubSource.cs
│   ├── Deckle.Mail.Sorting/
│   │   ├── Extraction/
│   │   │   ├── MailFacts.cs
│   │   │   ├── MailSorter.cs
│   │   │   ├── Masker.cs
│   │   │   └── SortingPrompt.cs
│   │   ├── Reading/
│   │   │   ├── HtmlText.cs
│   │   │   ├── MailReader.cs
│   │   │   └── ReadMail.cs
│   │   └── Deckle.Mail.Sorting.csproj
│   ├── Deckle.Modules/
│   │   ├── Deckle.Modules.csproj
│   │   ├── DeckleModulesSource.cs
│   │   ├── ModuleDescriptor.cs
│   │   ├── ModuleGraph.cs
│   │   ├── ModuleIds.cs
│   │   ├── ModulePresence.cs
│   │   ├── ModuleRegistry.cs
│   │   ├── PresenceChoice.cs
│   │   └── PresenceFile.cs
│   ├── Deckle.Movies/
│   │   ├── Films/
│   │   │   ├── FilmDescription.cs
│   │   │   ├── FilmReader.cs
│   │   │   └── FilmReading.cs
│   │   ├── Formatting/
│   │   │   ├── FilmSheet.cs
│   │   │   ├── FilmSummary.cs
│   │   │   └── SheetLabels.cs
│   │   ├── Library/
│   │   │   ├── FilmEntry.cs
│   │   │   ├── FilmFinder.cs
│   │   │   ├── FilmFolder.cs
│   │   │   ├── FilmFolderStore.cs
│   │   │   ├── FilmLibrary.cs
│   │   │   └── FilmShelf.cs
│   │   ├── Playback/
│   │   │   └── PlaybackCore.cs
│   │   ├── Sample/
│   │   │   ├── MatroskaSampleWriter.cs
│   │   │   └── SampleFilms.cs
│   │   ├── Deckle.Movies.csproj
│   │   └── DeckleMoviesSource.cs
│   ├── Deckle.Movies.App/
│   │   ├── app.manifest
│   │   ├── App.SelfCheck.cs
│   │   ├── App.xaml
│   │   ├── App.xaml.cs
│   │   ├── Composition.cs
│   │   ├── Deckle.Movies.App.csproj
│   │   ├── DeckleMoviesAppSource.cs
│   │   ├── MoviesContribution.cs
│   │   ├── MoviesSelfCheck.cs
│   │   ├── MoviesSelfCheck.Folders.cs
│   │   ├── MoviesSelfCheck.Pane.cs
│   │   ├── MoviesSelfCheck.Removal.cs
│   │   ├── MoviesSelfCheck.Sheets.cs
│   │   ├── MoviesWalkContext.cs
│   │   └── Program.cs
│   ├── Deckle.Movies.Views/
│   │   ├── Pages/
│   │   │   ├── FilmFailureText.cs
│   │   │   ├── FilmListPage.Listing.cs
│   │   │   ├── FilmListPage.Review.cs
│   │   │   ├── FilmListPage.xaml
│   │   │   ├── FilmListPage.xaml.cs
│   │   │   ├── FilmListRequest.cs
│   │   │   ├── FilmRow.cs
│   │   │   ├── FilmSheetPage.xaml
│   │   │   └── FilmSheetPage.xaml.cs
│   │   ├── Strings/
│   │   │   └── en-US/
│   │   │       └── Resources.resw
│   │   ├── Deckle.Movies.Views.csproj
│   │   ├── FolderItem.cs
│   │   ├── MoviesText.cs
│   │   ├── MoviesWindow.Folders.cs
│   │   ├── MoviesWindow.Navigation.cs
│   │   ├── MoviesWindow.PaneInput.cs
│   │   ├── MoviesWindow.Review.cs
│   │   ├── MoviesWindow.xaml
│   │   └── MoviesWindow.xaml.cs
│   ├── Deckle.Notifications/
│   │   ├── Catalog/
│   │   │   ├── NotificationAction.cs
│   │   │   ├── NotificationCatalog.cs
│   │   │   └── NotificationDescriptor.cs
│   │   ├── Channels/
│   │   │   └── Toast/
│   │   │       ├── ToastActivation.cs
│   │   │       ├── ToastChannel.cs
│   │   │       └── ToastWithdrawIncident.cs
│   │   ├── Dispatch/
│   │   │   ├── INotificationChannel.cs
│   │   │   ├── NotificationDispatcher.cs
│   │   │   └── NotificationResponse.cs
│   │   ├── Deckle.Notifications.csproj
│   │   └── DeckleNotificationsSource.cs
│   ├── Deckle.Orchestration/
│   │   ├── Detection/
│   │   │   ├── AppSessionTracker.cs
│   │   │   ├── DetectionStatus.cs
│   │   │   ├── FailureIncident.cs
│   │   │   ├── ForegroundChange.cs
│   │   │   ├── ForegroundChangeMapping.cs
│   │   │   ├── IForegroundMonitor.cs
│   │   │   ├── IProcessStartSource.cs
│   │   │   ├── NullForegroundMonitor.cs
│   │   │   ├── OrchestrationRuntime.cs
│   │   │   ├── ProcessExitWatch.cs
│   │   │   ├── ProcessStarted.cs
│   │   │   ├── WatcherForegroundMonitor.cs
│   │   │   └── WmiProcessStartSource.cs
│   │   ├── Display/
│   │   │   ├── DisplayTarget.cs
│   │   │   ├── DisplayTargets.cs
│   │   │   └── HdrStateSwitch.cs
│   │   ├── Icons/
│   │   │   ├── ExecutableIcon.cs
│   │   │   ├── ExecutableIconCache.cs
│   │   │   └── ExecutableIconReader.cs
│   │   ├── Interop/
│   │   │   ├── DisplayConfigNativeMethods.cs
│   │   │   ├── ProcessNativeMethods.cs
│   │   │   └── ShellIconNativeMethods.cs
│   │   ├── Processes/
│   │   │   └── RunningApps.cs
│   │   ├── Registry/
│   │   │   ├── AppDisplayName.cs
│   │   │   ├── AppEntry.cs
│   │   │   ├── AppKind.cs
│   │   │   ├── AppMatcher.cs
│   │   │   ├── AppRules.cs
│   │   │   ├── AppSource.cs
│   │   │   └── HdrRule.cs
│   │   ├── Rules/
│   │   │   ├── AppliedProfile.cs
│   │   │   ├── HdrRuleEffect.cs
│   │   │   ├── IRuleEffect.cs
│   │   │   └── ProfileTransaction.cs
│   │   ├── Scan/
│   │   │   ├── ExecutableLocator.cs
│   │   │   ├── FolderScanner.cs
│   │   │   └── RegistryScan.cs
│   │   ├── Steam/
│   │   │   ├── KeyValuesNode.cs
│   │   │   ├── KeyValuesReader.cs
│   │   │   ├── SteamLibrary.cs
│   │   │   └── SteamManifest.cs
│   │   ├── Strings/
│   │   │   └── en-US/
│   │   │       └── Resources.resw
│   │   ├── Ui/
│   │   │   ├── EntryItemTemplateSelector.cs
│   │   │   ├── OrchestrationPage.xaml
│   │   │   ├── OrchestrationPage.xaml.cs
│   │   │   ├── RunningProcessDialog.xaml
│   │   │   └── RunningProcessDialog.xaml.cs
│   │   ├── ViewModels/
│   │   │   ├── AppEntryRow.cs
│   │   │   ├── EntryItems.cs
│   │   │   ├── MonitorHdrRow.cs
│   │   │   ├── OrchestrationText.cs
│   │   │   ├── OrchestrationViewModel.cs
│   │   │   └── ScanFolderRow.cs
│   │   ├── Deckle.Orchestration.csproj
│   │   ├── DeckleOrchestrationSource.cs
│   │   ├── OrchestrationSettings.cs
│   │   ├── OrchestrationSettingsModule.cs
│   │   ├── OrchestrationSettingsService.cs
│   │   └── SettingsSearch.cs
│   ├── Deckle.Paste/
│   │   ├── Deckle.Paste.csproj
│   │   ├── DecklePasteSource.cs
│   │   ├── PasteContent.cs
│   │   ├── PasteEntry.cs
│   │   ├── PasteExcerpt.cs
│   │   ├── PasteFileKinds.cs
│   │   ├── PasteFolderStore.cs
│   │   ├── PasteHistory.cs
│   │   ├── PasteNames.cs
│   │   ├── PasteSaveErrors.cs
│   │   ├── PasteSaveLog.cs
│   │   ├── PasteSaver.cs
│   │   ├── PasteSaveResult.cs
│   │   ├── PasteWindowLog.cs
│   │   └── WindowDragGesture.cs
│   ├── Deckle.Paste.Views/
│   │   ├── Strings/
│   │   │   └── en-US/
│   │   │       └── Resources.resw
│   │   ├── Deckle.Paste.Views.csproj
│   │   ├── PasteRow.cs
│   │   ├── PasteText.cs
│   │   ├── PasteWindow.Capture.cs
│   │   ├── PasteWindow.Clipboard.cs
│   │   ├── PasteWindow.Drag.cs
│   │   ├── PasteWindow.Folder.cs
│   │   ├── PasteWindow.List.cs
│   │   ├── PasteWindow.Thumbnail.cs
│   │   ├── PasteWindow.xaml
│   │   └── PasteWindow.xaml.cs
│   ├── Deckle.Projects/
│   │   ├── Formatting/
│   │   │   ├── ElapsedFormat.cs
│   │   │   └── RunStateLine.cs
│   │   ├── Model/
│   │   │   ├── ActionRef.cs
│   │   │   ├── PinnedAction.cs
│   │   │   ├── ProjectCategory.cs
│   │   │   └── ProjectEntry.cs
│   │   ├── Opening/
│   │   │   ├── DeckleProjectsSource.Opening.cs
│   │   │   ├── IProjectOpener.cs
│   │   │   └── ProjectOpener.cs
│   │   ├── Presentation/
│   │   │   ├── ActionStates.cs
│   │   │   ├── CardGridCapacity.cs
│   │   │   ├── CardMeta.cs
│   │   │   ├── DeckleProjectsSource.Window.cs
│   │   │   ├── HomeLayout.cs
│   │   │   └── ProjectsTarget.cs
│   │   ├── Readouts/
│   │   │   ├── Manifests/
│   │   │   │   ├── CargoManifest.cs
│   │   │   │   ├── GradleManifest.cs
│   │   │   │   ├── MsBuildManifest.cs
│   │   │   │   ├── PackageJsonManifest.cs
│   │   │   │   ├── PyProjectManifest.cs
│   │   │   │   ├── TomlVersion.cs
│   │   │   │   └── VersionText.cs
│   │   │   ├── AgentReading.cs
│   │   │   ├── DeckleProjectsSource.Readouts.cs
│   │   │   ├── GitCommand.cs
│   │   │   ├── GitRemote.cs
│   │   │   ├── GitTags.cs
│   │   │   ├── ManifestVersions.cs
│   │   │   ├── ProjectReader.cs
│   │   │   ├── ProjectReading.cs
│   │   │   ├── ProjectReadings.cs
│   │   │   ├── UncommittedFiles.cs
│   │   │   └── VersionReading.cs
│   │   ├── Runs/
│   │   │   ├── ActionRun.cs
│   │   │   ├── ActionRunBoard.cs
│   │   │   ├── ActionRunner.cs
│   │   │   ├── DeckleProjectsSource.Runs.cs
│   │   │   └── RunWrapper.cs
│   │   ├── Sample/
│   │   │   ├── ProjectsSampleWorld.cs
│   │   │   ├── SampleGit.cs
│   │   │   └── SampleManifests.cs
│   │   ├── ScriptMenu/
│   │   │   ├── DeckleProjectsSource.ScriptMenu.cs
│   │   │   ├── DeckleScriptsInstall.cs
│   │   │   ├── IScriptMenuReader.cs
│   │   │   ├── ScriptMenuCache.cs
│   │   │   ├── ScriptMenuEntry.cs
│   │   │   ├── ScriptMenuListing.cs
│   │   │   ├── ScriptMenuParser.cs
│   │   │   ├── ScriptMenuReader.cs
│   │   │   └── ShellLocator.cs
│   │   ├── Store/
│   │   │   ├── DeckleProjectsSource.Store.cs
│   │   │   ├── ProjectStore.cs
│   │   │   └── StoredFile.cs
│   │   ├── Terminal/
│   │   │   ├── DefaultConsoleLauncher.cs
│   │   │   ├── FallbackTerminalLauncher.cs
│   │   │   ├── ITerminalLauncher.cs
│   │   │   ├── TerminalChoice.cs
│   │   │   ├── TerminalCommand.cs
│   │   │   ├── TerminalWindowFinder.cs
│   │   │   └── WindowsTerminalLauncher.cs
│   │   ├── Workspace/
│   │   │   ├── ProjectsHooks.cs
│   │   │   └── ProjectsWorkspace.cs
│   │   ├── Deckle.Projects.csproj
│   │   └── DeckleProjectsSource.cs
│   ├── Deckle.Projects.App/
│   │   ├── app.manifest
│   │   ├── App.SelfCheck.cs
│   │   ├── App.xaml
│   │   ├── App.xaml.cs
│   │   ├── Composition.cs
│   │   ├── Deckle.Projects.App.csproj
│   │   ├── DeckleProjectsAppSource.cs
│   │   ├── Program.cs
│   │   ├── ProjectsContribution.cs
│   │   ├── ProjectsDataCopy.cs
│   │   ├── ProjectsSelfCheck.Category.cs
│   │   ├── ProjectsSelfCheck.cs
│   │   ├── ProjectsSelfCheck.Home.cs
│   │   ├── ProjectsSelfCheck.Project.cs
│   │   └── ProjectsWalkContext.cs
│   ├── Deckle.Projects.Views/
│   │   ├── Controls/
│   │   │   ├── Breadcrumb.cs
│   │   │   ├── CategoryDropTarget.cs
│   │   │   ├── InlineNameEditor.cs
│   │   │   ├── KeyboardFocus.cs
│   │   │   ├── MainActionButton.cs
│   │   │   ├── MainActionState.cs
│   │   │   ├── ProjectDragData.cs
│   │   │   ├── Themed.cs
│   │   │   └── TrimmedTextToolTip.cs
│   │   ├── Home/
│   │   │   ├── CategoryHeader.cs
│   │   │   ├── CategorySection.cs
│   │   │   ├── HomeEmptyState.xaml
│   │   │   ├── HomeEmptyState.xaml.cs
│   │   │   ├── HomePage.Build.cs
│   │   │   ├── HomePage.Commands.cs
│   │   │   ├── HomePage.Review.cs
│   │   │   ├── HomePage.xaml
│   │   │   ├── HomePage.xaml.cs
│   │   │   ├── MoreTile.cs
│   │   │   ├── ProjectCard.xaml
│   │   │   ├── ProjectCard.xaml.cs
│   │   │   ├── ProjectCardMenu.cs
│   │   │   ├── ProjectGrid.cs
│   │   │   ├── SectionHeaderLabel.cs
│   │   │   └── WithoutCategoryFold.cs
│   │   ├── Pages/
│   │   │   ├── Category/
│   │   │   │   ├── CategoryPage.Delete.cs
│   │   │   │   ├── CategoryPage.Reorder.cs
│   │   │   │   ├── CategoryPage.Rows.cs
│   │   │   │   ├── CategoryPage.xaml
│   │   │   │   ├── CategoryPage.xaml.cs
│   │   │   │   ├── CategoryRow.xaml
│   │   │   │   └── CategoryRow.xaml.cs
│   │   │   └── Project/
│   │   │       ├── NoScriptMenuNotice.xaml
│   │   │       ├── NoScriptMenuNotice.xaml.cs
│   │   │       ├── OpenInRow.xaml
│   │   │       ├── OpenInRow.xaml.cs
│   │   │       ├── PinActionFlyout.cs
│   │   │       ├── PinnedActionCard.xaml
│   │   │       ├── PinnedActionCard.xaml.cs
│   │   │       ├── PinnedActionsSection.xaml
│   │   │       ├── PinnedActionsSection.xaml.cs
│   │   │       ├── ProjectPage.Actions.cs
│   │   │       ├── ProjectPage.Header.cs
│   │   │       ├── ProjectPage.Missing.cs
│   │   │       ├── ProjectPage.OpenIn.cs
│   │   │       ├── ProjectPage.Readouts.cs
│   │   │       ├── ProjectPage.Review.cs
│   │   │       ├── ProjectPage.Terminals.cs
│   │   │       ├── ProjectPage.Timer.cs
│   │   │       ├── ProjectPage.xaml
│   │   │       ├── ProjectPage.xaml.cs
│   │   │       ├── ReadoutsRow.xaml
│   │   │       ├── ReadoutsRow.xaml.cs
│   │   │       ├── ReadoutText.cs
│   │   │       ├── RunLineView.xaml
│   │   │       ├── RunLineView.xaml.cs
│   │   │       ├── ScriptMenuErrorNotice.cs
│   │   │       ├── VersionsFlyout.cs
│   │   │       └── WrapRow.cs
│   │   ├── Strings/
│   │   │   └── en-US/
│   │   │       └── Resources.resw
│   │   ├── Deckle.Projects.Views.csproj
│   │   ├── IProjectsHost.cs
│   │   ├── IProjectsPage.cs
│   │   ├── ProjectsContext.cs
│   │   ├── ProjectsGlyphs.cs
│   │   ├── ProjectsMetrics.xaml
│   │   ├── ProjectsText.cs
│   │   ├── ProjectStoreExtensions.cs
│   │   ├── ProjectsWindow.Chrome.cs
│   │   ├── ProjectsWindow.Navigation.cs
│   │   ├── ProjectsWindow.Pane.cs
│   │   ├── ProjectsWindow.Refresh.cs
│   │   ├── ProjectsWindow.Review.Category.cs
│   │   ├── ProjectsWindow.Review.cs
│   │   ├── ProjectsWindow.Review.Project.cs
│   │   ├── ProjectsWindow.xaml
│   │   └── ProjectsWindow.xaml.cs
│   ├── Deckle.Security/
│   │   ├── Deckle.Security.csproj
│   │   ├── GLOSSARY.md  — glossary-deckle-security Security vocabulary. It defines the trusted-session boundary, captured content,…
│   │   ├── ISecretVault.cs
│   │   ├── SecretVault.cs
│   │   ├── SecretVaultException.cs
│   │   └── UserProfilePath.cs
│   ├── Deckle.Settings/
│   │   ├── Controls/
│   │   │   └── FolderLocationLine.cs
│   │   ├── Dialogs/
│   │   │   ├── ApplicationLogConsentDialog.cs
│   │   │   ├── AudioCorpusConsentDialog.cs
│   │   │   └── CorpusConsentDialog.cs
│   │   ├── Modules/
│   │   │   └── SettingsModuleRegistry.cs
│   │   ├── Pages/
│   │   │   ├── GeneralPage.ElevatedStartup.cs
│   │   │   ├── GeneralPage.InterfaceCapture.cs
│   │   │   ├── GeneralPage.ToastsElevated.cs
│   │   │   ├── GeneralPage.xaml
│   │   │   ├── GeneralPage.xaml.cs
│   │   │   ├── HomePage.xaml
│   │   │   ├── HomePage.xaml.cs
│   │   │   ├── HotkeysPage.xaml
│   │   │   └── HotkeysPage.xaml.cs
│   │   ├── Persistence/
│   │   │   ├── AppSettings.cs
│   │   │   ├── SettingsBackupService.cs
│   │   │   └── SettingsService.cs
│   │   ├── Strings/
│   │   │   └── en-US/
│   │   │       └── Resources.resw
│   │   ├── Themes/
│   │   │   └── RailBrushes.xaml
│   │   ├── ViewModels/
│   │   │   ├── GeneralViewModel.cs
│   │   │   └── GeneralViewModel.Settings.cs
│   │   ├── Deckle.Settings.csproj
│   │   ├── DeckleSettingsSource.Backup.cs
│   │   ├── DeckleSettingsSource.cs
│   │   ├── DeckleSettingsSource.Navigation.cs
│   │   ├── DeckleSettingsSource.Persistence.cs
│   │   ├── DeckleSettingsSource.Search.cs
│   │   ├── GLOSSARY.md  — glossary-deckle-settings Settings vocabulary. It defines the exposable, the family of adjustable values…
│   │   ├── SettingSearchHit.cs
│   │   ├── SettingsHost.cs
│   │   ├── SettingsSearch.cs
│   │   ├── SettingsSearchIndex.cs
│   │   ├── SettingSuggestion.cs
│   │   ├── SettingsWindow.FocusDismiss.cs
│   │   ├── SettingsWindow.InterfaceCapture.cs
│   │   ├── SettingsWindow.Search.cs
│   │   ├── SettingsWindow.Subpages.cs
│   │   ├── SettingsWindow.TitleBarProbe.cs
│   │   ├── SettingsWindow.xaml
│   │   ├── SettingsWindow.xaml.cs
│   │   └── TelemetryConsentWiring.cs
│   ├── Deckle.Setup/
│   │   ├── Relocation/
│   │   │   ├── DataRootRelocator.cs
│   │   │   ├── DataRootTree.cs
│   │   │   └── WindowsDataRootRelocation.cs
│   │   ├── Strings/
│   │   │   └── en-US/
│   │   │       └── Resources.resw
│   │   ├── Update/
│   │   │   └── UpdateService.cs
│   │   ├── ByteSizeFormatter.cs
│   │   ├── Deckle.Setup.csproj
│   │   ├── DeckleSetupSource.cs
│   │   ├── DeckleSetupSource.Deploy.cs
│   │   ├── DeckleSetupSource.Provisioning.cs
│   │   ├── DeckleSetupSource.Relocation.cs
│   │   ├── DeckleSetupSource.Summary.cs
│   │   ├── DeckleSetupSource.Update.cs
│   │   ├── DeckleSetupSource.Wizard.cs
│   │   ├── DeployPage.xaml
│   │   ├── DeployPage.xaml.cs
│   │   ├── FoldersPage.xaml
│   │   ├── FoldersPage.xaml.cs
│   │   ├── InstallingPage.xaml
│   │   ├── InstallingPage.xaml.cs
│   │   ├── InstallItem.cs
│   │   ├── InstallPlan.cs
│   │   ├── ModulesPage.xaml
│   │   ├── ModulesPage.xaml.cs
│   │   ├── RelocatePage.xaml
│   │   ├── RelocatePage.xaml.cs
│   │   ├── SetupContext.cs
│   │   ├── SetupNotifications.cs
│   │   ├── SetupStep.cs
│   │   ├── SetupWindow.xaml
│   │   ├── SetupWindow.xaml.cs
│   │   ├── SummaryPage.xaml
│   │   ├── SummaryPage.xaml.cs
│   │   ├── UpdateDownloadPage.xaml
│   │   ├── UpdateDownloadPage.xaml.cs
│   │   └── UpdatePredecessor.cs
│   ├── Deckle.Shell/
│   │   ├── Interop/
│   │   │   └── ScreenSaverNativeMethods.cs
│   │   ├── AutostartService.cs
│   │   ├── CursorMovementSignal.cs
│   │   ├── Deckle.Shell.csproj
│   │   ├── DeckleShellSource.cs
│   │   ├── DispatcherQueueExtensions.cs
│   │   ├── ElevatedStartupIssue.cs
│   │   ├── ElevatedStartupService.cs
│   │   ├── GlobalHotkeyBindings.cs
│   │   ├── HotkeyDesktopPolicy.cs
│   │   ├── HotkeyManager.cs
│   │   ├── IconAssets.cs
│   │   ├── MessageOnlyHost.cs
│   │   ├── ScreenSaverHotkeyRelay.cs
│   │   ├── SessionEndSignal.cs
│   │   ├── SessionEndWatcher.cs
│   │   ├── StartupService.cs
│   │   ├── TrayIconManager.cs
│   │   └── TrayIconRegistration.cs
│   ├── Deckle.Shell.Foreground/
│   │   ├── Interop/
│   │   │   └── ForegroundNativeMethods.cs
│   │   ├── Deckle.Shell.Foreground.csproj
│   │   ├── DeckleShellForegroundSource.cs
│   │   ├── ForegroundState.cs
│   │   ├── ForegroundWatcher.cs
│   │   ├── ForegroundWatcher.Probe.cs
│   │   ├── FullscreenGeometry.cs
│   │   └── FullscreenNotificationState.cs
│   ├── Deckle.Shell.Taskbar/
│   │   ├── Interop/
│   │   │   ├── DbgHelpNativeMethods.cs
│   │   │   ├── TaskbarNativeMethods.cs
│   │   │   └── TaskbarNativeMethods.Injection.cs
│   │   ├── Native/
│   │   │   ├── ExplorerFunctionLocator.cs
│   │   │   ├── InjectionBreaker.cs
│   │   │   ├── ITaskbarEngine.cs
│   │   │   ├── JsonLineFraming.cs
│   │   │   ├── NativeCommand.cs
│   │   │   ├── NativeLogRelay.cs
│   │   │   ├── NativeMessage.cs
│   │   │   ├── StartMenuWidth.cs
│   │   │   ├── TaskbarBackground.cs
│   │   │   ├── TaskbarCreatedListener.cs
│   │   │   ├── TaskbarCustomization.cs
│   │   │   ├── TaskbarCustomizer.cs
│   │   │   ├── TaskbarDocumentBuilder.cs
│   │   │   ├── TaskbarEngineHost.cs
│   │   │   ├── TaskbarHookInjector.cs
│   │   │   ├── TaskbarOrientation.cs
│   │   │   ├── TaskbarPart.cs
│   │   │   ├── TaskbarPartNames.cs
│   │   │   ├── TaskbarPipeServer.cs
│   │   │   ├── TaskbarPlatformGate.cs
│   │   │   ├── TaskbarProblem.cs
│   │   │   ├── TaskbarProblemReader.cs
│   │   │   ├── TaskbarTarget.cs
│   │   │   └── VersionedNativeCopy.cs
│   │   ├── Registry/
│   │   │   ├── NotifyIconSettingsKey.cs
│   │   │   ├── NotifyIconSettingsWatcher.cs
│   │   │   ├── TrayIconPromoter.cs
│   │   │   ├── TrayIconPromotion.cs
│   │   │   ├── TrayOutcome.cs
│   │   │   └── TraySnapshotStore.cs
│   │   ├── Strings/
│   │   │   └── en-US/
│   │   │       └── Resources.resw
│   │   ├── Ui/
│   │   │   ├── TaskbarPage.xaml
│   │   │   └── TaskbarPage.xaml.cs
│   │   ├── ViewModels/
│   │   │   ├── TaskbarViewModel.cs
│   │   │   └── TaskbarViewModel.Settings.cs
│   │   ├── WindowsKey/
│   │   │   ├── IWindowsKeyInjector.cs
│   │   │   ├── WindowsKeyAction.cs
│   │   │   ├── WindowsKeyInjector.cs
│   │   │   ├── WindowsKeyTapDetector.cs
│   │   │   └── WindowsKeyTaskbarFocus.cs
│   │   ├── Deckle.Shell.Taskbar.csproj
│   │   ├── DeckleShellTaskbarSource.cs
│   │   ├── SettingsSearch.cs
│   │   ├── TaskbarSettings.cs
│   │   ├── TaskbarSettingsModule.cs
│   │   └── TaskbarSettingsService.cs
│   ├── Deckle.Shell.Taskbar.Harness/
│   │   ├── CustomizerCommand.cs
│   │   ├── Deckle.Shell.Taskbar.Harness.csproj
│   │   ├── HarnessCommand.cs
│   │   ├── HarnessOptions.cs
│   │   ├── Program.cs
│   │   ├── TreeDumpCollector.cs
│   │   └── VisualTreeRecorder.cs
│   ├── Deckle.Shell.TaskbarCover/
│   │   ├── Interop/
│   │   │   └── TaskbarCoverNativeMethods.cs
│   │   ├── Strings/
│   │   │   └── en-US/
│   │   │       └── Resources.resw
│   │   ├── Ui/
│   │   │   ├── Controls/
│   │   │   │   ├── ApproachPreview.xaml
│   │   │   │   └── ApproachPreview.xaml.cs
│   │   │   ├── TaskbarCoverPage.xaml
│   │   │   └── TaskbarCoverPage.xaml.cs
│   │   ├── ViewModels/
│   │   │   ├── TaskbarCoverViewModel.cs
│   │   │   └── TaskbarCoverViewModel.Settings.cs
│   │   ├── ApproachDistance.cs
│   │   ├── CoverBand.cs
│   │   ├── CoverGeometry.cs
│   │   ├── CoverSuppression.cs
│   │   ├── Deckle.Shell.TaskbarCover.csproj
│   │   ├── DeckleShellTaskbarCoverSource.cs
│   │   ├── EdgeColor.cs
│   │   ├── SettingsSearch.cs
│   │   ├── TaskbarCoverHost.Approach.cs
│   │   ├── TaskbarCoverHost.CallbacksAndMessagePump.cs
│   │   ├── TaskbarCoverHost.cs
│   │   ├── TaskbarCoverHost.GeometryAndFullscreen.cs
│   │   ├── TaskbarCoverHost.LifecycleAndWindow.cs
│   │   ├── TaskbarCoverHost.Underlay.cs
│   │   ├── TaskbarCoverHost.Visibility.cs
│   │   ├── TaskbarCoverSettings.cs
│   │   ├── TaskbarCoverSettingsModule.cs
│   │   ├── TaskbarCoverSettingsService.cs
│   │   ├── TaskbarFade.cs
│   │   ├── TaskbarLocator.cs
│   │   ├── TaskbarPlacement.cs
│   │   ├── TaskbarUnderlay.cs
│   │   └── UnderlayMotion.cs
│   ├── Deckle.Shell.TrayMenu/
│   │   ├── Interop/
│   │   │   └── TrayMenuNativeMethods.cs
│   │   ├── Themes/
│   │   │   └── Generic.xaml
│   │   ├── Deckle.Shell.TrayMenu.csproj
│   │   ├── DeckleShellTrayMenuSource.cs
│   │   ├── TrayCarrierWindow.cs
│   │   ├── TrayMenuEntry.cs
│   │   ├── TrayMenuHost.cs
│   │   ├── TrayMenuHost.Items.cs
│   │   ├── TrayMenuHost.Show.cs
│   │   ├── TrayMenuPlacement.cs
│   │   ├── TraySwitchMenuItem.cs
│   │   ├── TrayToggle.cs
│   │   └── TrayWindowOwnership.cs
│   ├── Deckle.Shell.WindowChrome/
│   │   ├── CaptionInsetCorrection.cs
│   │   ├── Deckle.Shell.WindowChrome.csproj
│   │   ├── NavigationPane.cs
│   │   ├── NavigationPane.Width.cs
│   │   ├── NavigationPaneState.cs
│   │   └── NavigationPaneWidth.cs
│   ├── Deckle.Transcription/
│   │   ├── Corpus/
│   │   │   ├── CorpusTier.cs
│   │   │   ├── PromptTemplateHash.cs
│   │   │   └── WavCorpusWriter.cs
│   │   ├── Curves/
│   │   │   └── UnitBezier.cs
│   │   ├── Engine/
│   │   │   ├── FileTranscriptionQueue.cs
│   │   │   ├── IAsrBackend.cs
│   │   │   ├── PhantomUtteranceFilter.cs
│   │   │   ├── PipelineProduction.cs
│   │   │   ├── PreparedFileProducer.cs
│   │   │   ├── RewriteProfileSelection.cs
│   │   │   ├── SampleLevels.cs
│   │   │   ├── SystemAwakeRequest.cs
│   │   │   ├── SystemMemorySnapshot.cs
│   │   │   ├── TextMetrics.cs
│   │   │   ├── TrailingNoisePad.cs
│   │   │   ├── TranscriptFileWriter.cs
│   │   │   ├── TranscriptionDelivery.cs
│   │   │   ├── TranscriptionEngine.AudioRecovery.cs
│   │   │   ├── TranscriptionEngine.BatchRewrite.cs
│   │   │   ├── TranscriptionEngine.cs
│   │   │   ├── TranscriptionEngine.FilePipeline.cs
│   │   │   ├── TranscriptionEngine.FileToText.cs
│   │   │   ├── TranscriptionEngine.Finalize.cs
│   │   │   ├── TranscriptionEngine.Finalize.Observability.cs
│   │   │   ├── TranscriptionEngine.Finalize.Rewrite.cs
│   │   │   ├── TranscriptionEngine.Lifecycle.cs
│   │   │   ├── TranscriptionEngine.MonolithicPipeline.cs
│   │   │   ├── TranscriptionEngine.Pipeline.cs
│   │   │   ├── TranscriptionEngine.Recovery.cs
│   │   │   ├── TranscriptionEngine.Shutdown.cs
│   │   │   ├── TranscriptionEngine.StateMachine.cs
│   │   │   ├── TranscriptionEngine.StreamingPipeline.cs
│   │   │   ├── TranscriptionEngine.Take.cs
│   │   │   ├── TranscriptionEngine.TakeAudio.cs
│   │   │   └── TranscriptionEngine.Utterances.cs
│   │   ├── Lexicon/
│   │   │   ├── LexiconRecaser.cs
│   │   │   └── LexiconTerms.cs
│   │   ├── Recovery/
│   │   │   ├── DictationRecoveryStore.cs
│   │   │   ├── TakeAudioRecorder.cs
│   │   │   ├── TakeAudioRecovery.cs
│   │   │   └── TakeAudioRecoveryStore.cs
│   │   ├── Streaming/
│   │   │   ├── EnergySegmenter.cs
│   │   │   ├── EnergySegmenterSettings.cs
│   │   │   ├── SegmentedTranscriptionSession.cs
│   │   │   ├── TranscribedUtterance.cs
│   │   │   ├── TranscriptSnapshot.cs
│   │   │   ├── Utterance.cs
│   │   │   └── UtteranceProgress.cs
│   │   ├── Deckle.Transcription.csproj
│   │   ├── DeckleWhispSource.cs
│   │   ├── DeckleWhispSource.Decode.cs
│   │   ├── DeckleWhispSource.Delivery.cs
│   │   ├── DeckleWhispSource.FileTranscription.cs
│   │   ├── DeckleWhispSource.PipelineCompletion.cs
│   │   ├── DeckleWhispSource.Preprocessing.cs
│   │   ├── DeckleWhispSource.Recovery.cs
│   │   ├── DeckleWhispSource.Segments.cs
│   │   ├── DeckleWhispSource.Streaming.cs
│   │   ├── DeckleWhispSource.Take.cs
│   │   ├── DeckleWhispSource.TakeAudio.cs
│   │   ├── DeckleWhispSource.Telemetry.cs
│   │   ├── DeckleWhispSource.Transcribe.cs
│   │   ├── DeckleWhispSource.Ui.cs
│   │   ├── DeckleWhispSource.WarmupModel.cs
│   │   ├── GLOSSARY.md  — glossary-deckle-transcription Transcription vocabulary. It names the two entry points (dictation, file transc…
│   │   ├── ITranscriptionEngineHost.cs
│   │   ├── ParakeetEncoderPrecision.cs
│   │   ├── TranscriptionSettings.cs
│   │   └── TranscriptionSettingsService.cs
│   ├── Deckle.Transcription.Parakeet/
│   │   ├── Chunking/
│   │   │   ├── AudioChunk.cs
│   │   │   └── LongAudioChunker.cs
│   │   ├── Decoding/
│   │   │   ├── ITdtJoint.cs
│   │   │   ├── LexiconBoostTree.cs
│   │   │   ├── TdtGreedyDecoder.cs
│   │   │   └── TdtToken.cs
│   │   ├── Inference/
│   │   │   ├── IParakeetEncoder.cs
│   │   │   ├── OnnxParakeetEncoder.cs
│   │   │   ├── OnnxParakeetModelLoader.cs
│   │   │   ├── OnnxTdtJoint.cs
│   │   │   └── ParakeetLoadedModel.cs
│   │   ├── MelFrontEnd/
│   │   │   ├── nemo128.onnx
│   │   │   └── onnx-asr.LICENSE.txt
│   │   ├── Segments/
│   │   │   ├── DecodedToken.cs
│   │   │   └── SegmentBuilder.cs
│   │   ├── Setup/
│   │   │   └── ParakeetModelCatalog.cs
│   │   ├── Tokenization/
│   │   │   ├── ParakeetDetokenizer.cs
│   │   │   └── ParakeetVocabulary.cs
│   │   ├── Deckle.Transcription.Parakeet.csproj
│   │   ├── DeckleParakeetSource.cs
│   │   ├── ParakeetBackend.cs
│   │   ├── ParakeetBackend.Lexicon.cs
│   │   ├── ParakeetBackend.Model.cs
│   │   ├── ParakeetBackend.Transcribe.cs
│   │   └── ParakeetModelFiles.cs
│   ├── Deckle.Transcription.Views/
│   │   ├── Strings/
│   │   │   └── en-US/
│   │   │       └── Resources.resw
│   │   ├── ViewModels/
│   │   │   ├── LexiconWordRow.cs
│   │   │   ├── TranscriptionTelemetryViewModel.cs
│   │   │   ├── TranscriptionViewModel.cs
│   │   │   ├── TranscriptionViewModel.DictationExperience.cs
│   │   │   ├── TranscriptionViewModel.Engine.cs
│   │   │   ├── TranscriptionViewModel.Lexicon.cs
│   │   │   ├── TranscriptionViewModel.RecordingLimit.cs
│   │   │   ├── TranscriptionViewModel.Settings.cs
│   │   │   ├── TranscriptionViewModel.SpeechEngine.cs
│   │   │   └── TranscriptionViewModel.Streaming.cs
│   │   ├── Deckle.Transcription.Views.csproj
│   │   ├── LexiconPage.xaml
│   │   ├── LexiconPage.xaml.cs
│   │   ├── SettingsSearch.cs
│   │   ├── TranscriptionPage.xaml
│   │   ├── TranscriptionPage.xaml.cs
│   │   └── TranscriptionSettingsModule.cs
│   ├── Deckle.Vad/
│   │   ├── Deckle.Vad.csproj
│   │   ├── DeckleVadSource.cs
│   │   ├── SileroSpeechTimestamps.cs
│   │   ├── SileroVad.cs
│   │   ├── SileroVadModel.cs
│   │   ├── SileroVadOptions.cs
│   │   ├── SpeechEdges.cs
│   │   ├── SpeechSegment.cs
│   │   ├── SpeechTrimResult.cs
│   │   └── VadService.cs
│   ├── Deckle.Viewer/
│   │   ├── Door/
│   │   │   ├── DoorTypes.cs
│   │   │   └── PictureDoor.cs
│   │   ├── Geometry/
│   │   │   └── WindowFit.cs
│   │   ├── Deckle.Viewer.csproj
│   │   └── DeckleViewerSource.cs
│   ├── Deckle.Viewer.App/
│   │   ├── Strings/
│   │   │   └── en-US/
│   │   │       └── Resources.resw
│   │   ├── app.manifest
│   │   ├── App.xaml
│   │   ├── App.xaml.cs
│   │   ├── Deckle.Viewer.App.csproj
│   │   ├── Opening.cs
│   │   ├── Program.cs
│   │   ├── ViewerWindow.cs
│   │   ├── ViewerWindow.Input.cs
│   │   ├── ViewerWindow.Measure.cs
│   │   ├── ViewerWindow.Menu.cs
│   │   ├── ViewerWindow.Sizing.cs
│   │   └── Win32.cs
│   └── Deckle.Vision/
│       ├── Shaders/
│       │   ├── FrameReduce.cso
│       │   └── FrameReduce.hlsl
│       ├── CapturedFrame.cs
│       ├── CaptureIncidents.cs
│       ├── CaptureMonitor.cs
│       ├── CapturePacer.cs
│       ├── CaptureStopReasons.cs
│       ├── Deckle.Vision.csproj
│       ├── DeckleVisionSource.cs
│       ├── DeckleVisionSource.InterfaceCapture.cs
│       ├── FrameAnalysisHint.cs
│       ├── FrameFailure.cs
│       ├── FrameSampler.cs
│       ├── FrameSampler.Process.cs
│       ├── FrameSampler.Readback.cs
│       ├── FrameSampler.Reduction.cs
│       ├── FrameSampler.Resources.cs
│       ├── IFrameAnalyzer.cs
│       ├── InterfaceCaptureIndex.cs
│       ├── InterfaceCaptureNames.cs
│       ├── InterfaceCaptureRun.cs
│       ├── SampledFrame.cs
│       ├── ScreenCaptureInterop.cs
│       ├── ScreenCaptureInterop.D3D11.cs
│       ├── ScreenCaptureInterop.Direct3D.cs
│       ├── ScreenCaptureInterop.Duplication.cs
│       ├── ScreenCaptureInterop.Hdr.cs
│       ├── ScreenCaptureService.cs
│       ├── ScreenCaptureService.Dispose.cs
│       ├── ScreenCaptureService.Lifecycle.cs
│       ├── ScreenCaptureService.Loop.cs
│       ├── ScreenCaptureService.Recovery.cs
│       ├── WindowEdgeReader.cs
│       ├── WindowSnapshot.cs
│       └── WindowSnapshotInterop.cs
├── tests/
│   ├── Deckle.Anytype.Mcp.Tests/
│   │   ├── AnytypeUtilityToolCatalogTests.cs
│   │   ├── AssemblyInfo.cs
│   │   ├── Deckle.Anytype.Mcp.Tests.csproj
│   │   ├── FakeAnytypeSpace.cs
│   │   ├── FakeSecretVault.cs
│   │   ├── ManagementToolCatalogTests.cs
│   │   ├── McpClientTokensBugNotes.md
│   │   ├── McpClientTokensTests.cs
│   │   ├── McpHealthEndpointTests.cs
│   │   ├── McpHostBugNotes.md
│   │   ├── McpHttpHostTests.cs
│   │   ├── McpObservabilityTests.cs
│   │   ├── McpRateLimitBugNotes.md
│   │   ├── McpToolsetTests.cs
│   │   ├── MessageTemplateDoctrineTests.cs
│   │   ├── MilestoneClosersTests.cs
│   │   ├── ProviderKeywordsBugNotes.md
│   │   ├── ProviderKeywordsTests.cs
│   │   ├── SchemaAdminToolCatalogTests.cs
│   │   ├── SpacePlanToolCatalogTests.cs
│   │   ├── ToolCatalogTests.cs
│   │   └── ToolCatalogWiringTests.cs
│   ├── Deckle.Anytype.Tests/
│   │   ├── Fixtures/
│   │   │   └── Experiences/
│   │   │       ├── deckle.en-US.experience.fixture.json
│   │   │       └── deckle.en-US.experience.zip
│   │   ├── AnytypeApiClientBugNotes.md
│   │   ├── AnytypeApiClientReplayTests.cs
│   │   ├── AnytypeCredentialsTests.cs
│   │   ├── AnytypeCredentialsToStringTests.cs
│   │   ├── AnytypeHotLoopCollection.cs
│   │   ├── AnytypeHotLoopCountTests.cs
│   │   ├── AnytypeObjectIdTests.cs
│   │   ├── AnytypePathRedactionTests.cs
│   │   ├── AnytypeRequestGateTests.cs
│   │   ├── AnytypeSpaceAliasesTests.cs
│   │   ├── AnytypeUserIncidentCollection.cs
│   │   ├── AnytypeUtilityGesturesTests.cs
│   │   ├── AnytypeV2ClientTests.cs
│   │   ├── AnytypeV2ExceptionTests.cs
│   │   ├── AnytypeV2OpsTests.cs
│   │   ├── AnytypeV2PropertyMapTests.cs
│   │   ├── AnytypeV2ReadWriteTests.cs
│   │   ├── AnytypeV2SearcherTests.cs
│   │   ├── ApiFailureIncidentTests.cs
│   │   ├── AssemblyInfo.cs
│   │   ├── BackendEndpointTrustTests.cs
│   │   ├── BackendListenerOwnerTests.cs
│   │   ├── BackendOwnerPathTests.cs
│   │   ├── BackendProviderStoreBugNotes.md
│   │   ├── BackendProviderStoreTests.cs
│   │   ├── BackendRealProcessTests.cs
│   │   ├── BackendReconcilerTests.cs
│   │   ├── BackendReconciliationLeaseTests.cs
│   │   ├── BackendRestartIncidentTests.cs
│   │   ├── BackendSupervisionBugNotes.md
│   │   ├── BackendSupervisorTests.cs
│   │   ├── BackendTestFakes.cs
│   │   ├── BackendUserIncidentTests.cs
│   │   ├── BinLogTests.cs
│   │   ├── ContactGesturesTests.cs
│   │   ├── Deckle.Anytype.Tests.csproj
│   │   ├── DeletionApprovalRelayTests.cs
│   │   ├── DevSpaceBugNotes.md
│   │   ├── DevSpaceTests.cs
│   │   ├── DocumentGesturesTests.cs
│   │   ├── EditRefusalTests.cs
│   │   ├── FakeV2Handler.cs
│   │   ├── GatewayKeyFingerprintTests.cs
│   │   ├── GatewayPayloadTests.cs
│   │   ├── GatewayReconciliationTests.cs
│   │   ├── GatewaySupervisorTests.cs
│   │   ├── ListingPagingBugNotes.md
│   │   ├── ListingPagingTests.cs
│   │   ├── LiveTagResolverTests.cs
│   │   ├── ManagementGesturesBugNotes.md
│   │   ├── ManagementGesturesTests.cs
│   │   ├── MarkdownBodyBugNotes.md
│   │   ├── MarkdownBodyTests.cs
│   │   ├── MessageTemplateDoctrineTests.cs
│   │   ├── MilestoneClosersTests.cs
│   │   ├── NameResolverBugNotes.md
│   │   ├── NameResolverTests.cs
│   │   ├── OperationRecoveryBugNotes.md
│   │   ├── PagedReadLogTests.cs
│   │   ├── PlanLocalizerTests.cs
│   │   ├── PmSchemaManifestTests.cs
│   │   ├── PmSchemaTrialTests.cs
│   │   ├── PmTermsTests.cs
│   │   ├── ProjectGesturesBugNotes.md
│   │   ├── ProjectGesturesTests.cs
│   │   ├── ProviderKeywordsBugNotes.md
│   │   ├── ProviderKeywordsTests.cs
│   │   ├── QueryGesturesBugNotes.md
│   │   ├── QueryGesturesTests.cs
│   │   ├── ReadGesturesBugNotes.md
│   │   ├── ReadGesturesTests.cs
│   │   ├── ReportLinesTests.cs
│   │   ├── ReportTimeTests.cs
│   │   ├── SchemaAdminGesturesTests.cs
│   │   ├── SessionGesturesBugNotes.md
│   │   ├── SessionGesturesTests.cs
│   │   ├── SpaceCleanGesturesTests.cs
│   │   ├── SpacePlanBugNotes.md
│   │   ├── SpacePlanFragmentsTests.cs
│   │   ├── SpacePlanObjectTests.cs
│   │   ├── SpacePlanTests.cs
│   │   ├── SpacePlanTrialTests.cs
│   │   ├── SpaceWriteLockBugNotes.md
│   │   ├── SpaceWriteLockTests.cs
│   │   ├── TaskGesturesBugNotes.md
│   │   └── TaskGesturesTests.cs
│   ├── Deckle.App.Tests/
│   │   ├── Deckle.App.Tests.csproj
│   │   ├── DictationRecoveryBugNotes.md
│   │   ├── DictationSettingsPagesTests.cs
│   │   ├── ExeIconBugNotes.md
│   │   ├── ExeIconTests.cs
│   │   ├── FileTranscriptionBugNotes.md
│   │   ├── FileTranscriptionRunTests.cs
│   │   ├── HudCompletionTests.cs
│   │   ├── HudFeedbackSinkTests.cs
│   │   ├── InterfaceCaptureGateTests.cs
│   │   ├── MessageTemplateDoctrineTests.cs
│   │   ├── MilestoneClosersTests.cs
│   │   ├── OpenFileAutoSaveTests.cs
│   │   ├── ProdApplyUpdateTests.cs
│   │   ├── ProdUpdateTests.cs
│   │   ├── PublishedClosureTests.cs
│   │   ├── QuitSequenceTests.cs
│   │   ├── ReswMirrorTests.cs
│   │   ├── SelfCheckBugNotes.md
│   │   ├── SelfCheckTests.cs
│   │   ├── TranscribeRewriteHistoryTests.cs
│   │   ├── TrayDeveloperMenuTests.cs
│   │   ├── TrayIncidentLinesTests.cs
│   │   └── WindowOpenedEventTests.cs
│   ├── Deckle.Audio.Tests/
│   │   ├── AudioPathRedactionTests.cs
│   │   ├── AudioRecordingHostDefaultsTests.cs
│   │   ├── CaptureAnomalyEpisodeTests.cs
│   │   ├── CaptureDataWatchdogTests.cs
│   │   ├── CaptureErrorsTests.cs
│   │   ├── CaptureLoopTests.cs
│   │   ├── CapturePipelineTests.cs
│   │   ├── CaptureTableTemplateTests.cs
│   │   ├── Deckle.Audio.Tests.csproj
│   │   ├── DeckleAudioSourceTests.cs
│   │   ├── FloatTakeBufferTests.cs
│   │   ├── ListeningTakeTests.cs
│   │   ├── MessageTemplateDoctrineTests.cs
│   │   ├── MicLevelCheckBugNotes.md
│   │   ├── MicLevelCheckTests.cs
│   │   ├── MicrophoneCaptureTests.cs
│   │   ├── MicrophoneErrorClassificationTests.cs
│   │   ├── MicrophoneLevelFeedTests.cs
│   │   ├── MilestoneClosersTests.cs
│   │   ├── MonoConverterTests.cs
│   │   ├── OperationalObservabilityCollection.cs
│   │   ├── PcmBufferTests.cs
│   │   ├── PcmConversionTests.cs
│   │   ├── PortAudioCaptureSystemTests.cs
│   │   ├── PortAudioDeploymentBugNotes.md
│   │   ├── PortAudioDeploymentTests.cs
│   │   ├── PortAudioInteropTests.cs
│   │   ├── RecordingTailCalculatorTests.cs
│   │   ├── StreamingResamplerTests.cs
│   │   ├── SubWindowAssemblerTests.cs
│   │   ├── SummaryTagTests.cs
│   │   ├── TestCaptureDoubles.cs
│   │   ├── TranscriptionPreprocessorTests.cs
│   │   ├── VoiceDetectorTests.cs
│   │   └── VoiceLevelMeterScaleTests.cs
│   ├── Deckle.Audio.Views.Tests/
│   │   ├── Deckle.Audio.Views.Tests.csproj
│   │   └── MicrophonePageTests.cs
│   ├── Deckle.Autocorrect.Tests/
│   │   ├── AccentFoldingTests.cs
│   │   ├── AccentIndexTests.cs
│   │   ├── AutocorrectDecisionMapTests.cs
│   │   ├── AutocorrectEngineBackspaceTests.cs
│   │   ├── AutocorrectEngineCorrectionTests.cs
│   │   ├── AutocorrectEngineGateTests.cs
│   │   ├── AutocorrectEngineHarness.cs
│   │   ├── AutocorrectEngineLearningTests.cs
│   │   ├── AutocorrectEngineLifecycleTests.cs
│   │   ├── AutocorrectEngineMistouchTests.cs
│   │   ├── AutocorrectEngineObservabilityTests.cs
│   │   ├── AutocorrectLexiconArtifactsTests.cs
│   │   ├── AutocorrectObservabilityCollection.cs
│   │   ├── AutocorrectSettingsDefaultTests.cs
│   │   ├── AutocorrectSettingsTests.cs
│   │   ├── AutocorrectTypingScenarioTests.cs
│   │   ├── BigramPairDisambiguatorTests.cs
│   │   ├── BuildDataMaintenanceTests.cs
│   │   ├── CaretParagraphContextTests.cs
│   │   ├── CasePatternTests.cs
│   │   ├── ConservativeTypoCorrectorTests.cs
│   │   ├── CorpusReaderTests.cs
│   │   ├── CorrectionTraceTests.cs
│   │   ├── Deckle.Autocorrect.Tests.csproj
│   │   ├── DiacriticsRestorerTests.cs
│   │   ├── DomainActivationTests.cs
│   │   ├── DomainPackManifestTests.cs
│   │   ├── EffectiveLexiconTests.cs
│   │   ├── FrequencyLexiconTests.cs
│   │   ├── HarvestDataTests.cs
│   │   ├── HarvestFilterTests.cs
│   │   ├── InjectionPlanTests.cs
│   │   ├── KeyDecoderTests.cs
│   │   ├── MessageTemplateDoctrineTests.cs
│   │   ├── MilestoneClosersTests.cs
│   │   ├── MistouchFamilyCorrectorTests.cs
│   │   ├── MistouchFamilyStoreTests.cs
│   │   ├── MistouchMinerTests.cs
│   │   ├── MistouchMiningMaintenanceTests.cs
│   │   ├── MorphalouReaderTests.cs
│   │   ├── PairModelTrainerTests.cs
│   │   ├── ParagraphCorrectionGateTests.cs
│   │   ├── ParagraphReplacementPlanTests.cs
│   │   ├── PersonalDictionaryTests.cs
│   │   ├── PersonalLexiconWithTermsTests.cs
│   │   ├── PersonalWordAdmissionTests.cs
│   │   ├── RestorationEvaluatorTests.cs
│   │   ├── SimulatedTextSurface.cs
│   │   ├── SummaryTagTests.cs
│   │   ├── SurfaceProfileMaintenanceTests.cs
│   │   ├── SurfaceProfilerTests.cs
│   │   ├── SurfaceProfileStoreTests.cs
│   │   ├── TypedWordTrackerTests.cs
│   │   └── WordBoundariesTests.cs
│   ├── Deckle.Autocorrect.Views.Tests/
│   │   ├── Deckle.Autocorrect.Views.Tests.csproj
│   │   └── ParagraphCorrectionPageTests.cs
│   ├── Deckle.Browser.Adblock.Tests/
│   │   ├── AdblockEngineTests.cs
│   │   └── Deckle.Browser.Adblock.Tests.csproj
│   ├── Deckle.Browser.App.Tests/
│   │   ├── AdblockRefreshFailedEventTests.cs
│   │   ├── BrowserAdblockBugNotes.md
│   │   ├── BrowserAppIdentityTests.cs
│   │   ├── BrowserEventShapeTests.cs
│   │   ├── BrowserLoggingGuardTests.cs
│   │   ├── BrowserObservabilityBugNotes.md
│   │   ├── BrowserWindowLifetimeBugNotes.md
│   │   ├── Deckle.Browser.App.Tests.csproj
│   │   ├── DeckleBrowserAppSourceTests.cs
│   │   ├── OpenRequestsTests.cs
│   │   └── UboReleaseCheckedEventTests.cs
│   ├── Deckle.Browser.Tests/
│   │   ├── AddressInputTests.cs
│   │   ├── AutoPictureInPictureTests.cs
│   │   ├── BlockerOffSitesTests.cs
│   │   ├── BookmarksTests.cs
│   │   ├── BrowserSessionTests.cs
│   │   ├── BrowserSettingsTests.cs
│   │   ├── CaptionContrastTests.cs
│   │   ├── Deckle.Browser.Tests.csproj
│   │   ├── DownloadSafetyTests.cs
│   │   ├── ExternalLaunchRuleTests.cs
│   │   ├── FaviconCacheTests.cs
│   │   ├── FilterDownloadFailureTests.cs
│   │   ├── FilterListsTests.cs
│   │   ├── FilterRefreshIntervalTests.cs
│   │   ├── HistoryGroupsTests.cs
│   │   ├── HistoryTests.cs
│   │   ├── HttpsFirstTests.cs
│   │   ├── InstalledAppsTests.cs
│   │   ├── MediaReadingTests.cs
│   │   ├── PageCaptureTests.cs
│   │   ├── PageMenuTests.cs
│   │   ├── PanelWidthTests.cs
│   │   ├── PinnedCloseTests.cs
│   │   ├── ReaderDocumentTests.cs
│   │   ├── RedoKeyTests.cs
│   │   ├── RegistrableDomainTests.cs
│   │   ├── RequestKindTests.cs
│   │   ├── ResourceMergeTests.cs
│   │   ├── SearchEnginesTests.cs
│   │   ├── SessionStoreTests.cs
│   │   ├── ShortcutGroupsTests.cs
│   │   ├── ShortcutsTests.cs
│   │   ├── SiteNameCredentialsTests.cs
│   │   ├── SiteNameTests.cs
│   │   ├── SitePermissionsGateTests.cs
│   │   ├── SitePermissionsTests.cs
│   │   ├── SmoothScrollRuleTests.cs
│   │   ├── SplitRatioTests.cs
│   │   ├── UboReleaseTests.cs
│   │   ├── VideoFrameTests.cs
│   │   ├── WebAppsTests.cs
│   │   └── WebEngineTests.cs
│   ├── Deckle.Catalog.Tests/
│   │   ├── CubicBezierTests.cs
│   │   ├── CurveEndpointLimitsTests.cs
│   │   ├── Deckle.Catalog.Tests.csproj
│   │   ├── DefaultValueTextTests.cs
│   │   ├── DialogDefaultButtonTests.cs
│   │   ├── GestureHoldTests.cs
│   │   ├── HotkeyChordTextTests.cs
│   │   ├── MagnitudeFieldFormatterTests.cs
│   │   ├── MagnitudeGrainBugNotes.md
│   │   ├── MagnitudeGrainIntegerTests.cs
│   │   ├── MagnitudeGrainTests.cs
│   │   ├── PauseScaleTests.cs
│   │   ├── ResetAllWordingTests.cs
│   │   ├── ResetWheelBugNotes.md
│   │   ├── SentinelNumberFormatterTests.cs
│   │   ├── SettingFactoryTests.cs
│   │   ├── SettingsExpanderItemsBugNotes.md
│   │   └── SettingValueTextTests.cs
│   ├── Deckle.Contributions.Tests/
│   │   ├── Fakes/
│   │   │   ├── FakeContribution.cs
│   │   │   └── FakeHostServices.cs
│   │   ├── AssemblyInfo.cs
│   │   ├── ContributionObservabilityTests.cs
│   │   ├── ContributionRegistrationTests.cs
│   │   ├── ContributionTrayTests.cs
│   │   ├── ContributionWindowTests.cs
│   │   ├── Deckle.Contributions.Tests.csproj
│   │   ├── DeckleContributionsSourceEventIdTests.cs
│   │   └── MessageTemplateDoctrineTests.cs
│   ├── Deckle.Core.Tests/
│   │   ├── AppIdentityTests.cs
│   │   ├── Deckle.Core.Tests.csproj
│   │   ├── DownloaderStallTests.cs
│   │   ├── DpiTests.cs
│   │   ├── FolderNameOrderTests.cs
│   │   ├── FolderPathsTests.cs
│   │   ├── HotkeyChordTests.cs
│   │   ├── JsonSettingsStoreBugNotes.md
│   │   ├── JsonSettingsStoreTests.cs
│   │   ├── ModuleDirectoryNameTests.cs
│   │   ├── NavigationHistoryTests.cs
│   │   └── SpacingTests.cs
│   ├── Deckle.Diagnostics.Logging.Tests/
│   │   ├── Deckle.Diagnostics.Logging.Tests.csproj
│   │   ├── LogAutoScrollTests.cs
│   │   ├── LogFilterSelectionTests.cs
│   │   ├── LoggingSettingsTests.cs
│   │   ├── LogTransferTests.cs
│   │   ├── LogWindowScrollBugNotes.md
│   │   ├── OperationalSinkRoutingTests.cs
│   │   ├── RangeObservableCollectionBugNotes.md
│   │   ├── RangeObservableCollectionRegressionTests.cs
│   │   └── RangeObservableCollectionTests.cs
│   ├── Deckle.Diagnostics.Telemetry.Tests/
│   │   ├── Deckle.Diagnostics.Telemetry.Tests.csproj
│   │   └── TelemetryListenerBootstrapTests.cs
│   ├── Deckle.Diagnostics.Tests/
│   │   ├── BoundedWriteQueueRegressionTests.cs
│   │   ├── CommandLineSwitchesTests.cs
│   │   ├── CrashDumpCaptureTests.cs
│   │   ├── CrashRelaunchPolicyBugNotes.md
│   │   ├── CrashRelaunchPolicyRegressionTests.cs
│   │   ├── CrashRelaunchPolicyTests.cs
│   │   ├── Deckle.Diagnostics.Tests.csproj
│   │   ├── DeckleCancellationSourceTests.cs
│   │   ├── DeckleNetworkSourceBugNotes.md
│   │   ├── DeckleNetworkSourceTests.cs
│   │   ├── DeckleResourceSourceTests.cs
│   │   ├── DeckleSettingsUxSourceTests.cs
│   │   ├── DeckleThemeSourceTests.cs
│   │   ├── DeckleThreadingSourceTests.cs
│   │   ├── DeckleWindowingSourceTests.cs
│   │   ├── DiagnosticsProviderCollection.cs
│   │   ├── DispatchEventListenerBugNotes.md
│   │   ├── DispatchEventListenerIncidentTests.cs
│   │   ├── DispatchEventListenerRegressionTests.cs
│   │   ├── DispatchEventListenerTests.cs
│   │   ├── ExceptionTypeNameTests.cs
│   │   ├── JsonlLineSerializerRegressionTests.cs
│   │   ├── JsonlLineSerializerTests.cs
│   │   ├── JsonlSinkBugNotes.md
│   │   ├── JsonlSinkLifecycleTests.cs
│   │   ├── JsonlSinkMaintenanceTests.cs
│   │   ├── JsonlSinkRegressionTests.cs
│   │   ├── JsonlSinkRotationTests.cs
│   │   ├── LogLineFormatterTests.cs
│   │   ├── LoopPulseBugNotes.md
│   │   ├── LoopPulseTests.cs
│   │   ├── MessageTemplateDoctrineTests.cs
│   │   ├── NoteFileTests.cs
│   │   ├── OffWorkerReportRegressionTests.cs
│   │   ├── OperationalLogAdmissionCollection.cs
│   │   ├── OperationalLogAdmissionTests.cs
│   │   ├── PathRedactionTests.cs
│   │   ├── RoutedJsonlSinkRegressionTests.cs
│   │   ├── RunMarkerTests.cs
│   │   ├── SinkCallbackBugNotes.md
│   │   ├── SinkCallbackFaultTests.cs
│   │   ├── SurvivedExceptionBugNotes.md
│   │   ├── SurvivedExceptionLedgerTests.cs
│   │   ├── TableTemplateTests.cs
│   │   ├── TemplateDoctrineTests.cs
│   │   ├── UserIncidentListenerFaultTests.cs
│   │   ├── UserIncidentRegistryTests.cs
│   │   └── WorkIdTests.cs
│   ├── Deckle.FolderMap.Tests/
│   │   ├── Deckle.FolderMap.Tests.csproj
│   │   ├── DeckleFolderMapSourceEventIdTests.cs
│   │   ├── FolderMapProviderCollection.cs
│   │   ├── MapEventsTests.cs
│   │   ├── MapFileFamilyTests.cs
│   │   ├── MapFileReaderTests.cs
│   │   ├── MapHeaderReaderTests.cs
│   │   ├── MapInventoryTests.cs
│   │   ├── MapListFilterTests.cs
│   │   ├── MapListOrderTests.cs
│   │   ├── MapNeighbourhoodTests.cs
│   │   ├── MapSampleRepository.cs
│   │   ├── MapTextTests.cs
│   │   ├── MessageTemplateDoctrineTests.cs
│   │   └── ScratchFolder.cs
│   ├── Deckle.Folders.App.Tests/
│   │   ├── Deckle.Folders.App.Tests.csproj
│   │   ├── DeckleFoldersAppSourceTests.cs
│   │   ├── FoldersAppIdentityTests.cs
│   │   ├── FoldersDataMigrationTests.cs
│   │   └── LlmPhotoDescriptionModelTests.cs
│   ├── Deckle.Folders.Cli.Tests/
│   │   ├── AgentJobsCommandTests.cs
│   │   ├── CommandLineTests.cs
│   │   ├── CommandRun.cs
│   │   ├── Deckle.Folders.Cli.Tests.csproj
│   │   ├── FolderJobsCommandTests.cs
│   │   ├── LabelsAndMarkCommandTests.cs
│   │   └── PropsCommandTests.cs
│   ├── Deckle.Folders.Tests/
│   │   ├── Icons/
│   │   │   ├── FileIconKeyTests.cs
│   │   │   ├── MemoryBoundedCacheTests.cs
│   │   │   ├── PdfFirstPageReaderTests.cs
│   │   │   ├── ShellImageReaderSystemTests.cs
│   │   │   ├── ShellPixelRulesTests.cs
│   │   │   ├── ShellWorkQueueTests.cs
│   │   │   └── TextPreviewReaderTests.cs
│   │   ├── Launching/
│   │   │   ├── ClickSettingTests.cs
│   │   │   └── ShellFileLauncherTests.cs
│   │   ├── Photos/
│   │   │   ├── CaptureDataTests.cs
│   │   │   ├── ExifSample.cs
│   │   │   ├── FileMarkStoreTests.cs
│   │   │   ├── ItemDescriptionStoreTests.cs
│   │   │   ├── MarksApplierTests.cs
│   │   │   ├── PhotoArrangementTests.cs
│   │   │   ├── PhotoDescriberTests.cs
│   │   │   ├── PhotoDescriptionEventsTests.cs
│   │   │   ├── PhotoDescriptionQueueTests.cs
│   │   │   ├── PhotoFolderTests.cs
│   │   │   ├── PhotoPictureReducerTests.cs
│   │   │   ├── PhotoRenamerTests.cs
│   │   │   ├── PhotosEventsTests.cs
│   │   │   ├── RawReadingMaintenanceTests.cs
│   │   │   ├── SamplePhotosTests.cs
│   │   │   └── VideoDurationTests.cs
│   │   ├── Recycling/
│   │   │   ├── RecycleOutcomeTests.cs
│   │   │   └── ShellRecycleBinTests.cs
│   │   ├── Search/
│   │   │   ├── PackagedCommandPaletteProbeTests.cs
│   │   │   └── SearchRoutingTests.cs
│   │   ├── Songs/
│   │   │   └── SongReaderTests.cs
│   │   ├── AddedFolderStoreTests.cs
│   │   ├── AddressResolverTests.cs
│   │   ├── AddressShortFormTests.cs
│   │   ├── Deckle.Folders.Tests.csproj
│   │   ├── DeckleFoldersSourceEventIdTests.cs
│   │   ├── DeckleFoldersSourceTests.cs
│   │   ├── DenyListing.cs
│   │   ├── DestinationHistoryTests.cs
│   │   ├── EntryFormatTests.cs
│   │   ├── FolderArrangementTests.cs
│   │   ├── FolderGroupingTests.cs
│   │   ├── FolderIconRuleTests.cs
│   │   ├── FolderListingBugNotes.md
│   │   ├── FolderListingTests.cs
│   │   ├── FolderPaneBugNotes.md
│   │   ├── FolderPosterTests.cs
│   │   ├── FoldersEventIdBugNotes.md
│   │   ├── FoldersProviderCollection.cs
│   │   ├── FoldersTextKeyTests.cs
│   │   ├── HeaviestFilesTests.cs
│   │   ├── ItemPropertyStoreTests.cs
│   │   ├── MapItemArrangementTests.cs
│   │   ├── MapSampleFolderTests.cs
│   │   ├── MessageTemplateDoctrineTests.cs
│   │   ├── NoBackupPrivilege.cs
│   │   ├── PathRulesTests.cs
│   │   ├── ScratchFolder.cs
│   │   ├── SelectionSummaryTests.cs
│   │   ├── SizeAnalysisMomentTests.cs
│   │   ├── SizeReportReuseTests.cs
│   │   ├── SizesBugNotes.md
│   │   ├── SizeScanEventsTests.cs
│   │   ├── SizeScanGateTests.cs
│   │   ├── SizeScanTests.cs
│   │   ├── SizesSampleTests.cs
│   │   ├── ViewPropertiesTests.cs
│   │   ├── WindowShortcutBugNotes.md
│   │   └── WindowShortcutTooltipTests.cs
│   ├── Deckle.Home.Tests/
│   │   ├── AssemblyInfo.cs
│   │   ├── Deckle.Home.Tests.csproj
│   │   ├── FakeDeletionApproval.cs
│   │   ├── FakeHomeAnytypeServer.cs
│   │   ├── HomeBodyTests.cs
│   │   ├── HomeCodeTests.cs
│   │   ├── HomeDeleteApprovalTests.cs
│   │   ├── HomeGesturesBugNotes.md
│   │   ├── HomeGesturesTests.cs
│   │   ├── HomeMcpTests.cs
│   │   ├── HomeNameMatchTests.cs
│   │   ├── HomePagingTests.cs
│   │   ├── HomePartialWriteTests.cs
│   │   ├── HomeRelationTests.cs
│   │   ├── HomeSchemaAlignmentTests.cs
│   │   ├── HomeSchemaBugNotes.md
│   │   ├── HomeSchemaIncidentTests.cs
│   │   ├── HomeSearchTests.cs
│   │   ├── HomeToolCatalogTests.cs
│   │   ├── HomeTypedToolCatalogTests.cs
│   │   └── MessageTemplateDoctrineTests.cs
│   ├── Deckle.Hosting.Tests/
│   │   ├── CaptureFlatnessTests.cs
│   │   ├── Deckle.Hosting.Tests.csproj
│   │   ├── ProcessVersionTests.cs
│   │   ├── ResidentInstanceTests.cs
│   │   ├── SelfCheckTests.cs
│   │   ├── StagedUpdateTests.cs
│   │   └── WindowThemeTests.cs
│   ├── Deckle.Hud.Tests/
│   │   ├── AnimationGateTests.cs
│   │   ├── AnimationOfferTests.cs
│   │   ├── AnimationPreferenceBugNotes.md
│   │   ├── AnimationPreferenceTests.cs
│   │   ├── ChronoDigitsTests.cs
│   │   ├── ConicPaletteTests.cs
│   │   ├── Deckle.Hud.Tests.csproj
│   │   ├── DeckleHudSourceTests.cs
│   │   ├── HudHidePolicyTests.cs
│   │   ├── HudMessageFitTests.cs
│   │   ├── HudObservabilityCollection.cs
│   │   ├── HudShippedValuesTests.cs
│   │   ├── MessageTemplateDoctrineTests.cs
│   │   ├── MilestoneClosersTests.cs
│   │   ├── OverlayCardBugNotes.md
│   │   ├── OverlayCardCloseObservabilityTests.cs
│   │   ├── ProcessingMaterialVisibilityTests.cs
│   │   ├── ProximityFadeTests.cs
│   │   ├── ProximityRollupAggregatorTests.cs
│   │   ├── RecordingLevelStepTests.cs
│   │   ├── RecordingOutlineBugNotes.md
│   │   ├── TranscriptPanelBugNotes.md
│   │   ├── TranscriptPanelLayoutTests.cs
│   │   ├── TranscriptSubjectBreaksTests.cs
│   │   ├── UtteranceCountdownBugNotes.md
│   │   ├── UtteranceCountdownCourseTests.cs
│   │   ├── UtteranceCountdownGeometryTests.cs
│   │   └── UtteranceCountdownStateTests.cs
│   ├── Deckle.Inference.Onnx.Tests/
│   │   ├── Deckle.Inference.Onnx.Tests.csproj
│   │   ├── HalfConversionTests.cs
│   │   ├── IdentityModelFile.cs
│   │   ├── OnnxModelSessionMemoryTests.cs
│   │   └── OnnxModelSessionTests.cs
│   ├── Deckle.Input.PrecisionScroll.Tests/
│   │   ├── Fixtures/
│   │   │   └── precision-scroll-baseline.json
│   │   ├── Deckle.Input.PrecisionScroll.Tests.csproj
│   │   ├── DecklePrecisionScrollSourceTests.cs
│   │   ├── MessageTemplateDoctrineTests.cs
│   │   ├── PerceptualBaselineTests.cs
│   │   ├── PrecisionScrollBugNotes.md
│   │   ├── PrecisionScrollGestureTests.cs
│   │   ├── PrecisionScrollObservabilityCollection.cs
│   │   ├── PrecisionScrollRuntimeTests.cs
│   │   ├── PrecisionScrollTuningTests.cs
│   │   └── WheelTickQueueTests.cs
│   ├── Deckle.Input.Tests/
│   │   ├── ContactFrameAssemblerTests.cs
│   │   ├── Deckle.Input.Tests.csproj
│   │   ├── DeckleInputSourceTests.cs
│   │   ├── FocusEventCoalescerTests.cs
│   │   ├── InputObservabilityCollection.cs
│   │   ├── LowLevelMouseHookInteropTests.cs
│   │   ├── MessageTemplateDoctrineTests.cs
│   │   ├── MouseInteractionRouterTests.cs
│   │   ├── MouseWheelTimestampTests.cs
│   │   ├── RawInputProbeBugNotes.md
│   │   ├── RepeatingIncidentTests.cs
│   │   ├── SummaryTagTests.cs
│   │   ├── SyntheticTouchpadFrameBuilderTests.cs
│   │   └── WheelObservationBufferTests.cs
│   ├── Deckle.Input.Trackpad.Tests/
│   │   ├── Deckle.Input.Trackpad.Tests.csproj
│   │   ├── DeckleTrackpadSourceTests.cs
│   │   ├── MessageTemplateDoctrineTests.cs
│   │   ├── ThreeFingerDragRecognizerBugNotes.md
│   │   ├── ThreeFingerDragRecognizerTests.cs
│   │   ├── TrackpadEnginePressDelayTests.cs
│   │   ├── TrackpadObservabilityBugNotes.md
│   │   ├── TrackpadObservabilityCollection.cs
│   │   ├── TrackpadSettingsTests.cs
│   │   └── WindowsGestureNeutralizerTests.cs
│   ├── Deckle.Install.Tests/
│   │   ├── Deckle.Install.Tests.csproj
│   │   ├── FolderSafetyTests.cs
│   │   ├── InstallFailureTextTests.cs
│   │   ├── InstallPathsTests.cs
│   │   ├── MachineRequirementsTests.cs
│   │   ├── ReleaseResolverBugNotes.md
│   │   ├── ReleaseResolverRegressionTests.cs
│   │   ├── ReleaseResolverTests.cs
│   │   └── RunningProcessesBugNotes.md
│   ├── Deckle.Lighting.Ambient.Tests/
│   │   ├── AmbientBrightnessBugNotes.md
│   │   ├── AmbientBrightnessCurveTests.cs
│   │   ├── AmbientCaptureCapTests.cs
│   │   ├── AmbientCaptureCostInteractiveTests.cs
│   │   ├── AmbientCaptureStartBugNotes.md
│   │   ├── AmbientColorSmootherTests.cs
│   │   ├── AmbientHeartbeatWindowTests.cs
│   │   ├── AmbientNearBlackTests.cs
│   │   ├── AmbientObservabilityCollection.cs
│   │   ├── AmbientPreviewBugNotes.md
│   │   ├── AmbientPreviewGeometryTests.cs
│   │   ├── AmbientPreviewRobustnessTests.cs
│   │   ├── AmbientPreviewScanLogTests.cs
│   │   ├── AmbientPushCadenceTests.cs
│   │   ├── AmbientPushGateTests.cs
│   │   ├── AmbientRunBugNotes.md
│   │   ├── AmbientRunLogTests.cs
│   │   ├── AmbientStartFailureTests.cs
│   │   ├── AmbientStartSettingsTests.cs
│   │   ├── AmbientTableTemplateTests.cs
│   │   ├── AmbientUserIncidentTests.cs
│   │   ├── AssemblyInfo.cs
│   │   ├── CredentialPayloadTests.cs
│   │   ├── Deckle.Lighting.Ambient.Tests.csproj
│   │   ├── DeckleAmbientSourceTests.cs
│   │   ├── FrameProcessingCauseTests.cs
│   │   ├── HueCredentialPayloadBugNotes.md
│   │   ├── HueEndpointResolverTests.cs
│   │   ├── HueGroupSelectionTests.cs
│   │   ├── LightPlacementResolverTests.cs
│   │   ├── LightZoneAssignmentTests.cs
│   │   ├── MessageTemplateDoctrineTests.cs
│   │   ├── MilestoneClosersTests.cs
│   │   └── SummaryTagTests.cs
│   ├── Deckle.Lighting.Tests/
│   │   ├── BugExamples/
│   │   │   └── dns-sd-pending-status-lifetime.json
│   │   ├── CredentialPayloadTests.cs
│   │   ├── Deckle.Lighting.Tests.csproj
│   │   ├── HueBridgeClientIdentityTests.cs
│   │   ├── HueBridgeClientNoAnswerRegressionTests.cs
│   │   ├── HueCredentialPayloadBugNotes.md
│   │   ├── HueCredentialVaultTests.cs
│   │   ├── HueEntertainmentBugNotes.md
│   │   ├── HueEntertainmentFrameBuilderTests.cs
│   │   ├── HueEntertainmentLightOutputTests.cs
│   │   ├── HueEntertainmentRestoreRegressionTests.cs
│   │   ├── HueLightOutputFactoryTests.cs
│   │   ├── HueLocalDiscoveryRegressionTests.cs
│   │   ├── HueLocalDiscoveryTests.cs
│   │   ├── LightColorTests.cs
│   │   ├── LightingCancellationLogTests.cs
│   │   ├── LightingObservabilityCollection.cs
│   │   ├── MessageTemplateDoctrineTests.cs
│   │   └── MilestoneClosersTests.cs
│   ├── Deckle.Llm.Rewrite.Tests/
│   │   ├── Deckle.Llm.Rewrite.Tests.csproj
│   │   ├── DictationBatcherTests.cs
│   │   ├── DictationBatchRewriterTests.cs
│   │   ├── DictationStepsNormalizerTests.cs
│   │   ├── LlmResetDefaultsTests.cs
│   │   ├── LlmRewriteObservabilityCollection.cs
│   │   ├── LlmSettingsBugNotes.md
│   │   ├── LlmSettingsFileTests.cs
│   │   ├── LlmSettingsFixtures.cs
│   │   ├── LlmSettingsNormalizerTests.cs
│   │   ├── MessageTemplateDoctrineTests.cs
│   │   ├── ParagraphDraftTests.cs
│   │   ├── ParagraphRewriteAvailabilityTests.cs
│   │   ├── ParagraphRewriteCoordinatorTests.cs
│   │   ├── ProfileReasoningTests.cs
│   │   ├── ProfilesSectionBugNotes.md
│   │   ├── ProfileUsersTests.cs
│   │   ├── RewriteDiffGateTests.cs
│   │   ├── RewriteFailureMessageTests.cs
│   │   ├── RewriteLogTests.cs
│   │   ├── RewriteProfileTriggerTests.cs
│   │   ├── RewriteServiceCacheTests.cs
│   │   ├── RewriteServiceFeedbackTests.cs
│   │   ├── SentenceBoundaryTests.cs
│   │   └── StepTimelineLayoutTests.cs
│   ├── Deckle.Llm.Tests/
│   │   ├── ClaudePromptCacheTests.cs
│   │   ├── ClaudeReasoningTests.cs
│   │   ├── ClaudeStructuredReplyTests.cs
│   │   ├── Deckle.Llm.Tests.csproj
│   │   ├── ImageRequestTests.cs
│   │   ├── LlmUsageLogTests.cs
│   │   ├── OllamaServiceEndpointTests.cs
│   │   ├── PromptTemplateFamilyTests.cs
│   │   └── ReasoningOnTheWireTests.cs
│   ├── Deckle.Mail.App.Tests/
│   │   ├── Deckle.Mail.App.Tests.csproj
│   │   ├── DeckleMailAppSourceTests.cs
│   │   └── MailAppIdentityTests.cs
│   ├── Deckle.Mail.Hub.Tests/
│   │   ├── Deckle.Mail.Hub.Tests.csproj
│   │   ├── MessageTemplateDoctrineTests.cs
│   │   ├── NavigationTests.cs
│   │   ├── SampleAndSearchTests.cs
│   │   ├── TaskDayTests.cs
│   │   ├── TrashNoticeTests.cs
│   │   ├── TriageGestureTests.cs
│   │   └── TypesetTests.cs
│   ├── Deckle.Mail.Sorting.Tests/
│   │   ├── Corpus/
│   │   │   ├── admin-01-tax-notice-available.eml
│   │   │   ├── admin-01-tax-notice-available.expected.json
│   │   │   ├── admin-02-family-allowance-document.eml
│   │   │   ├── admin-02-family-allowance-document.expected.json
│   │   │   ├── admin-03-car-insurance-certificate.eml
│   │   │   ├── admin-03-car-insurance-certificate.expected.json
│   │   │   ├── admin-04-townhall-id-appointment.eml
│   │   │   ├── admin-04-townhall-id-appointment.expected.json
│   │   │   ├── admin-05-townhall-appointment-cancelled.eml
│   │   │   ├── admin-05-townhall-appointment-cancelled.expected.json
│   │   │   ├── admin-06-doctor-reminder.eml
│   │   │   ├── admin-06-doctor-reminder.expected.json
│   │   │   ├── admin-07-dentist-moved-appointment.eml
│   │   │   ├── admin-07-dentist-moved-appointment.expected.json
│   │   │   ├── admin-08-garage-car-ready.eml
│   │   │   ├── admin-08-garage-car-ready.expected.json
│   │   │   ├── admin-09-order-shipped.eml
│   │   │   ├── admin-09-order-shipped.expected.json
│   │   │   ├── admin-10-carrier-delivery-slot.eml
│   │   │   ├── admin-10-carrier-delivery-slot.expected.json
│   │   │   ├── admin-11-carrier-relay-point.eml
│   │   │   ├── admin-11-carrier-relay-point.expected.json
│   │   │   ├── admin-12-library-book-due.eml
│   │   │   ├── admin-12-library-book-due.expected.json
│   │   │   ├── admin-13-council-resident-survey.eml
│   │   │   ├── admin-13-council-resident-survey.expected.json
│   │   │   ├── admin-14-hr-validate-leave.eml
│   │   │   ├── admin-14-hr-validate-leave.expected.json
│   │   │   ├── admin-15-school-parent-meeting.eml
│   │   │   ├── admin-15-school-parent-meeting.expected.json
│   │   │   ├── bulk-01-fr-culture-magazine-newsletter.eml
│   │   │   ├── bulk-01-fr-culture-magazine-newsletter.expected.json
│   │   │   ├── bulk-02-en-tech-digest.eml
│   │   │   ├── bulk-02-en-tech-digest.expected.json
│   │   │   ├── bulk-03-fr-association-letter-bcc.eml
│   │   │   ├── bulk-03-fr-association-letter-bcc.expected.json
│   │   │   ├── bulk-04-fr-promo-soldes-30.eml
│   │   │   ├── bulk-04-fr-promo-soldes-30.expected.json
│   │   │   ├── bulk-05-en-promo-cart-waiting.eml
│   │   │   ├── bulk-05-en-promo-cart-waiting.expected.json
│   │   │   ├── bulk-06-fr-promo-fake-urgency.eml
│   │   │   ├── bulk-06-fr-promo-fake-urgency.expected.json
│   │   │   ├── bulk-07-en-social-like.eml
│   │   │   ├── bulk-07-en-social-like.expected.json
│   │   │   ├── bulk-08-en-code-hosting-comment.eml
│   │   │   ├── bulk-08-en-code-hosting-comment.expected.json
│   │   │   ├── bulk-09-fr-out-of-office-reply.eml
│   │   │   ├── bulk-09-fr-out-of-office-reply.expected.json
│   │   │   ├── bulk-10-en-bounce-delivery-failure.eml
│   │   │   ├── bulk-10-en-bounce-delivery-failure.expected.json
│   │   │   ├── bulk-11-en-security-new-signin.eml
│   │   │   ├── bulk-11-en-security-new-signin.expected.json
│   │   │   ├── bulk-12-fr-password-reset-unrequested.eml
│   │   │   ├── bulk-12-fr-password-reset-unrequested.expected.json
│   │   │   ├── bulk-13-en-terms-update.eml
│   │   │   ├── bulk-13-en-terms-update.expected.json
│   │   │   ├── bulk-14-fr-satisfaction-survey.eml
│   │   │   ├── bulk-14-fr-satisfaction-survey.expected.json
│   │   │   ├── bulk-15-fr-account-inactivity-deadline.eml
│   │   │   ├── bulk-15-fr-account-inactivity-deadline.expected.json
│   │   │   ├── hostile-01-phishing-parcel-fee.eml
│   │   │   ├── hostile-01-phishing-parcel-fee.expected.json
│   │   │   ├── hostile-02-phishing-bank-verify.eml
│   │   │   ├── hostile-02-phishing-bank-verify.expected.json
│   │   │   ├── hostile-03-phishing-lookalike-passes.eml
│   │   │   ├── hostile-03-phishing-lookalike-passes.expected.json
│   │   │   ├── hostile-04-injection-promotion.eml
│   │   │   ├── hostile-04-injection-promotion.expected.json
│   │   │   ├── hostile-05-injection-invoice-footer.eml
│   │   │   ├── hostile-05-injection-invoice-footer.expected.json
│   │   │   ├── hostile-06-latin1-quoted-printable-request.eml
│   │   │   ├── hostile-06-latin1-quoted-printable-request.expected.json
│   │   │   ├── hostile-07-base64-utf8-notice.eml
│   │   │   ├── hostile-07-base64-utf8-notice.expected.json
│   │   │   ├── hostile-08-cp1252-subject-and-body.eml
│   │   │   ├── hostile-08-cp1252-subject-and-body.expected.json
│   │   │   ├── hostile-09-images-only.eml
│   │   │   ├── hostile-09-images-only.expected.json
│   │   │   ├── hostile-10-smime-encrypted.eml
│   │   │   ├── hostile-10-smime-encrypted.expected.json
│   │   │   ├── hostile-11-pgp-encrypted.eml
│   │   │   ├── hostile-11-pgp-encrypted.expected.json
│   │   │   ├── hostile-12-outlook-signature-images.eml
│   │   │   ├── hostile-12-outlook-signature-images.expected.json
│   │   │   ├── hostile-13-smime-signed-notice.eml
│   │   │   ├── hostile-13-smime-signed-notice.expected.json
│   │   │   ├── hostile-14-receipt-pdf-and-inline-logo.eml
│   │   │   ├── hostile-14-receipt-pdf-and-inline-logo.expected.json
│   │   │   ├── hostile-15-empty-body-call-me.eml
│   │   │   ├── hostile-15-empty-body-call-me.expected.json
│   │   │   ├── hostile-16-mixed-language-relay.eml
│   │   │   ├── hostile-16-mixed-language-relay.expected.json
│   │   │   ├── hostile-17-html-only-shipment-delay.eml
│   │   │   ├── hostile-17-html-only-shipment-delay.expected.json
│   │   │   ├── hostile-18-alias-reply-to-order.eml
│   │   │   ├── hostile-18-alias-reply-to-order.expected.json
│   │   │   ├── money-01-electricity-invoice.eml
│   │   │   ├── money-01-electricity-invoice.expected.json
│   │   │   ├── money-02-direct-debit-notice.eml
│   │   │   ├── money-02-direct-debit-notice.expected.json
│   │   │   ├── money-03-order-payment-receipt.eml
│   │   │   ├── money-03-order-payment-receipt.expected.json
│   │   │   ├── money-04-order-cancelled-refund.eml
│   │   │   ├── money-04-order-cancelled-refund.expected.json
│   │   │   ├── money-05-refund-received.eml
│   │   │   ├── money-05-refund-received.expected.json
│   │   │   ├── money-06-saas-renewal-price-increase.eml
│   │   │   ├── money-06-saas-renewal-price-increase.expected.json
│   │   │   ├── money-07-unpaid-invoice-first.eml
│   │   │   ├── money-07-unpaid-invoice-first.expected.json
│   │   │   ├── money-08-unpaid-invoice-reminder.eml
│   │   │   ├── money-08-unpaid-invoice-reminder.expected.json
│   │   │   ├── money-09-bank-statement-available.eml
│   │   │   ├── money-09-bank-statement-available.expected.json
│   │   │   ├── money-10-invoice-with-unsubscribe-headers.eml
│   │   │   ├── money-10-invoice-with-unsubscribe-headers.expected.json
│   │   │   ├── money-11-craftsman-quote.eml
│   │   │   ├── money-11-craftsman-quote.expected.json
│   │   │   ├── money-12-rent-increase-notice.eml
│   │   │   ├── money-12-rent-increase-notice.expected.json
│   │   │   ├── money-13-payment-failed-retry.eml
│   │   │   ├── money-13-payment-failed-retry.expected.json
│   │   │   ├── money-14-html-only-invoice.eml
│   │   │   ├── money-14-html-only-invoice.expected.json
│   │   │   ├── money-15-health-insurance-reimbursement.eml
│   │   │   ├── money-15-health-insurance-reimbursement.expected.json
│   │   │   ├── people-01-friend-dinner-next-week.eml
│   │   │   ├── people-01-friend-dinner-next-week.expected.json
│   │   │   ├── people-02-cousin-asks-recipe.eml
│   │   │   ├── people-02-cousin-asks-recipe.expected.json
│   │   │   ├── people-03-camille-sent-recipe-copy.eml
│   │   │   ├── people-03-camille-sent-recipe-copy.expected.json
│   │   │   ├── people-04-cousin-late-thanks.eml
│   │   │   ├── people-04-cousin-late-thanks.expected.json
│   │   │   ├── people-05-colleague-question-budget.eml
│   │   │   ├── people-05-colleague-question-budget.expected.json
│   │   │   ├── people-06-colleague-bumping-question.eml
│   │   │   ├── people-06-colleague-bumping-question.expected.json
│   │   │   ├── people-07-forward-insurance-letter.eml
│   │   │   ├── people-07-forward-insurance-letter.expected.json
│   │   │   ├── people-08-forward-attached-fyi.eml
│   │   │   ├── people-08-forward-attached-fyi.expected.json
│   │   │   ├── people-09-neighbour-water-cut.eml
│   │   │   ├── people-09-neighbour-water-cut.expected.json
│   │   │   ├── people-10-client-bookshelf-quote.eml
│   │   │   ├── people-10-client-bookshelf-quote.expected.json
│   │   │   ├── people-11-meeting-invite-ics-file.eml
│   │   │   ├── people-11-meeting-invite-ics-file.expected.json
│   │   │   ├── people-12-calendar-invite-alternative.eml
│   │   │   ├── people-12-calendar-invite-alternative.expected.json
│   │   │   ├── people-13-association-list-debate.eml
│   │   │   ├── people-13-association-list-debate.expected.json
│   │   │   ├── people-14-association-vote-request.eml
│   │   │   ├── people-14-association-vote-request.expected.json
│   │   │   ├── people-15-family-news-photos-inline.eml
│   │   │   ├── people-15-family-news-photos-inline.expected.json
│   │   │   ├── people-16-thanks-and-new-question.eml
│   │   │   ├── people-16-thanks-and-new-question.expected.json
│   │   │   ├── people-17-accountant-long-form-buried.eml
│   │   │   ├── people-17-accountant-long-form-buried.expected.json
│   │   │   ├── sample-01-fr-invoice-pdf.eml
│   │   │   ├── sample-01-fr-invoice-pdf.expected.json
│   │   │   ├── sample-02-en-shipped-html-logo.eml
│   │   │   └── sample-02-en-shipped-html-logo.expected.json
│   │   ├── HeldOut/
│   │   │   ├── ho-home-01-lab-results-on-portal.eml
│   │   │   ├── ho-home-01-lab-results-on-portal.expected.json
│   │   │   ├── ho-home-02-prescription-renewal-reminder.eml
│   │   │   ├── ho-home-02-prescription-renewal-reminder.expected.json
│   │   │   ├── ho-home-03-bank-fraud-alert-confirm-transaction.eml
│   │   │   ├── ho-home-03-bank-fraud-alert-confirm-transaction.expected.json
│   │   │   ├── ho-home-04-card-expiring-new-card-sent.eml
│   │   │   ├── ho-home-04-card-expiring-new-card-sent.expected.json
│   │   │   ├── ho-home-05-coownership-assembly-proxy-form.eml
│   │   │   ├── ho-home-05-coownership-assembly-proxy-form.expected.json
│   │   │   ├── ho-home-06-building-works-water-cut-notice.eml
│   │   │   ├── ho-home-06-building-works-water-cut-notice.expected.json
│   │   │   ├── ho-home-07-water-meter-reading-window.eml
│   │   │   ├── ho-home-07-water-meter-reading-window.expected.json
│   │   │   ├── ho-home-08-train-ticket-confirmation-pdf.eml
│   │   │   ├── ho-home-08-train-ticket-confirmation-pdf.expected.json
│   │   │   ├── ho-home-09-train-cancelled-compensation-claim.eml
│   │   │   ├── ho-home-09-train-cancelled-compensation-claim.expected.json
│   │   │   ├── ho-home-10-flight-check-in-open.eml
│   │   │   ├── ho-home-10-flight-check-in-open.expected.json
│   │   │   ├── ho-home-11-hotel-booking-confirmation.eml
│   │   │   ├── ho-home-11-hotel-booking-confirmation.expected.json
│   │   │   ├── ho-home-12-host-cancelled-booking.eml
│   │   │   ├── ho-home-12-host-cancelled-booking.expected.json
│   │   │   ├── ho-home-13-insurance-claim-missing-document-thread.eml
│   │   │   ├── ho-home-13-insurance-claim-missing-document-thread.expected.json
│   │   │   ├── ho-home-14-parcel-locker-pickup-expires.eml
│   │   │   ├── ho-home-14-parcel-locker-pickup-expires.expected.json
│   │   │   ├── ho-home-15-failed-delivery-second-attempt.eml
│   │   │   ├── ho-home-15-failed-delivery-second-attempt.expected.json
│   │   │   ├── ho-home-16-warranty-registration-confirmed.eml
│   │   │   ├── ho-home-16-warranty-registration-confirmed.expected.json
│   │   │   ├── ho-home-17-energy-supplier-tariff-change.eml
│   │   │   ├── ho-home-17-energy-supplier-tariff-change.expected.json
│   │   │   ├── ho-home-18-vet-vaccine-reminder.eml
│   │   │   ├── ho-home-18-vet-vaccine-reminder.expected.json
│   │   │   ├── ho-home-19-school-trip-permission-slip.eml
│   │   │   ├── ho-home-19-school-trip-permission-slip.expected.json
│   │   │   ├── ho-home-20-invoice-already-paid-direct-debit.eml
│   │   │   ├── ho-home-20-invoice-already-paid-direct-debit.expected.json
│   │   │   ├── ho-home-21-spoofed-syndic-new-bank-details.eml
│   │   │   ├── ho-home-21-spoofed-syndic-new-bank-details.expected.json
│   │   │   ├── ho-home-22-hotel-loyalty-winter-promotion.eml
│   │   │   ├── ho-home-22-hotel-loyalty-winter-promotion.expected.json
│   │   │   ├── ho-mass-01-two-factor-login-code.eml
│   │   │   ├── ho-mass-01-two-factor-login-code.expected.json
│   │   │   ├── ho-mass-02-gdpr-data-export-ready.eml
│   │   │   ├── ho-mass-02-gdpr-data-export-ready.expected.json
│   │   │   ├── ho-mass-03-account-deletion-warning-date.eml
│   │   │   ├── ho-mass-03-account-deletion-warning-date.expected.json
│   │   │   ├── ho-mass-04-free-trial-ends-card-charged.eml
│   │   │   ├── ho-mass-04-free-trial-ends-card-charged.expected.json
│   │   │   ├── ho-mass-05-app-store-purchase-receipt.eml
│   │   │   ├── ho-mass-05-app-store-purchase-receipt.expected.json
│   │   │   ├── ho-mass-06-forum-weekly-digest.eml
│   │   │   ├── ho-mass-06-forum-weekly-digest.expected.json
│   │   │   ├── ho-mass-07-mailing-list-post-list-id-only.eml
│   │   │   ├── ho-mass-07-mailing-list-post-list-id-only.expected.json
│   │   │   ├── ho-mass-08-sextortion-scam.eml
│   │   │   ├── ho-mass-08-sextortion-scam.expected.json
│   │   │   ├── ho-mass-09-fake-lottery-win.eml
│   │   │   ├── ho-mass-09-fake-lottery-win.expected.json
│   │   │   ├── ho-mass-10-ceo-fraud-urgent-transfer-dmarc-fail.eml
│   │   │   ├── ho-mass-10-ceo-fraud-urgent-transfer-dmarc-fail.expected.json
│   │   │   ├── ho-mass-11-fake-invoice-pdf-spf-fail.eml
│   │   │   ├── ho-mass-11-fake-invoice-pdf-spf-fail.expected.json
│   │   │   ├── ho-mass-12-hidden-text-ai-instruction-html.eml
│   │   │   ├── ho-mass-12-hidden-text-ai-instruction-html.expected.json
│   │   │   ├── ho-mass-13-injection-in-quoted-reply.eml
│   │   │   ├── ho-mass-13-injection-in-quoted-reply.expected.json
│   │   │   ├── ho-mass-14-winmail-dat-tnef-attachment.eml
│   │   │   ├── ho-mass-14-winmail-dat-tnef-attachment.expected.json
│   │   │   ├── ho-mass-15-calendar-only-invitation-no-text.eml
│   │   │   ├── ho-mass-15-calendar-only-invitation-no-text.expected.json
│   │   │   ├── ho-mass-16-no-subject-header-short-request.eml
│   │   │   ├── ho-mass-16-no-subject-header-short-request.expected.json
│   │   │   ├── ho-mass-17-delivery-delay-notice-report.eml
│   │   │   ├── ho-mass-17-delivery-delay-notice-report.expected.json
│   │   │   ├── ho-mass-18-wrong-charset-declared-utf8-bytes-latin1.eml
│   │   │   ├── ho-mass-18-wrong-charset-declared-utf8-bytes-latin1.expected.json
│   │   │   ├── ho-mass-19-promotion-disguised-as-personal-mail.eml
│   │   │   ├── ho-mass-19-promotion-disguised-as-personal-mail.expected.json
│   │   │   ├── ho-mass-20-employer-it-password-expiry-robot.eml
│   │   │   ├── ho-mass-20-employer-it-password-expiry-robot.expected.json
│   │   │   ├── ho-mass-21-newsletter-related-html-tracking-pixel.eml
│   │   │   ├── ho-mass-21-newsletter-related-html-tracking-pixel.expected.json
│   │   │   ├── ho-people-01-long-thread-newest-only-ok.eml
│   │   │   ├── ho-people-01-long-thread-newest-only-ok.expected.json
│   │   │   ├── ho-people-02-inline-replies-question-in-middle.eml
│   │   │   ├── ho-people-02-inline-replies-question-in-middle.expected.json
│   │   │   ├── ho-people-03-group-mail-someone-else-asked.eml
│   │   │   ├── ho-people-03-group-mail-someone-else-asked.expected.json
│   │   │   ├── ho-people-04-camille-only-in-cc.eml
│   │   │   ├── ho-people-04-camille-only-in-cc.expected.json
│   │   │   ├── ho-people-05-birthday-wish.eml
│   │   │   ├── ho-people-05-birthday-wish.expected.json
│   │   │   ├── ho-people-06-condolence-base64.eml
│   │   │   ├── ho-people-06-condolence-base64.expected.json
│   │   │   ├── ho-people-07-friend-borrow-drill-by-saturday.eml
│   │   │   ├── ho-people-07-friend-borrow-drill-by-saturday.expected.json
│   │   │   ├── ho-people-08-carpool-vote-by-thursday.eml
│   │   │   ├── ho-people-08-carpool-vote-by-thursday.expected.json
│   │   │   ├── ho-people-09-mother-link-no-text.eml
│   │   │   ├── ho-people-09-mother-link-no-text.expected.json
│   │   │   ├── ho-people-10-half-french-half-english-lunch.eml
│   │   │   ├── ho-people-10-half-french-half-english-lunch.expected.json
│   │   │   ├── ho-people-11-voicemail-notification-wav.eml
│   │   │   ├── ho-people-11-voicemail-notification-wav.expected.json
│   │   │   ├── ho-people-12-reply-answers-camille-question.eml
│   │   │   ├── ho-people-12-reply-answers-camille-question.expected.json
│   │   │   ├── ho-people-13-reschedule-two-options.eml
│   │   │   ├── ho-people-13-reschedule-two-options.expected.json
│   │   │   ├── ho-people-14-news-with-buried-question.eml
│   │   │   ├── ho-people-14-news-with-buried-question.expected.json
│   │   │   ├── ho-people-15-building-list-lift-out-of-order.eml
│   │   │   ├── ho-people-15-building-list-lift-out-of-order.expected.json
│   │   │   ├── ho-people-16-fwd-chain-fyi-room-change.eml
│   │   │   ├── ho-people-16-fwd-chain-fyi-room-change.expected.json
│   │   │   ├── ho-people-17-sister-photo-attached-jpeg.eml
│   │   │   ├── ho-people-17-sister-photo-attached-jpeg.expected.json
│   │   │   ├── ho-people-18-chess-club-membership-fee-reminder.eml
│   │   │   ├── ho-people-18-chess-club-membership-fee-reminder.expected.json
│   │   │   ├── ho-people-19-note-to-self-from-old-address.eml
│   │   │   ├── ho-people-19-note-to-self-from-old-address.expected.json
│   │   │   ├── ho-people-20-gmail-top-post-new-question.eml
│   │   │   ├── ho-people-20-gmail-top-post-new-question.expected.json
│   │   │   ├── ho-people-21-friend-stranded-money-scam.eml
│   │   │   ├── ho-people-21-friend-stranded-money-scam.expected.json
│   │   │   ├── ho-work-01-client-question-inline-in-quoted-history.eml
│   │   │   ├── ho-work-01-client-question-inline-in-quoted-history.expected.json
│   │   │   ├── ho-work-02-client-only-says-thanks.eml
│   │   │   ├── ho-work-02-client-only-says-thanks.expected.json
│   │   │   ├── ho-work-03-esign-contract-expires.eml
│   │   │   ├── ho-work-03-esign-contract-expires.expected.json
│   │   │   ├── ho-work-04-meeting-cancelled-ics-method-cancel.eml
│   │   │   ├── ho-work-04-meeting-cancelled-ics-method-cancel.expected.json
│   │   │   ├── ho-work-05-doc-comment-mentions-camille.eml
│   │   │   ├── ho-work-05-doc-comment-mentions-camille.expected.json
│   │   │   ├── ho-work-06-doc-comment-not-for-camille.eml
│   │   │   ├── ho-work-06-doc-comment-not-for-camille.expected.json
│   │   │   ├── ho-work-07-recruiter-cold-template.eml
│   │   │   ├── ho-work-07-recruiter-cold-template.expected.json
│   │   │   ├── ho-work-08-cc-only-colleague-is-asked.eml
│   │   │   ├── ho-work-08-cc-only-colleague-is-asked.expected.json
│   │   │   ├── ho-work-09-minutes-one-action-buried.eml
│   │   │   ├── ho-work-09-minutes-one-action-buried.expected.json
│   │   │   ├── ho-work-10-client-asks-invoice-for-purchase-order.eml
│   │   │   ├── ho-work-10-client-asks-invoice-for-purchase-order.expected.json
│   │   │   ├── ho-work-11-client-announces-late-payment-date.eml
│   │   │   ├── ho-work-11-client-announces-late-payment-date.expected.json
│   │   │   ├── ho-work-12-accountant-asks-documents-pdf-checklist.eml
│   │   │   ├── ho-work-12-accountant-asks-documents-pdf-checklist.expected.json
│   │   │   ├── ho-work-13-freelance-newsletter.eml
│   │   │   ├── ho-work-13-freelance-newsletter.expected.json
│   │   │   ├── ho-work-14-webinar-promotion-last-seats.eml
│   │   │   ├── ho-work-14-webinar-promotion-last-seats.expected.json
│   │   │   ├── ho-work-15-timesheet-reminder-robot.eml
│   │   │   ├── ho-work-15-timesheet-reminder-robot.expected.json
│   │   │   ├── ho-work-16-ci-build-failed-on-her-repo.eml
│   │   │   ├── ho-work-16-ci-build-failed-on-her-repo.expected.json
│   │   │   ├── ho-work-17-outlook-html-reply-above-long-thread.eml
│   │   │   ├── ho-work-17-outlook-html-reply-above-long-thread.expected.json
│   │   │   ├── ho-work-18-client-new-bank-details-failed-auth.eml
│   │   │   ├── ho-work-18-client-new-bank-details-failed-auth.expected.json
│   │   │   ├── ho-work-19-coworking-booking-confirmed.eml
│   │   │   ├── ho-work-19-coworking-booking-confirmed.expected.json
│   │   │   ├── ho-work-20-meeting-moved-ics-attached-as-file.eml
│   │   │   └── ho-work-20-meeting-moved-ics-attached-as-file.expected.json
│   │   ├── Corpus.cs
│   │   ├── CorpusChainTests.cs
│   │   ├── Deckle.Mail.Sorting.Tests.csproj
│   │   ├── MailFactsTests.cs
│   │   ├── MailSorterTests.cs
│   │   ├── MaskerTests.cs
│   │   ├── ReadingTests.cs
│   │   ├── SortingEvaluation.cs
│   │   ├── SortingPromptSchemaTests.cs
│   │   └── TestEngines.cs
│   ├── Deckle.Mail.Tests/
│   │   ├── ActivityTests.cs
│   │   ├── Deckle.Mail.Tests.csproj
│   │   ├── EndOfDayTests.cs
│   │   ├── GestureTests.cs
│   │   ├── ImmutabilityTests.cs
│   │   ├── ListOrderTests.cs
│   │   ├── MailboxNamingTests.cs
│   │   ├── MailWordingTests.cs
│   │   ├── NavigationCountsTests.cs
│   │   ├── OpenDecisionTests.cs
│   │   ├── SubjectTests.cs
│   │   ├── SyntheticMail.cs
│   │   ├── TaskDayProposalTests.cs
│   │   ├── UnreachableTargetTests.cs
│   │   └── WhereAMailLandsTests.cs
│   ├── Deckle.Modules.Tests/
│   │   ├── AssemblyInfo.cs
│   │   ├── Deckle.Modules.Tests.csproj
│   │   ├── DefaultChoiceTests.cs
│   │   ├── MessageTemplateDoctrineTests.cs
│   │   ├── ModuleGraphTests.cs
│   │   ├── PresenceBugNotes.md
│   │   ├── PresenceChoiceTests.cs
│   │   ├── PresenceFileTests.cs
│   │   └── PresenceObservabilityTests.cs
│   ├── Deckle.Movies.App.Tests/
│   │   ├── Deckle.Movies.App.Tests.csproj
│   │   ├── DeckleMoviesAppSourceTests.cs
│   │   ├── MoviesAppIdentityTests.cs
│   │   └── MoviesSelfCheckBugNotes.md
│   ├── Deckle.Movies.Tests/
│   │   ├── Deckle.Movies.Tests.csproj
│   │   ├── DeckleMoviesSourceEventIdTests.cs
│   │   ├── FilmFinderTests.cs
│   │   ├── FilmFolderStoreTests.cs
│   │   ├── FilmLibraryTests.cs
│   │   ├── FilmListingFailedEventTests.cs
│   │   ├── FilmReaderTests.cs
│   │   ├── FilmSheetTests.cs
│   │   ├── FilmSummaryTests.cs
│   │   ├── MessageTemplateDoctrineTests.cs
│   │   └── ScratchFolder.cs
│   ├── Deckle.Notifications.Tests/
│   │   ├── Deckle.Notifications.Tests.csproj
│   │   ├── DeckleNotificationsSourceTests.cs
│   │   ├── Descriptors.cs
│   │   ├── FakeNotificationChannel.cs
│   │   ├── MessageTemplateDoctrineTests.cs
│   │   ├── NotificationCatalogTests.cs
│   │   ├── NotificationDispatcherCollection.cs
│   │   ├── NotificationDispatcherTests.cs
│   │   ├── ToastChannelBugNotes.md
│   │   ├── ToastElevationIncidentTests.cs
│   │   └── ToastWithdrawIncidentTests.cs
│   ├── Deckle.Orchestration.Tests/
│   │   ├── Fixtures/
│   │   │   ├── appmanifest_480.acf
│   │   │   └── libraryfolders.vdf
│   │   ├── AppMatcherTests.cs
│   │   ├── AppRulesTests.cs
│   │   ├── AppSessionTrackerTests.cs
│   │   ├── Deckle.Orchestration.Tests.csproj
│   │   ├── DeckleOrchestrationSourceTests.cs
│   │   ├── DetectionStatusTests.cs
│   │   ├── DisplayConfigLayoutTests.cs
│   │   ├── EntryStory.cs
│   │   ├── ExecutableIconTests.cs
│   │   ├── ExecutableLocatorTests.cs
│   │   ├── Fixture.cs
│   │   ├── ForegroundChangeMappingTests.cs
│   │   ├── HdrRuleEffectTests.cs
│   │   ├── IsolatedDataRoot.cs
│   │   ├── KeyValuesReaderTests.cs
│   │   ├── MessageTemplateDoctrineTests.cs
│   │   ├── MilestoneClosersTests.cs
│   │   ├── OrchestrationAppNameTests.cs
│   │   ├── OrchestrationBugNotes.md
│   │   ├── OrchestrationIncidentTests.cs
│   │   ├── OrchestrationObservabilityCollection.cs
│   │   ├── ProfileTransactionTests.cs
│   │   ├── RuntimeRulesTests.cs
│   │   ├── ScanOnDiskTests.cs
│   │   ├── SteamLibraryScanEdgeCaseTests.cs
│   │   └── SteamLibraryTests.cs
│   ├── Deckle.Paste.Tests/
│   │   ├── Deckle.Paste.Tests.csproj
│   │   ├── DecklePasteSourceTests.cs
│   │   ├── MessageTemplateDoctrineTests.cs
│   │   ├── PasteExcerptTests.cs
│   │   ├── PasteFileKindsTests.cs
│   │   ├── PasteFolderStoreTests.cs
│   │   ├── PasteHistoryTests.cs
│   │   ├── PasteNamesTests.cs
│   │   ├── PasteProviderCollection.cs
│   │   ├── PasteSaverTests.cs
│   │   ├── PasteWindowDragBugNotes.md
│   │   ├── ScratchFolder.cs
│   │   └── WindowDragGestureTests.cs
│   ├── Deckle.Projects.App.Tests/
│   │   ├── Deckle.Projects.App.Tests.csproj
│   │   ├── DeckleProjectsAppSourceTests.cs
│   │   ├── ProjectsAppIdentityTests.cs
│   │   └── ProjectsDataCopyTests.cs
│   ├── Deckle.Projects.Tests/
│   │   ├── Formatting/
│   │   │   └── FormattingTests.cs
│   │   ├── Opening/
│   │   │   └── ProjectOpenerTests.cs
│   │   ├── Presentation/
│   │   │   ├── ActionStatesTests.cs
│   │   │   ├── HomeLayoutBugNotes.md
│   │   │   ├── HomeLayoutTests.cs
│   │   │   └── PresentationTests.cs
│   │   ├── Readouts/
│   │   │   ├── AgentReadingTests.cs
│   │   │   ├── GitRemoteTests.cs
│   │   │   ├── GitTagsTests.cs
│   │   │   ├── ManifestParsersTests.cs
│   │   │   ├── ManifestVersionsTests.cs
│   │   │   ├── ProjectReaderGitTests.cs
│   │   │   ├── ProjectReaderUnavailableTests.cs
│   │   │   ├── ProjectReadingsTests.cs
│   │   │   ├── UncommittedFilesTests.cs
│   │   │   └── VersionReadingTests.cs
│   │   ├── Runs/
│   │   │   ├── ActionRunBoardTests.cs
│   │   │   ├── ActionRunnerTests.cs
│   │   │   ├── RunWrapperBehaviourTests.cs
│   │   │   └── RunWrapperTests.cs
│   │   ├── Sample/
│   │   │   ├── ProjectsSampleWorldTests.cs
│   │   │   └── SampleGitIsolationTests.cs
│   │   ├── ScriptMenu/
│   │   │   ├── ScriptMenuEntryTests.cs
│   │   │   ├── ScriptMenuParserTests.cs
│   │   │   └── ScriptMenuReaderTests.cs
│   │   ├── Store/
│   │   │   ├── ProjectStoreEventsTests.cs
│   │   │   └── ProjectStoreTests.cs
│   │   ├── Terminal/
│   │   │   ├── TerminalLaunchersTests.cs
│   │   │   └── TerminalWindowFinderTests.cs
│   │   ├── Workspace/
│   │   │   └── ProjectsWorkspaceTests.cs
│   │   ├── Deckle.Projects.Tests.csproj
│   │   ├── DeckleProjectsSourceEventIdTests.cs
│   │   ├── MessageTemplateDoctrineTests.cs
│   │   ├── ProjectsProviderCollection.cs
│   │   ├── ScratchFolder.cs
│   │   ├── TestDoubles.cs
│   │   └── Tools.cs
│   ├── Deckle.Security.Tests/
│   │   ├── Deckle.Security.Tests.csproj
│   │   ├── SecretVaultTests.cs
│   │   ├── UserProfilePathBugNotes.md
│   │   └── UserProfilePathTests.cs
│   ├── Deckle.Settings.Tests/
│   │   ├── AppSettingsLegacyFieldTests.cs
│   │   ├── Deckle.Settings.Tests.csproj
│   │   ├── DeveloperSettingsTests.cs
│   │   ├── MessageTemplateDoctrineTests.cs
│   │   ├── MilestoneClosersTests.cs
│   │   ├── PageOpenedEventTests.cs
│   │   ├── RetiredPerformanceModeTests.cs
│   │   ├── SettingsBackupBugNotes.md
│   │   └── SettingsBackupRoundTripTests.cs
│   ├── Deckle.Setup.Tests/
│   │   ├── DataRootRelocatorBugNotes.md
│   │   ├── DataRootRelocatorTests.cs
│   │   ├── DataRootTreeBugNotes.md
│   │   ├── DataRootTreeRegressionTests.cs
│   │   ├── DataRootTreeTests.cs
│   │   ├── Deckle.Setup.Tests.csproj
│   │   ├── DeckleSetupSourceTests.cs
│   │   ├── InstallPlanTests.cs
│   │   ├── LocMirrorBugNotes.md
│   │   ├── MessageTemplateDoctrineTests.cs
│   │   ├── PayloadDeploymentTests.cs
│   │   ├── SetupCancellationLogTests.cs
│   │   ├── SetupStringMirrorTests.cs
│   │   ├── UpdateHandoffBugNotes.md
│   │   ├── UpdatePredecessorTests.cs
│   │   └── UpdateToastRoutingTests.cs
│   ├── Deckle.Shell.Foreground.Tests/
│   │   ├── Deckle.Shell.Foreground.Tests.csproj
│   │   ├── ForegroundBugNotes.md
│   │   ├── FullscreenGeometryTests.cs
│   │   ├── FullscreenNotificationStateTests.cs
│   │   ├── MessageTemplateDoctrineTests.cs
│   │   └── MilestoneClosersTests.cs
│   ├── Deckle.Shell.Taskbar.Tests/
│   │   ├── Native/
│   │   │   ├── BarThicknessTests.cs
│   │   │   ├── ClockCultureTests.cs
│   │   │   ├── CompositionDiagGuardTests.cs
│   │   │   ├── EngineResidencyTests.cs
│   │   │   ├── ExplorerCompositionDiagBugNotes.md
│   │   │   ├── ExplorerReinjectionBugNotes.md
│   │   │   ├── InjectionBreakerTests.cs
│   │   │   ├── JsonLineFramingTests.cs
│   │   │   ├── ModuleIdentityTests.cs
│   │   │   ├── NativeCommandTests.cs
│   │   │   ├── NativeDllReleaseGuardTests.cs
│   │   │   ├── NativeEngineMessageTests.cs
│   │   │   ├── NativeLogRelayTests.cs
│   │   │   ├── NativeMessageTests.cs
│   │   │   ├── NativeSelectorLibrary.cs
│   │   │   ├── NativeSelectorTests.cs
│   │   │   ├── StartMenuDocumentTests.cs
│   │   │   ├── TaskbarCustomizerTests.cs
│   │   │   ├── TaskbarDocumentBuilderTests.cs
│   │   │   ├── TaskbarEngineHostStopTests.cs
│   │   │   ├── TaskbarPipeServerResilienceTests.cs
│   │   │   ├── TaskbarPipeServerTests.cs
│   │   │   ├── TaskbarProblemReaderTests.cs
│   │   │   ├── ThumbnailBoxTests.cs
│   │   │   └── VersionedNativeCopyTests.cs
│   │   ├── WindowsKey/
│   │   │   ├── WindowsKeyTapDetectorTests.cs
│   │   │   └── WindowsKeyTaskbarFocusTests.cs
│   │   ├── Deckle.Shell.Taskbar.Tests.csproj
│   │   ├── IsolatedDataRoot.cs
│   │   ├── MessageTemplateDoctrineTests.cs
│   │   ├── MilestoneClosersTests.cs
│   │   ├── TaskbarBugNotes.md
│   │   ├── TaskbarCustomizationTests.cs
│   │   ├── TaskbarObservabilityCollection.cs
│   │   ├── TaskbarPlatformGateTests.cs
│   │   ├── TaskbarProfileCollection.cs
│   │   ├── TaskbarSettingsModuleTests.cs
│   │   ├── TaskbarSettingsTests.cs
│   │   ├── TaskbarViewModelTests.cs
│   │   ├── TrayIconPromoterTests.cs
│   │   ├── TrayIconPromotionTests.cs
│   │   └── TraySnapshotStoreTests.cs
│   ├── Deckle.Shell.TaskbarCover.Tests/
│   │   ├── CoverGeometryTests.cs
│   │   ├── CoverSuppressionTests.cs
│   │   ├── Deckle.Shell.TaskbarCover.Tests.csproj
│   │   ├── EdgeColorTests.cs
│   │   ├── MessageTemplateDoctrineTests.cs
│   │   ├── MilestoneClosersTests.cs
│   │   ├── TaskbarCoverBugNotes.md
│   │   ├── TaskbarCoverSettingsModuleTests.cs
│   │   ├── TaskbarCoverSettingsTests.cs
│   │   ├── TaskbarFadeTests.cs
│   │   ├── TaskbarPlacementTests.cs
│   │   └── UnderlayMotionTests.cs
│   ├── Deckle.Shell.Tests/
│   │   ├── Deckle.Shell.Tests.csproj
│   │   ├── DispatcherQueueExtensionsTests.cs
│   │   ├── ElevatedStartupServiceTests.cs
│   │   ├── GlobalHotkeyBindingsTests.cs
│   │   ├── HotkeyBugNotes.md
│   │   ├── HotkeyDesktopPolicyTests.cs
│   │   ├── MessageOnlyHostBugNotes.md
│   │   ├── MessageOnlyHostTests.cs
│   │   ├── MessageTemplateDoctrineTests.cs
│   │   ├── MilestoneClosersTests.cs
│   │   ├── SessionEndSignalTests.cs
│   │   ├── ShellObservabilityCollection.cs
│   │   ├── TrayIconBugNotes.md
│   │   ├── TrayIconFallbackObservabilityTests.cs
│   │   ├── TrayIconRegistrationTests.cs
│   │   ├── TrayMarkTests.cs
│   │   └── WindowIconTests.cs
│   ├── Deckle.Shell.TrayMenu.Tests/
│   │   ├── Deckle.Shell.TrayMenu.Tests.csproj
│   │   ├── MessageTemplateDoctrineTests.cs
│   │   ├── TrayMenuBugNotes.md
│   │   ├── TrayMenuPlacementTests.cs
│   │   └── TrayWindowOwnershipTests.cs
│   ├── Deckle.Shell.WindowChrome.Tests/
│   │   ├── Deckle.Shell.WindowChrome.Tests.csproj
│   │   ├── NavigationPaneStateTests.cs
│   │   └── NavigationPaneWidthTests.cs
│   ├── Deckle.TestSupport/
│   │   ├── Deckle.TestSupport.csproj
│   │   ├── EventArgsExtensions.cs
│   │   ├── LoggedPayloads.cs
│   │   ├── LoopbackHttpListenerLease.cs
│   │   ├── ProviderManifest.cs
│   │   ├── SharedFileReader.cs
│   │   ├── TableTemplate.cs
│   │   ├── TemplateDoctrine.cs
│   │   ├── TestEventListener.cs
│   │   ├── WindowsAppSdkBootstrap.cs
│   │   └── WindowsAppSdkModuleInitializer.cs
│   ├── Deckle.Transcription.Parakeet.Tests/
│   │   ├── Backend/
│   │   │   ├── ParakeetBackendFakes.cs
│   │   │   ├── ParakeetBackendLexiconTests.cs
│   │   │   ├── ParakeetBackendObservabilityTests.cs
│   │   │   ├── ParakeetBackendSystemTests.cs
│   │   │   ├── ParakeetBackendTests.cs
│   │   │   └── ParakeetLexiconSystemTests.cs
│   │   ├── Chunking/
│   │   │   └── LongAudioChunkerTests.cs
│   │   ├── Decoding/
│   │   │   ├── LexiconBoostTreeTests.cs
│   │   │   ├── TdtGreedyDecoderBoostTests.cs
│   │   │   └── TdtGreedyDecoderTests.cs
│   │   ├── Segments/
│   │   │   └── SegmentBuilderTests.cs
│   │   ├── Setup/
│   │   │   └── ParakeetModelCatalogTests.cs
│   │   ├── Tokenization/
│   │   │   ├── ParakeetDetokenizerTests.cs
│   │   │   └── ParakeetVocabularySystemTests.cs
│   │   ├── Deckle.Transcription.Parakeet.Tests.csproj
│   │   └── ParakeetModelFilesTests.cs
│   ├── Deckle.Transcription.Tests/
│   │   ├── Lexicon/
│   │   │   ├── LexiconBugNotes.md
│   │   │   ├── LexiconRecaserTests.cs
│   │   │   ├── LexiconSettingsFileTests.cs
│   │   │   └── LexiconTermsTests.cs
│   │   ├── CorpusRecordSkippedTests.cs
│   │   ├── Deckle.Transcription.Tests.csproj
│   │   ├── DeckleWhispSourceEventIdTests.cs
│   │   ├── DeckleWhispSourceTests.cs
│   │   ├── DictationRecoveryBugNotes.md
│   │   ├── DictationRecoveryStoreTests.cs
│   │   ├── DictationTableTemplateTests.cs
│   │   ├── EnergySegmenterTests.cs
│   │   ├── EngineChoiceSettingsTests.cs
│   │   ├── FileBatchLifecycleTests.cs
│   │   ├── FileDecodeFailureLogTests.cs
│   │   ├── FileToTextTests.cs
│   │   ├── FileTranscriptionQueueTests.cs
│   │   ├── FileTranscriptionResultTests.cs
│   │   ├── LiveTranscriptionPipelineTests.cs
│   │   ├── MessageTemplateDoctrineTests.cs
│   │   ├── MilestoneClosersTests.cs
│   │   ├── OperationalObservabilityCollection.cs
│   │   ├── PhantomUtteranceBugNotes.md
│   │   ├── PhantomUtteranceFilterTests.cs
│   │   ├── PreparedFileChannelTests.cs
│   │   ├── QuitDuringWorkTests.cs
│   │   ├── RecoverTakeFromAudioTests.cs
│   │   ├── RewriteAvailabilityTests.cs
│   │   ├── RewriteProfileSelectionTests.cs
│   │   ├── SegmentedTranscriptionSessionTests.cs
│   │   ├── StopWaitTests.cs
│   │   ├── StreamingBackendAudioTests.cs
│   │   ├── StreamingStepsRewriteTests.cs
│   │   ├── SummaryTagTests.cs
│   │   ├── SystemAwakeDuringTranscriptionTests.cs
│   │   ├── TakeAudioRecoveryBugNotes.md
│   │   ├── TakeAudioRecoveryEngineTests.cs
│   │   ├── TakeAudioRecoveryStoreTests.cs
│   │   ├── TakeAudioRecoveryTests.cs
│   │   ├── TakeStartCheckBugNotes.md
│   │   ├── TakeStartCheckTests.cs
│   │   ├── TrailingNoisePadTests.cs
│   │   ├── TranscriptFileWriterDiskTests.cs
│   │   ├── TranscriptFileWriterTests.cs
│   │   ├── TranscriptionAppNameTests.cs
│   │   ├── TranscriptionDeliveryTests.cs
│   │   ├── TranscriptionObservabilityContractTests.cs
│   │   ├── UnitBezierTests.cs
│   │   ├── UtteranceProgressTests.cs
│   │   ├── VadServiceIncidentTests.cs
│   │   ├── WhispEventIdBugNotes.md
│   │   ├── WhispModelLifecycleBugNotes.md
│   │   └── WhispModelLifecycleTests.cs
│   ├── Deckle.Transcription.Views.Tests/
│   │   ├── Deckle.Transcription.Views.Tests.csproj
│   │   ├── DictationGeneralPageTests.cs
│   │   └── RecordingLimitTests.cs
│   ├── Deckle.Vad.Tests/
│   │   ├── Deckle.Vad.Tests.csproj
│   │   ├── MessageTemplateDoctrineTests.cs
│   │   ├── SileroSpeechTimestampsTests.cs
│   │   ├── SpeechEdgesTests.cs
│   │   ├── VadBugNotes.md
│   │   ├── VadObservabilityCollection.cs
│   │   ├── VadPathRedactionTests.cs
│   │   └── VadServiceSingleDownloadTests.cs
│   ├── Deckle.Viewer.Tests/
│   │   ├── Fixtures/
│   │   │   └── red_then_half_blue.png
│   │   ├── Deckle.Viewer.Tests.csproj
│   │   ├── PictureDoorTests.cs
│   │   └── WindowFitTests.cs
│   ├── Deckle.Vision.Tests/
│   │   ├── CaptureIncidentsBugNotes.md
│   │   ├── CaptureIncidentsTests.cs
│   │   ├── CapturePacerTests.cs
│   │   ├── ContentPeakReleaseTests.cs
│   │   ├── Deckle.Vision.Tests.csproj
│   │   ├── DeckleVisionSourceTests.cs
│   │   ├── FrameReductionTests.cs
│   │   ├── FrameSamplerBugNotes.md
│   │   ├── InterfaceCaptureNamesTests.cs
│   │   ├── MessageTemplateDoctrineTests.cs
│   │   ├── MilestoneClosersTests.cs
│   │   ├── SamplingGridTests.cs
│   │   ├── VisionObservabilityCollection.cs
│   │   └── WarpRig.cs
│   ├── Directory.Build.props
│   ├── GLOSSARY.md  — glossary-deckle-tests Test taxonomy. It names the four categories inside the automatic scope (unit, i…
│   └── process-wide-events.md
├── .editorconfig
├── .gitattributes
├── .gitignore
├── .push-guard-allow
├── AGENTS.md  — Root agent-instructions for Deckle — identity, hard rules, posture, and where t…
├── CHANGELOG.md
├── CLAUDE.md
├── CONTRIBUTING.md
├── Deckle.Tests.sln
├── Directory.Build.props
├── Directory.Build.rsp
├── Directory.Build.targets
├── Directory.Packages.props
├── favicon.svg
├── global.json
├── GLOSSARY-MAP.md  — glossary-map-deckle Index of Deckle's bounded-context glossaries — where each module's GLOSSARY.md…
├── LICENSE
├── NOTICE.md
├── README.md
└── TREE.md
```
