using Deckle.Mail.Sorting.Extraction;
using Xunit;

namespace Deckle.Mail.Sorting.Tests;

[Trait("Category", "unit")]
public class MailFactsTests
{
    [Fact]
    public void AReplyWrappedInFencesAndASentenceParses()
    {
        var facts = MailFacts.Parse("""
            Sure, here is the answer:
            ```json
            {"asks":"yes","changes_something":false,"set_aside_reason":null,"title":"Pay the invoice",
             "deadline":{"date":"2026-12-15","time":"17:30","quote":"by 15 December"},"matter_numbers":["FA-1"]}
            ```
            Hope it helps.
            """);

        Assert.Equal(Asking.Yes, facts.Asks);
        Assert.Equal("Pay the invoice", facts.Title);
        Assert.Equal(new FactDeadline(new DateOnly(2026, 12, 15), new TimeOnly(17, 30), "by 15 December"), facts.Deadline);
        Assert.Equal(["FA-1"], facts.MatterNumbers);
    }

    [Fact]
    public void AReplyThatCorrectsItselfIsReadFromItsLastObject()
    {
        // As a model answered on the synthetic set: a first object, a remark, a corrected one.
        var facts = MailFacts.Parse("""
            {"asks":"no","changes_something":false,"set_aside_reason":"promotion","title":"Soldes d'hiver {30 %}","deadline":null,"matter_numbers":[]}

            Wait, the mail is in English, so the title should be too.

            {"asks":"no","changes_something":false,"set_aside_reason":"promotion","title":"Winter sale: 30% off","deadline":null,"matter_numbers":[]}
            """);

        Assert.Equal("Winter sale: 30% off", facts.Title);
    }

    [Fact]
    public void NoActionNeededParsesAndANullStringIsNull()
    {
        var facts = MailFacts.Parse("""{"asks":"no","changes_something":false,"set_aside_reason":"no_action_needed","title":"Thanks","deadline":null,"matter_numbers":[]}""");
        Assert.Equal(SetAsideReason.NoActionNeeded, facts.SetAsideReason);
        Assert.Null(facts.Deadline);

        var none = MailFacts.Parse("""{"asks":"UNSURE","set_aside_reason":"null","title":"x","deadline":{"date":"2026-12-01","time":"null","quote":"q"}}""");
        Assert.Null(none.SetAsideReason);
        Assert.Equal(Asking.Unsure, none.Asks);
        Assert.Null(none.Deadline!.Time);
    }

    [Fact]
    public void ANullDeadlineParses()
    {
        Assert.Null(MailFacts.Parse("""{"asks":"no","title":"A title","deadline":null}""").Deadline);
    }

    [Theory]
    [InlineData("""{"asks":"yes","deadline":null}""")]
    [InlineData("""{"asks":"yes","title":"  "}""")]
    [InlineData("""{"title":"No asks"}""")]
    [InlineData("""{"asks":"yes","title":"t","deadline":{"date":"15/12/2026","quote":"q"}}""")]
    [InlineData("I cannot sort this mail.")]
    [InlineData("{ not json }")]
    public void AnUnusableReplyThrows(string reply)
    {
        Assert.Throws<FormatException>(() => MailFacts.Parse(reply));
    }
}
