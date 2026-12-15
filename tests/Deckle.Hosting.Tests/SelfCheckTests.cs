using Deckle.Hosting.SelfCheck;
using Xunit;

namespace Deckle.Hosting.Tests;

// Pins the rules of the self-check that decide whether the maintainer's data is
// safe and whether a run passes: the data-root gate, the verdict of the report,
// the reading of the run's log and the microphone classification. The mode that
// opens real windows is run by scripts/self-check.ps1, not here.
public class SelfCheckTests
{
    // The windows of the composition the tests stand for: the published Deckle's.
    private static readonly SelfCheckWindows Catalog = new(
        ["settings", "log", "transcribe-rewrite", "paste-to-folder", "mail", "folders", "projects"],
        ["settings", "transcribe-rewrite", "paste-to-folder", "mail", "folders", "projects"]);

    private static SelfCheckMicrophone Probe(string outcome, string? stage = null)
        => new(outcome, stage, "E_NOTFOUND", "0x80070490");

    private const string DefaultRoot = @"C:\Users\someone\AppData\Local\Deckle";

    // ── The data-root gate ───────────────────────────────────────────────────

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [Trait("Category", "unit")]
    public void Gate_RefusesWhenTheVariableIsNotSet(string? variable)
    {
        SelfCheckGateResult result = SelfCheckDataRootGate.Evaluate(variable, DefaultRoot);

        Assert.False(result.Allowed);
        Assert.Contains("not set", result.Reason);
    }

    [Theory]
    [InlineData(@"C:\Users\someone\AppData\Local\Deckle")]
    [InlineData(@"C:\Users\someone\AppData\Local\Deckle\")]
    [InlineData(@"c:\users\SOMEONE\appdata\local\deckle")]
    [InlineData(@"C:\Users\someone\AppData\Local\Other\..\Deckle")]
    [Trait("Category", "unit")]
    public void Gate_RefusesTheDefaultRootWhateverItsSpelling(string variable)
    {
        SelfCheckGateResult result = SelfCheckDataRootGate.Evaluate(variable, DefaultRoot);

        Assert.False(result.Allowed);
        Assert.Contains("default data root", result.Reason);
    }

    [Fact]
    [Trait("Category", "unit")]
    public void Gate_RefusesAFolderInsideTheDefaultRoot()
    {
        SelfCheckGateResult result = SelfCheckDataRootGate.Evaluate(DefaultRoot + @"\self-check", DefaultRoot);

        Assert.False(result.Allowed);
        Assert.Contains("inside", result.Reason);
    }

    [Theory]
    [InlineData(@"C:\Temp\deckle-self-check\run1\data")]
    // A sibling whose name starts like the default root is not inside it.
    [InlineData(@"C:\Users\someone\AppData\Local\Deckle-self-check")]
    [Trait("Category", "unit")]
    public void Gate_AllowsARootOfItsOwn(string variable)
    {
        Assert.True(SelfCheckDataRootGate.Evaluate(variable, DefaultRoot).Allowed);
    }

    // ── The verdict ──────────────────────────────────────────────────────────

    private static SelfCheckReport PassingReport()
    {
        var report = new SelfCheckReport
        {
            Completed = true,
            RequiredWindows = Catalog.Windows,
            RequiresMicrophone = true,
        };
        report.Surfaces.Add(new SelfCheckSurface("settings", "general", "General", true, 300, @"captures\settings-general.png"));
        report.Surfaces.Add(new SelfCheckSurface("log", null, null, true, 400, @"captures\log.png"));
        report.Surfaces.Add(new SelfCheckSurface("transcribe-rewrite", null, null, true, 300, @"captures\transcribe-rewrite.png"));
        report.Surfaces.Add(new SelfCheckSurface("paste-to-folder", null, null, true, 200, @"captures\paste-to-folder.png"));
        report.Surfaces.Add(new SelfCheckSurface("mail", "triage", "Triage", true, 300, @"captures\mail-triage.png"));
        report.Surfaces.Add(new SelfCheckSurface("folders", "files", null, true, 400, @"captures\folders-files.png"));
        report.Surfaces.Add(new SelfCheckSurface("projects", "h1", null, true, 400, @"captures\projects-h1.png"));
        report.Microphone = new SelfCheckMicrophone(SelfCheckMicrophone.Ok, null, "OK", "0");
        return report;
    }

    [Fact]
    [Trait("Category", "unit")]
    public void Verdict_PassesWhenEverythingLoadedAndTheMicrophoneIsFine()
    {
        SelfCheckReport report = PassingReport();

        report.Judge();

        Assert.Equal("passed", report.Outcome);
        Assert.Empty(report.Failures);
    }

    [Fact]
    [Trait("Category", "unit")]
    public void Verdict_IsVoidWhenASurfaceHoldsAValueThatCannotBeTrue()
    {
        SelfCheckReport report = PassingReport();
        report.Surfaces[1] = report.Surfaces[1] with
        {
            Void = "the system's capture is one colour (#FFFFFF) on 99.99 % of its interior, a value that cannot be true",
        };

        report.Judge();

        Assert.Equal("void", report.Outcome);
        Assert.Contains(report.Failures, f => f.StartsWith("log: void: ") && f.Contains("#FFFFFF"));
    }

    [Fact]
    [Trait("Category", "unit")]
    public void Verdict_IsFailedNotVoidWhenAFailureComesWithoutAVoidSurface()
    {
        SelfCheckReport report = PassingReport();
        report.Completed = false;

        report.Judge();

        Assert.Equal("failed", report.Outcome);
    }

    // ── The bench's figures ──────────────────────────────────────────────────

    // A machine without the runtime or a model is a fact about it: the take the
    // bench asked for is reported skipped, and the run still passes.
    [Fact]
    [Trait("Category", "unit")]
    public void Verdict_WarnsWhenTheBenchDictationWasSkipped()
    {
        SelfCheckReport report = PassingReport();
        report.Perf = new SelfCheckPerf
        {
            Dictation = new SelfCheckDictation(SelfCheckDictation.Skipped, "speech_model_missing", "parakeet", 0, 0),
        };

        report.Judge();

        Assert.Equal("passed", report.Outcome);
        Assert.Contains(report.Warnings, w => w.Contains("speech_model_missing"));
    }

    [Fact]
    [Trait("Category", "unit")]
    public void Verdict_FailsWhenTheBenchDictationReturnedNoText()
    {
        SelfCheckReport report = PassingReport();
        report.Perf = new SelfCheckPerf
        {
            Dictation = new SelfCheckDictation(SelfCheckDictation.Failed, "no_text", "parakeet", 900, 0),
        };

        report.Judge();

        Assert.Equal("failed", report.Outcome);
        Assert.Contains(report.Failures, f => f.StartsWith("dictation"));
    }

    // The bench reads these names from the file: renaming one breaks every saved pass.
    [Fact]
    [Trait("Category", "unit")]
    public void Report_WritesTheBenchFiguresUnderTheirContractNames()
    {
        SelfCheckReport report = PassingReport();
        report.Perf = new SelfCheckPerf
        {
            StartupReadyMs = 1234,
            Footprint = new SelfCheckFootprint(1, 2, 3, 4, 5),
            Dictation = new SelfCheckDictation(SelfCheckDictation.Ok, null, "parakeet", 900, 12),
        };

        string json = report.ToJson();

        Assert.Contains("\"startup_ready_ms\": 1234", json);
        Assert.Contains("\"private_working_set_bytes\": 2", json);
        Assert.Contains("\"handles\": 4", json);
        Assert.Contains("\"wall_ms\": 900", json);
    }

    [Fact]
    [Trait("Category", "unit")]
    public void Footprint_ReadsThisProcess()
    {
        SelfCheckFootprint footprint = SelfCheckFootprint.Read();

        Assert.True(footprint.WorkingSetBytes > 0);
        Assert.True(footprint.PrivateWorkingSetBytes > 0);
        Assert.True(footprint.Handles > 0);
    }

    // The overflow of 0.87.14 killed the process on one page: what is left on
    // disk is a report that did not complete, with the page it was opening.
    [Fact]
    [Trait("Category", "regression")]
    public void Verdict_FailsAndNamesThePageWhenTheRunDidNotComplete()
    {
        SelfCheckReport report = PassingReport();
        report.Completed = false;
        report.Current = "settings/diagnostics (Diagnostics)";

        report.Judge();

        Assert.Equal("failed", report.Outcome);
        Assert.Contains(report.Failures, f => f.Contains("settings/diagnostics"));
    }

    // The taskbar showed the generic icon on every window (ExeIconBugNotes.md):
    // an icon the run could not find is a failure, never an empty image.
    [Fact]
    [Trait("Category", "regression")]
    public void Verdict_FailsAndNamesTheSourceWhenATaskbarIconIsMissing()
    {
        SelfCheckReport report = PassingReport();
        report.Surfaces.Add(new SelfCheckSurface("icons", "exe", "The icon embedded in Deckle.exe", true, 0, null,
            Technique: "icon", Error: "no icon"));

        report.Judge();

        Assert.Equal("failed", report.Outcome);
        Assert.Contains(report.Failures, f => f.StartsWith("icons/exe") && f.Contains("no icon"));
    }

    [Fact]
    [Trait("Category", "unit")]
    public void Verdict_FailsWhenAPageDidNotComplete()
    {
        SelfCheckReport report = PassingReport();
        report.Surfaces.Add(new SelfCheckSurface("settings", "ambient", "Ambient", false, 3000, null));

        report.Judge();

        Assert.Equal("failed", report.Outcome);
        Assert.Contains(report.Failures, f => f.StartsWith("settings/ambient"));
    }

    // Projects' P1 threw "The page does not show the highest tag as the
    // version." and the report called it a navigation that did not complete
    // (2026-11-24): a step that threw is named by what it threw.
    [Fact]
    [Trait("Category", "regression")]
    public void Verdict_NamesWhatAFailedStepThrewRatherThanANavigationTimeout()
    {
        SelfCheckReport report = PassingReport();
        const string thrown = "InvalidOperationException: The page does not show the highest tag as the version.";
        report.Surfaces.Add(new SelfCheckSurface("projects", "p1", null, false, 368, null, Technique: "window-capture", Error: thrown));

        report.Judge();

        Assert.Equal("failed", report.Outcome);
        string failure = Assert.Single(report.Failures, f => f.StartsWith("projects/p1"));
        Assert.Contains(thrown, failure);
        Assert.DoesNotContain("navigation", failure);
    }

    [Fact]
    [Trait("Category", "unit")]
    public void Verdict_FailsWhenAPageLoadedButNoImageWasTaken()
    {
        SelfCheckReport report = PassingReport();
        report.Surfaces[0] = report.Surfaces[0] with { Png = null };

        report.Judge();

        Assert.Equal("failed", report.Outcome);
    }

    // The Autocorrect group's flyout stayed open over the Diagnostics image.
    [Fact]
    [Trait("Category", "regression")]
    public void Verdict_FailsWhenAnImageWasTakenWithAPopupOpen()
    {
        SelfCheckReport report = PassingReport();
        report.Surfaces[0] = report.Surfaces[0] with { PopupsClosed = 1, PopupsStillOpen = 1 };

        report.Judge();

        Assert.Equal("failed", report.Outcome);
        Assert.Contains(report.Failures, f => f.Contains("popup"));
    }

    [Fact]
    [Trait("Category", "regression")]
    public void Verdict_AcceptsAPopupThatWasClosedBeforeTheImage()
    {
        SelfCheckReport report = PassingReport();
        report.Surfaces[0] = report.Surfaces[0] with { PopupsClosed = 1 };

        report.Judge();

        Assert.Equal("passed", report.Outcome);
    }

    [Theory]
    [InlineData("settings")]
    [InlineData("log")]
    [InlineData("transcribe-rewrite")]
    [InlineData("paste-to-folder")]
    [InlineData("mail")]
    [InlineData("folders")]
    [InlineData("projects")]
    [Trait("Category", "unit")]
    public void Verdict_FailsWhenARequiredWindowWasNeverWalked(string window)
    {
        SelfCheckReport report = PassingReport();
        report.Surfaces.RemoveAll(s => s.Window == window);

        report.Judge();

        Assert.Equal("failed", report.Outcome);
        Assert.Contains(report.Failures, f => f.StartsWith(window));
    }

    // portaudio.dll beside the wrong folder: the library did not load.
    [Fact]
    [Trait("Category", "regression")]
    public void Verdict_FailsWhenTheNativeMicrophoneLibraryDidNotLoad()
    {
        SelfCheckReport report = PassingReport();
        report.Microphone = Probe(SelfCheckMicrophone.LoadFailed, "load");

        report.Judge();

        Assert.Equal("failed", report.Outcome);
        Assert.Contains(report.Failures, f => f.Contains(SelfCheckMicrophone.LoadFailed));
    }

    [Theory]
    [InlineData("resolve", SelfCheckMicrophone.DeviceMissing)]
    [InlineData("open", SelfCheckMicrophone.DeviceBusy)]
    [InlineData("open", SelfCheckMicrophone.DeviceRefused)]
    [Trait("Category", "unit")]
    public void Verdict_OnlyWarnsWhenTheDeviceIsMissingBusyOrRefusing(
        string stage, string expectedOutcome)
    {
        SelfCheckReport report = PassingReport();
        report.Microphone = Probe(expectedOutcome, stage);

        report.Judge();

        Assert.Equal(expectedOutcome, report.Microphone.Outcome);
        Assert.Equal("passed", report.Outcome);
        Assert.Single(report.Warnings);
    }

    // deploy-prod of v0.129.0 and v0.130.0 failed on a machine with no
    // microphone: the probe's own MicrophoneOpenFailed line failed the run that
    // the verdict had only warned about.
    [Theory]
    [InlineData("resolve", SelfCheckMicrophone.DeviceMissing)]
    [InlineData("open", SelfCheckMicrophone.DeviceBusy)]
    [Trait("Category", "regression")]
    public void Verdict_PassesWhenTheOnlyErrorIsTheProbeReportingAMachineFact(string stage, string outcome)
    {
        SelfCheckReport report = PassingReport();
        report.Microphone = Probe(outcome, stage);
        report.Errors.Add(new SelfCheckLogEvent("t", "Error", "Deckle-Audio", "MicrophoneOpenFailed", "probe"));

        report.Judge();

        Assert.Equal("passed", report.Outcome);
        Assert.Single(report.Errors);
    }

    [Fact]
    [Trait("Category", "regression")]
    public void Verdict_StillFailsOnTheProbesErrorWhenTheLibraryDidNotLoad()
    {
        SelfCheckReport report = PassingReport();
        report.Microphone = Probe(SelfCheckMicrophone.LoadFailed, "load");
        report.Errors.Add(new SelfCheckLogEvent("t", "Error", "Deckle-Audio", "MicrophoneOpenFailed", "probe"));

        report.Judge();

        Assert.Equal("failed", report.Outcome);
        Assert.Contains(report.Failures, f => f.Contains("MicrophoneOpenFailed"));
    }

    [Fact]
    [Trait("Category", "regression")]
    public void Verdict_StillFailsOnAnotherErrorBesideAMissingMicrophone()
    {
        SelfCheckReport report = PassingReport();
        report.Microphone = Probe(SelfCheckMicrophone.DeviceMissing, "resolve");
        report.Errors.Add(new SelfCheckLogEvent("t", "Error", "Deckle-Audio", "MicrophoneOpenFailed", "probe"));
        report.Errors.Add(new SelfCheckLogEvent("t", "Error", "Deckle-Settings", "NavFailedThrew", "boom"));

        report.Judge();

        Assert.Equal("failed", report.Outcome);
        Assert.Contains(report.Failures, f => f.StartsWith("1 log event") && f.Contains("NavFailedThrew"));
    }

    [Fact]
    [Trait("Category", "unit")]
    public void Verdict_FailsWhenPortAudioCouldNotInitialize()
    {
        SelfCheckReport report = PassingReport();
        report.Microphone = Probe(SelfCheckMicrophone.InitializeFailed, "initialize");

        report.Judge();

        Assert.Equal("failed", report.Outcome);
    }

    [Fact]
    [Trait("Category", "unit")]
    public void Verdict_FailsOnALoggedError()
    {
        SelfCheckReport report = PassingReport();
        report.Errors.Add(new SelfCheckLogEvent("t", "Error", "Deckle-Settings", "NavFailedThrew", "boom"));

        report.Judge();

        Assert.Equal("failed", report.Outcome);
    }

    [Fact]
    [Trait("Category", "unit")]
    public void Report_SurvivesAJsonRoundTrip()
    {
        SelfCheckReport report = PassingReport();
        report.Current = "settings/home";

        SelfCheckReport? read = SelfCheckReport.Parse(report.ToJson());

        Assert.NotNull(read);
        Assert.Equal(report.Surfaces.Count, read.Surfaces.Count);
        Assert.Equal("passed", read.Outcome);
        Assert.Equal("settings/home", read.Current);
    }

    // ── The target (--only) ──────────────────────────────────────────────────

    [Theory]
    [InlineData("mail", "mail", null)]
    [InlineData("settings", "settings", null)]
    [InlineData("settings/general", "settings", "general")]
    [InlineData(" Settings/LLM-Rewrite ", "settings", "llm-rewrite")]
    [InlineData("mail/activity", "mail", "activity")]
    [InlineData("folders/photos-gallery", "folders", "photos-gallery")]
    [InlineData("projects/p3", "projects", "p3")]
    [InlineData("paste-to-folder", "paste-to-folder", null)]
    [InlineData("paste-to-folder/failed", "paste-to-folder", "failed")]
    [InlineData("paste-to-folder/full", "paste-to-folder", "full")]
    [Trait("Category", "unit")]
    public void Target_NamesAWindowOrOneOfItsViews(string text, string window, string? view)
    {
        SelfCheckTarget? target = SelfCheckTarget.Parse(text, Catalog, out _);

        Assert.NotNull(target);
        Assert.Equal(window, target.Window);
        Assert.Equal(view, target.View);
    }

    // A target a full run never walks is still one --only reaches.
    [Fact]
    [Trait("Category", "unit")]
    public void Target_NamesAnOnDemandTarget()
    {
        var catalog = Catalog with { OnDemand = ["tray-menu"] };

        SelfCheckTarget? target = SelfCheckTarget.Parse("tray-menu", catalog, out _);

        Assert.NotNull(target);
        Assert.Equal("tray-menu", target.Window);
        Assert.Null(target.View);
    }

    // A mistyped target must refuse the run, and say what it could have been.
    [Theory]
    [InlineData("")]
    [InlineData("setings")]
    [InlineData("settings/general/more")]
    [Trait("Category", "unit")]
    public void Target_RefusesWhatNamesNoWindowAndListsTheWindows(string text)
    {
        SelfCheckTarget? target = SelfCheckTarget.Parse(text, Catalog, out string reason);

        Assert.Null(target);
        foreach (string window in Catalog.Windows) Assert.Contains(window, reason);
    }

    [Theory]
    [InlineData("log/window")]
    [InlineData("settings/")]
    [Trait("Category", "unit")]
    public void Target_RefusesAViewWhereNoneCanBeNamed(string text)
    {
        Assert.Null(SelfCheckTarget.Parse(text, Catalog, out string reason));
        Assert.Contains("<window>/<view>", reason);
    }

    // A walk whose states build on each other: a full walk photographs them
    // all; a targeted one reaches the states before its target without a
    // picture, photographs the target, and is then done.
    [Fact]
    [Trait("Category", "unit")]
    public void WalkGate_PhotographsEveryStateOfAFullWalkAndNeverEndsIt()
    {
        var gate = new SelfCheckWalkGate(null);

        Assert.True(gate.Photographs("files"));
        Assert.True(gate.Photographs("sizes"));
        Assert.False(gate.Done);
        gate.ThrowIfDone();
    }

    [Fact]
    [Trait("Category", "unit")]
    public void WalkGate_PhotographsOnlyItsTargetThenEndsTheWalk()
    {
        var gate = new SelfCheckWalkGate("sizes");

        Assert.False(gate.Photographs("files"));
        gate.ThrowIfDone();
        Assert.True(gate.Photographs("sizes"));

        Assert.True(gate.Done);
        Assert.Throws<OperationCanceledException>(gate.ThrowIfDone);
    }

    [Fact]
    [Trait("Category", "unit")]
    public void WalkGate_KeepsTheStatesItCameToWhenTheTargetIsNoneOfThem()
    {
        var gate = new SelfCheckWalkGate("sizzes");

        gate.Photographs("files");
        gate.Photographs("sizes");

        Assert.False(gate.Reached);
        Assert.Equal(["files", "sizes"], gate.Offered);
    }

    [Fact]
    [Trait("Category", "unit")]
    public void Target_IsReadFromTheArgumentAfterItsFlag()
    {
        Assert.Null(SelfCheckTarget.ReadArgument(["Deckle.exe", "--self-check", @"C:\out"]));
        Assert.Equal("mail", SelfCheckTarget.ReadArgument(["Deckle.exe", "--self-check", @"C:\out", "--only", "mail"]));
        // The flag with nothing after it is a target that names nothing, not a full run.
        Assert.Equal("", SelfCheckTarget.ReadArgument(["Deckle.exe", "--self-check", @"C:\out", "--only"]));
    }

    private static SelfCheckReport TargetedReport(string only)
        => new() { Completed = true, Only = only };

    [Fact]
    [Trait("Category", "unit")]
    public void Verdict_OfATargetedRunAsksOnlyForItsTarget()
    {
        SelfCheckReport report = TargetedReport("settings/general");
        report.Surfaces.Add(new SelfCheckSurface("settings", "general", "General", true, 300, @"captures\settings-general.png"));

        report.Judge();

        Assert.Equal("passed", report.Outcome);
    }

    [Fact]
    [Trait("Category", "unit")]
    public void Verdict_OfATargetedRunStillFailsWhenItsPageDidNotLoad()
    {
        SelfCheckReport report = TargetedReport("settings/general");
        report.Surfaces.Add(new SelfCheckSurface("settings", "general", "General", false, 3000, null));

        report.Judge();

        Assert.Equal("failed", report.Outcome);
    }

    [Fact]
    [Trait("Category", "unit")]
    public void Verdict_FailsAndListsTheViewsWhenTheTargetedViewDoesNotExist()
    {
        SelfCheckReport report = TargetedReport("settings/genral");
        report.Views = ["home", "general"];

        report.Judge();

        Assert.Equal("failed", report.Outcome);
        Assert.Contains(report.Failures, f => f.StartsWith("settings/genral") && f.Contains("home, general"));
    }

    [Fact]
    [Trait("Category", "unit")]
    public void Verdict_FailsWhenTheTargetedWindowWasNeverWalked()
    {
        SelfCheckReport report = TargetedReport("mail");
        report.Surfaces.Add(new SelfCheckSurface("log", null, null, true, 400, @"captures\log.png"));

        report.Judge();

        Assert.Equal("failed", report.Outcome);
        Assert.Contains(report.Failures, f => f.StartsWith("mail"));
    }

    // ── The images ───────────────────────────────────────────────────────────

    // RenderTargetBitmap hands over premultiplied BGRA with a transparent page
    // background: the image must come out opaque, on the surface's colour.
    [Fact]
    [Trait("Category", "unit")]
    public void Flatten_PutsTransparentPixelsOnTheSurfaceAndKeepsOpaqueOnes()
    {
        var surface = Windows.UI.Color.FromArgb(255, 0xF9, 0xF9, 0xF9);
        byte[] bgra =
        [
            0, 0, 0, 0,          // transparent
            10, 20, 30, 255,     // opaque, kept
        ];

        ElementImage.FlattenOnto(bgra, surface);

        Assert.Equal(new byte[] { 0xF9, 0xF9, 0xF9, 255, 10, 20, 30, 255 }, bgra);
    }

    // A page is rendered at its own bounds, its title against the image's
    // edge: the margin gives it the room it has in the window.
    [Fact]
    [Trait("Category", "unit")]
    public void Pad_SurroundsTheImageWithTheSurfaceAndKeepsItsPixelsInPlace()
    {
        var surface = Windows.UI.Color.FromArgb(255, 3, 2, 1);
        // Two pixels side by side.
        byte[] bgra = [10, 20, 30, 255, 40, 50, 60, 255];

        byte[] padded = ElementImage.Pad(bgra, width: 2, height: 1, margin: 1, surface);

        // 4 wide, 3 high: a row of surface, the image between two surface
        // pixels, a row of surface.
        byte[] s = [1, 2, 3, 255];
        Assert.Equal(
            [.. s, .. s, .. s, .. s,
             .. s, 10, 20, 30, 255, 40, 50, 60, 255, .. s,
             .. s, .. s, .. s, .. s],
            padded);
    }

    [Fact]
    [Trait("Category", "unit")]
    public void Flatten_AddsTheSurfaceInProportionToWhatTheAlphaLetsThrough()
    {
        var surface = Windows.UI.Color.FromArgb(255, 200, 200, 200);
        // Premultiplied half-covered black: colour 0, alpha 128.
        byte[] bgra = [0, 0, 0, 128];

        ElementImage.FlattenOnto(bgra, surface);

        Assert.Equal(200 * (255 - 128) / 255, bgra[0]);
        Assert.Equal(255, bgra[3]);
    }

    [Fact]
    [Trait("Category", "unit")]
    public void Verdict_FailsWhenAPageRenderedNothingAndSaysWhy()
    {
        SelfCheckReport report = PassingReport();
        report.Surfaces[0] = report.Surfaces[0] with { Png = null, Error = "InvalidOperationException: empty" };

        report.Judge();

        Assert.Equal("failed", report.Outcome);
        Assert.Contains(report.Failures, f => f.Contains("empty"));
    }

    // ── The run's log ────────────────────────────────────────────────────────

    [Fact]
    [Trait("Category", "unit")]
    public void LogReader_KeepsOnlyErrorAndCriticalLines()
    {
        string[] lines =
        [
            """{"timestamp":"t1","level":"Warning","provider":"Deckle-App","event":"A","message":"w"}""",
            """{"timestamp":"t2","level":"Error","provider":"Deckle-Audio","event":"MicrophoneOpenFailed","message":"first\nsecond"}""",
            """{"timestamp":"t3","level":"Critical","provider":"Deckle-App","event":"CrashAppDomain","message":"c"}""",
            """{"timestamp":"t4","level":"Informational","provider":"Deckle-App","event":"B","message":"i"}""",
            "{ this line was cut by a crash",
            "",
        ];

        List<SelfCheckLogEvent> found = SelfCheckLogReader.ReadSevere(lines);

        Assert.Equal(["MicrophoneOpenFailed", "CrashAppDomain"], found.Select(e => e.Event));
        Assert.Equal("first", found[0].Message);
    }
}
