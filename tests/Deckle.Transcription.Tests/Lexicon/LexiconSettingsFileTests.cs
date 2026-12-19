using System.Text.Json;
using Xunit;

namespace Deckle.Transcription.Tests.Lexicon;

[Trait("Category", "unit")]
public sealed class LexiconSettingsFileTests
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    [Fact]
    public void AFileWithTheRetiredStrengthKeepsItsWordsAndSwitch()
    {
        var settings = JsonSerializer.Deserialize<TranscriptionSettings>(
            """{ "lexicon": { "terms": ["Deckle", "WinUI"], "boostEnabled": false, "boostStrength": 3.5 } }""",
            Options)!;

        Assert.Equal(["Deckle", "WinUI"], settings.Lexicon.Terms);
        Assert.False(settings.Lexicon.BoostEnabled);
        Assert.Empty(settings.Lexicon.HeardForms);
    }

    [Fact]
    public void HeardFormsAreSavedWithTheirWordAndReadBack()
    {
        var settings = new TranscriptionSettings();
        settings.Lexicon.Terms = ["Deckle", "WinUI"];
        settings.Lexicon.HeardForms["Deckle"] = ["des cols", "Decal"];

        var reloaded = JsonSerializer.Deserialize<TranscriptionSettings>(
            JsonSerializer.Serialize(settings, Options), Options)!;

        Assert.Equal(["Deckle", "WinUI"], reloaded.Lexicon.Terms);
        Assert.Equal(["des cols", "Decal"], reloaded.Lexicon.HeardForms["Deckle"]);
        Assert.False(reloaded.Lexicon.HeardForms.ContainsKey("WinUI"));
    }
}
