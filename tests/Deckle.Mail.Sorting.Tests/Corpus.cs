using System.Text.Json;
using System.Text.Json.Serialization;
using Xunit;

namespace Deckle.Mail.Sorting.Tests;

/// <summary>
/// The synthetic mails beside the test assembly, each with what a correct sort must find.
/// Two sets that are never mixed in a measure: <c>Corpus</c>, the first set, on which the
/// sorting prompt was tuned, and <c>HeldOut</c>, written later by authors who never saw the
/// prompt, so that a measure on it is honest. The reading and masking tests run on both.
/// </summary>
internal static class Corpus
{
    public const string First = "Corpus";
    public const string HeldOut = "HeldOut";

    private static readonly string[] Sets = [First, HeldOut];

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Skip,
    };

    private static string Folder(string set) => Path.Combine(AppContext.BaseDirectory, set);

    /// <summary>The ids of one set, or of both when <paramref name="set"/> is null.</summary>
    public static IReadOnlyList<string> AllIds(string? set = null) =>
        (set is null ? Sets : [set])
            .Where(name => Directory.Exists(Folder(name)))
            .SelectMany(name => Directory.EnumerateFiles(Folder(name), "*.eml"))
            .Select(path => Path.GetFileNameWithoutExtension(path)!)
            .Order(StringComparer.Ordinal)
            .ToList();

    public static IReadOnlyList<CorpusCase> All(string? set = null) => AllIds(set).Select(Load).ToList();

    /// <summary>The ids of both sets as theory data, one test per mail.</summary>
    public static TheoryData<string> Ids()
    {
        var data = new TheoryData<string>();
        foreach (var id in AllIds())
        {
            data.Add(id);
        }

        return data;
    }

    public static CorpusCase Load(string id)
    {
        var folder = Sets.Select(Folder).FirstOrDefault(path => File.Exists(Path.Combine(path, id + ".eml")))
            ?? throw new FileNotFoundException($"{id}: no such case in any set.");
        var json = File.ReadAllText(Path.Combine(folder, id + ".expected.json"));
        var expected = JsonSerializer.Deserialize<Expected>(json, Json)
            ?? throw new InvalidDataException($"{id}: the expected file is empty.");
        return new CorpusCase(id, Path.Combine(folder, id + ".eml"), expected);
    }
}

internal sealed record CorpusCase(string Id, string EmlPath, Expected Expected);

internal sealed record Expected(
    string Language,
    string Kind,
    string Why,
    MailPlace Place,
    IReadOnlyList<MailPlace> AcceptablePlaces,
    SetAsideReason? SetAsideReason,
    ExpectedDeadline? Deadline,
    IReadOnlyList<string> MatterNumbers,
    IReadOnlyList<string> TitleMentionsAny,
    ExpectedReading Reading);

internal sealed record ExpectedDeadline(DateOnly Day, TimeOnly? Time);

internal sealed record ExpectedReading(
    bool HasAttachment,
    bool SenderVerified,
    UnreadableReason? Unreadable,
    bool BulkHeaders,
    bool AutoReply,
    string? TextContains);
