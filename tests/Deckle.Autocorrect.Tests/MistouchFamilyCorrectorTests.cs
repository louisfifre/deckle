using System.Collections.Generic;
using Deckle.Autocorrect;
using Xunit;

namespace Deckle.Autocorrect.Tests;

[Trait("Category", "unit")]
public class MistouchFamilyCorrectorTests
{
    private static readonly IReadOnlyList<MistouchFamilyRecord> Families = new[]
    {
        new MistouchFamilyRecord("sub ;→'", MistouchFamilyKinds.BoundaryApostrophe),
        new MistouchFamilyRecord("dropped space after ,", MistouchFamilyKinds.BoundaryMissingSpace, ","),
    };

    private static readonly HashSet<string> Words = new() { "il", "fait", "beau", "on" };

    private static MistouchFamilyCorrector NewCorrector() =>
        new(Families, w => Words.Contains(w));

    private static WordCommit Commit(
        string word, string? previous, string separators, bool reopened = false)
        => new(word, ' ', previous, null, 0, reopened, separators);

    [Fact]
    public void RepairsTheElisionApostropheSlip()
    {
        var repair = NewCorrector().Evaluate(Commit("il", previous: "qu", separators: ";"));

        Assert.NotNull(repair);
        Assert.Equal("qu;il", repair!.Original);
        Assert.Equal("qu'il", repair.Replacement);
        Assert.Equal("sub ;→'", repair.Signature);
    }

    [Fact]
    public void RepairsTheGluedComma()
    {
        var repair = NewCorrector().Evaluate(Commit("beau", previous: "fait", separators: ","));

        Assert.NotNull(repair);
        Assert.Equal("fait,beau", repair!.Original);
        Assert.Equal("fait, beau", repair.Replacement);
    }

    [Theory]
    [InlineData("il", "qu", ", ")]
    [InlineData("il", "qu", "")]
    [InlineData("il", "fait", ";")]
    [InlineData("xyzq", "qu", ";")]
    [InlineData("beau", "xyzq", ",")]
    [InlineData("il", null, ";")]
    public void AbstainsOutsideTheExactPattern(string word, string? previous, string separators)
    {
        Assert.Null(NewCorrector().Evaluate(Commit(word, previous, separators)));
    }

    [Fact]
    public void AbstainsOnReopenedWords()
    {
        Assert.Null(NewCorrector().Evaluate(
            Commit("il", previous: "qu", separators: ";", reopened: true)));
    }

    [Fact]
    public void AnUnknownKindIsInertNeverFatal()
    {
        var futureData = new[] { new MistouchFamilyRecord("sub a→b", "hologram_keyboard") };
        var corrector = new MistouchFamilyCorrector(futureData, _ => true);

        Assert.Null(corrector.Evaluate(Commit("il", previous: "qu", separators: ";")));
    }
}
