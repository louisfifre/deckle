using System.Text.Json;
using System.Text.Json.Serialization;
using Xunit;

namespace Deckle.Mail.Sorting.Tests;

/// <summary>The synthetic mails beside the test assembly, each with what a correct sort must find.</summary>
internal static class Corpus
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Skip,
    };

    private static string Folder => Path.Combine(AppContext.BaseDirectory, "Corpus");

    public static IReadOnlyList<string> AllIds() =>
        Directory.Exists(Folder)
            ? Directory.EnumerateFiles(Folder, "*.eml").Select(path => Path.GetFileNameWithoutExtension(path)!).Order(StringComparer.Ordinal).ToList()
            : [];

    public static IReadOnlyList<CorpusCase> All() => AllIds().Select(Load).ToList();

    /// <summary>The ids as theory data, one test per mail.</summary>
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
        var json = File.ReadAllText(Path.Combine(Folder, id + ".expected.json"));
        var expected = JsonSerializer.Deserialize<Expected>(json, Json)
            ?? throw new InvalidDataException($"{id}: the expected file is empty.");
        return new CorpusCase(id, Path.Combine(Folder, id + ".eml"), expected);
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
