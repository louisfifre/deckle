using System.IO;
using Deckle.Autocorrect;
using Deckle.Autocorrect.Lab;
using Xunit;

namespace Deckle.Autocorrect.Tests;

[Trait("Category", "unit")]
public class RestorationEvaluatorTests
{
    private sealed class ScriptedPolicy : ICorrectionPolicy
    {
        private readonly Dictionary<string, (string repl, string? requirePrev)> _rules;

        public ScriptedPolicy(Dictionary<string, (string, string?)> rules) => _rules = rules;

        public string? LastPrevForA { get; private set; }

        public CorrectionDecision? Evaluate(string word, IReadOnlyList<string> leftContext, CorrectionTrace? trace = null)
        {
            string? previousWord = leftContext.Count > 0 ? leftContext[^1] : null;
            if (word == "a")
                LastPrevForA = previousWord;

            if (!_rules.TryGetValue(word, out var rule))
                return null;
            if (rule.requirePrev is not null && rule.requirePrev != previousWord)
                return null;
            return new CorrectionDecision(word, rule.repl, CorrectionReason.LexicalGate);
        }
    }

    private static ScriptedPolicy Policy() => new(new Dictionary<string, (string, string?)>
    {
        ["le"] = ("là", null),
        ["marche"] = ("marché", null),
        ["a"] = ("à", "etait"),
        ["cote"] = ("coté", null),
    });

    private static RestorationReport Evaluate(string reference, ICorrectionPolicy policy) =>
        RestorationEvaluator.Evaluate(new StringReader(reference), policy);

    [Fact]
    public void BinsEachTokenIntoItsClass()
    {
        var report = Evaluate("le chat marché était à côté.", Policy());

        Assert.Equal(6L, report.TotalTokens);

        Assert.Equal(4L, report.AccentedRef);
        Assert.Equal(2L, report.Restored);
        Assert.Equal(1L, report.Missed);
        Assert.Equal(1L, report.WrongForm);

        Assert.Equal(2L, report.BareRef);
        Assert.Equal(1L, report.Untouched);
        Assert.Equal(1L, report.FalseCorrections);
    }

    [Fact]
    public void TopListsNameTheOffenders()
    {
        var report = Evaluate("le chat marché était à côté.", Policy());

        Assert.Contains(("était", 1L), report.TopMissed);
        Assert.Contains(("côté", 1L), report.TopWrongForm);
        Assert.Contains(("le", 1L), report.TopFalseCorrections);
    }

    [Fact]
    public void DerivedRatesMatchTheCounts()
    {
        var report = Evaluate("le chat marché était à côté.", Policy());

        Assert.Equal(2.0 / 4.0, report.RestorationRecall, 6);
        Assert.Equal(1.0 / 2.0, report.FalseCorrectionRate, 6);
        Assert.Equal(3.0 / 6.0, report.WordAccuracy, 6);

        Assert.Equal(4L, report.EmittedCorrections);
        Assert.Equal(2L, report.Corruptions);
        Assert.Equal(2.0 / 4.0, report.Precision, 6);
    }

    [Fact]
    public void EmptyDenominatorRatesReadAsNaNNotZero()
    {
        var report = Evaluate("chat chien.", Policy());

        Assert.Equal(0L, report.AccentedRef);
        Assert.Equal(0L, report.EmittedCorrections);
        Assert.True(double.IsNaN(report.RestorationRecall));
        Assert.True(double.IsNaN(report.Precision));
        Assert.Equal(0.0, report.FalseCorrectionRate, 6);
    }

    [Fact]
    public void BreaksDownEmittedCorrectionsByStage()
    {
        var report = Evaluate("le chat marché était à côté.", Policy());

        Assert.True(report.ByStage.TryGetValue(CorrectionReason.LexicalGate, out var gate));
        Assert.Equal(4L, gate!.Acted);
        Assert.Equal(2L, gate.Correct);
        Assert.Equal(2L, gate.Wrong);
    }

    [Fact]
    public void ChainsThePreviousOutputWithinTheSentence()
    {
        var policy = Policy();
        Evaluate("le chat marché était à côté.", policy);

        Assert.Equal("etait", policy.LastPrevForA);
    }

    [Fact]
    public void TypingSimulationStripsAccentsKeepingCase()
    {
        var policy = new ScriptedPolicy(new Dictionary<string, (string, string?)>
        {
            ["Francais"] = ("Français", null),
        });

        var report = RestorationEvaluator.Evaluate(new StringReader("Français."), policy);

        Assert.Equal(1L, report.AccentedRef);
        Assert.Equal(1L, report.Restored);
    }
}
