using Deckle.Llm;
using Deckle.Mail.Sorting.Extraction;
using Deckle.Mail.Sorting.Reading;
using Xunit;

namespace Deckle.Mail.Sorting.Tests;

[Trait("Category", "unit")]
public class MailSorterTests
{
    private const string Text = "Bonjour Camille Martin,\nvotre facture FA-2026-1 est à régler\navant le 15 décembre 2026.";

    private static ReadMail Mail(string text = Text, UnreadableReason? unreadable = null) =>
        new(
            new Mail(
                "<m1@example.com>", "perso", "camille@example.com",
                new MailSender("billing@example.net", "Billing"),
                new DateTimeOffset(2026, 12, 1, 9, 30, 0, TimeSpan.FromHours(1)),
                "Votre facture"),
            text)
        { Unreadable = unreadable };

    private static (SortOutcome Outcome, FakeEngine Engine) Run(string reply, ReadMail? mail = null)
    {
        var engine = FakeEngine.Replying(reply);
        var outcome = new MailSorter(engine, "m", CorpusOwner.Masker()).Sort(mail ?? Mail(), CancellationToken.None);
        return (outcome, engine);
    }

    private static string Reply(string asks, bool changes = false, string? reason = null, string title = "Régler la facture", string deadline = "null", string numbers = "[]") =>
        $$"""{"asks":"{{asks}}","changes_something":{{(changes ? "true" : "false")}},"set_aside_reason":{{(reason is null ? "null" : $"\"{reason}\"")}},"title":"{{title}}","deadline":{{deadline}},"matter_numbers":{{numbers}}}""";

    [Fact]
    public void AskingYesIsATriageRowWithItsDeadline()
    {
        var (outcome, engine) = Run(Reply("yes", deadline: """{"date":"2026-12-15","time":null,"quote":"avant  le 15\ndécembre 2026"}"""));

        Assert.Equal(MailPlace.Triage, outcome.Judgment.Place);
        Assert.Equal("Régler la facture", outcome.Judgment.Sentence);
        Assert.Equal(new Deadline(new DateOnly(2026, 12, 15)), outcome.Judgment.Deadline);
        Assert.Null(outcome.Failure);
        var request = Assert.Single(engine.Requests);
        Assert.Equal("mail-sort", request.Label);
        Assert.Equal(0, request.Temperature);
        Assert.Equal(PromptCacheScope.SystemPrompt, request.Cache);
        Assert.Equal(SortingPrompt.System, request.SystemPrompt);
    }

    [Fact]
    public void TheRequestCarriesTheReplySchemaAndTheOutputCap()
    {
        var (_, engine) = Run(Reply("yes"));

        var request = Assert.Single(engine.Requests);
        Assert.Equal(SortingPrompt.ResponseSchema, request.JsonSchema);
        Assert.Equal(SortingPrompt.MaxReplyTokens, request.MaxOutputTokens);
    }

    [Fact]
    public void TheModelSeesWhomTheMailIsAddressedToAndThatTheOwnerIsOnlyInCopy()
    {
        var mail = Mail() with { To = ["Julien <julien@example.org>"], Cc = ["Camille Martin <camille@example.com>"] };

        var (_, engine) = Run(Reply("yes"), mail);

        var sent = Assert.Single(engine.Requests).UserText;
        Assert.Contains("To: Julien <julien@example.org>\n", sent, StringComparison.Ordinal);
        Assert.Contains("Cc: [OWNER_NAME] <[OWNER_EMAIL]>\n", sent, StringComparison.Ordinal);
    }

    [Fact]
    public void UnsureWithAReasonIsADoubtfulSetAside()
    {
        var judgment = Run(Reply("unsure", reason: "promotion")).Outcome.Judgment;

        Assert.Equal(MailPlace.SetAside, judgment.Place);
        Assert.Equal(SetAsideReason.Promotion, judgment.SetAsideReason);
        Assert.True(judgment.Doubtful);
    }

    [Fact]
    public void UnsureWithoutAReasonAsks()
    {
        Assert.Equal(MailPlace.Triage, Run(Reply("unsure")).Outcome.Judgment.Place);
    }

    [Fact]
    public void NoThatChangesSomethingInforms()
    {
        Assert.Equal(MailPlace.Information, Run(Reply("no", changes: true)).Outcome.Judgment.Place);
    }

    [Fact]
    public void NoThatChangesNothingIsSetAsideWithItsReasonOrNoActionNeeded()
    {
        var receipt = Run(Reply("no", reason: "receipt")).Outcome.Judgment;
        Assert.Equal(SetAsideReason.Receipt, receipt.SetAsideReason);
        Assert.False(receipt.Doubtful);

        Assert.Equal(SetAsideReason.NoActionNeeded, Run(Reply("no")).Outcome.Judgment.SetAsideReason);
    }

    [Fact]
    public void ADeadlineWhoseQuoteIsNotInTheTextIsDropped()
    {
        var (outcome, _) = Run(Reply("yes", deadline: """{"date":"2026-12-20","time":null,"quote":"avant le 20 décembre"}"""));
        Assert.Null(outcome.Judgment.Deadline);

        var (empty, _) = Run(Reply("yes", deadline: """{"date":"2026-12-20","time":null,"quote":""}"""));
        Assert.Null(empty.Judgment.Deadline);
    }

    [Fact]
    public void AMatterNumberNotInTheTextIsDropped()
    {
        var (outcome, _) = Run(Reply("yes", numbers: """["fa-2026-1","FA-2026-999"]"""));
        Assert.Equal(["fa-2026-1"], outcome.Judgment.MatterNumbers);
    }

    [Fact]
    public void TheTitleComesBackWithTheOwnersValuesAndAnEmptyOneIsTheSubject()
    {
        Assert.Equal("Réponse à Camille Martin", Run(Reply("yes", title: "Réponse à [OWNER_NAME]")).Outcome.Judgment.Sentence);
        Assert.Equal("Votre facture", Run("""{"asks":"yes","title":"   "}""").Outcome.Judgment.Sentence);
    }

    [Fact]
    public void AnUnreadableMailMakesNoCall()
    {
        var (outcome, engine) = Run(Reply("no"), Mail("", UnreadableReason.Encrypted));

        Assert.Empty(engine.Requests);
        Assert.Equal(UnreadableReason.Encrypted, outcome.Judgment.Unreadable);
        Assert.Null(outcome.Failure);
    }

    [Fact]
    public void AFailingEngineWaitsInTriage()
    {
        var engine = new FakeEngine(_ => throw new HttpRequestException("down"));
        var outcome = new MailSorter(engine, "m", CorpusOwner.Masker()).Sort(Mail(), CancellationToken.None);

        Assert.Equal(MailPlace.Triage, outcome.Judgment.Place);
        Assert.Equal("Votre facture", outcome.Judgment.Sentence);
        Assert.Contains("down", outcome.Failure);
    }

    [Fact]
    public void ACancellationIsNotAFailure()
    {
        var engine = new FakeEngine(_ => throw new OperationCanceledException());
        Assert.Throws<OperationCanceledException>(() => new MailSorter(engine, "m", CorpusOwner.Masker()).Sort(Mail(), CancellationToken.None));
    }

    [Theory]
    [InlineData("I do not know.")]
    [InlineData("{\"asks\":\"maybe\",\"title\":\"x\"}")]
    [InlineData(null)]
    public void AGarbageReplyWaitsInTriage(string? reply)
    {
        var engine = new FakeEngine(_ => reply);
        var outcome = new MailSorter(engine, "m", CorpusOwner.Masker()).Sort(Mail(), CancellationToken.None);

        Assert.Equal(MailPlace.Triage, outcome.Judgment.Place);
        Assert.NotNull(outcome.Failure);
    }

    [Fact]
    public void ThePromptIsShortAndTheUserTextHasItsLines()
    {
        Assert.True(SortingPrompt.System.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length < 900);

        var (_, engine) = Run(Reply("yes"));
        var user = engine.Requests[0].UserText;
        Assert.StartsWith("Received: Tuesday 1 December 2026 09:30 +01:00\nFrom: Billing <billing@example.net>\nTo: [OWNER_EMAIL]\nSubject: Votre facture\n\nText:\nBonjour [OWNER_NAME]", user);
    }
}
