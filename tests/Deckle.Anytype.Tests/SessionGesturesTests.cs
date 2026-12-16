using System.Net;
using System.Text.Json.Nodes;
using Deckle.Anytype;
using Xunit;

namespace Deckle.Anytype.Tests;

[Trait("Category", "integration")]
public class SessionGesturesTests
{
    const string TaskId      = "bafyreitaskbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";
    const string OtherTaskId = "bafyreitask2bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";
    const string ProjectId   = "bafyreiprojccccccccccccccccccccccccccccccccccccccccccc";
    const string NewReport   = "bafyreinewdddddddddddddddddddddddddddddddddddddddddddddd";
    static CancellationToken Ct => TestContext.Current.CancellationToken;

    static SessionGestures NewGestures(
        FakeAnytypeServer server, FakeV2Handler? v2 = null, TimeProvider? time = null)
    {
        var client = new AnytypeApiClient(server.Credentials);
        var v2Client = new AnytypeV2Client(
            new AnytypeCredentials("http://127.0.0.1:31012", "2025-11-08", "test-bearer", "space-1"),
            null,
            v2 ?? new FakeV2Handler());
        return new SessionGestures(client, new NameResolver(client), v2Client, time);
    }

    sealed class StoppedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 6, 12, 14, 5, 30, TimeSpan.Zero);

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    const string LogPath = "/v2/spaces/space-1/objects/" + NewReport;

    static string V2Report(bool withBlock, params string[] moreBlockTypes)
    {
        var blocks = new JsonArray();
        if (withBlock) blocks.Add(new JsonObject { ["id"] = "h1", ["type"] = "heading_1" });
        for (int i = 0; i < moreBlockTypes.Length; i++)
            blocks.Add(new JsonObject { ["id"] = $"b{i}", ["type"] = moreBlockTypes[i] });
        return "{\"properties\":{},\"outline\":" + blocks.ToJsonString() + "}";
    }

    static JsonArray LoggedOps(FakeV2Handler handler)
    {
        FakeV2Handler.Seen patch = Assert.Single(handler.Requests, r => r.Method == "PATCH");
        Assert.Equal(LogPath, patch.PathAndQuery);
        return (JsonArray)JsonNode.Parse(patch.Body!)!["ops"]!;
    }

    static JsonObject TaskObject(string id, string name) => new()
    {
        ["object"] = new JsonObject
        {
            ["id"] = id,
            ["name"] = name,
            ["markdown"] = "",
            ["properties"] = new JsonArray(new JsonObject
            {
                ["key"] = DevSpace.Props.Projects,
                ["objects"] = new JsonArray(ProjectId),
            }),
        },
    };

    static JsonObject ReportObject(string id, string markdown, params string[] taskIds) => new()
    {
        ["object"] = new JsonObject
        {
            ["id"] = id,
            ["markdown"] = markdown,
            ["properties"] = new JsonArray(
                new JsonObject { ["key"] = DevSpace.Props.Tasks, ["objects"] = Refs(taskIds) }),
        },
    };

    static JsonArray Refs(string[] ids)
    {
        var array = new JsonArray();
        foreach (string id in ids) array.Add(id);
        return array;
    }

    static string V2Named(string id, string type, string name, string extraProperties = "") =>
        "{\"id\":\"" + id + "\",\"type\":\"" + type + "\",\"properties\":{\"name\":\"" + name + "\""
        + extraProperties + "}}";

    static FakeV2Handler WireOpenReads(string? createAnswer = null, string taskType = "task") =>
        new FakeV2Handler()
            .Reply(HttpStatusCode.OK, V2Named(TaskId, taskType, "Tâche d'ancrage",
                ",\"" + DevSpace.Props.Projects + "\":[\"" + ProjectId + "\"]"))
            .Reply(HttpStatusCode.OK, V2Named(ProjectId, "project", "Mon projet"))
            .Reply(HttpStatusCode.Created,
                createAnswer ?? "{\"id\":\"" + NewReport + "\",\"type\":\"rapport\",\"etag\":\"1ea04e49\"}");

    const string OldReport = "bafyreioldeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeee";

    static string Json(JsonObject o) => o.ToJsonString();

    static string SearchOf(params (string Id, string[] Tasks)[] reports)
    {
        var data = new JsonArray();
        foreach (var (id, tasks) in reports)
            data.Add(new JsonObject
            {
                ["id"] = id, ["name"] = "", ["type"] = "report",
                ["properties"] = new JsonObject { [DevSpace.Props.Tasks] = Refs(tasks) },
            });
        return Json(new JsonObject { ["data"] = data, ["has_more"] = false });
    }

    static string Markdown(string md) => Json(new JsonObject { ["markdown"] = md });

    const string Journal =
        "# Journal 2026-06-12\n\n2026-06-12 09:00\n\nDébut\n\n --- \n\n"
        + "2026-06-12 10:00\n\nLivré, en attente de retour\n\n --- \n\n2026-06-12 13:00\n\nReprise";

    [Fact]
    public async Task CloseReportWritesTheClosingEntryTicksTheTasksAndSumsTheirRealTime()
    {
        using var server = new FakeAnytypeServer();
        server.OnPatchObject(TaskId, TaskObject(TaskId, "Tâche d'ancrage"));
        server.OnPatchObject(OtherTaskId, TaskObject(OtherTaskId, "Autre"));
        FakeV2Handler v2 = new FakeV2Handler()
            .Reply(HttpStatusCode.OK, V2Named(NewReport, "report", "",
                ",\"" + DevSpace.Props.Tasks + "\":[\"" + TaskId + "\",\"" + OtherTaskId + "\"]"))
            .Reply(HttpStatusCode.OK, Markdown(Journal))
            .Reply(HttpStatusCode.OK, V2Report(true, "paragraph"))
            .Reply(HttpStatusCode.OK, "{}")
            .Reply(HttpStatusCode.OK, SearchOf((NewReport, [TaskId, OtherTaskId]), (OldReport, [TaskId])))
            .Reply(HttpStatusCode.OK, Markdown("# Journal 2026-06-10\n\n2026-06-10 18:00\n\n"
                + ReportTime.ClosingLine(1.5, "fin", corrected: false)))
            .Reply(HttpStatusCode.OK, V2Named(TaskId, "task", "Tâche d'ancrage"))
            .Reply(HttpStatusCode.OK, SearchOf((NewReport, [TaskId, OtherTaskId])))
            .Reply(HttpStatusCode.OK, V2Named(OtherTaskId, "task", "Autre"));

        string answer = await NewGestures(server, v2, new StoppedClock())
            .CloseReportAsync(NewReport, "Fini pour aujourd'hui.", done: [TaskId], ct: Ct);

        string logged = LoggedOps(v2)[0]!["markdown"]!.GetValue<string>();
        Assert.Contains("Clôture · temps réel 2,08 h. Fini pour aujourd'hui.", logged);

        var patches = server.Requests.Where(r => r.Method == "PATCH").ToList();
        Assert.Contains(patches, p => p.Path.EndsWith(TaskId) && p.Body.Contains("\"done\"") && p.Body.Contains("true"));
        Assert.DoesNotContain(patches, p => p.Path.EndsWith(OtherTaskId) && p.Body.Contains("\"done\""));
        Assert.Equal(2.54, RealHours(patches, TaskId));
        Assert.Equal(1.04, RealHours(patches, OtherTaskId));

        Assert.StartsWith("Rapport clos : temps réel 2,08 h", answer, StringComparison.Ordinal);
        Assert.Contains("[x] Tâche d'ancrage · temps réel 2,54 h", answer);
        Assert.Contains("[ ] Autre · temps réel 1,04 h", answer);
    }

    static double RealHours(IEnumerable<FakeAnytypeServer.Received> patches, string taskId)
    {
        FakeAnytypeServer.Received patch = Assert.Single(patches, p => p.Path.EndsWith(taskId)
            && p.Body.Contains(DevSpace.Props.TimeActual));
        JsonObject entry = (JsonObject)JsonNode.Parse(patch.Body)!["properties"]![0]!;
        return entry["number"]!.GetValue<double>();
    }

    [Fact]
    public async Task CloseReportTakesACorrectedFigureInsteadOfTheComputedOne()
    {
        using var server = new FakeAnytypeServer();
        server.OnPatchObject(TaskId, TaskObject(TaskId, "Tâche d'ancrage"));
        FakeV2Handler v2 = new FakeV2Handler()
            .Reply(HttpStatusCode.OK, V2Named(NewReport, "report", "",
                ",\"" + DevSpace.Props.Tasks + "\":[\"" + TaskId + "\"]"))
            .Reply(HttpStatusCode.OK, Markdown(Journal))
            .Reply(HttpStatusCode.OK, V2Report(true, "paragraph"))
            .Reply(HttpStatusCode.OK, "{}")
            .Reply(HttpStatusCode.OK, SearchOf((NewReport, [TaskId])))
            .Reply(HttpStatusCode.OK, V2Named(TaskId, "task", "Tâche d'ancrage"));

        await NewGestures(server, v2, new StoppedClock())
            .CloseReportAsync(NewReport, "Fini.", correctedHours: 1, ct: Ct);

        Assert.Contains("temps réel 1 h (corrigé). Fini.", LoggedOps(v2)[0]!["markdown"]!.GetValue<string>());
        Assert.Equal(1, RealHours(server.Requests.Where(r => r.Method == "PATCH"), TaskId));
    }

    [Fact]
    public async Task CloseReportRefusesToTickATaskTheReportDoesNotCarryBeforeWriting()
    {
        using var server = new FakeAnytypeServer();
        FakeV2Handler v2 = new FakeV2Handler()
            .Reply(HttpStatusCode.OK, V2Named(NewReport, "report", "",
                ",\"" + DevSpace.Props.Tasks + "\":[\"" + TaskId + "\"]"));

        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => NewGestures(server, v2, new StoppedClock())
                .CloseReportAsync(NewReport, "Fini.", done: [OtherTaskId], ct: Ct));

        Assert.Contains("n'est pas une tâche de ce rapport", error.Message);
        Assert.DoesNotContain(v2.Requests, r => r.Method == "PATCH");
        Assert.Empty(server.Requests);
    }

    [Fact]
    public async Task OpenReportCreatesAReportHeadedByTodayAndLinkedToTheAnchorTask()
    {
        using var server = new FakeAnytypeServer();
        FakeV2Handler v2 = WireOpenReads();

        string answer = await NewGestures(server, v2, new StoppedClock()).OpenReportAsync(TaskId, Ct);

        Assert.StartsWith($"report_id : {NewReport}\n", answer, StringComparison.Ordinal);

        JsonObject create = CreateBody(v2);
        Assert.Equal(DevSpace.Types.Report, create["type"]!.GetValue<string>());
        Assert.Equal("# Journal 2026-06-12", create["markdown"]!.GetValue<string>());
        Assert.False(create.ContainsKey("name"));

        var props = (JsonObject)create["properties"]!;
        Assert.Equal([DevSpace.Props.Tasks], props.Select(p => p.Key));

        Assert.Equal(TaskId, ((JsonArray)props[DevSpace.Props.Tasks]!).Single()!.GetValue<string>());

        Assert.False(props.ContainsKey(DevSpace.Props.Projects));

        FakeV2Handler.Seen post = CreateRequest(v2);
        Assert.False(string.IsNullOrWhiteSpace(post.Header("Idempotency-Key")));
    }

    [Fact]
    public async Task OpenReportFailsWhenTheCreateAnswerCarriesNoId()
    {
        using var server = new FakeAnytypeServer();
        FakeV2Handler v2 = WireOpenReads(createAnswer: "{\"type\":\"rapport\"}");

        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => NewGestures(server, v2).OpenReportAsync(TaskId, Ct));

        Assert.Contains("n'a pas d'id", error.Message);
    }

    [Fact]
    public async Task OpenReportAnswersWithTheIdAndOneLineNamingTheTaskAndItsProject()
    {
        using var server = new FakeAnytypeServer();
        FakeV2Handler v2 = WireOpenReads();

        string answer = await NewGestures(server, v2).OpenReportAsync(TaskId, Ct);

        Assert.Equal($"report_id : {NewReport}\nTâche d'ancrage · Mon projet", answer);
        Assert.Equal(["GET", "GET", "POST"], v2.Requests.Select(r => r.Method));
        Assert.DoesNotContain(v2.Requests, r => r.PathAndQuery.Contains("/search"));
        Assert.Empty(server.Requests);
    }

    [Fact]
    public async Task OpenReportNamesADashWhenTheTaskHasNoProject()
    {
        using var server = new FakeAnytypeServer();
        FakeV2Handler v2 = new FakeV2Handler()
            .Reply(HttpStatusCode.OK, V2Named(TaskId, "task", "Tâche d'ancrage"))
            .Reply(HttpStatusCode.Created, "{\"id\":\"" + NewReport + "\"}");

        string answer = await NewGestures(server, v2).OpenReportAsync(TaskId, Ct);

        Assert.Equal($"report_id : {NewReport}\nTâche d'ancrage · —", answer);
    }

    [Fact]
    [Trait("Category", "regression")]
    public async Task OpenReportStillOpensWhenTheProjectCannotBeRead()
    {
        using var server = new FakeAnytypeServer();
        FakeV2Handler v2 = new FakeV2Handler()
            .Reply(HttpStatusCode.OK, V2Named(TaskId, "task", "Tâche d'ancrage",
                ",\"" + DevSpace.Props.Projects + "\":[\"" + ProjectId + "\"]"))
            .Reply(HttpStatusCode.NotFound, "{\"message\":\"object not found\"}")
            .Reply(HttpStatusCode.Created, "{\"id\":\"" + NewReport + "\"}");

        string answer = await NewGestures(server, v2).OpenReportAsync(TaskId, Ct);

        Assert.Equal($"report_id : {NewReport}\nTâche d'ancrage · (projet non lu)", answer);
        Assert.Single(v2.Requests, r => r.Method == "POST");
    }

    [Fact]
    [Trait("Category", "regression")]
    public async Task OpenReportRequiresTheTaskIdBeforeReadingOrWriting()
    {
        using var server = new FakeAnytypeServer();
        var v2 = new FakeV2Handler();

        ArgumentException error = await Assert.ThrowsAsync<ArgumentException>(
            () => NewGestures(server, v2).OpenReportAsync("Tâche d'ancrage", Ct));

        Assert.Contains("id Anytype stable", error.Message);
        Assert.Empty(server.Requests);
        Assert.Empty(v2.Requests);
    }

    [Fact]
    [Trait("Category", "regression")]
    public async Task OpenReportRefusesAnObjectThatIsNotATaskBeforeCreating()
    {
        using var server = new FakeAnytypeServer();
        FakeV2Handler v2 = WireOpenReads(taskType: "idea");

        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => NewGestures(server, v2).OpenReportAsync(TaskId, Ct));

        Assert.Contains("pas une tâche", error.Message);
        Assert.DoesNotContain(v2.Requests, r => r.Method == "POST");
    }

    [Fact]
    public async Task TouchAppendsTheTaskToTheCurrentReportsLinkedTasks()
    {
        using var server = new FakeAnytypeServer();
        server.OnGetObject(OtherTaskId, TaskObject(OtherTaskId, "Autre tâche"));
        server.OnGetObject(NewReport, ReportObject(NewReport, "# Journal", TaskId));
        server.OnPatchObject(NewReport, ReportObject(NewReport, "# Journal", TaskId, OtherTaskId));

        var gestures = NewGestures(server);
        await gestures.TouchTaskAsync(NewReport, OtherTaskId, Ct);

        JsonObject patch = server.LastBodyFor("PATCH");
        var props = (JsonArray)patch["properties"]!;
        JsonObject tasksProp = FindProp(props, DevSpace.Props.Tasks);
        var ids = ((JsonArray)tasksProp["objects"]!).Select(n => n!.GetValue<string>()).ToArray();

        Assert.Equal(new[] { TaskId, OtherTaskId }, ids);
    }

    [Fact]
    public async Task LogAppendsOneTwoParagraphEntryAtTheEndOfTheBody()
    {
        using var server = new FakeAnytypeServer();
        var v2 = new FakeV2Handler()
            .Reply(HttpStatusCode.OK, V2Report(withBlock: true))
            .Reply(HttpStatusCode.OK, "{}");

        await NewGestures(server, v2, new StoppedClock()).LogAsync("  writes the tests \n", NewReport, Ct);

        JsonArray ops = LoggedOps(v2);
        JsonObject op = (JsonObject)Assert.Single(ops)!;
        Assert.Equal("insert_blocks", op["op"]!.GetValue<string>());
        Assert.Equal("last", op["position"]!.GetValue<string>());
        Assert.Equal("2026-06-12 14:05\n\nwrites the tests\n\n ", op["markdown"]!.GetValue<string>());

        FakeV2Handler.Seen patch = v2.Requests.Single(r => r.Method == "PATCH");
        Assert.False(patch.HasHeader("If-Match"));
        Assert.False(string.IsNullOrWhiteSpace(patch.Header("Idempotency-Key")));
        Assert.Empty(server.Requests);
    }

    [Theory]
    [InlineData("paragraph")]
    [InlineData("bulleted")]
    public async Task LogSeparatesAnEntryFromThePreviousOneWithADivider(string earlierBlockType)
    {
        using var server = new FakeAnytypeServer();
        var v2 = new FakeV2Handler()
            .Reply(HttpStatusCode.OK, V2Report(withBlock: true, "paragraph", earlierBlockType))
            .Reply(HttpStatusCode.OK, "{}");

        await NewGestures(server, v2, new StoppedClock()).LogAsync("writes the tests", NewReport, Ct);

        Assert.Equal(
            "---\n\n2026-06-12 14:05\n\nwrites the tests\n\n ",
            LoggedOps(v2).Single()!["markdown"]!.GetValue<string>());
    }

    [Fact]
    public async Task LogAcknowledgesWithoutEchoingTheLineItAppended()
    {
        using var server = new FakeAnytypeServer();
        var v2 = new FakeV2Handler()
            .Reply(HttpStatusCode.OK, V2Report(withBlock: true))
            .Reply(HttpStatusCode.OK, "{}");

        string response = await NewGestures(server, v2, new StoppedClock())
            .LogAsync("a single line not to send back", NewReport, Ct);

        Assert.Equal("Noté.", response);
        Assert.DoesNotContain("single line", response);
        Assert.Contains("a single line not to send back", LoggedOps(v2).Single()!["markdown"]!.GetValue<string>());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [Trait("Category", "regression")]
    public async Task LogOnAFreshReportWritesTheJournalHeadingFirst(bool outlineKeyPresent)
    {
        using var server = new FakeAnytypeServer();
        string read = outlineKeyPresent
            ? V2Report(withBlock: false)
            : "{\"properties\":{}}";
        var v2 = new FakeV2Handler()
            .Reply(HttpStatusCode.OK, read)
            .Reply(HttpStatusCode.OK, "{}");

        await NewGestures(server, v2, new StoppedClock()).LogAsync("writes the tests", NewReport, Ct);

        Assert.Equal(
            "# Journal 2026-06-12\n\n2026-06-12 14:05\n\nwrites the tests\n\n ",
            LoggedOps(v2).Single()!["markdown"]!.GetValue<string>());
    }

    [Fact]
    public async Task LogDatesTheHeadingTodayWhenTheReportHasNoHeadingBlock()
    {
        using var server = new FakeAnytypeServer();
        var v2 = new FakeV2Handler()
            .Reply(HttpStatusCode.OK, "{\"properties\":{},\"outline\":[]}")
            .Reply(HttpStatusCode.OK, "{}");

        await NewGestures(server, v2, new StoppedClock()).LogAsync("writes the tests", NewReport, Ct);

        Assert.StartsWith(
            "# Journal 2026-06-12\n\n",
            LoggedOps(v2).Single()!["markdown"]!.GetValue<string>(),
            StringComparison.Ordinal);
        Assert.Empty(server.Requests);
    }

    [Fact]
    [Trait("Category", "regression")]
    public async Task LogRequiresTheReportIdBeforeReadingOrWriting()
    {
        using var server = new FakeAnytypeServer();
        var v2 = new FakeV2Handler();

        ArgumentException error = await Assert.ThrowsAsync<ArgumentException>(
            () => NewGestures(server, v2).LogAsync("writes the tests", "Journal du jour", Ct));

        Assert.Contains("id Anytype stable", error.Message);
        Assert.Empty(server.Requests);
        Assert.Empty(v2.Requests);
    }

    static FakeV2Handler.Seen CreateRequest(FakeV2Handler v2) =>
        Assert.Single(v2.Requests,
            r => r.Method == "POST" && r.PathAndQuery == "/v2/spaces/space-1/objects");

    static JsonObject CreateBody(FakeV2Handler v2) =>
        (JsonObject)JsonNode.Parse(CreateRequest(v2).Body!)!;

    static JsonObject FindProp(JsonArray props, string key)
    {
        foreach (JsonNode? node in props)
            if (node is JsonObject p && p["key"]?.GetValue<string>() == key)
                return p;
        throw new InvalidOperationException($"Property « {key} » not found in payload.");
    }
}
