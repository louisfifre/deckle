using System.Net;
using System.Text.Json.Nodes;
using PenpotMcp.Penpot;
using Xunit;

namespace PenpotMcp.Tests;

[Trait("Category", "unit")]
public class PenpotApiTests
{
    [Fact]
    public async Task Sends_token_header_and_json_to_the_command_url()
    {
        var handler = new FakeHandler().Answer("get-all-projects", "get-all-projects.json");
        var projects = await handler.Api("x").GetAllProjectsAsync(TestContext.Current.CancellationToken);

        var seen = Assert.Single(handler.Requests);
        Assert.Equal("Token x", seen.Authorization);
        Assert.Equal("application/json", seen.Accept);
        Assert.Equal("/api/main/methods/get-all-projects", seen.Uri.AbsolutePath);
        Assert.Equal(HttpMethod.Post, seen.Method);
        var project = Assert.Single(projects);
        Assert.Equal("Atelier", project.Name);
        Assert.Equal(Fixtures.ProjectId, project.Id);
    }

    [Fact]
    public async Task Reads_project_files()
    {
        var handler = new FakeHandler().Answer("get-project-files", "get-project-files.json");
        var files = await handler.Api().GetProjectFilesAsync(Fixtures.ProjectId, TestContext.Current.CancellationToken);
        var file = Assert.Single(files);
        Assert.Equal(Fixtures.FileId, file.Id);
        Assert.False(file.IsShared);
        Assert.Equal(Fixtures.ProjectId, JsonNode.Parse(handler.Requests[0].Body)!["projectId"]!.GetValue<Guid>());
    }

    [Fact]
    public async Task Get_file_sends_only_the_id_and_lists_pages_in_order_with_objects()
    {
        var handler = new FakeHandler().Answer("get-file", "get-file.json");
        var file = await handler.Api().GetFileAsync(Fixtures.FileId, TestContext.Current.CancellationToken);

        var body = JsonNode.Parse(handler.Requests[0].Body)!.AsObject();
        Assert.Equal(["id"], body.Select(p => p.Key).ToArray());
        Assert.Equal(7, file.Revn);
        Assert.Equal(["🖼️ Couverture", "📐 Références"], file.Pages.Select(p => p.Name).ToArray());
        Assert.Equal(Fixtures.Page1, file.Pages[0].Id);
        var objects = file.Objects(Fixtures.Page1);
        Assert.Equal(4, objects.Count);
        Assert.Equal("rect", objects[Fixtures.Rectangle]["type"]!.GetValue<string>());
    }

    [Fact]
    public async Task Update_file_carries_revn_vern_and_one_session_id_per_instance()
    {
        var handler = new FakeHandler()
            .Answer("get-file", "get-file.json")
            .Answer("update-file", "update-file.json");
        var api = handler.Api();
        var file = await api.GetFileAsync(Fixtures.FileId, TestContext.Current.CancellationToken);
        var change = PageChanges.AddPage(Guid.NewGuid(), "Nouvelle");

        await api.UpdateFileAsync(file, [change], TestContext.Current.CancellationToken);
        await api.UpdateFileAsync(file, [change], TestContext.Current.CancellationToken);

        var updates = handler.Requests.Where(r => r.Uri.AbsolutePath.EndsWith("update-file"))
            .Select(r => TransitBody.Parse(r.Body)).ToList();
        Assert.Equal(2, updates.Count);
        Assert.Equal(7, updates[0]["revn"]!.GetValue<long>());
        Assert.Equal(0, updates[0]["vern"]!.GetValue<long>());
        Assert.Equal(Fixtures.FileId, updates[0]["id"]!.GetValue<Guid>());
        Assert.Equal("add-page", updates[0]["changes"]![0]!["type"]!.GetValue<string>());
        Assert.Equal(updates[0]["sessionId"]!.GetValue<string>(), updates[1]["sessionId"]!.GetValue<string>());
        Assert.NotEqual(Guid.Empty, updates[0]["sessionId"]!.GetValue<Guid>());
    }

    // Regression, 4 December 2026: sent as JSON, the uuid of a mod-obj set stayed a string and
    // Penpot 2.19.3 refused make_component ("invalid shape found", component-id not a uuid).
    [Fact]
    public async Task Update_file_goes_as_transit_with_uuid_values_tagged()
    {
        var handler = new FakeHandler().Answer("get-file", "get-file.json").Answer("update-file", "update-file.json");
        var api = handler.Api();
        var file = await api.GetFileAsync(Fixtures.FileId, TestContext.Current.CancellationToken);
        var component = Guid.NewGuid();
        var changes = new[]
        {
            ComponentChanges.MarkMainRoot(Fixtures.Board, Fixtures.Page1, component, Fixtures.FileId),
            ComponentChanges.Rename(Fixtures.Text, Fixtures.Page1, "~ " + component),
        };

        await api.UpdateFileAsync(file, changes, TestContext.Current.CancellationToken);

        var raw = JsonNode.Parse(handler.Requests[^1].Body)!.AsObject();
        Assert.Equal(Fixtures.FileId.ToString(), raw["~:id"]!.GetValue<string>());
        var sets = raw["~:changes"]![0]!["~:operations"]!.AsArray();
        Assert.Equal("~u" + component, sets.Single(o => o!["~:attr"]!.GetValue<string>() == "component-id")!["~:val"]!.GetValue<string>());
        Assert.Equal("~u" + Fixtures.FileId, sets.Single(o => o!["~:attr"]!.GetValue<string>() == "component-file")!["~:val"]!.GetValue<string>());
        var name = raw["~:changes"]![1]!["~:operations"]![0]!["~:val"]!.GetValue<string>();
        Assert.Equal("~~ " + component, name);
    }

    [Fact]
    public async Task Two_instances_use_two_session_ids()
    {
        var h1 = new FakeHandler().Answer("get-file", "get-file.json").Answer("update-file", "update-file.json");
        var h2 = new FakeHandler().Answer("get-file", "get-file.json").Answer("update-file", "update-file.json");
        foreach (var h in new[] { h1, h2 })
        {
            var api = h.Api();
            await api.UpdateFileAsync(await api.GetFileAsync(Fixtures.FileId, TestContext.Current.CancellationToken), [], TestContext.Current.CancellationToken);
        }
        string Session(FakeHandler h) => TransitBody.Parse(h.Requests[^1].Body)["sessionId"]!.GetValue<string>();
        Assert.NotEqual(Session(h1), Session(h2));
    }

    [Fact]
    public async Task Error_body_becomes_exception_with_its_code_and_never_the_token()
    {
        var handler = new FakeHandler().Answer("update-file", "update-file.error.json", HttpStatusCode.BadRequest);
        var api = handler.Api("secret-token-123");

        var ex = await Assert.ThrowsAsync<PenpotApiException>(() =>
            api.CallAsync("update-file", new JsonObject(), TestContext.Current.CancellationToken));

        Assert.Equal(400, ex.Status);
        Assert.Equal("validation", ex.Type);
        Assert.Equal("revn-conflict", ex.Code);
        Assert.StartsWith("Penpot refused the change (update-file: 400 validation/revn-conflict ", ex.Message);
        Assert.DoesNotContain("secret-token-123", ex.ToString());
    }

    [Fact]
    public async Task Error_without_json_body_keeps_the_status()
    {
        var handler = new FakeHandler();
        var ex = await Assert.ThrowsAsync<PenpotApiException>(() =>
            handler.Api().CallAsync("get-file", new JsonObject(), TestContext.Current.CancellationToken));
        Assert.Equal(404, ex.Status);
    }
}
