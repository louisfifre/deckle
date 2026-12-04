using System.Globalization;
using System.Text;
using Deckle.Llm;
using Deckle.Llm.Rewrite;
using Deckle.Mail.Sorting.Extraction;
using Deckle.Mail.Sorting.Reading;
using Deckle.Security;
using Xunit;

namespace Deckle.Mail.Sorting.Tests;

/// <summary>
/// A measurement, not a test: sorts the whole corpus with a real model and writes a report.
/// DECKLE_MAIL_EVAL picks the engine: claude:&lt;model&gt;, openai:&lt;endpoint&gt;|&lt;model&gt;,
/// ollama:&lt;endpoint&gt;|&lt;model&gt;, dump:&lt;folder&gt;, replay:&lt;folder&gt;.
/// claude: calls through the Claude provider of Deckle's settings, with the key
/// Deckle stores for it, as a rewrite does; with no key stored the measure is skipped.
/// DECKLE_MAIL_EVAL_SET picks the set: Corpus (the default, the set the prompt was tuned on) or HeldOut.
/// DECKLE_MAIL_EVAL_OUT is the path of the Markdown report.
/// </summary>
[Trait("Category", "evaluation")]
public class SortingEvaluation
{
    private sealed record Row(
        CorpusCase Case, SortOutcome Outcome, MailPlace Place, SetAsideReason? Reason, bool PlaceOk, bool Lost,
        string DeadlineExpected, string DeadlineGot, string DeadlineKind, bool TitleOk, int NumbersExpected, int NumbersFound);

    [Fact]
    public void SortTheCorpusWithARealModel()
    {
        var setting = Environment.GetEnvironmentVariable("DECKLE_MAIL_EVAL");
        Assert.SkipUnless(!string.IsNullOrWhiteSpace(setting), "Set DECKLE_MAIL_EVAL (claude:<model>, openai:<endpoint>|<model>, ollama:<endpoint>|<model>, dump:<folder>, replay:<folder>) to measure.");
        setting = setting!.Trim();
        var colon = setting.IndexOf(':');
        var kind = colon < 0 ? setting : setting[..colon];
        var argument = colon < 0 ? "" : setting[(colon + 1)..];

        var masker = CorpusOwner.Masker();
        // One set per measure: the two are never mixed, or the tuned set would flatter the held-out one.
        var set = Environment.GetEnvironmentVariable("DECKLE_MAIL_EVAL_SET") is { Length: > 0 } named ? named.Trim() : Corpus.First;
        if (set is not (Corpus.First or Corpus.HeldOut))
        {
            throw new InvalidOperationException($"DECKLE_MAIL_EVAL_SET \"{set}\" is not {Corpus.First} or {Corpus.HeldOut}.");
        }

        var cases = Corpus.All(set);

        if (kind == "dump")
        {
            Directory.CreateDirectory(argument);
            File.WriteAllText(Path.Combine(argument, "system.txt"), SortingPrompt.System);
            foreach (var corpusCase in cases)
            {
                var read = CorpusChainTests.ReadCase(corpusCase);
                File.WriteAllText(
                    Path.Combine(argument, corpusCase.Id + ".user.txt"),
                    SortingPrompt.UserText(read, masker.Mask(read.Text), masker));
            }

            return;
        }

        ReplayEngine? replay = null;
        string model;
        IGenerationEngine engine;
        switch (kind)
        {
            case "claude":
                model = argument;
                engine = StoredClaude();
                break;
            case "openai":
                (var openAiEndpoint, model) = Split(argument);
                engine = new OpenAiCompatibleEngine(openAiEndpoint, () => Environment.GetEnvironmentVariable("DECKLE_MAIL_EVAL_KEY"));
                break;
            case "ollama":
                (var ollamaEndpoint, model) = Split(argument);
                engine = new OllamaEngine(ollamaEndpoint);
                break;
            case "replay":
                model = "replay";
                engine = replay = new ReplayEngine(argument);
                break;
            default:
                throw new InvalidOperationException($"DECKLE_MAIL_EVAL \"{setting}\" is not claude:, openai:, ollama:, dump: or replay:.");
        }

        var sorter = new MailSorter(engine, model, masker);
        var rows = new List<Row>();
        foreach (var corpusCase in cases)
        {
            if (replay is not null)
            {
                replay.CurrentId = corpusCase.Id;
            }

            var read = CorpusChainTests.ReadCase(corpusCase);
            var outcome = sorter.Sort(read, CancellationToken.None);
            rows.Add(Evaluate(corpusCase, read, outcome));
        }

        var report = Report(setting, set, rows);
        var path = Environment.GetEnvironmentVariable("DECKLE_MAIL_EVAL_OUT");
        if (string.IsNullOrWhiteSpace(path))
        {
            path = Path.Combine(AppContext.BaseDirectory, "mail-sorting-evaluation.md");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllText(path, report);
        TestContext.Current.SendDiagnosticMessage("Sorting evaluation written to " + path);
    }

    // The real call to Claude is played only once the owner has stored a key in
    // Deckle: the engine comes from the provider list and the vault a rewrite uses.
    private static IGenerationEngine StoredClaude()
    {
        var providers = LlmSettingsService.Instance.Current.Providers;
        var claude = providers.FirstOrDefault(provider => provider.Kind == LlmProviderKind.Claude && provider.Enabled);
        Assert.SkipWhen(claude is null, "No enabled Claude provider in Deckle's settings.");
        Assert.SkipUnless(
            SecretVault.CreateDefault().Contains(LlmProviderSecrets.ApiKeyName(claude!.Id)),
            "No Claude key is stored in Deckle: the real call waits for one.");
        return LlmProviderEngines.CreateDefault(() => providers).Resolve(claude.Id)!;
    }

    private static (string Endpoint, string Model) Split(string argument)
    {
        var bar = argument.LastIndexOf('|');
        return bar < 0 ? throw new InvalidOperationException("Expected <endpoint>|<model>.") : (argument[..bar], argument[(bar + 1)..]);
    }

    private static Row Evaluate(CorpusCase corpusCase, ReadMail read, SortOutcome outcome)
    {
        var expected = corpusCase.Expected;
        var place = CorpusChainTests.CorePlace(read, outcome.Judgment);
        var reason = place == MailPlace.SetAside ? outcome.Judgment.SetAsideReason : null;
        var placeOk = place == expected.Place || expected.AcceptablePlaces.Contains(place);
        var lost = place == MailPlace.SetAside && expected.Place != MailPlace.SetAside;

        var want = expected.Deadline;
        var got = outcome.Judgment.Deadline;
        var deadlineKind = (want, got) switch
        {
            (null, null) => "none",
            (null, _) => "invented",
            (_, null) => "missed",
            _ => want.Day == got.Day && want.Time == got.Time ? "exact" : "wrong",
        };

        var title = outcome.Judgment.Sentence ?? "";
        var titleOk = expected.TitleMentionsAny.Any(word => title.Contains(word, StringComparison.OrdinalIgnoreCase));
        var found = expected.MatterNumbers.Count(number => outcome.Judgment.MatterNumbers.Contains(number, StringComparer.OrdinalIgnoreCase));
        return new Row(corpusCase, outcome, place, reason, placeOk, lost, Show(want?.Day, want?.Time), Show(got?.Day, got?.Time), deadlineKind, titleOk, expected.MatterNumbers.Count, found);
    }

    private static string Show(DateOnly? day, TimeOnly? time) =>
        day is null ? "-" : day.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + (time is null ? "" : " " + time.Value.ToString("HH:mm", CultureInfo.InvariantCulture));

    private static string Report(string setting, string set, List<Row> rows)
    {
        var n = rows.Count;
        string Percent(int count, int total) => total == 0 ? "n/a" : $"{count} ({100.0 * count / total:0.#} %)";

        var expectedSetAside = rows.Where(r => r.Case.Expected.Place == MailPlace.SetAside).ToList();
        var lost = rows.Where(r => r.Lost).ToList();
        var failures = rows.Where(r => r.Outcome.Failure is not null).ToList();
        var times = rows.Where(r => r.Outcome.Generation is not null).Select(r => r.Outcome.Generation!.Value.TotalMs).Order().ToList();
        var numbersExpected = rows.Sum(r => r.NumbersExpected);
        var promptTokens = rows.Sum(r => (long)(r.Outcome.Generation?.PromptTokens ?? 0) + (r.Outcome.Generation?.CacheReadTokens ?? 0) + (r.Outcome.Generation?.CacheWriteTokens ?? 0));
        var outputTokens = rows.Sum(r => (long)(r.Outcome.Generation?.EvalTokens ?? 0));

        var text = new StringBuilder();
        text.Append("# Mail sorting evaluation\n\n");
        text.Append($"Engine: `{(setting.StartsWith("claude:", StringComparison.Ordinal) || setting.StartsWith("replay:", StringComparison.Ordinal) ? setting : setting.Split('|').Last())}`\n\n");
        text.Append("## Summary\n\n");
        text.Append($"- Cases: {n}\n");
        text.Append($"- Place correct (exact or acceptable): {Percent(rows.Count(r => r.PlaceOk), n)}\n");
        text.Append($"- LOST mails (expected Triage or Information, judged SetAside without doubt): {lost.Count}{(lost.Count == 0 ? "" : " — " + string.Join(", ", lost.Select(r => r.Case.Id)))}\n");
        text.Append($"- Set-aside reason correct among expected SetAside: {Percent(expectedSetAside.Count(r => r.Reason == r.Case.Expected.SetAsideReason), expectedSetAside.Count)}\n");
        text.Append($"- Deadline: exact {rows.Count(r => r.DeadlineKind == "exact")}, wrong {rows.Count(r => r.DeadlineKind == "wrong")}, invented {rows.Count(r => r.DeadlineKind == "invented")}, missed {rows.Count(r => r.DeadlineKind == "missed")}\n");
        text.Append($"- Matter numbers recall: {Percent(rows.Sum(r => r.NumbersFound), numbersExpected)}\n");
        // An unreadable mail has no title to judge.
        var titled = rows.Where(r => r.Outcome.Judgment.Unreadable is null).ToList();
        text.Append($"- Title mentions one of titleMentionsAny (readable mails): {Percent(titled.Count(r => r.TitleOk), titled.Count)}\n");
        text.Append($"- Failures (engine error or unparsable reply): {failures.Count}{(failures.Count == 0 ? "" : " — " + string.Join("; ", failures.Select(r => r.Case.Id + ": " + r.Outcome.Failure)))}\n");
        text.Append(times.Count == 0
            ? "- Time per mail: n/a\n"
            : $"- Time per mail: median {times[times.Count / 2]} ms, max {times[^1]} ms\n");
        text.Append($"- Tokens: prompt {promptTokens}, output {outputTokens}\n\n");

        text.Append("## Cases\n\n");
        text.Append("| id | expected | got | deadline expected | deadline got | place | reason | deadline | title | title got |\n");
        text.Append("|---|---|---|---|---|---|---|---|---|---|\n");
        foreach (var r in rows)
        {
            var expected = r.Case.Expected;
            var wantReason = expected.Place == MailPlace.SetAside ? $"{expected.Place}/{expected.SetAsideReason}" : expected.Place.ToString();
            var gotText = r.Place == MailPlace.SetAside ? $"{r.Place}/{r.Reason}" : r.Place.ToString();
            if (r.Outcome.Judgment.Doubtful)
            {
                gotText += " (doubtful)";
            }

            var reasonMark = expected.Place == MailPlace.SetAside ? Mark(r.Reason == expected.SetAsideReason) : "";
            var title = (r.Outcome.Judgment.Sentence ?? "(unreadable)").Replace("|", "\\|").Replace("\n", " ");
            text.Append($"| {r.Case.Id} | {wantReason} | {gotText} | {r.DeadlineExpected} | {r.DeadlineGot} | {(r.Lost ? "LOST" : Mark(r.PlaceOk))} | {reasonMark} | {(r.DeadlineKind == "none" ? "" : r.DeadlineKind)} | {Mark(r.TitleOk)} | {title} |\n");
        }

        return text.ToString();
    }

    private static string Mark(bool ok) => ok ? "ok" : "no";
}
