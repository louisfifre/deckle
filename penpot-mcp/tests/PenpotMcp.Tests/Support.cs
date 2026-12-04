using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using PenpotMcp.Penpot;

namespace PenpotMcp.Tests;

public static class Fixtures
{
    public static readonly Guid FileId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    public static readonly Guid ProjectId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    public static readonly Guid Page1 = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001");
    public static readonly Guid Page2 = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000002");
    public static readonly Guid Board = Guid.Parse("bbbbbbbb-0000-0000-0000-000000000001");
    public static readonly Guid Rectangle = Guid.Parse("bbbbbbbb-0000-0000-0000-000000000002");
    public static readonly Guid Text = Guid.Parse("bbbbbbbb-0000-0000-0000-000000000003");

    public static string Path(string name) => System.IO.Path.Combine(AppContext.BaseDirectory, "Recorded", name);

    /// <summary>The recorded reply: the "reply" member of the fixture file ("_source" says where it comes from).</summary>
    public static string Reply(string name) =>
        JsonNode.Parse(File.ReadAllText(Path(name)))!["reply"]!.ToJsonString();

    public static JsonObject Json(string name) => JsonNode.Parse(File.ReadAllText(Path(name)))!.AsObject();
}

public sealed class FakeHandler : HttpMessageHandler
{
    public sealed record Seen(HttpMethod Method, Uri Uri, string? Authorization, string? Accept, string Body);

    public List<Seen> Requests { get; } = [];
    private readonly Dictionary<string, (HttpStatusCode Status, string Body)> _answers = [];

    public FakeHandler Answer(string command, string fixture, HttpStatusCode status = HttpStatusCode.OK)
    {
        _answers[command] = (status, Fixtures.Reply(fixture));
        return this;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(ct);
        Requests.Add(new Seen(request.Method, request.RequestUri!, request.Headers.Authorization?.ToString(),
            request.Headers.Accept.ToString(), body));
        var command = request.RequestUri!.Segments[^1];
        var (status, text) = _answers.TryGetValue(command, out var a) ? a : (HttpStatusCode.NotFound, "{}");
        return new HttpResponseMessage(status) { Content = new StringContent(text, Encoding.UTF8, "application/json") };
    }

    public PenpotApi Api(string token = "x") =>
        new(new HttpClient(this) { BaseAddress = new Uri("http://penpot.test/") }, token);
}

/// <summary>Reads back a transit+json body the way the fakes expect JSON: "~:kebab" keys to camelCase, "~u" uuids and "~~" escapes to plain strings.</summary>
public static class TransitBody
{
    // Re-parsed so that its values read as parsed JSON does (GetValue<Guid> on a string).
    public static JsonObject Parse(string body) => JsonNode.Parse(Decode(JsonNode.Parse(body))!.ToJsonString())!.AsObject();

    private static JsonNode? Decode(JsonNode? node) => node switch
    {
        JsonObject o when o.Count == 1 && o["~#set"] is JsonArray set =>
            new JsonArray(set.Select(n => (JsonNode)JsonValue.Create(n!.GetValue<string>().TrimStart('~', ':'))!).ToArray()),
        JsonObject o when o.Count == 1 && (o["~#rect"] ?? o["~#point"]) is JsonObject record => Decode(record),
        JsonObject o => new JsonObject(o.Select(kv => KeyValuePair.Create(Camel(kv.Key), Decode(kv.Value)))),
        JsonArray a => new JsonArray(a.Select(Decode).ToArray()),
        JsonValue v when v.TryGetValue<string>(out var s) => JsonValue.Create(
            s.StartsWith("~u", StringComparison.Ordinal) || s.StartsWith("~:", StringComparison.Ordinal) ? s[2..] : s.StartsWith('~') ? s[1..] : s),
        _ => node?.DeepClone(),
    };

    private static string Camel(string key)
    {
        if (key.StartsWith("~:", StringComparison.Ordinal)) key = key[2..];
        var sb = new StringBuilder(key.Length);
        for (var i = 0; i < key.Length; i++)
        {
            if (key[i] == '-' && i + 1 < key.Length) sb.Append(char.ToUpperInvariant(key[++i]));
            else sb.Append(key[i]);
        }
        return sb.ToString();
    }
}
