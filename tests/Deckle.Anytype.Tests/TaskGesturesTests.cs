using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Deckle.Anytype;
using Deckle.TestSupport;
using Xunit;

namespace Deckle.Anytype.Tests;

[Trait("Category", "integration")]
public class TaskGesturesTests
{
    const string TaskId = "bafyreitaskaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    static CancellationToken Ct => TestContext.Current.CancellationToken;

    static TaskGestures NewGestures(FakeAnytypeServer server, FakeV2Handler? v2 = null, bool withSlot = false)
    {
        if (withSlot)
        {
            server.OnListProperties(new JsonObject
            {
                ["data"] = new JsonArray(new JsonObject
                {
                    ["id"] = SlotPropertyId, ["key"] = "slot", ["name"] = "Créneau", ["format"] = "select",
                }),
                ["pagination"] = new JsonObject { ["has_more"] = false },
            });
            server.OnListPropertyTags(SlotPropertyId, new JsonObject
            {
                ["data"] = new JsonArray(
                    new JsonObject { ["key"] = "cap", ["name"] = "Cap" },
                    new JsonObject { ["key"] = "passion", ["name"] = "Passion" }),
                ["pagination"] = new JsonObject { ["has_more"] = false },
            });
        }
        else
        {
            server.OnListProperties(new JsonObject
            {
                ["data"] = new JsonArray(),
                ["pagination"] = new JsonObject { ["has_more"] = false },
            });
        }

        var client = new AnytypeApiClient(server.Credentials);
        var v2Client = new AnytypeV2Client(
            new AnytypeCredentials("http://127.0.0.1:31012", "2025-11-08", "test-bearer", "space-1"),
            null,
            v2 ?? new FakeV2Handler());
        return new TaskGestures(client, new NameResolver(client), v2Client);
    }

    const string ProjectId = "bafyreiprojectaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    const string ObjectsPath = "/v2/spaces/space-1/objects";

    static string TypeName(string type) => DevSpace.TaskType.NameFor(DevSpace.TaskType.Resolve(type)!)!;

    static FakeV2Handler CreateReply(FakeV2Handler? handler = null)
        => (handler ?? new FakeV2Handler()).Reply(HttpStatusCode.Created, $"{{\"id\":\"{TaskId}\"}}");

    static FakeV2Handler CreateReadThenAccept(string readJson, string? etag = ETag)
    {
        var handler = CreateReply();
        if (etag is null) handler.Reply(HttpStatusCode.OK, readJson);
        else handler.Reply(HttpStatusCode.OK, readJson, ("ETag", etag));
        return handler.Reply(HttpStatusCode.OK, "{}");
    }

    static JsonObject[] BornFromTemplateBlocks() =>
    [
        Block("pb1", "relation"),
        Block("pb2", "relation"),
        Block("d0", "divider"),
        Block("r1", "row"),
        Block("c1", "column", indent: 1),
        Block("h1", "heading_2", ReadGestures.ChecklistHeading, indent: 2),
        Block("slot", "checkbox", indent: 2),
        Block("c2", "column", indent: 1),
        Block("dv1", "dataview", indent: 2),
        Block("d1", "divider"),
        Block("h2", "heading_2", ReadGestures.NotesHeading + " "),
        Block("dv2", "dataview"),
    ];

    [Fact]
    public async Task CreatePostsTheTaskWithoutNamingATemplateWithTheV2Properties()
    {
        using var server = new FakeAnytypeServer();
        FakeV2Handler v2 = CreateReply();

        string digest = await NewGestures(server, v2).CreateAsync(
            ProjectId, "Ma tâche", type: "production", priority: 3, ct: Ct);

        FakeV2Handler.Seen post = Assert.Single(v2.Requests);
        Assert.Equal("POST", post.Method);
        Assert.Equal(ObjectsPath, post.PathAndQuery);
        Assert.False(string.IsNullOrWhiteSpace(post.Header("Idempotency-Key")));
        Assert.False(post.HasHeader("If-Match"));

        JsonObject body = (JsonObject)JsonNode.Parse(post.Body!)!;
        Assert.Equal(DevSpace.Types.Task, body["type"]!.GetValue<string>());
        Assert.Equal("Ma tâche", body["name"]!.GetValue<string>());
        Assert.False(body.ContainsKey("template"));
        Assert.False(body.ContainsKey("markdown"));
        Assert.False(body.ContainsKey("template_id"));

        JsonObject props = body["properties"]!.AsObject();
        Assert.Equal(ProjectId, props[DevSpace.Props.Projects]!.AsArray().Single()!.GetValue<string>());
        Assert.Equal(TypeName("production"), props[DevSpace.Props.TaskType]!.AsArray().Single()!.GetValue<string>());
        Assert.Equal("3", props[DevSpace.Props.Priority]!.AsArray().Single()!.GetValue<string>());

        Assert.Contains("Tâche créée : Ma tâche", digest);
        Assert.Contains($"id : {TaskId}", digest);
        Assert.Contains("Priorité : 3", digest);
        Assert.All(server.Requests, r => Assert.Equal($"/v1/spaces/{FakeAnytypeServer.Space}/properties", r.Path));
    }

    [Fact]
    public async Task CreateTakesTheOrchestratorAndTheOrchestrationType()
    {
        using var server = new FakeAnytypeServer();
        FakeV2Handler v2 = CreateReply();
        const string OrchestratorId = "bafyreiorchestratoraaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";

        await NewGestures(server, v2).CreateAsync(
            ProjectId, "Ma tâche", type: "orchestration", orchestratedBy: OrchestratorId, ct: Ct);

        JsonObject props = ((JsonObject)JsonNode.Parse(Assert.Single(v2.Requests).Body!)!)["properties"]!.AsObject();
        Assert.Equal("Orchestrer", props[DevSpace.Props.TaskType]!.AsArray().Single()!.GetValue<string>());
        Assert.Equal(OrchestratorId, props[DevSpace.Props.OrchestratedBy]!.AsArray().Single()!.GetValue<string>());
    }

    const string SlotPropertyId = "bafyreislotpropertyaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";

    [Fact]
    public async Task CreateTakesTheDueDateTheEstimateAndTheDoneDefinition()
    {
        using var server = new FakeAnytypeServer();
        FakeV2Handler v2 = CreateReply();

        string digest = await NewGestures(server, v2).CreateAsync(
            ProjectId, "Ma tâche", type: "production",
            dueDate: "2026-11-10", timeEstimated: 1.5, doneDefinition: "  Le test passe.  ", ct: Ct);

        JsonObject props = ((JsonObject)JsonNode.Parse(Assert.Single(v2.Requests).Body!)!)["properties"]!.AsObject();
        Assert.Equal("2026-11-10", props[DevSpace.Props.DueDate]!.GetValue<string>());
        Assert.Equal(1.5, props[DevSpace.Props.TimeEstimated]!.GetValue<double>());
        Assert.Equal("Le test passe.", props[DevSpace.Props.DoneDefinition]!.GetValue<string>());
        Assert.Contains("Date cible : 2026-11-10", digest);
        Assert.Contains("Temps estimé : 1,5 h", digest);
    }

    [Fact]
    public async Task CreateTakesABlankDueDateAsAnUnplacedTask()
    {
        using var server = new FakeAnytypeServer();
        FakeV2Handler v2 = CreateReply();

        await NewGestures(server, v2).CreateAsync(ProjectId, "Ma tâche", type: "production", dueDate: "  ", ct: Ct);

        JsonObject props = ((JsonObject)JsonNode.Parse(Assert.Single(v2.Requests).Body!)!)["properties"]!.AsObject();
        Assert.False(props.ContainsKey(DevSpace.Props.DueDate));
    }

    [Fact]
    public async Task CreateLeavesTheDateEmptyWhenTheTaskIsNotPlaced()
    {
        using var server = new FakeAnytypeServer();
        FakeV2Handler v2 = CreateReply();

        string digest = await NewGestures(server, v2).CreateAsync(
            ProjectId, "Ma tâche", type: "production", ct: Ct);

        JsonObject props = ((JsonObject)JsonNode.Parse(Assert.Single(v2.Requests).Body!)!)["properties"]!.AsObject();
        Assert.False(props.ContainsKey(DevSpace.Props.DueDate));
        Assert.Contains("Date cible : aucune", digest);
    }

    [Fact]
    public async Task CreateSetsCapWhenTheSpaceHasASlotAndNoneIsGiven()
    {
        using var server = new FakeAnytypeServer();
        FakeV2Handler v2 = CreateReply();

        string digest = await NewGestures(server, v2, withSlot: true).CreateAsync(
            ProjectId, "Ma tâche", type: "production", ct: Ct);

        JsonObject props = ((JsonObject)JsonNode.Parse(Assert.Single(v2.Requests).Body!)!)["properties"]!.AsObject();
        Assert.Equal("Cap", props["slot"]!.AsArray().Single()!.GetValue<string>());
        Assert.Contains("Créneau : Cap", digest);
    }

    [Fact]
    public async Task CreateSetsTheSlotItIsGivenByKeyOrName()
    {
        using var server = new FakeAnytypeServer();
        FakeV2Handler v2 = CreateReply();

        await NewGestures(server, v2, withSlot: true).CreateAsync(
            ProjectId, "Ma tâche", type: "production", slot: "passion", ct: Ct);

        JsonObject props = ((JsonObject)JsonNode.Parse(Assert.Single(v2.Requests).Body!)!)["properties"]!.AsObject();
        Assert.Equal("Passion", props["slot"]!.AsArray().Single()!.GetValue<string>());
    }

    [Fact]
    public async Task CreateRefusesAnUnknownSlotBeforeCreatingAnything()
    {
        using var server = new FakeAnytypeServer();
        var v2 = new FakeV2Handler();

        ArgumentException error = await Assert.ThrowsAsync<ArgumentException>(
            () => NewGestures(server, v2, withSlot: true).CreateAsync(
                ProjectId, "Ma tâche", type: "production", slot: "Sieste", ct: Ct));

        Assert.Contains("Cap", error.Message);
        Assert.Empty(v2.Requests);
    }

    [Fact]
    public async Task CreateStillCreatesTheTaskWhenTheSpaceHasNoSlotAndSaysSo()
    {
        using var server = new FakeAnytypeServer();
        FakeV2Handler v2 = CreateReply();

        string digest = await NewGestures(server, v2).CreateAsync(
            ProjectId, "Ma tâche", type: "production", slot: "Cap", ct: Ct);

        JsonObject props = ((JsonObject)JsonNode.Parse(Assert.Single(v2.Requests).Body!)!)["properties"]!.AsObject();
        Assert.DoesNotContain(props, p => p.Key is "slot" or "creneau");
        Assert.Contains("Créneau : non posé", digest);
    }

    [Theory]
    [InlineData("10/11/2026", null)]
    [InlineData(null, 0.0)]
    [InlineData(null, -1.0)]
    public async Task CreateRefusesAnUnreadableDateOrAnEstimateBelowZeroBeforeAnyRequest(string? date, double? hours)
    {
        using var server = new FakeAnytypeServer();
        var v2 = new FakeV2Handler();

        await Assert.ThrowsAsync<ArgumentException>(
            () => NewGestures(server, v2).CreateAsync(
                ProjectId, "Ma tâche", type: "production", dueDate: date, timeEstimated: hours, ct: Ct));

        Assert.Empty(v2.Requests);
        Assert.Empty(server.Requests);
    }

    [Fact]
    public async Task CreateLeavesTheTemplateBodyUntouchedWhenThereIsNoChecklistNorNotes()
    {
        using var server = new FakeAnytypeServer();
        FakeV2Handler v2 = CreateReply();

        string digest = await NewGestures(server, v2).CreateAsync(
            ProjectId, "Ma tâche", type: "production", checklist: ["  ", ""], notes: "   ", ct: Ct);

        Assert.Equal("POST", Assert.Single(v2.Requests).Method);
        Assert.DoesNotContain("Priorité", digest);
        Assert.DoesNotContain("Sous-tâches", digest);
    }

    [Fact]
    [Trait("Category", "regression")]
    public async Task CreateFillsTheEmptySlotThenInsertsTheRestWithoutDeletingAnything()
    {
        using var server = new FakeAnytypeServer();
        FakeV2Handler v2 = CreateReadThenAccept(V2Task(BornFromTemplateBlocks()));

        string digest = await NewGestures(server, v2).CreateAsync(
            ProjectId, "Ma tâche", type: "production",
            checklist: ["  relire ", "", "livrer", "tester"], ct: Ct);

        Assert.Equal(new[] { "POST", "GET", "PATCH" }, v2.Requests.Select(r => r.Method));
        Assert.Equal(TaskPath, v2.Requests[1].PathAndQuery.Split('?')[0]);

        JsonArray ops = SentOps(v2);
        Assert.DoesNotContain(ops, op => op!["op"]!.GetValue<string>() is "delete_block" or "replace_subtree");
        Assert.Equal(2, ops.Count);

        JsonObject fill = ops[0]!.AsObject();
        Assert.Equal("update_block", fill["op"]!.GetValue<string>());
        Assert.Equal("slot", fill["id"]!.GetValue<string>());
        Assert.Equal("relire", fill["set"]!["text"]!.GetValue<string>());
        Assert.False(fill["set"]!["checked"]!.GetValue<bool>());

        JsonObject insert = ops[1]!.AsObject();
        Assert.Equal("insert_blocks", insert["op"]!.GetValue<string>());
        Assert.Equal("slot", insert["after"]!.GetValue<string>());
        Assert.Equal(new[] { "livrer", "tester" }, insert["blocks"]!.AsArray().Select(b => b!["text"]!.GetValue<string>()));
        Assert.All(insert["blocks"]!.AsArray(), b =>
        {
            Assert.Equal("checkbox", b!["type"]!.GetValue<string>());
            Assert.False(b["checked"]!.GetValue<bool>());
        });

        Assert.Equal(ETag, SentPatch(v2).Header("If-Match"));
        Assert.Contains("Sous-tâches : 3", digest);
    }

    [Fact]
    public async Task CreateWithOneItemFillsTheSlotAndInsertsNothingElse()
    {
        using var server = new FakeAnytypeServer();
        FakeV2Handler v2 = CreateReadThenAccept(V2Task(BornFromTemplateBlocks()));

        await NewGestures(server, v2).CreateAsync(
            ProjectId, "Ma tâche", type: "production", checklist: ["seule"], ct: Ct);

        JsonObject op = OnlyOp(v2);
        Assert.Equal("update_block", op["op"]!.GetValue<string>());
        Assert.Equal("slot", op["id"]!.GetValue<string>());
    }

    [Fact]
    public async Task CreateInsertsTheNotesRightAfterTheNotesHeadingAndKeepsWhatIsThere()
    {
        using var server = new FakeAnytypeServer();
        FakeV2Handler v2 = CreateReadThenAccept(V2Task(BornFromTemplateBlocks()));

        await NewGestures(server, v2).CreateAsync(
            ProjectId, "Ma tâche", type: "production", notes: "  Attention au cache.  ", ct: Ct);

        JsonObject op = OnlyOp(v2);
        Assert.Equal("insert_blocks", op["op"]!.GetValue<string>());
        Assert.Equal("h2", op["after"]!.GetValue<string>());
        Assert.Equal("Attention au cache.", op["markdown"]!.GetValue<string>());
        Assert.Equal(ETag, SentPatch(v2).Header("If-Match"));
    }

    [Fact]
    [Trait("Category", "regression")]
    public async Task CreateInsertsTheNotesUnderARenamedNotesHeading()
    {
        using var server = new FakeAnytypeServer();
        FakeV2Handler v2 = CreateReadThenAccept(V2Task(
            Block("h1", "heading_2", ReadGestures.ChecklistHeading),
            Block("h2", "heading_2", ReadGestures.NotesHeadings[0])));

        await NewGestures(server, v2).CreateAsync(
            ProjectId, "Ma tâche", type: "production", notes: "Un mot.", ct: Ct);

        JsonObject op = OnlyOp(v2);
        Assert.Equal("h2", op["after"]!.GetValue<string>());
        Assert.Equal("Un mot.", op["markdown"]!.GetValue<string>());
    }

    [Fact]
    public async Task CreateSendsChecklistAndNotesInOneBatch()
    {
        using var server = new FakeAnytypeServer();
        FakeV2Handler v2 = CreateReadThenAccept(V2Task(BornFromTemplateBlocks()));

        await NewGestures(server, v2).CreateAsync(
            ProjectId, "Ma tâche", type: "production",
            checklist: ["relire", "livrer"], notes: "Un mot.", ct: Ct);

        JsonArray ops = SentOps(v2);
        Assert.Equal(
            new[] { "update_block", "insert_blocks", "insert_blocks" },
            ops.Select(op => op!["op"]!.GetValue<string>()));
        Assert.Equal("h2", ops[2]!["after"]!.GetValue<string>());
    }

    [Fact]
    public async Task CreateWithoutASlotInsertsTheItemsAfterTheLastCheckbox()
    {
        using var server = new FakeAnytypeServer();
        FakeV2Handler v2 = CreateReadThenAccept(V2Task(
            Block("h1", "heading_2", ReadGestures.ChecklistHeading),
            Block("a1", "checkbox", "déjà là"),
            Block("a2", "checkbox", "aussi"),
            Block("h2", "heading_2", ReadGestures.NotesHeading)));

        await NewGestures(server, v2).CreateAsync(
            ProjectId, "Ma tâche", type: "production", checklist: ["relire", "livrer"], ct: Ct);

        JsonObject op = OnlyOp(v2);
        Assert.Equal("insert_blocks", op["op"]!.GetValue<string>());
        Assert.Equal("a2", op["after"]!.GetValue<string>());
        Assert.Equal(new[] { "relire", "livrer" }, op["blocks"]!.AsArray().Select(b => b!["text"]!.GetValue<string>()));
    }

    [Fact]
    public async Task CreateWithoutASlotNorACheckboxInsertsTheItemsAfterTheChecklistHeading()
    {
        using var server = new FakeAnytypeServer();
        FakeV2Handler v2 = CreateReadThenAccept(V2Task(
            Block("h1", "heading_2", ReadGestures.ChecklistHeading + " "),
            Block("h2", "heading_2", ReadGestures.NotesHeading)));

        await NewGestures(server, v2).CreateAsync(
            ProjectId, "Ma tâche", type: "production", checklist: ["relire"], ct: Ct);

        JsonObject op = OnlyOp(v2);
        Assert.Equal("insert_blocks", op["op"]!.GetValue<string>());
        Assert.Equal("h1", op["after"]!.GetValue<string>());
    }

    [Fact]
    public async Task CreateAppendsTheNotesWithTheirHeadingWhenTheTemplateHasNone()
    {
        using var server = new FakeAnytypeServer();
        FakeV2Handler v2 = CreateReadThenAccept(V2Task(Block("p0", "paragraph", "Du texte.")));

        await NewGestures(server, v2).CreateAsync(
            ProjectId, "Ma tâche", type: "production", notes: "Attention au cache.", ct: Ct);

        JsonObject op = OnlyOp(v2);
        Assert.Equal("insert_blocks", op["op"]!.GetValue<string>());
        Assert.Equal("last", op["position"]!.GetValue<string>());
        Assert.Equal($"## {ReadGestures.NotesHeading}\nAttention au cache.", op["markdown"]!.GetValue<string>());
    }

    [Fact]
    public async Task CreateSendsNoIfMatchWhenTheReadOfTheNewTaskGaveNoETag()
    {
        using var server = new FakeAnytypeServer();
        FakeV2Handler v2 = CreateReadThenAccept(V2Task(BornFromTemplateBlocks()), etag: null);

        await NewGestures(server, v2).CreateAsync(
            ProjectId, "Ma tâche", type: "production", checklist: ["relire"], ct: Ct);

        Assert.False(SentPatch(v2).HasHeader("If-Match"));
    }

    [Fact]
    [Trait("Category", "regression")]
    public async Task CreateNamesTheCreatedTaskWhenTheFillFails()
    {
        using var server = new FakeAnytypeServer();
        FakeV2Handler v2 = CreateReply()
            .Reply(HttpStatusCode.OK, V2Task(BornFromTemplateBlocks()), ("ETag", ETag))
            .Reply(HttpStatusCode.Conflict, "{\"status\":409,\"code\":\"etag_mismatch\",\"message\":\"stale\"}");

        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => NewGestures(server, v2).CreateAsync(
                ProjectId, "Ma tâche", type: "production", checklist: ["relire"], ct: Ct));

        Assert.Contains(TaskId, error.Message);
        Assert.Contains("créée", error.Message);
        Assert.Contains("pas été remplies", error.Message);
        Assert.Contains("a changé entre sa lecture et l'écriture", error.Message);
        Assert.IsType<AnytypeV2Exception>(error.InnerException);
    }

    [Fact]
    [Trait("Category", "regression")]
    public async Task CreateNamesTheCreatedTaskWhenItsReadFails()
    {
        using var server = new FakeAnytypeServer();
        FakeV2Handler v2 = CreateReply()
            .Reply(HttpStatusCode.NotFound, "{\"status\":404,\"code\":\"object_not_found\",\"message\":\"gone\"}");

        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => NewGestures(server, v2).CreateAsync(
                ProjectId, "Ma tâche", type: "production", notes: "Un mot.", ct: Ct));

        Assert.Contains(TaskId, error.Message);
        Assert.DoesNotContain(v2.Requests, r => r.Method == "PATCH");
    }

    [Fact]
    [Trait("Category", "regression")]
    public async Task CreateNamesTheCreatedTaskWhenTheFillTimesOut()
    {
        using var server = new FakeAnytypeServer();
        FakeV2Handler v2 = CreateReply().Fail(new TaskCanceledException("timeout"));

        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => NewGestures(server, v2).CreateAsync(
                ProjectId, "Ma tâche", type: "production", notes: "Un mot.", ct: Ct));

        Assert.Contains(TaskId, error.Message);
        Assert.Contains("Ne la recrée pas", error.Message);
    }

    [Fact]
    [Trait("Category", "regression")]
    public async Task CreateRefusesAnUnknownTypeBeforeAnyRequest()
    {
        using var server = new FakeAnytypeServer();
        var v2 = new FakeV2Handler();

        ArgumentException error = await Assert.ThrowsAsync<ArgumentException>(
            () => NewGestures(server, v2).CreateAsync(
                ProjectId, "Ma tâche", type: "n'importe quoi", ct: Ct));

        Assert.Contains("Type de tâche inconnu", error.Message);
        Assert.Empty(v2.Requests);
        Assert.Empty(server.Requests);
    }

    [Fact]
    [Trait("Category", "regression")]
    public async Task CreateRefusesMoreItemsThanOneInsertTakesBeforeCreatingAnything()
    {
        using var server = new FakeAnytypeServer();
        var v2 = new FakeV2Handler();
        string[] tooMany = Enumerable.Range(0, 257).Select(i => $"étape {i}").ToArray();

        await Assert.ThrowsAsync<ArgumentException>(
            () => NewGestures(server, v2).CreateAsync(
                ProjectId, "Ma tâche", type: "production", checklist: tooMany, ct: Ct));

        Assert.Empty(v2.Requests);
    }

    const string TaskPath = "/v2/spaces/space-1/objects/" + TaskId;
    const string ETag = "\"e1\"";

    static JsonObject Block(string id, string type, string? text = null, bool? @checked = null, int indent = 0)
    {
        var block = new JsonObject { ["id"] = id, ["type"] = type, ["indent"] = indent };
        if (text is not null) block["text"] = text;
        if (@checked is { } ticked) block["checked"] = ticked;
        return block;
    }

    static string V2Task(params JsonObject[] blocks) => new JsonObject
    {
        ["properties"] = new JsonObject { ["name"] = "Ma tâche" },
        ["blocks"] = new JsonArray(blocks.Select(b => (JsonNode)b.DeepClone()).ToArray()),
    }.ToJsonString();

    static JsonObject[] TemplateBlocks() =>
    [
        Block("h1", "heading_2", ReadGestures.ChecklistHeading),
        Block("d1", "divider"),
        Block("slot", "checkbox"),
        Block("d2", "divider"),
        Block("h2", "heading_2", ReadGestures.NotesHeading),
        Block("n1", "paragraph", "Une note."),
    ];

    static FakeV2Handler ReadThenAccept(string readJson, string? etag = ETag)
    {
        var handler = new FakeV2Handler();
        if (etag is null) handler.Reply(HttpStatusCode.OK, readJson);
        else handler.Reply(HttpStatusCode.OK, readJson, ("ETag", etag));
        return handler.Reply(HttpStatusCode.OK, "{}");
    }

    static JsonArray SentOps(FakeV2Handler handler)
    {
        FakeV2Handler.Seen patch = Assert.Single(handler.Requests, r => r.Method == "PATCH");
        Assert.Equal(TaskPath, patch.PathAndQuery);
        return (JsonArray)JsonNode.Parse(patch.Body!)!["ops"]!;
    }

    static JsonObject OnlyOp(FakeV2Handler handler) => (JsonObject)Assert.Single(SentOps(handler))!;

    static FakeV2Handler.Seen SentPatch(FakeV2Handler handler)
        => Assert.Single(handler.Requests, r => r.Method == "PATCH");

    [Theory]
    [InlineData(true, "Sous-tâche cochée dans Ma tâche : brief")]
    [InlineData(false, "Sous-tâche décochée dans Ma tâche : brief")]
    public async Task SubtaskSetsTheExactStateOnTheMatchedCheckboxWithOneUpdateBlock(bool done, string answer)
    {
        using var server = new FakeAnytypeServer();
        var v2 = ReadThenAccept(V2Task(
            Block("a1", "checkbox", "Rédiger le BRIEF", @checked: true),
            Block("a2", "checkbox", "relire")));

        string response = await NewGestures(server, v2).SubtaskAsync(TaskId, "brief", done, Ct);

        JsonObject op = OnlyOp(v2);
        Assert.Equal("update_block", op["op"]!.GetValue<string>());
        Assert.Equal("a1", op["id"]!.GetValue<string>());
        Assert.Equal(done, op["set"]!["checked"]!.GetValue<bool>());
        Assert.Single(op["set"]!.AsObject());
        Assert.False(SentPatch(v2).HasHeader("If-Match"));
        Assert.Equal(answer, response);
        Assert.Empty(server.Requests);
    }

    [Fact]
    public async Task SubtaskWithDoneTrueOnAnAlreadyCheckedItemSendsTheSameSet()
    {
        using var server = new FakeAnytypeServer();
        var v2 = ReadThenAccept(V2Task(Block("a1", "checkbox", "terminé", @checked: true)));

        await NewGestures(server, v2).SubtaskAsync(TaskId, "terminé", done: true, ct: Ct);

        JsonObject op = OnlyOp(v2);
        Assert.Equal("a1", op["id"]!.GetValue<string>());
        Assert.True(op["set"]!["checked"]!.GetValue<bool>());
    }

    [Fact]
    [Trait("Category", "regression")]
    public async Task SubtaskMatchesAnEscapedLabelTypedNaturally()
    {
        using var server = new FakeAnytypeServer();
        var v2 = ReadThenAccept(V2Task(
            Block("h1", "heading_2", ReadGestures.ChecklistHeading),
            Block("a1", "checkbox", "dessiner get\\_task\\_properties")));

        await NewGestures(server, v2).SubtaskAsync(TaskId, "get_task_properties", done: true, ct: Ct);

        JsonObject op = OnlyOp(v2);
        Assert.Equal("update_block", op["op"]!.GetValue<string>());
        Assert.Equal("a1", op["id"]!.GetValue<string>());
        Assert.True(op["set"]!["checked"]!.GetValue<bool>());
    }

    [Fact]
    [Trait("Category", "regression")]
    public async Task SubtaskMatchesALabelWithBracketsAsTaskChecklistShowsIt()
    {
        using var server = new FakeAnytypeServer();
        var v2 = ReadThenAccept(V2Task(
            Block("h1", "heading_2", ReadGestures.ChecklistHeading),
            Block("a1", "checkbox", "les réunions entre collègues \\[…\\] je pose des idées"),
            Block("a2", "checkbox", "autre ligne")));

        string reply = await NewGestures(server, v2).SubtaskAsync(TaskId, "les réunions entre collègues […]", done: true, ct: Ct);

        Assert.StartsWith("Sous-tâche cochée", reply);
        JsonObject op = OnlyOp(v2);
        Assert.Equal("update_block", op["op"]!.GetValue<string>());
        Assert.Equal("a1", op["id"]!.GetValue<string>());
        Assert.True(op["set"]!["checked"]!.GetValue<bool>());
    }

    [Fact]
    [Trait("Category", "regression")]
    public async Task SubtaskMatchesABracketLabelPassedEscaped()
    {
        using var server = new FakeAnytypeServer();
        var v2 = ReadThenAccept(V2Task(
            Block("h1", "heading_2", ReadGestures.ChecklistHeading),
            Block("a1", "checkbox", "les réunions entre collègues \\[…\\] je pose des idées"),
            Block("a2", "checkbox", "autre ligne")));

        string reply = await NewGestures(server, v2).SubtaskAsync(TaskId, "les réunions entre collègues \\[…\\]", done: true, ct: Ct);

        Assert.StartsWith("Sous-tâche cochée", reply);
        JsonObject op = OnlyOp(v2);
        Assert.Equal("update_block", op["op"]!.GetValue<string>());
        Assert.Equal("a1", op["id"]!.GetValue<string>());
        Assert.True(op["set"]!["checked"]!.GetValue<bool>());
    }

    [Fact]
    [Trait("Category", "regression")]
    public async Task SubtaskRefusesAnAmbiguousPartialLabelWithoutWriting()
    {
        using var server = new FakeAnytypeServer();
        var v2 = new FakeV2Handler().Reply(HttpStatusCode.OK, V2Task(
            Block("a1", "checkbox", "Relire le brief"),
            Block("a2", "checkbox", "Relire le rapport")));

        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => NewGestures(server, v2).SubtaskAsync(TaskId, "relire", done: true, ct: Ct));

        Assert.Contains("ambiguë", error.Message);
        Assert.DoesNotContain(v2.Requests, request => request.Method == "PATCH");
    }

    [Fact]
    [Trait("Category", "regression")]
    public async Task SubtaskFindsACheckboxNestedInsideColumns()
    {
        using var server = new FakeAnytypeServer();
        var v2 = ReadThenAccept(V2Task(
            Block("r1", "row"),
            Block("c1", "column", indent: 1),
            Block("a1", "checkbox", "dans la colonne", indent: 2),
            Block("c2", "column", indent: 1),
            Block("a2", "checkbox", "autre colonne", indent: 2)));

        await NewGestures(server, v2).SubtaskAsync(TaskId, "autre colonne", done: true, ct: Ct);

        JsonObject op = OnlyOp(v2);
        Assert.Equal("update_block", op["op"]!.GetValue<string>());
        Assert.Equal("a2", op["id"]!.GetValue<string>());
    }

    [Fact]
    [Trait("Category", "regression")]
    public async Task SubtaskFillsTheTemplatesEmptySlotBeforeAddingABlock()
    {
        using var server = new FakeAnytypeServer();
        var v2 = ReadThenAccept(V2Task(TemplateBlocks()));

        string response = await NewGestures(server, v2).SubtaskAsync(TaskId, "première", done: false, ct: Ct);

        JsonObject op = OnlyOp(v2);
        Assert.Equal("update_block", op["op"]!.GetValue<string>());
        Assert.Equal("slot", op["id"]!.GetValue<string>());
        Assert.Equal("première", op["set"]!["text"]!.GetValue<string>());
        Assert.False(op["set"]!["checked"]!.GetValue<bool>());
        Assert.Equal(ETag, SentPatch(v2).Header("If-Match"));
        Assert.Equal("Sous-tâche ajoutée à Ma tâche : première", response);
    }

    [Fact]
    [Trait("Category", "regression")]
    public async Task SubtaskTurnsAStaleETagOnANewItemIntoARetryRefusal()
    {
        using var server = new FakeAnytypeServer();
        var v2 = new FakeV2Handler()
            .Reply(HttpStatusCode.OK, V2Task(TemplateBlocks()), ("ETag", ETag))
            .Reply(HttpStatusCode.Conflict, "{\"status\":409,\"code\":\"etag_mismatch\",\"message\":\"stale\"}");

        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => NewGestures(server, v2).SubtaskAsync(TaskId, "première", done: false, ct: Ct));

        Assert.Contains("a changé depuis la lecture", error.Message);
        Assert.Contains("rien n'a été écrit", error.Message);
        Assert.Contains("Relance", error.Message);
        Assert.Equal(["GET", "PATCH"], v2.Requests.Select(r => r.Method));
    }

    [Fact]
    [Trait("Category", "regression")]
    public async Task SubtaskWithNoMatchFollowsTheLastItemNotTheNotes()
    {
        using var server = new FakeAnytypeServer();
        var v2 = ReadThenAccept(V2Task(
            Block("h1", "heading_2", ReadGestures.ChecklistHeading),
            Block("a1", "checkbox", "une", @checked: true),
            Block("a2", "checkbox", "encore une"),
            Block("h2", "heading_2", ReadGestures.NotesHeading),
            Block("n1", "paragraph", "deux")));

        await NewGestures(server, v2).SubtaskAsync(TaskId, "deux", done: true, ct: Ct);

        JsonObject op = OnlyOp(v2);
        Assert.Equal("insert_blocks", op["op"]!.GetValue<string>());
        Assert.Equal("a2", op["after"]!.GetValue<string>());
        Assert.False(op.ContainsKey("position"));
        JsonObject block = (JsonObject)Assert.Single(op["blocks"]!.AsArray())!;
        Assert.Equal("checkbox", block["type"]!.GetValue<string>());
        Assert.Equal("deux", block["text"]!.GetValue<string>());
        Assert.True(block["checked"]!.GetValue<bool>());
        Assert.Equal(ETag, SentPatch(v2).Header("If-Match"));
    }

    [Fact]
    public async Task SubtaskWithNoMatchFollowsTheChecklistHeadingWhenThereIsNoItem()
    {
        using var server = new FakeAnytypeServer();
        var v2 = ReadThenAccept(V2Task(
            Block("p0", "paragraph", "Intro."),
            Block("h1", "heading_2", ReadGestures.ChecklistHeading + " "),
            Block("h2", "heading_2", ReadGestures.NotesHeading),
            Block("n1", "paragraph", "Une note.")));

        await NewGestures(server, v2).SubtaskAsync(TaskId, "première", done: false, ct: Ct);

        JsonObject op = OnlyOp(v2);
        Assert.Equal("insert_blocks", op["op"]!.GetValue<string>());
        Assert.Equal("h1", op["after"]!.GetValue<string>());
        Assert.False(op["blocks"]![0]!["checked"]!.GetValue<bool>());
        Assert.Equal(ETag, SentPatch(v2).Header("If-Match"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SubtaskWithNoChecklistAtAllAppendsAtTheEnd(bool blocksKeyPresent)
    {
        using var server = new FakeAnytypeServer();
        string read = blocksKeyPresent
            ? V2Task(Block("p0", "paragraph", "Du texte."))
            : "{\"properties\":{\"name\":\"Ma tâche\"}}";
        var v2 = ReadThenAccept(read);

        await NewGestures(server, v2).SubtaskAsync(TaskId, "première", done: false, ct: Ct);

        JsonObject op = OnlyOp(v2);
        Assert.Equal("insert_blocks", op["op"]!.GetValue<string>());
        Assert.Equal("last", op["position"]!.GetValue<string>());
        Assert.False(op.ContainsKey("after"));
        Assert.Equal("première", op["blocks"]![0]!["text"]!.GetValue<string>());
        Assert.Equal(ETag, SentPatch(v2).Header("If-Match"));
    }

    [Fact]
    public async Task SubtaskSendsNoIfMatchWhenTheReadGaveNoETag()
    {
        using var server = new FakeAnytypeServer();
        var v2 = ReadThenAccept(V2Task(TemplateBlocks()), etag: null);

        await NewGestures(server, v2).SubtaskAsync(TaskId, "première", done: false, ct: Ct);

        Assert.False(SentPatch(v2).HasHeader("If-Match"));
    }

    [Fact]
    public async Task SubtaskReplayKeepsOneItemInTheRequestedState()
    {
        using var server = new FakeAnytypeServer();
        var v2 = new FakeV2Handler()
            .Reply(HttpStatusCode.OK, V2Task(Block("h1", "heading_2", ReadGestures.ChecklistHeading)), ("ETag", ETag))
            .Reply(HttpStatusCode.OK, "{}")
            .Reply(HttpStatusCode.OK, V2Task(
                Block("h1", "heading_2", ReadGestures.ChecklistHeading),
                Block("a1", "checkbox", "relire")), ("ETag", "\"e2\""))
            .Reply(HttpStatusCode.OK, "{}");

        TaskGestures gestures = NewGestures(server, v2);
        await gestures.SubtaskAsync(TaskId, "relire", done: false, ct: Ct);
        await gestures.SubtaskAsync(TaskId, "relire", done: false, ct: Ct);

        var patches = v2.Requests.Where(r => r.Method == "PATCH").ToArray();
        Assert.Equal(2, patches.Length);
        var second = (JsonObject)((JsonArray)JsonNode.Parse(patches[1].Body!)!["ops"]!).Single()!;
        Assert.Equal("update_block", second["op"]!.GetValue<string>());
        Assert.Equal("a1", second["id"]!.GetValue<string>());
        Assert.False(second["set"]!["checked"]!.GetValue<bool>());
    }

    [Fact]
    [Trait("Category", "regression")]
    public async Task SubtaskRejectsABlankLabelBeforeReadingOrWriting()
    {
        using var server = new FakeAnytypeServer();
        var v2 = new FakeV2Handler();

        ArgumentException error = await Assert.ThrowsAsync<ArgumentException>(
            () => NewGestures(server, v2).SubtaskAsync(TaskId, "   ", done: false, ct: Ct));

        Assert.Contains("libellé", error.Message);
        Assert.Empty(server.Requests);
        Assert.Empty(v2.Requests);
    }
}

internal sealed class FakeAnytypeServer : IDisposable
{
    public const string Space = "test-space";

    readonly LoopbackHttpListenerLease _listenerLease;
    readonly HttpListener _listener;
    readonly string _prefix;
    readonly List<Route> _routes = new();
    readonly ConcurrentDictionary<string, int> _routeHits = new();
    readonly ConcurrentQueue<Received> _received = new();
    readonly Task _loop;

    sealed record Route(string Method, string Path, int Status, string Json);
    sealed record Pager(string Method, string Path, IReadOnlyList<JsonNode> Rows, int? PageCap);
    readonly List<Pager> _pagers = new();
    public readonly record struct Received(string Method, string Path, string Query, string Body);

    public FakeAnytypeServer()
    {
        _listenerLease = LoopbackHttpListenerLease.Start();
        _prefix = _listenerLease.Prefix;
        _listener = _listenerLease.Listener;
        _loop = Task.Run(ServeAsync);
    }

    public AnytypeCredentials Credentials =>
        new(_prefix.TrimEnd('/'), "2025-11-08", "test-key", Space);

    string SpacePath => $"/v1/spaces/{Space}";

    public void OnGetObject(string id, JsonObject response) =>
        _routes.Add(new("GET", $"{SpacePath}/objects/{id}", 200, response.ToJsonString()));

    public void OnPatchObject(string id, JsonObject response, int status = 200) =>
        _routes.Add(new("PATCH", $"{SpacePath}/objects/{id}", status, response.ToJsonString()));

    public void OnPostObject(JsonObject response, int status = 200) =>
        _routes.Add(new("POST", $"{SpacePath}/objects", status, response.ToJsonString()));

    public void OnListTypes(JsonObject response) =>
        _routes.Add(new("GET", $"{SpacePath}/types", 200, response.ToJsonString()));

    public void OnPostType(JsonObject response) =>
        _routes.Add(new("POST", $"{SpacePath}/types", 201, response.ToJsonString()));

    public void OnPatchType(string id, JsonObject response, int status = 200) =>
        _routes.Add(new("PATCH", $"{SpacePath}/types/{id}", status, response.ToJsonString()));

    public void OnPatchProperty(string id, JsonObject response, int status = 200) =>
        _routes.Add(new("PATCH", $"{SpacePath}/properties/{id}", status, response.ToJsonString()));

    public void OnPostProperty(JsonObject response, int status = 201) =>
        _routes.Add(new("POST", $"{SpacePath}/properties", status, response.ToJsonString()));

    public void OnDeleteObject(string id, JsonObject response) =>
        _routes.Add(new("DELETE", $"{SpacePath}/objects/{id}", 200, response.ToJsonString()));

    public void OnPostChat(JsonObject response) =>
        _routes.Add(new("POST", $"{SpacePath}/chats", 201, response.ToJsonString()));

    public void OnGetChatMessages(string chatId, JsonObject response) =>
        _routes.Add(new("GET", $"{SpacePath}/chats/{chatId}/messages", 200, response.ToJsonString()));

    public void OnPostChatMessage(string chatId, JsonObject response) =>
        _routes.Add(new("POST", $"{SpacePath}/chats/{chatId}/messages", 201, response.ToJsonString()));

    public void OnSearch(JsonObject response) =>
        _routes.Add(new("POST", $"{SpacePath}/search", 200, response.ToJsonString()));

    public void OnV2Search(JsonObject response) =>
        _routes.Add(new("POST", $"/v2/spaces/{Space}/search", 200, response.ToJsonString()));

    public void OnV2Get(string relativePath, JsonObject response, int status = 200) =>
        _routes.Add(new("GET", $"/v2/spaces/{Space}/{relativePath}", status, response.ToJsonString()));

    public void OnPostListObjects(string listId, string rawJson) =>
        _routes.Add(new("POST", $"{SpacePath}/lists/{listId}/objects", 200, rawJson));

    public void OnDeleteListObject(string listId, string objectId, string rawJson = "\"removed\"") =>
        _routes.Add(new("DELETE", $"{SpacePath}/lists/{listId}/objects/{objectId}", 200, rawJson));

    public void OnListProperties(JsonObject response) =>
        _routes.Add(new("GET", $"{SpacePath}/properties", 200, response.ToJsonString()));

    public void OnListPropertyTags(string propertyId, JsonObject response) =>
        _routes.Add(new("GET", $"{SpacePath}/properties/{propertyId}/tags", 200, response.ToJsonString()));

    public void OnPostPropertyTag(string propertyId, JsonObject response) =>
        _routes.Add(new("POST", $"{SpacePath}/properties/{propertyId}/tags", 201, response.ToJsonString()));

    public void OnPagedSearch(IEnumerable<JsonObject> rows, int? pageCap = null) =>
        OnPaged("POST", $"{SpacePath}/search", rows, pageCap);

    public void OnPagedListTypes(IEnumerable<JsonObject> rows, int? pageCap = null) =>
        OnPaged("GET", $"{SpacePath}/types", rows, pageCap);

    public void OnPagedListProperties(IEnumerable<JsonObject> rows, int? pageCap = null) =>
        OnPaged("GET", $"{SpacePath}/properties", rows, pageCap);

    public void OnPagedListPropertyTags(string propertyId, IEnumerable<JsonObject> rows, int? pageCap = null) =>
        OnPaged("GET", $"{SpacePath}/properties/{propertyId}/tags", rows, pageCap);

    void OnPaged(string method, string path, IEnumerable<JsonObject> rows, int? pageCap) =>
        _pagers.Add(new Pager(method, path, rows.Cast<JsonNode>().ToArray(), pageCap));

    JsonObject? ServePage(string method, string path, string query)
    {
        Pager? pager = _pagers.FirstOrDefault(p => p.Method == method && p.Path == path);
        if (pager is null) return null;

        var parameters = System.Web.HttpUtility.ParseQueryString(query);
        int offset = int.TryParse(parameters["offset"], out int parsedOffset) ? Math.Max(parsedOffset, 0) : 0;
        int limit = int.TryParse(parameters["limit"], out int parsedLimit) && parsedLimit > 0
            ? parsedLimit
            : int.MaxValue;
        if (pager.PageCap is int cap) limit = Math.Min(limit, cap);

        var page = new JsonArray();
        foreach (JsonNode row in pager.Rows.Skip(offset).Take(limit)) page.Add(row.DeepClone());
        return new JsonObject
        {
            ["data"] = page,
            ["pagination"] = new JsonObject
            {
                ["total"] = pager.Rows.Count,
                ["offset"] = offset,
                ["limit"] = limit,
                ["has_more"] = offset + page.Count < pager.Rows.Count,
            },
        };
    }

    public JsonObject LastBodyFor(string method)
    {
        Received last = _received.Where(r => r.Method == method).LastOrDefault();
        if (last.Method is null)
            throw new InvalidOperationException($"No {method} request was received.");
        return (JsonObject)JsonNode.Parse(last.Body)!;
    }

    public IReadOnlyList<Received> Requests => _received.ToArray();

    async Task ServeAsync()
    {
        while (_listener.IsListening)
        {
            HttpListenerContext ctx;
            try { ctx = await _listener.GetContextAsync(); }
            catch { return; }

            string method = ctx.Request.HttpMethod;
            Uri url = ctx.Request.Url!;
            string path = url.AbsolutePath;
            string body;
            using (var reader = new StreamReader(ctx.Request.InputStream, Encoding.UTF8))
                body = await reader.ReadToEndAsync();
            _received.Enqueue(new Received(method, path, url.Query, body));

            JsonObject? paged = ServePage(method, path, url.Query);
            Route? route = paged is null ? NextRoute(method, path) : null;
            byte[] payload = Encoding.UTF8.GetBytes(paged?.ToJsonString() ?? route?.Json ?? "{}");
            ctx.Response.StatusCode = paged is not null ? 200 : route?.Status ?? 404;
            ctx.Response.ContentType = "application/json";
            ctx.Response.ContentLength64 = payload.Length;
            await ctx.Response.OutputStream.WriteAsync(payload);
            ctx.Response.Close();
        }
    }

    Route? NextRoute(string method, string path)
    {
        Route[] matches = _routes.Where(r => r.Method == method && r.Path == path).ToArray();
        if (matches.Length == 0) return null;

        string key = method + " " + path;
        int hit = _routeHits.AddOrUpdate(key, 1, (_, count) => count + 1);
        return matches[Math.Min(hit - 1, matches.Length - 1)];
    }

    public void Dispose()
    {
        _listenerLease.Dispose();
        try { _loop.Wait(TimeSpan.FromSeconds(2)); } catch { }
    }
}
