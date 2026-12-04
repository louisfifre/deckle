using System.Text.Json;
using Deckle.Llm;
using Deckle.Mail.Sorting.Extraction;

namespace Deckle.Mail.Sorting.Tests;

/// <summary>The values that identify the owner in the synthetic corpus.</summary>
internal static class CorpusOwner
{
    public static readonly (string Tag, string Value)[] Values =
    [
        ("OWNER_EMAIL", "camille@example.com"),
        ("OWNER_EMAIL", "achats@example.com"),
        ("OWNER_EMAIL", "camille.martin@example.org"),
        ("OWNER_NAME", "Camille Martin"),
        ("OWNER_PHONE", "06 39 98 12 34"),
        ("OWNER_ADDRESS", "12 rue des Exemples"),
    ];

    public static Masker Masker() => new(Values);
}

/// <summary>Answers a fixed reply (or throws, or returns no text) and records the requests.</summary>
internal sealed class FakeEngine(Func<GenerationRequest, string?> answer) : IGenerationEngine
{
    public List<GenerationRequest> Requests { get; } = [];

    public static FakeEngine Replying(string reply) => new(_ => reply);

    public GenerationResult Generate(GenerationRequest request, CancellationToken cancellationToken)
    {
        Requests.Add(request);
        return new GenerationResult(answer(request), 5, 0, 0, 0, 10, 20);
    }
}

/// <summary>Answers the facts a corpus case's expected.json implies (without any deadline: it has no quote).</summary>
internal sealed class OracleEngine(Expected expected) : IGenerationEngine
{
    public GenerationResult Generate(GenerationRequest request, CancellationToken cancellationToken)
    {
        var word = expected.TitleMentionsAny.FirstOrDefault() ?? "mail";
        var (asks, changes, reason) = expected.Place switch
        {
            MailPlace.Triage => ("yes", false, "null"),
            MailPlace.Information => ("no", true, "null"),
            _ => ("no", false, expected.SetAsideReason switch
            {
                SetAsideReason.Newsletter => "newsletter",
                SetAsideReason.Promotion => "promotion",
                SetAsideReason.Receipt => "receipt",
                _ => "no_action_needed",
            }),
        };

        var reply = JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["asks"] = asks,
            ["changes_something"] = changes,
            ["set_aside_reason"] = reason,
            ["title"] = "Mail about " + word,
            ["deadline"] = null,
            ["matter_numbers"] = expected.MatterNumbers,
        });
        return new GenerationResult(reply, 1, 0, 0, 0, 0, 0);
    }
}

/// <summary>Answers the recorded reply of the case being sorted: <c>&lt;folder&gt;/&lt;id&gt;.reply.txt</c>, with an optional first line <c># ms=n</c>.</summary>
internal sealed class ReplayEngine(string folder) : IGenerationEngine
{
    public string CurrentId { get; set; } = "";

    public GenerationResult Generate(GenerationRequest request, CancellationToken cancellationToken)
    {
        var path = Path.Combine(folder, CurrentId + ".reply.txt");
        if (!File.Exists(path))
        {
            throw new FileNotFoundException("no recorded reply", path);
        }

        var text = File.ReadAllText(path);
        long ms = 0;
        if (text.StartsWith("# ms=", StringComparison.Ordinal))
        {
            var end = text.IndexOf('\n');
            var line = end < 0 ? text : text[..end];
            long.TryParse(line["# ms=".Length..].Trim(), out ms);
            text = end < 0 ? "" : text[(end + 1)..];
        }

        return new GenerationResult(text, ms, 0, 0, 0, 0, 0);
    }
}
