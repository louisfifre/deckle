using Xunit;

namespace Deckle.Llm.Rewrite.Tests;

[Trait("Category", "unit")]
public sealed class ApproximateWordsTests
{
    [Theory]
    [InlineData(0, 0)]
    [InlineData(100, 20)]
    [InlineData(600, 100)]
    [InlineData(2000, 330)]
    [InlineData(5960, 990)]
    [InlineData(5990, 1000)]
    [InlineData(6000, 1000)]
    [InlineData(6300, 1100)]
    [InlineData(10000, 1700)]
    [InlineData(30000, 5000)]
    public void AStepLengthReadsInWordsToTheNearestTenThenHundred(int chars, int words)
    {
        Assert.Equal(words, DictationRewriteSettings.ApproximateWords(chars));
    }
}
