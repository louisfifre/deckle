using System.Net;
using System.Net.Http;
using System.Text.Json.Nodes;
using Deckle.Anytype;
using Xunit;

namespace Deckle.Anytype.Tests;

// The plan's « objects » section as linked demo content: « object:<Name> »
// references resolved to ids, a single reference sent as an array for an
// « objects » property, an existing object found again by its recorded id, a
// reference to nothing refused before any call, and a body sent as blocks.
[Trait("Category", "unit")]
public sealed class SpacePlanObjectTests
{
    static string Id(char c) => "bafyrei" + new string(c, 52);

    // Answers a creation with the next id and an object read with an empty body;
    // keeps every creation body.
    sealed class Recorder : HttpMessageHandler
    {
        public List<JsonObject> Created = [];
        int _next;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            string answer;
            if (request.Method == HttpMethod.Post)
            {
                string text = await request.Content!.ReadAsStringAsync(ct);
                Created.Add(JsonNode.Parse(text)!.AsObject());
                answer = new JsonObject { ["id"] = Id((char)('a' + _next++)) }.ToJsonString();
            }
            else answer = new JsonObject { ["id"] = Id('z'), ["blocks"] = new JsonArray() }.ToJsonString();
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(answer, System.Text.Encoding.UTF8, "application/json"),
            };
        }
    }

    static JsonObject Plan(string objects) => JsonNode.Parse($$"""
    {
      "plan_version": 1,
      "properties": [
        { "key": "projects", "name": "Projects", "format": "objects" },
        { "key": "owner_note", "name": "Owner note", "format": "text" }
      ],
      "types": [ { "key": "ticket", "name": "Ticket", "plural_name": "Tickets", "layout": "basic",
                   "properties": [ "projects", "owner_note" ] } ],
      "pages": [ { "name": "Handbook", "blocks": [ { "type": "paragraph", "text": "Hello" } ] } ],
      "objects": {{objects}}
    }
    """)!.AsObject();

    static SpacePlanRead Live(SpacePlan plan, LivePlanRefs refs) => new(
        new JsonObject
        {
            ["properties"] = new JsonArray(plan.Manifest.Properties
                .Select(p => (JsonNode?)new JsonObject { ["key"] = p.Key, ["format"] = p.Format }).ToArray()),
        },
        refs, new Dictionary<string, string>(), [], new Dictionary<string, string>(), new Dictionary<string, string>());

    static async Task<Recorder> RunAsync(SpacePlan plan, LivePlanRefs refs, ISet<string>? existing = null)
    {
        var server = new Recorder();
        using var api = new AnytypeApiClient(
            new AnytypeCredentials("http://127.0.0.1:31012", "2025-11-08", "test-bearer", "space-1"), endpointTrust: null, server);
        SpacePlanRead live = Live(plan, refs);
        IReadOnlyList<PlanStep> steps = SpacePlanPlanner.Plan(plan, live.Plan, existing ?? new HashSet<string>(), true, false)
            .Where(s => s.Kind == "object_create").ToList();
        await new SpacePlanExecutor(api, new PlanApi(api.V2, "space-1"), live).RunAsync(steps, [], CancellationToken.None);
        return server;
    }

    [Fact]
    public async Task AReferenceBecomesTheIdOfTheObjectMadeBefore()
    {
        SpacePlan plan = SpacePlan.Parse(Plan("""
        [ { "type": "ticket", "name": "Alpha" },
          { "type": "ticket", "name": "Beta", "properties": { "projects": ["object:Alpha", "object:Handbook"], "owner_note": "object-ish text" } } ]
        """));
        var refs = new LivePlanRefs();
        refs.SetObject("Handbook", Id('h'));

        Recorder server = await RunAsync(plan, refs);

        JsonObject beta = server.Created[1]["properties"]!.AsObject();
        Assert.Equal([Id('a'), Id('h')], beta["projects"]!.AsArray().Select(n => n!.GetValue<string>()));
        // A string without the prefix goes unchanged.
        Assert.Equal("object-ish text", beta["owner_note"]!.GetValue<string>());
    }

    [Fact]
    public async Task ASingleReferenceToAnObjectsPropertyIsSentAsAnArray()
    {
        SpacePlan plan = SpacePlan.Parse(Plan("""
        [ { "type": "ticket", "name": "Alpha" },
          { "type": "ticket", "name": "Beta", "properties": { "projects": "object:Alpha" } } ]
        """));

        Recorder server = await RunAsync(plan, new LivePlanRefs());

        JsonArray projects = Assert.IsType<JsonArray>(server.Created[1]["properties"]!["projects"]);
        Assert.Equal([Id('a')], projects.Select(n => n!.GetValue<string>()));
    }

    [Fact]
    public async Task AReferenceToAnExistingObjectResolvesThroughItsRecordedId()
    {
        SpacePlan plan = SpacePlan.Parse(Plan("""
        [ { "type": "ticket", "name": "Alpha" },
          { "type": "ticket", "name": "Beta", "properties": { "projects": "object:Alpha" } } ]
        """));
        var refs = new LivePlanRefs();
        refs.SetObject("Alpha", Id('e'));

        Recorder server = await RunAsync(plan, refs, new HashSet<string> { "ticket|Alpha" });

        JsonObject only = Assert.Single(server.Created);
        Assert.Equal("Beta", only["properties"]!["name"]!.GetValue<string>());
        Assert.Equal(Id('e'), only["properties"]!["projects"]![0]!.GetValue<string>());
    }

    [Fact]
    public void TheValidatorRefusesAReferenceToNothingOrToALaterObject()
    {
        SpacePlan unknown = SpacePlan.Parse(Plan("""
        [ { "type": "ticket", "name": "Beta", "properties": { "projects": "object:Ghost" } } ]
        """));
        Assert.Contains(SpacePlanValidator.Validate(unknown), p => p.Contains("object:Ghost") && p.Contains("Beta"));

        SpacePlan later = SpacePlan.Parse(Plan("""
        [ { "type": "ticket", "name": "Beta", "properties": { "projects": ["object:Alpha"] } },
          { "type": "ticket", "name": "Alpha" } ]
        """));
        Assert.Contains(SpacePlanValidator.Validate(later), p => p.Contains("object:Alpha"));

        SpacePlan fine = SpacePlan.Parse(Plan("""
        [ { "type": "ticket", "name": "Alpha" },
          { "type": "ticket", "name": "Beta", "properties": { "projects": ["object:Alpha", "object:Handbook"] } } ]
        """));
        Assert.Empty(SpacePlanValidator.Validate(fine));
    }

    [Fact]
    public void TheValidatorRefusesAPropertyTheStructureDoesNotHave()
    {
        SpacePlan plan = SpacePlan.Parse(Plan("""
        [ { "type": "ticket", "name": "Alpha", "properties": { "nowhere": "x" } } ]
        """));
        Assert.Contains(SpacePlanValidator.Validate(plan), p => p.Contains("« nowhere »"));
    }

    [Fact]
    public async Task AnObjectBodyAndIconAreSentAsBlocks()
    {
        SpacePlan plan = SpacePlan.Parse(Plan("""
        [ { "type": "ticket", "name": "Alpha", "icon": { "format": "emoji", "emoji": "🏠" },
            "blocks": [ { "type": "heading_2", "text": "Why" }, { "type": "paragraph", "text": "Because." } ] } ]
        """));
        Assert.Empty(SpacePlanValidator.Validate(plan));

        Recorder server = await RunAsync(plan, new LivePlanRefs());

        JsonObject sent = Assert.Single(server.Created);
        JsonArray blocks = Assert.IsType<JsonArray>(sent["blocks"]);
        Assert.Equal(2, blocks.Count);
        Assert.Equal("heading_2", blocks[0]!["type"]!.GetValue<string>());
        Assert.Equal("Because.", blocks[1]!["text"]!.GetValue<string>());
        Assert.Equal("🏠", sent["icon"]!["emoji"]!.GetValue<string>());
        Assert.Equal("none", sent["template"]!.GetValue<string>());
    }
}
