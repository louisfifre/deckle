using Deckle.Llm.Rewrite;
using Xunit;

namespace Deckle.Llm.Rewrite.Tests;

// Threshold 20 throughout unless stated.
[Trait("Category", "unit")]
public sealed class DictationBatcherTests
{
    [Fact]
    public void ShortUtterancesTravelTogetherAndCloseAtTheUtteranceThatReachesTheThreshold()
    {
        var batcher = new DictationBatcher(20);

        Assert.Null(batcher.Push("Un.", startsParagraph: false));
        Assert.Null(batcher.Push("Deux trois.", startsParagraph: true));
        DictationBatch? batch = batcher.Push("Quatre cinq.", startsParagraph: false);

        Assert.NotNull(batch);
        Assert.Equal(0, batch.Index);
        Assert.Equal("Un.\n\nDeux trois. Quatre cinq.", batch.Text);
        Assert.False(batch.StartsParagraph);
    }

    [Fact]
    public void ABatchStartsAParagraphWhenItsFirstUtteranceDoes()
    {
        var batcher = new DictationBatcher(20);
        batcher.Push("Une première phrase.", startsParagraph: false);

        DictationBatch? batch = batcher.Push("Une seconde phrase ici.", startsParagraph: true);

        Assert.NotNull(batch);
        Assert.Equal("Une seconde phrase ici.", batch.Text);
        Assert.True(batch.StartsParagraph);
    }

    [Fact]
    public void BatchNeverClosesUnderTheThreshold()
    {
        var batcher = new DictationBatcher(100);

        Assert.Null(batcher.Push("Court.", startsParagraph: false));
        Assert.Null(batcher.Push("Encore court.", startsParagraph: true));
        Assert.Null(batcher.Push("Toujours court.", startsParagraph: true));
    }

    [Fact]
    public void UnfinishedTailIsCarriedIntoTheNextBatch()
    {
        var batcher = new DictationBatcher(20);

        DictationBatch? first = batcher.Push("Première phrase bien finie ici. Et puis ensuite", startsParagraph: false);
        DictationBatch? second = batcher.Push("on continue.", startsParagraph: false);

        Assert.NotNull(first);
        Assert.Equal("Première phrase bien finie ici.", first.Text);
        Assert.NotNull(second);
        Assert.Equal(1, second.Index);
        Assert.Equal("Et puis ensuite on continue.", second.Text);
        Assert.False(second.StartsParagraph);
    }

    [Fact]
    public void AParagraphAfterACarriedFragmentStaysInsideTheNextBatch()
    {
        var batcher = new DictationBatcher(20);

        batcher.Push("Phrase finie. Et puis", startsParagraph: false);
        DictationBatch? next = batcher.Push("Nouvelle idée ici.", startsParagraph: true);

        Assert.NotNull(next);
        Assert.Equal("Et puis\n\nNouvelle idée ici.", next.Text);
        Assert.False(next.StartsParagraph);
    }

    [Fact]
    public void AParagraphBeforeACarriedUtteranceStaysAtTheSeam()
    {
        var batcher = new DictationBatcher(30);

        batcher.Push("Une première phrase.", startsParagraph: false);
        DictationBatch? batch = batcher.Push("Et puis ensuite", startsParagraph: true);

        Assert.NotNull(batch);
        Assert.Equal("Une première phrase.", batch.Text);
        Assert.Equal("Et puis ensuite", batcher.OpenText);
        Assert.True(batcher.OpenStartsParagraph);
    }

    [Fact]
    public void TextWithNoTerminatorIsSentWhole()
    {
        var batcher = new DictationBatcher(20);
        const string unpunctuated = "une dictée sans aucune ponctuation du tout";

        DictationBatch? batch = batcher.Push(unpunctuated, startsParagraph: false);

        Assert.NotNull(batch);
        Assert.Equal(unpunctuated, batch.Text);
    }

    [Fact]
    public void FlushReturnsTheRemainderWithoutCarry()
    {
        var batcher = new DictationBatcher(40);
        batcher.Push("Phrase finie. Et puis", startsParagraph: false);

        DictationBatch? rest = batcher.Flush();

        Assert.NotNull(rest);
        Assert.Equal("Phrase finie. Et puis", rest.Text);
    }

    [Fact]
    public void FlushReturnsNullWhenNothingRemains()
    {
        var batcher = new DictationBatcher(20);
        batcher.Push("Reste", startsParagraph: false);
        batcher.Flush();

        Assert.Null(batcher.Flush());
    }

    [Fact]
    public void BlankUtteranceIsIgnored()
    {
        var batcher = new DictationBatcher(20);

        Assert.Null(batcher.Push("   ", startsParagraph: true));
        Assert.Null(batcher.Flush());
    }
}
