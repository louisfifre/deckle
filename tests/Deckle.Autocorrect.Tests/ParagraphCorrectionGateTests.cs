using System.Text.Json;
using Xunit;

namespace Deckle.Autocorrect.Tests;

[Trait("Category", "unit")]
public sealed class ParagraphCorrectionGateTests
{
    private static readonly FocusedSurface Editor =
        new("notepad", IsPassword: false, IsTextEditable: true);

    private static AutocorrectSettings Settings(
        bool paragraph = true, bool autocorrect = true, bool enrolled = true)
    {
        var settings = new AutocorrectSettings
        {
            Enabled = autocorrect,
            ParagraphCorrection = paragraph,
        };
        if (enrolled) settings.Apps["notepad"] = true;
        return settings;
    }

    [Fact]
    public void ActsWhenEveryConditionHolds()
    {
        Assert.True(ParagraphCorrectionGate.IsActive(Settings(), Editor, ollamaAvailable: true));
    }

    [Fact]
    public void TheOwnSwitchOffTurnsItOff()
    {
        Assert.False(ParagraphCorrectionGate.IsActive(Settings(paragraph: false), Editor, true));
        Assert.False(ParagraphCorrectionGate.IsActive(Settings(paragraph: false), null, true));
    }

    [Fact]
    public void TheAutocorrectSwitchOffTurnsItOff()
    {
        Assert.False(ParagraphCorrectionGate.IsActive(Settings(autocorrect: false), Editor, true));
        Assert.False(ParagraphCorrectionGate.IsActive(Settings(autocorrect: false), null, true));
    }

    [Fact]
    public void AnUnavailableOllamaOrModelTurnsItOff()
    {
        Assert.False(ParagraphCorrectionGate.IsActive(Settings(), Editor, ollamaAvailable: false));
        Assert.False(ParagraphCorrectionGate.IsActive(Settings(), null, ollamaAvailable: false));
    }

    [Fact]
    public void AnAppWhereAutocorrectDoesNotActTurnsItOff()
    {
        Assert.False(ParagraphCorrectionGate.IsActive(Settings(enrolled: false), Editor, true));

        AutocorrectSettings declined = Settings(enrolled: false);
        declined.Apps["notepad"] = false;
        Assert.False(ParagraphCorrectionGate.IsActive(declined, Editor, true));
    }

    [Fact]
    public void TheAppIsMatchedWithoutRegardToCase()
    {
        var surface = new FocusedSurface("NotePad", IsPassword: false, IsTextEditable: true);

        Assert.True(ParagraphCorrectionGate.IsActive(Settings(), surface, true));
    }

    [Fact]
    public void APasswordFieldTurnsItOff()
    {
        var password = Editor with { IsPassword = true };

        Assert.False(ParagraphCorrectionGate.IsActive(Settings(), password, true));
    }

    [Fact]
    public void ASurfaceThatIsNotTextEditableTurnsItOff()
    {
        Assert.False(ParagraphCorrectionGate.IsActive(Settings(), FocusedSurface.Unknown, true));
    }

    [Fact]
    public void WithoutAKnownSurfaceTheHostRunsWhereverAnAppMightBeEnrolled()
    {
        Assert.True(ParagraphCorrectionGate.IsActive(Settings(enrolled: false), null, true));
    }

    [Fact]
    public void ASettingsFileWithoutTheSwitchLeavesItOff()
    {
        Assert.False(Load("""{"enabled":true,"apps":{"notepad":true}}""").ParagraphCorrection);
        Assert.False(new AutocorrectSettings().ParagraphCorrection);
    }

    [Fact]
    public void ASettingsFileSavedWithTheSwitchOnKeepsItOn()
    {
        Assert.True(Load("""{"enabled":true,"paragraphCorrection":true}""").ParagraphCorrection);
    }

    private static AutocorrectSettings Load(string json) =>
        JsonSerializer.Deserialize<AutocorrectSettings>(
            json, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase })!;

    [Fact]
    public void TheEnginesPerAppDecisionIsTheSettingsOwn()
    {
        AutocorrectSettings s = Settings();

        Assert.True(s.IsEnabledFor("notepad"));
        Assert.False(s.IsEnabledFor("chrome"));
        Assert.False(s.IsEnabledFor(""));
    }
}
