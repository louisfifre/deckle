using Deckle.Llm.Rewrite;
using Xunit;

namespace Deckle.Llm.Rewrite.Tests;

[Trait("Category", "unit")]
public class RewriteDiffGateTests
{
    [Fact]
    public void IdenticalTextIsAcceptedIdentity()
    {
        var verdict = RewriteDiffGate.Evaluate(
            "Je pense que ça marche.",
            "Je pense que ça marche.");

        Assert.True(verdict.Accepted);
        Assert.True(verdict.IsIdentity);
    }

    [Fact]
    public void SentenceBoundariesAndAccentsAreAccepted()
    {
        var verdict = RewriteDiffGate.Evaluate(
            "je pense que ca marche pas mal la suite arrive demain",
            "Je pense que ça marche pas mal. La suite arrive demain.");

        Assert.True(verdict.Accepted);
        Assert.False(verdict.IsIdentity);
    }

    [Fact]
    public void ElisionRepairsAreAccepted()
    {
        var verdict = RewriteDiffGate.Evaluate(
            "jai fini cest bon",
            "j'ai fini, c'est bon.");

        Assert.True(verdict.Accepted);
    }

    [Fact]
    public void PhoneticResegmentationIsAccepted()
    {
        var verdict = RewriteDiffGate.Evaluate(
            "je bosse samarreter depuis ce matin",
            "je bosse sans m'arrêter depuis ce matin");

        Assert.True(verdict.Accepted);
    }

    [Fact]
    public void AdjacentDuplicateDeletionIsAccepted()
    {
        var verdict = RewriteDiffGate.Evaluate(
            "le le chat dort",
            "le chat dort");

        Assert.True(verdict.Accepted);
    }

    [Fact]
    public void FillerDeletionIsAccepted()
    {
        var verdict = RewriteDiffGate.Evaluate(
            "euh je pense que ça marche",
            "je pense que ça marche");

        Assert.True(verdict.Accepted);
    }

    [Fact]
    public void FillerPhraseDeletionIsAccepted()
    {
        var verdict = RewriteDiffGate.Evaluate(
            "du coup je pense que ça marche",
            "je pense que ça marche");

        Assert.True(verdict.Accepted);
    }

    [Fact]
    public void ContentWordDeletionIsRejected()
    {
        var verdict = RewriteDiffGate.Evaluate(
            "je pense que ça marche vraiment bien",
            "je pense que ça marche bien");

        Assert.False(verdict.Accepted);
        Assert.Contains(verdict.Edits, e => e.Ruling == DiffEditRuling.RejectedDeletion);
    }

    [Fact]
    public void EmptyRewriteIsRejected()
    {
        var verdict = RewriteDiffGate.Evaluate("je pense que ça marche", "");

        Assert.False(verdict.Accepted);
    }

    [Fact]
    public void FunctionWordInsertionIsAccepted()
    {
        var verdict = RewriteDiffGate.Evaluate(
            "ça marche pas",
            "ça ne marche pas");

        Assert.True(verdict.Accepted);
    }

    [Fact]
    public void ContentWordInsertionIsRejected()
    {
        var verdict = RewriteDiffGate.Evaluate(
            "le chat dort",
            "le chat dort profondément");

        Assert.False(verdict.Accepted);
        Assert.Contains(verdict.Edits, e => e.Ruling == DiffEditRuling.RejectedInsertion);
    }

    [Fact]
    public void VocabularySubstitutionIsRejected()
    {
        var verdict = RewriteDiffGate.Evaluate(
            "ma voiture est rouge",
            "ma véhicule est rouge");

        Assert.False(verdict.Accepted);
        Assert.Contains(verdict.Edits, e => e.Ruling == DiffEditRuling.RejectedReplacement);
    }

    [Fact]
    public void FrancizationOfATechnicalTermIsRejected()
    {
        var verdict = RewriteDiffGate.Evaluate(
            "le gate rejette tout",
            "le gâteau rejette tout");

        Assert.False(verdict.Accepted);
    }

    [Fact]
    public void GroupDilutionCannotHideASubstitution()
    {
        var verdict = RewriteDiffGate.Evaluate(
            "cest pas lisible",
            "c'est peu lisible");

        Assert.False(verdict.Accepted);
    }

    [Fact]
    public void MarkdownFormattingInsertionIsRejected()
    {
        var verdict = RewriteDiffGate.Evaluate(
            "le total fait 54",
            "le total fait **54**");

        Assert.False(verdict.Accepted);
    }

    [Fact]
    public void NumbersNeverDrift()
    {
        var verdict = RewriteDiffGate.Evaluate(
            "il y a 2026 lignes",
            "il y a 2027 lignes");

        Assert.False(verdict.Accepted);
    }

    [Fact]
    public void ReorderedWordsAreRejected()
    {
        var verdict = RewriteDiffGate.Evaluate(
            "le chat noir dort",
            "le noir chat dort");

        Assert.False(verdict.Accepted);
    }

    [Fact]
    public void OneViolationRejectsTheWholeParagraph()
    {
        var verdict = RewriteDiffGate.Evaluate(
            "euh je pense que ma voiture est rouge",
            "Je pense que ma véhicule est rouge.");

        Assert.False(verdict.Accepted);
        Assert.Contains(verdict.Edits, e => e.Ruling == DiffEditRuling.AllowedDeletion);
        Assert.Contains(verdict.Edits, e => e.Ruling == DiffEditRuling.RejectedReplacement);
    }

    [Fact]
    public void VerdictCarriesTheFullScriptInReadingOrder()
    {
        var verdict = RewriteDiffGate.Evaluate(
            "jai dit que ca marche",
            "J'ai dit que ça marche.");

        string rebuiltOriginal = string.Join(" ",
            verdict.Edits
                .Where(e => e.Original.Length > 0)
                .Select(e => e.Original));
        Assert.Equal("jai dit que ca marche", rebuiltOriginal);
    }
}
