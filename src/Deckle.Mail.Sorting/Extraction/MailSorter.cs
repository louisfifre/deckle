using System.Text.RegularExpressions;
using Deckle.Llm;
using Deckle.Mail.Sorting.Reading;

namespace Deckle.Mail.Sorting.Extraction;

public sealed record SortOutcome(MailJudgment Judgment, MailFacts? Facts, GenerationResult? Generation, string? Failure);

public sealed class MailSorter(IGenerationEngine engine, string model, Masker masker)
{
    public SortOutcome Sort(ReadMail mail, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(mail);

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

        var deadline = facts.Deadline is { } stated && Quoted(stated.Quote, maskedText, maskedSubject)
            ? new Deadline(stated.Date, stated.Time)
            : null;

        var numbers = facts.MatterNumbers
            .Where(number => Contains(maskedText, number) || Contains(maskedSubject, number))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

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
