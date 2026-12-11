using Deckle.Transcription.Parakeet.Tokenization;
using Xunit;

namespace Deckle.Transcription.Parakeet.Tests.Tokenization;

[Trait("Category", "system")]
public sealed class ParakeetVocabularySystemTests
{
    private static readonly string ModelFolder = Environment.GetEnvironmentVariable("DECKLE_PARAKEET_MODEL_DIR") ?? "";

    [Fact]
    public void RealVocabularyLoadsWithItsBlankLast()
    {
        string path = new ParakeetModelFiles(ModelFolder).Vocabulary;
        Assert.SkipUnless(File.Exists(path), $"No model at {path}.");

        ParakeetVocabulary vocabulary = ParakeetVocabulary.Load(path);

        Assert.Equal(vocabulary.Count - 1, vocabulary.BlankId);
        Assert.True(vocabulary.IsSilent(vocabulary.BlankId));
        Assert.True(vocabulary.IsSilent(0));
    }
}
