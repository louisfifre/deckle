using Deckle.Autocorrect;
using Xunit;

namespace Deckle.Autocorrect.Tests;

[Trait("Category", "unit")]
public class BigramPairDisambiguatorTests
{
    private static readonly AccentVariant Bare = new("a", 10000);
    private static readonly AccentVariant Grave = new("à", 9000);
    private static readonly IReadOnlyList<AccentVariant> Candidates = new[] { Bare, Grave };

    private static BigramPairDisambiguator FromRows(
        (string, string, string, long)[] rows, DisambiguatorOptions? options = null) =>
        new(rows, options);

    [Fact]
    public void ChoosesAccentedFormAfterFavoringContext()
    {
        var d = FromRows(new[]
        {
            ("a", "à", "va", 20L),
            ("a", "à", "", 20L),
        }, new DisambiguatorOptions { MarginRatio = 3.0 });

        Assert.Equal("à", d.Choose(["va"], Candidates));
    }

    [Fact]
    public void ChoosesBareFormAfterFavoringContext()
    {
        var d = FromRows(new[]
        {
            ("a", "a", "il", 10L),
            ("a", "a", "", 10L),
            ("a", "à", "", 5L),
        }, new DisambiguatorOptions { MarginRatio = 3.0 });

        Assert.Equal("a", d.Choose(["il"], Candidates));
    }

    [Fact]
    public void FallsBackToUnigramWhenContextEmpty()
    {
        var d = FromRows(new[]
        {
            ("a", "a", "", 100L),
            ("a", "à", "", 10L),
        });

        Assert.Equal("a", d.Choose([], Candidates));
    }

    [Fact]
    public void FallsBackToUnigramWhenPrevIsUnseen()
    {
        var d = FromRows(new[]
        {
            ("a", "a", "", 100L),
            ("a", "à", "", 10L),
        });

        Assert.Equal("a", d.Choose(["qux"], Candidates));
    }

    [Fact]
    public void ReturnsNullWhenMarginNotMet()
    {
        var d = FromRows(new[]
        {
            ("a", "a", "x", 6L),
            ("a", "à", "x", 6L),
            ("a", "a", "", 6L),
            ("a", "à", "", 6L),
        }, new DisambiguatorOptions { MarginRatio = 3.0 });

        Assert.Null(d.Choose(["x"], Candidates));
    }

    [Fact]
    public void ReturnsNullWhenEvidenceBelowMinimum()
    {
        var min = new DisambiguatorOptions().MinEvidence;
        var d = FromRows(new[]
        {
            ("a", "a", "", (long)(min - 1)),
            ("a", "à", "", 0L),
        });

        Assert.Null(d.Choose([], Candidates));
    }

    [Fact]
    public void ReturnsNullForFewerThanTwoCandidates()
    {
        var d = FromRows(new[] { ("a", "a", "", 100L) });

        Assert.Null(d.Choose(["il"], new[] { Bare }));
    }

    [Fact]
    public void LiteralBiasFlipsABorderlineCaseTowardTheBareForm()
    {
        var rows = new[]
        {
            ("a", "a", "z", 12L),
            ("a", "à", "z", 4L),
            ("a", "a", "", 12L),
            ("a", "à", "", 4L),
        };

        var noBias = FromRows(rows, new DisambiguatorOptions { MarginRatio = 3.0, LiteralBias = 1.0 });
        Assert.Null(noBias.Choose(["z"], Candidates));

        var biased = FromRows(rows, new DisambiguatorOptions { MarginRatio = 3.0, LiteralBias = 2.0 });
        Assert.Equal("a", biased.Choose(["z"], Candidates));
    }

    private static readonly (string, string, string, long)[] OrderDisagreeRows = new[]
    {
        ("a", "a", "", 5L),
        ("a", "à", "", 5L),
        ("a", "à", "la", 30L),
        ("a", "a", "la", 1L),
        ("a", "a", "de la", 20L),
        ("a", "à", "de la", 1L),
    };

    [Fact]
    public void TrigramContextOverridesBigram()
    {
        var d = FromRows(OrderDisagreeRows, new DisambiguatorOptions { MarginRatio = 3.0 });

        Assert.Equal("a", d.Choose(["de", "la"], Candidates));
    }

    [Fact]
    public void MaxContextOrderTwoIgnoresTrigram()
    {
        var d = FromRows(OrderDisagreeRows,
            new DisambiguatorOptions { MarginRatio = 3.0, MaxContextOrder = 2 });

        Assert.Equal("à", d.Choose(["de", "la"], Candidates));
    }

    [Fact]
    public void BacksOffToBigramWhenTrigramUnseen()
    {
        var d = FromRows(OrderDisagreeRows, new DisambiguatorOptions { MarginRatio = 3.0 });

        Assert.Equal("à", d.Choose(["xx", "la"], Candidates));
    }

    [Fact]
    public void ExposesSlotAndRowCounts()
    {
        var d = FromRows(new[]
        {
            ("a", "a", "il", 10L),
            ("a", "a", "", 10L),
            ("a", "à", "", 5L),
        });

        Assert.Equal(1, d.SlotCount);
        Assert.Equal(3L, d.RowCount);
    }
}
