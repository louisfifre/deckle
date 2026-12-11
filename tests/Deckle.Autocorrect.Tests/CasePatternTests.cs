using Deckle.Autocorrect;
using Xunit;

namespace Deckle.Autocorrect.Tests;

[Trait("Category", "unit")]
public class CasePatternTests
{
    [Fact]
    public void AllLowerKeepsReplacementAsIs()
    {
        Assert.Equal("français", CasePattern.Apply("francais", "français"));
    }

    [Fact]
    public void FirstUpperCapitalisesReplacement()
    {
        Assert.Equal("École", CasePattern.Apply("Ecole", "école"));
    }

    [Fact]
    public void SingleUpperCharIsTreatedAsFirstUpper()
    {
        Assert.Equal("À", CasePattern.Apply("A", "à"));
    }

    [Fact]
    public void AllUpperUppercasesReplacement()
    {
        Assert.Equal("FRANÇAIS", CasePattern.Apply("FRANCAIS", "français"));
    }

    [Fact]
    public void MixedCasePassesThroughAsIs()
    {
        Assert.Equal("français", CasePattern.Apply("fRaNcAis", "français"));
    }

    [Fact]
    public void EmptyInputsReturnReplacement()
    {
        Assert.Equal("école", CasePattern.Apply("", "école"));
    }
}
