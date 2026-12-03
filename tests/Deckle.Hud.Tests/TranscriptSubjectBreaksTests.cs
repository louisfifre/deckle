using Xunit;

namespace Deckle.Hud.Tests;

[Trait("Category", "unit")]
public sealed class TranscriptSubjectBreaksTests
{
    private static int LineCount(IReadOnlyList<TranscriptBlock> blocks) =>
        blocks.Sum(b => b.IsBreak ? 1 : b.Lines.Count);

    [Fact]
    public void Split_BreakBetweenTwoParagraphs_GivesTextBreakText_AndKeepsLineCount()
    {
        string text = "first\nsecond\n\n---\n\nthird";
        var blocks = TranscriptSubjectBreaks.Split(text);

        Assert.Equal(3, blocks.Count);
        Assert.False(blocks[0].IsBreak);
        Assert.Equal(new[] { "first", "second", "" }, blocks[0].Lines);
        Assert.True(blocks[1].IsBreak);
        Assert.Empty(blocks[1].Lines);
        Assert.False(blocks[2].IsBreak);
        Assert.Equal(new[] { "", "third" }, blocks[2].Lines);
        Assert.Equal(text.Split('\n').Length, LineCount(blocks));
    }

    [Theory]
    [InlineData("---")]
    [InlineData("----")]
    [InlineData("  ---  ")]
    [InlineData("\t---\t")]
    [InlineData("---\r")]
    public void IsBreakLine_TrueForThreeOrMoreHyphensOnly(string line) =>
        Assert.True(TranscriptSubjectBreaks.IsBreakLine(line));

    [Theory]
    [InlineData("-- -")]
    [InlineData("--")]
    [InlineData("---a")]
    [InlineData("a ---")]
    [InlineData("—")]
    [InlineData("")]
    public void IsBreakLine_FalseForAnythingElse(string line) =>
        Assert.False(TranscriptSubjectBreaks.IsBreakLine(line));

    [Fact]
    public void Split_TextWithoutBreak_IsOneTextBlockEqualToItsLines()
    {
        var blocks = TranscriptSubjectBreaks.Split("a\n\nb");

        var block = Assert.Single(blocks);
        Assert.False(block.IsBreak);
        Assert.Equal(new[] { "a", "", "b" }, block.Lines);
    }

    [Fact]
    public void Split_CrLfLineEndings_AreAccepted()
    {
        var blocks = TranscriptSubjectBreaks.Split("a\r\n---\r\nb");

        Assert.Equal(3, blocks.Count);
        Assert.True(blocks[1].IsBreak);
        Assert.Equal(new[] { "a" }, blocks[0].Lines);
        Assert.Equal(new[] { "b" }, blocks[2].Lines);
    }

    [Fact]
    public void Split_EmptyText_IsOneTextBlockWithOneEmptyLine()
    {
        var block = Assert.Single(TranscriptSubjectBreaks.Split(""));

        Assert.False(block.IsBreak);
        Assert.Equal(new[] { "" }, block.Lines);
    }

    [Fact]
    public void Split_TextStartingWithBreak_GivesBreakBlockFirst()
    {
        var blocks = TranscriptSubjectBreaks.Split("---\nafter");

        Assert.True(blocks[0].IsBreak);
        Assert.False(blocks[^1].IsBreak);
        Assert.Equal(2, LineCount(blocks));
    }

    [Fact]
    public void Split_TextEndingWithBreak_GivesBreakBlockLast()
    {
        var blocks = TranscriptSubjectBreaks.Split("before\n---");

        Assert.False(blocks[0].IsBreak);
        Assert.True(blocks[^1].IsBreak);
        Assert.Equal(2, LineCount(blocks));
    }
}
