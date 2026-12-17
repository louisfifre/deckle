using System.Text.Json.Nodes;
using Deckle.Anytype;
using Deckle.Anytype.Mcp;
using Xunit;

namespace Deckle.Anytype.Mcp.Tests;

[Trait("Category", "integration")]
public sealed class ToolCatalogWiringTests : IDisposable
{
    const string TaskId = "bafyreitaskaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    const string OtherTaskId = "bafyreitaskbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";
    const string ProjectId = "bafyreiprojectaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    const string ReportId = "bafyreireportaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    const string OtherReportId = "bafyreireportbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";

    static CancellationToken Ct => TestContext.Current.CancellationToken;

    readonly FakeAnytypeSpace _space = new();
    readonly AnytypeApiClient _client;
    readonly Clock _clock = new(new DateTime(2026, 11, 24, 9, 0, 0));
    readonly IReadOnlyList<ToolDescriptor> _tools;

    public ToolCatalogWiringTests()
    {
        _client = new AnytypeApiClient(_space.Credentials);
        var resolver = new NameResolver(_client);
        _tools = ToolCatalog.Build(
            new SessionGestures(_client, resolver, _client.V2, _clock),
            new TaskGestures(_client, resolver, _client.V2),
            new ProjectGestures(_client, resolver, _client.V2),
            new QueryGestures(_client, resolver, _client.V2),
            new ReadGestures(resolver, _client.V2),
            new DocumentGestures(_client),
            new ContactGestures(_client, resolver, _client.V2));
    }

    public void Dispose()
    {
        _client.Dispose();
        _space.Dispose();
    }

    sealed class Clock(DateTime start) : TimeProvider
    {
        DateTime _now = start;

        public void At(int hour, int minute) => _now = _now.Date.AddHours(hour).AddMinutes(minute);

        public override DateTimeOffset GetUtcNow() => new(DateTime.SpecifyKind(_now, DateTimeKind.Utc));

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    async Task<string> Call(string tool, JsonObject arguments) =>
        (await _tools.Single(t => t.Name == tool)
            .Handler((JsonObject)JsonNode.Parse(arguments.ToJsonString())!, Ct)).Text;

    FakeAnytypeSpace.Stored AddReport(string id, params string[] taskIds) =>
        _space.Add(id, DevSpace.Types.Report, "", "# Journal 2026-11-24",
            (DevSpace.Props.Tasks, FakeAnytypeSpace.Ids(taskIds)));

    [Fact]
    public async Task OpenReportOpensAReportOnTheTaskItIsGivenAndNamesTheTaskAndItsProject()
    {
        _space.Add(ProjectId, DevSpace.Types.Project, "Anytype");
        _space.Add(TaskId, DevSpace.Types.Task, "Écrire les tests",
            properties: (DevSpace.Props.Projects, FakeAnytypeSpace.Ids(ProjectId)));
        _space.Add(OtherTaskId, DevSpace.Types.Task, "Une autre tâche");

        string answer = await Call("open_report", new JsonObject { ["task"] = TaskId });

        FakeAnytypeSpace.Stored report = Assert.Single(
            _space.Objects, o => o.Type == DevSpace.Types.Report);
        Assert.Equal([TaskId], report.Ids(DevSpace.Props.Tasks));
        Assert.Equal($"report_id : {report.Id}\nÉcrire les tests · Anytype", answer);
    }

    [Fact]
    public async Task LogWritesTheLineInTheReportItIsGivenAndInNoOtherOne()
    {
        FakeAnytypeSpace.Stored target = AddReport(ReportId, TaskId);
        FakeAnytypeSpace.Stored other = AddReport(OtherReportId, TaskId);
        string otherBefore = other.Markdown;

        string answer = await Call("log", new JsonObject
        {
            ["line"] = "Choisi : un faux serveur Anytype.",
            ["report"] = ReportId,
        });

        Assert.Contains("Choisi : un faux serveur Anytype.", target.Markdown);
        Assert.Equal(otherBefore, other.Markdown);
        Assert.Equal("Noté.", answer);
    }

    [Fact]
    public async Task CloseReportWritesItsClosingEntryInTheReportAndTheTimeOnEachTaskItCarries()
    {
        _space.Add(TaskId, DevSpace.Types.Task, "Écrire les tests");
        _space.Add(OtherTaskId, DevSpace.Types.Task, "Relire");
        FakeAnytypeSpace.Stored report = AddReport(ReportId, TaskId, OtherTaskId);
        FakeAnytypeSpace.Stored elsewhere = AddReport(OtherReportId, TaskId);
        string elsewhereBefore = elsewhere.Markdown;

        string answer = await Call("close_report", new JsonObject
        {
            ["report"] = ReportId,
            ["summary"] = "Fini : les cinq outils. Reste : rien.",
            ["done"] = new JsonArray(TaskId),
            ["corrected_hours"] = 2,
        });

        Assert.Contains(
            ReportTime.ClosingLine(2, "Fini : les cinq outils. Reste : rien.", corrected: true),
            report.Markdown);
        Assert.Equal(elsewhereBefore, elsewhere.Markdown);

        Assert.True(_space[TaskId].Checkbox(DevSpace.Props.Done));
        Assert.False(_space[OtherTaskId].Checkbox(DevSpace.Props.Done));
        Assert.Equal(1, _space[TaskId].Number(DevSpace.Props.TimeActual));
        Assert.Equal(1, _space[OtherTaskId].Number(DevSpace.Props.TimeActual));

        Assert.Contains("[x] Écrire les tests", answer);
        Assert.Contains("[ ] Relire", answer);
    }

    [Fact]
    public async Task ClosingAReportAgainKeepsItsFigureAndDoesNotCountItTwice()
    {
        _space.Add(TaskId, DevSpace.Types.Task, "Écrire les tests");
        FakeAnytypeSpace.Stored report = AddReport(ReportId, TaskId);

        await WorkAndCloseOnce();
        Assert.Equal(2, _space[TaskId].Number(DevSpace.Props.TimeActual));

        _clock.At(11, 30);
        string answer = await Call("close_report", new JsonObject
        {
            ["report"] = ReportId, ["summary"] = "Résumé corrigé.",
        });

        Assert.Equal(2, _space[TaskId].Number(DevSpace.Props.TimeActual));
        Assert.Contains(ReportTime.ClosingLine(2, "Résumé corrigé.", corrected: false), report.Markdown);
        Assert.StartsWith("Rapport clos : temps réel 2 h", answer, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ClosingAReportAgainWithACorrectedTimeReplacesTheFigureInsteadOfAddingToIt()
    {
        _space.Add(TaskId, DevSpace.Types.Task, "Écrire les tests");
        AddReport(ReportId, TaskId);

        await WorkAndCloseOnce();
        _clock.At(11, 30);
        await Call("close_report", new JsonObject
        {
            ["report"] = ReportId, ["summary"] = "Temps corrigé.", ["corrected_hours"] = 3,
        });

        Assert.Equal(3, _space[TaskId].Number(DevSpace.Props.TimeActual));
    }

    async Task WorkAndCloseOnce()
    {
        _clock.At(9, 0);
        await Call("log", new JsonObject { ["line"] = "Début.", ["report"] = ReportId });
        _clock.At(10, 0);
        await Call("log", new JsonObject { ["line"] = "Livré.", ["report"] = ReportId });
        _clock.At(11, 0);
        await Call("close_report", new JsonObject { ["report"] = ReportId, ["summary"] = "Fini." });
    }

    [Fact]
    public async Task UpdateRenamesAndSetsThePropertiesOfTheObjectItIsGivenAndOfNoOtherOne()
    {
        _space.Add(TaskId, DevSpace.Types.Task, "Ancien titre");
        _space.Add(OtherTaskId, DevSpace.Types.Task, "Autre tâche");

        await Call("update", new JsonObject
        {
            ["object"] = TaskId,
            ["name"] = "Nouveau titre",
            ["properties"] = new JsonObject { [DevSpace.Props.DueDate] = "2026-12-01" },
        });

        Assert.Equal("Nouveau titre", _space[TaskId].Name);
        Assert.Equal("2026-12-01", _space[TaskId].Text(DevSpace.Props.DueDate));
        Assert.Equal("Autre tâche", _space[OtherTaskId].Name);
        Assert.Empty(_space[OtherTaskId].Properties);
    }

    [Fact]
    public async Task CreateTaskMakesATaskUnderTheProjectWithEachValueInItsOwnProperty()
    {
        _space.Add(ProjectId, DevSpace.Types.Project, "Anytype");
        _space.Add(OtherTaskId, DevSpace.Types.Task, "Orchestration");

        string answer = await Call("create_task", new JsonObject
        {
            ["project"] = ProjectId,
            ["name"] = "Écrire les tests des outils",
            ["type"] = "production",
            ["priority"] = 3,
            ["due_date"] = "2026-12-01",
            ["time_estimated"] = 1.5,
            ["done_definition"] = "Les cinq outils ont leur test.",
            ["orchestrated_by"] = OtherTaskId,
        });

        FakeAnytypeSpace.Stored task = Assert.Single(
            _space.Objects, o => o.Type == DevSpace.Types.Task && o.Id != OtherTaskId);
        Assert.Equal("Écrire les tests des outils", task.Name);
        Assert.Equal([ProjectId], task.Ids(DevSpace.Props.Projects));
        Assert.Equal([OtherTaskId], task.Ids(DevSpace.Props.OrchestratedBy));
        Assert.Equal(
            [DevSpace.TaskType.NameFor(DevSpace.TaskType.Resolve("production")!)!],
            task.Ids(DevSpace.Props.TaskType));
        Assert.Equal(["3"], task.Ids(DevSpace.Props.Priority));
        Assert.Equal("2026-12-01", task.Text(DevSpace.Props.DueDate));
        Assert.Equal(1.5, task.Number(DevSpace.Props.TimeEstimated));
        Assert.Equal("Les cinq outils ont leur test.", task.Text(DevSpace.Props.DoneDefinition));
        Assert.Contains($"id : {task.Id}", answer);
    }

    const string EpicId = "bafyreiepicaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";

    [Theory]
    [InlineData("subject_overview", "subject")]
    [InlineData("project_overview", "project")]
    public async Task SubjectOverviewAndItsFormerNameAnswerWithTheSubjectAndItsTasks(string tool, string argument)
    {
        _space.Add(ProjectId, DevSpace.Types.Project, "Anytype");
        _space.Add(TaskId, DevSpace.Types.Task, "Écrire les tests",
            properties: (DevSpace.Props.Projects, FakeAnytypeSpace.Ids(ProjectId)));

        string answer = await Call(tool, new JsonObject { [argument] = ProjectId });

        Assert.StartsWith($"id : {ProjectId}\nAnytype", answer, StringComparison.Ordinal);
        Assert.Contains("[ ] Écrire les tests", answer);
    }

    [Theory]
    [InlineData("project_properties", "project")]
    [InlineData("epic_properties", "epic")]
    public async Task ProjectPropertiesAndItsFormerNameAnswerWithTheProjet(string tool, string argument)
    {
        _space.Add(EpicId, DevSpace.Types.Epic, "Deckle");

        string answer = await Call(tool, new JsonObject { [argument] = EpicId });

        Assert.Contains(EpicId, answer);
        Assert.Contains("Deckle", answer);
    }

    [Theory]
    [InlineData("list_subjects")]
    [InlineData("list_projects")]
    public async Task ListSubjectsAndItsFormerNameListTheSubjectsThatAreNotArchived(string tool)
    {
        _space.Add(ProjectId, DevSpace.Types.Project, "Anytype");

        string answer = await Call(tool, new JsonObject());

        Assert.Contains("Anytype", answer);
    }

    [Theory]
    [InlineData("create_subject", "project")]
    [InlineData("create_project", "epic")]
    public async Task CreateSubjectAndItsFormerNameMakeASujetUnderTheProjetTheyAreGiven(string tool, string argument)
    {
        _space.Add(EpicId, DevSpace.Types.Epic, "Deckle");

        string answer = await Call(tool, new JsonObject { ["name"] = "Sécurité", [argument] = EpicId });

        FakeAnytypeSpace.Stored created = Assert.Single(_space.Objects, o => o.Type == DevSpace.Types.Project);
        Assert.Equal("Sécurité", created.Name);
        Assert.Equal([EpicId], created.Ids(DevSpace.Props.Epic));
        Assert.StartsWith("Sujet créé : Sécurité", answer, StringComparison.Ordinal);
        Assert.Contains("Ajouté au projet Deckle", answer);
    }

    [Fact]
    public async Task CreateTaskTakesSubjectOrItsFormerNameProject()
    {
        _space.Add(ProjectId, DevSpace.Types.Project, "Anytype");

        foreach (string argument in new[] { "subject", "project" })
            await Call("create_task", new JsonObject
            {
                [argument] = ProjectId, ["name"] = $"Tâche {argument}", ["type"] = "production",
            });

        foreach (string argument in new[] { "subject", "project" })
            Assert.Equal(
                [ProjectId],
                Assert.Single(_space.Objects, o => o.Name == $"Tâche {argument}").Ids(DevSpace.Props.Projects));
    }
}