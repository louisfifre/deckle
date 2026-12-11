using Xunit;

namespace Deckle.Autocorrect.Tests;

[Trait("Category", "integration")]
public sealed class AutocorrectEngineGateTests
{
    [Fact]
    public void KeystrokesOnAPasswordSurfaceAreNeverDecodedOrTracked()
    {
        var policy = ScriptedPolicy.Maps("ca", "ça");
        using var h = new AutocorrectEngineHarness(policy);
        h.Prober.Surface = AutocorrectEngineHarness.PasswordBox();
        h.Start();

        h.Type("ca");

        Assert.Equal(0, h.DecodeCharCount);
        Assert.Equal("", h.Tracker.CurrentWord);
        Assert.Empty(policy.Calls);
        Assert.Empty(h.Injector.Calls);
    }

    [Fact]
    public void InjectedKeystrokesAreFilteredBeforeTracking()
    {
        var policy = ScriptedPolicy.Maps("ca", "ça");
        using var h = new AutocorrectEngineHarness(policy);
        h.Prober.Surface = AutocorrectEngineHarness.Editable();
        h.Start();

        h.RaiseInjected('c');
        h.RaiseInjected('a');

        Assert.Equal("", h.Tracker.CurrentWord);
        Assert.Empty(policy.Calls);
    }

    [Fact]
    public void AnUndecidedProcessIsEvaluatedAndSuggestedButNeverCorrected()
    {
        var policy = ScriptedPolicy.Maps("ca", "ça");
        using var h = new AutocorrectEngineHarness(policy);
        h.Prober.Surface = AutocorrectEngineHarness.Editable("chrome");
        h.Start();

        h.Type("ca ");

        Assert.NotEmpty(policy.Calls);
        Assert.Empty(h.Injector.Calls);
        Assert.Equal(new[] { "chrome" }, h.EnrollmentSuggestions);
    }

    [Fact]
    public void ADeclinedProcessIsLeftEntirelyAlone()
    {
        var policy = ScriptedPolicy.Maps("ca", "ça");
        using var h = new AutocorrectEngineHarness(policy);
        h.Settings.Apps["chrome"] = false;
        h.Prober.Surface = AutocorrectEngineHarness.Editable("chrome");
        h.Start();

        h.Type("ca ");

        Assert.Empty(policy.Calls);
        Assert.Empty(h.Injector.Calls);
        Assert.Empty(h.EnrollmentSuggestions);
    }

    [Fact]
    public void AnUndecidedProcessIsSuggestedOnlyOncePerRun()
    {
        var policy = ScriptedPolicy.Maps("ca", "ça");
        using var h = new AutocorrectEngineHarness(policy);
        h.Prober.Surface = AutocorrectEngineHarness.Editable("chrome");
        h.Start();

        h.Type("ca ");
        h.Type("ca ");

        Assert.Equal(new[] { "chrome" }, h.EnrollmentSuggestions);
    }

    [Fact]
    public void ANonEditableSurfaceIsNeverDecodedOrTracked()
    {
        var policy = ScriptedPolicy.Maps("ca", "ça");
        using var h = new AutocorrectEngineHarness(policy);
        h.Prober.Surface = AutocorrectEngineHarness.ReadOnly();
        h.Start();

        h.Type("ca ");

        Assert.Equal(0, h.DecodeCharCount);
        Assert.Equal("", h.Tracker.CurrentWord);
        Assert.Empty(policy.Calls);
        Assert.Empty(h.Injector.Calls);
    }

    [Fact]
    public void WhenTheModuleIsDisabledNothingReachesThePolicy()
    {
        var policy = ScriptedPolicy.Maps("ca", "ça");
        using var h = new AutocorrectEngineHarness(policy);
        h.Settings.Enabled = false;
        h.Prober.Surface = AutocorrectEngineHarness.Editable();
        h.Start();

        h.Type("ca ");

        Assert.Empty(policy.Calls);
        Assert.Empty(h.Injector.Calls);
    }

    [Fact]
    public void TheSurfaceIsSeededOnStart()
    {
        using var h = new AutocorrectEngineHarness();
        h.Prober.Surface = AutocorrectEngineHarness.Editable("notepad");

        Assert.True(h.Start());

        Assert.True(h.Prober.ProbeCount >= 1);
        var seeded = Assert.Single(h.SurfaceChanges);
        Assert.Equal("notepad", seeded.Surface.ProcessName);
        Assert.True(seeded.Enrolled);
    }

    [Fact]
    public void AFocusChangeReprobesAndReportsTheNewSurface()
    {
        using var h = new AutocorrectEngineHarness();
        h.Prober.Surface = AutocorrectEngineHarness.Editable("notepad");
        h.Start();

        h.RefocusOn(AutocorrectEngineHarness.PasswordBox("notepad"));

        Assert.Equal(2, h.SurfaceChanges.Count);
        Assert.True(h.SurfaceChanges[^1].Surface.IsPassword);
        Assert.True(h.SurfaceChanges[^1].Enrolled);
    }
}
