using System.Text.RegularExpressions;
using Deckle.Llm;
using Deckle.Mail.Sorting.Reading;

namespace Deckle.Mail.Sorting.Extraction;

/// <summary>What sorting one mail gave: the judgment for the core, and what led to it.</summary>
/// <param name="Failure">Why the model's answer could not be used, or null.</param>
public sealed record SortOutcome(MailJudgment Judgment, MailFacts? Facts, GenerationResult? Generation, string? Failure);

/// <summary>One model call per mail returns typed facts; rules turn them into the core's judgment.</summary>
public sealed class MailSorter(IGenerationEngine engine, string model, Masker masker)
{
    public SortOutcome Sort(ReadMail mail, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(mail);

        // Nothing to read, so nothing to ask: no call, and the call is saved.
        if (mail.Unreadable is { } unreadable)
        {
            return new SortOutcome(MailJudgment.CouldNotRead(unreadable), null, null, null);
        }

        var subject = mail.Envelope.SubjectLine;
        var fallbackTitle = string.IsNullOrWhiteSpace(subject) ? "(no subject)" : subject.Trim();
        var maskedText = masker.Mask(mail.Text);
        var maskedSubject = masker.Mask(subject);
        var request = new GenerationRequest(
            model,
            SortingPrompt.System,
            SortingPrompt.UserText(mail, maskedText, masker),
            Label: "mail-sort",
            Temperature: 0,
            Cache: PromptCacheScope.SystemPrompt,
            JsonSchema: SortingPrompt.ResponseSchema,
            MaxOutputTokens: SortingPrompt.MaxReplyTokens);

        GenerationResult generation;
        try
        {
            generation = engine.Generate(request, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return Failed(fallbackTitle, null, "the engine failed: " + exception.Message);
        }

        if (generation.Text is null)
        {
            return Failed(fallbackTitle, generation, "the engine returned no text");
        }

        MailFacts facts;
        try
        {
            facts = MailFacts.Parse(generation.Text);
        }
        catch (FormatException exception)
        {
            return Failed(fallbackTitle, generation, "the reply is unusable: " + exception.Message);
        }

        var title = masker.Unmask(facts.Title).Trim();
        if (title.Length == 0)
        {
            title = fallbackTitle;
        }

        // A deadline only when the text states one: a quote the text does not
        // hold means the date is the model's invention. An empty quote proves nothing.
        var deadline = facts.Deadline is { } stated && Quoted(stated.Quote, maskedText, maskedSubject)
            ? new Deadline(stated.Date, stated.Time)
            : null;

        // A matter number joins mails into one subject: a wrong one would merge
        // two affairs, so only numbers written in the mail are kept.
        var numbers = facts.MatterNumbers
            .Where(number => Contains(maskedText, number) || Contains(maskedSubject, number))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        // Doubt keeps a mail out of the set-aside: with a reason it is set aside
        // doubtful (the core sends it to Triage); without one, it simply asks.
        var judgment = facts.Asks switch
        {
            Asking.Yes => MailJudgment.Asks(title, deadline),
            Asking.Unsure when facts.SetAsideReason is { } reason => MailJudgment.SetAside(reason, title, doubtful: true),
            Asking.Unsure => MailJudgment.Asks(title, deadline),
            _ when facts.ChangesSomething => MailJudgment.Informs(title),
            _ => MailJudgment.SetAside(facts.SetAsideReason ?? SetAsideReason.NoActionNeeded, title),
        };

        return new SortOutcome(judgment with { MatterNumbers = numbers }, facts, generation, null);
    }

    // A mail the sort could not judge waits with the requests, never set aside.
    private static SortOutcome Failed(string title, GenerationResult? generation, string failure) =>
        new(MailJudgment.Asks(title), null, generation, failure);

    private static bool Quoted(string quote, string text, string subject)
    {
        var wanted = Normalise(quote);
        return wanted.Length > 0
            && (Normalise(text).Contains(wanted, StringComparison.OrdinalIgnoreCase)
                || Normalise(subject).Contains(wanted, StringComparison.OrdinalIgnoreCase));
    }

    private static bool Contains(string haystack, string number) =>
        number.Length > 0 && haystack.Contains(number, StringComparison.OrdinalIgnoreCase);

    private static string Normalise(string text) => Regex.Replace(text, @"\s+", " ").Trim();
}
