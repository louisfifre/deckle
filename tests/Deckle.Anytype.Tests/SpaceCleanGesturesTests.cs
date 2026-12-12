using System.Net;
using System.Net.Http;
using System.Text.Json.Nodes;
using Deckle.Anytype;
using Xunit;

namespace Deckle.Anytype.Tests;

// The cleaning of a fresh space against a fake backend that keeps state: what
// the preview lists, what the apply removes, and what it says when the server
// answers 200 to a removal it does not do (measured on 2026-12-02).
[Trait("Category", "unit")]
public sealed class SpaceCleanGesturesTests
{
    const string Space = "trial";
    static readonly string ExampleTemplate = "bafyrei" + new string('a', 52);
    static readonly string WeeklyTemplate = "bafyrei" + new string('b', 52);
    static readonly string MyTemplate = "bafyrei" + new string('c', 52);

    // A fresh space as the proof read it, plus what a plan or a person adds.
    sealed class FreshSpace : HttpMessageHandler
    {
        public HashSet<string> Types = ["page", "collection", "template", "note", "project", "task", "audio", "ticket"];
        public HashSet<string> Properties = ["creator", "description", "done", "camera", "aperture", "status", "tag", "due_date", "ticket_state"];
        // id -> (name, for, shipped by the app)
        public Dictionary<string, (string Name, string For, bool Shipped)> Templates = new()
        {
            [ExampleTemplate] = ("Project example", "project", true),
            [WeeklyTemplate] = ("Weekly Plan", "page", true),
            [MyTemplate] = ("Ticket", "ticket", false),
        };
        // Removals the server answers 200 to and does not do.
        public HashSet<string> KeptByServer = ["page", "collection", "template", "audio", "creator", "description", "done"];
        public List<string> Deletes = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            string path = request.RequestUri!.AbsolutePath;
            string tail = path[(path.IndexOf("/v2/spaces/", StringComparison.Ordinal) + "/v2/spaces/".Length)..];
            string[] parts = tail.Split('/').Skip(1).Select(Uri.UnescapeDataString).ToArray();
            await Task.Yield();

            if (request.Method == HttpMethod.Get)
                return parts switch
                {
                    ["types"] => List(Types.Select(k => new JsonObject { ["key"] = k })),
                    ["properties"] => List(Properties.Select(k => new JsonObject { ["key"] = k })),
                    ["templates"] => List(Templates.Select(t => new JsonObject { ["id"] = t.Key, ["name"] = t.Value.Name, ["template_for"] = t.Value.For })),
                    ["objects", var id] when Templates.TryGetValue(id, out var t) => Json(new JsonObject
                    {
                        ["id"] = id,
                        ["properties"] = t.Shipped ? new JsonObject { ["import_type"] = "pb" } : new JsonObject { ["origin"] = "api" },
                    }),
                    _ => new HttpResponseMessage(HttpStatusCode.NotFound),
                };

            if (request.Method == HttpMethod.Delete)
            {
                Deletes.Add(string.Join('/', parts));
                string key = parts[1];
                if (!KeptByServer.Contains(key))
                    _ = parts[0] switch
                    {
                        "types" => Types.Remove(key),
                        "properties" => Properties.Remove(key),
                        _ => Templates.Remove(key),
                    };
                return Json(new JsonObject { ["id"] = key });
            }
            return new HttpResponseMessage(HttpStatusCode.MethodNotAllowed);
        }

        static HttpResponseMessage List(IEnumerable<JsonObject> rows) =>
            Json(new JsonObject { ["data"] = new JsonArray(rows.ToArray<JsonNode?>()), ["has_more"] = false });

        static HttpResponseMessage Json(JsonObject body) =>
            new(HttpStatusCode.OK) { Content = new StringContent(body.ToJsonString(), System.Text.Encoding.UTF8, "application/json") };
    }

    static (SpaceCleanGestures Clean, FreshSpace Server, AnytypeApiClient Api) Build()
    {
        var server = new FreshSpace();
        var api = new AnytypeApiClient(
            new AnytypeCredentials("http://127.0.0.1:31012", "2025-11-08", "test-bearer", "space-1"), endpointTrust: null, server);
        var aliases = new AnytypeSpaceAliases(new Dictionary<string, string> { [Space] = "space-1" });
        return (new SpaceCleanGestures(api, aliases), server, api);
    }

    static string[] Listed(SpaceCleanPreview preview) => preview.Removals.Select(r => r.Kind + ":" + r.Key).Order().ToArray();

    [Fact]
    public async Task PreviewListsWhatTheAppShippedAndTheOwnerCanRemoveButKeepsDeckleKeys()
    {
        var (clean, _, api) = Build();
        using var _ = api;

        SpaceCleanPreview preview = await clean.PreviewAsync(Space, keep: null);

        string[] expected = new[] { "type_delete:note" }
            .Concat(new[] { "aperture", "camera", "due_date", "status" }.Select(k => "property_delete:" + k))
            .Concat(new[] { ExampleTemplate, WeeklyTemplate }.Select(k => "template_delete:" + k))
            .Order().ToArray();
        Assert.Equal(expected, Listed(preview));
        foreach (string key in SpaceCleanGestures.DefaultKeep)
            Assert.Contains(preview.Kept, line => line.StartsWith(key + " :", StringComparison.Ordinal));
        Assert.Contains("Irréversible", preview.Rendered);
    }

    [Fact]
    public async Task AnEmptyKeepAlsoListsTheKeysDeckleUses()
    {
        var (clean, _, api) = Build();
        using var _ = api;

        SpaceCleanPreview preview = await clean.PreviewAsync(Space, keep: []);

        foreach (string key in SpaceCleanGestures.DefaultKeep)
            Assert.Contains(preview.Removals, r => r.Key == key);
    }

    [Fact]
    public async Task ApplyRemovesTheListAndLeavesWhatAPlanOrAPersonMade()
    {
        var (clean, server, api) = Build();
        using var _ = api;
        SpaceCleanPreview preview = await clean.PreviewAsync(Space, keep: null);

        string outcome = await clean.ApplyAsync(Space, preview.PreviewId, keep: null, confirm: true);

        Assert.Contains("L'espace est propre", outcome);
        Assert.Empty((await clean.PreviewAsync(Space, keep: null)).Removals);
        Assert.Contains("ticket", server.Types);
        Assert.Contains("ticket_state", server.Properties);
        Assert.Contains(MyTemplate, server.Templates.Keys);
        Assert.All(SpaceCleanGestures.DefaultKeep, key => Assert.True(server.Types.Contains(key) || server.Properties.Contains(key), key));
        Assert.DoesNotContain(server.Deletes, d => d.EndsWith("/page", StringComparison.Ordinal) || d.EndsWith("/creator", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ApplySaysWhatTheServerKeptDespiteItsAnswer()
    {
        var (clean, server, api) = Build();
        using var _ = api;
        server.KeptByServer.Add("note");
        SpaceCleanPreview preview = await clean.PreviewAsync(Space, keep: null);

        string outcome = await clean.ApplyAsync(Space, preview.PreviewId, keep: null, confirm: true);

        Assert.Contains("resté malgré la réponse du serveur : type note", outcome);
    }

    [Fact]
    public async Task ApplyRefusesWithoutConfirmationOrOnAChangedSpace()
    {
        var (clean, server, api) = Build();
        using var _ = api;
        SpaceCleanPreview preview = await clean.PreviewAsync(Space, keep: null);

        await Assert.ThrowsAsync<InvalidOperationException>(() => clean.ApplyAsync(Space, preview.PreviewId, null, confirm: false));
        server.Properties.Add("artist");
        await Assert.ThrowsAsync<InvalidOperationException>(() => clean.ApplyAsync(Space, preview.PreviewId, null, confirm: true));
        Assert.Empty(server.Deletes);
    }
}
