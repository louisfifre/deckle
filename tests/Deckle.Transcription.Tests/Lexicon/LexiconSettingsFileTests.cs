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
    }
}
