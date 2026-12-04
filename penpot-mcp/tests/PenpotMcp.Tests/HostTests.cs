using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using PenpotMcp.Hosting;
using PenpotMcp.Tools;
using PenpotMcp.Work;
using Xunit;

namespace PenpotMcp.Tests;

[Trait("Category", "integration")]
public class HostTests
{
    private const string Session = "session-secret-token";
    private const string Manager = "manager-secret-token";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static PenpotMcpSettings Settings(bool draw, bool export = false) => new()
    {
        BaseUrl = "http://penpot.test",
        PenpotToken = "penpot-token",
        SessionToken = Session,
        ManagerToken = Manager,
        DrawThroughApi = draw,
        ExportThroughApi = export,
    };

    private sealed class Running(WebApplication app, FakePenpot fake) : IAsyncDisposable
    {
        public FakePenpot Fake { get; } = fake;
        public string Endpoint => app.Urls.First() + "/mcp";
        public string BaseUrl => app.Urls.First();
        public ValueTask DisposeAsync() => app.DisposeAsync();
    }

    private static async Task<Running> StartAsync(bool draw, bool export = false)
    {
        var fake = new FakePenpot();
        var project = fake.AddProject("Deckle");
        fake.AddApplication(project, "Outpost Tools");
        var app = PenpotMcpHost.Build([], Settings(draw, export), fake, urls: "http://127.0.0.1:0");
        await app.StartAsync(Ct);
        return new Running(app, fake);
    }

    private static Task<McpClient> ConnectAsync(Running host, string token) =>
        McpClient.CreateAsync(new HttpClientTransport(new HttpClientTransportOptions
        {
            Endpoint = new Uri(host.Endpoint),
            TransportMode = HttpTransportMode.StreamableHttp,
            EnableStandaloneGetStream = false,
            AdditionalHeaders = new Dictionary<string, string> { ["Authorization"] = $"Bearer {token}" },
        }), cancellationToken: Ct);

    private static async Task<HttpResponseMessage> PostAsync(Running host, string? bearer)
    {
        using var http = new HttpClient();
        var request = new HttpRequestMessage(HttpMethod.Post, host.Endpoint)
        {
            Content = new StringContent("""{"jsonrpc":"2.0","id":1,"method":"tools/list"}""", Encoding.UTF8, "application/json"),
        };
        request.Headers.Accept.ParseAdd("application/json");
        request.Headers.Accept.ParseAdd("text/event-stream");
        if (bearer is not null) request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {bearer}");
        return await http.SendAsync(request, Ct);
    }

    [Fact]
    public async Task Without_a_bearer_or_with_an_unknown_one_the_answer_is_401_with_www_authenticate()
    {
        await using var host = await StartAsync(true);
        foreach (var bearer in new string?[] { null, "wrong" })
        {
            using var response = await PostAsync(host, bearer);
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.Equal("Bearer", response.Headers.WwwAuthenticate.ToString());
        }
    }

    [Fact]
    public async Task Health_answers_without_auth_and_get_mcp_is_refused()
    {
        await using var host = await StartAsync(true);
        using var http = new HttpClient();
        var health = await http.GetAsync(host.BaseUrl + "/health", Ct);
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        Assert.Equal("ok", JsonNode.Parse(await health.Content.ReadAsStringAsync(Ct))!["status"]!.GetValue<string>());
        var get = await http.GetAsync(host.Endpoint, Ct);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, get.StatusCode);
    }

    [Fact]
    public async Task Both_profiles_list_the_tools_and_draw_shapes_carries_each_profiles_description()
    {
        await using var host = await StartAsync(true, true);
        await using var session = await ConnectAsync(host, Session);
        await using var manager = await ConnectAsync(host, Manager);

        var sessionTools = await session.ListToolsAsync(cancellationToken: Ct);
        var managerTools = await manager.ListToolsAsync(cancellationToken: Ct);

        Assert.Equal(
            ["change_shapes", "copy_board", "draw_shapes", "find_designs", "new_application", "open_exploration", "put_in_reference", "show_boards"],
            sessionTools.Select(t => t.Name).Order().ToArray());
        Assert.Equal(
            sessionTools.Select(t => t.Name).Concat(["make_component"]).Order(),
            managerTools.Select(t => t.Name).Order());
        var names = managerTools.Select(t => t.Name).ToList();
        Assert.Equal(names.IndexOf("draw_shapes") + 1, names.IndexOf("make_component"));
        Assert.StartsWith("Draws boards, rectangles, ellipses, texts, icons, paths, images (kind image, from a url) and design-system components on an exploration page.",
            sessionTools.Single(t => t.Name == "draw_shapes").Description);
        Assert.StartsWith("Draws boards, rectangles, ellipses, texts, icons, paths, images (kind image, from a url) and design-system components on an exploration page, or on a reference page to redo it from the code.",
            managerTools.Single(t => t.Name == "draw_shapes").Description);
    }

    [Fact]
    public async Task Draw_shapes_is_absent_when_drawing_through_the_api_is_off()
    {
        await using var host = await StartAsync(false);
        await using var session = await ConnectAsync(host, Session);
        await using var manager = await ConnectAsync(host, Manager);
        var tools = await session.ListToolsAsync(cancellationToken: Ct);
        Assert.DoesNotContain(tools, t => t.Name == "draw_shapes");
        Assert.DoesNotContain(tools, t => t.Name == "make_component");
        Assert.DoesNotContain(await manager.ListToolsAsync(cancellationToken: Ct), t => t.Name is "draw_shapes" or "make_component");
        Assert.Contains("Drawing, and copying a reference page into an exploration, go through Penpot's own MCP, with the file open in a browser tab.", session.ServerInstructions);
    }

    [Fact]
    public async Task The_instructions_say_the_server_is_not_validated_by_Louis()
    {
        await using var host = await StartAsync(true);
        await using var session = await ConnectAsync(host, Session);
        Assert.Contains("not validated by Louis", session.ServerInstructions);
        Assert.DoesNotContain("go through Penpot's own MCP", session.ServerInstructions);
        Assert.Contains("Images of boards come from export_shape", session.ServerInstructions);
    }

    [Fact]
    public async Task A_tool_call_through_the_protocol_reaches_the_fake_penpot()
    {
        await using var host = await StartAsync(true);
        await using var session = await ConnectAsync(host, Session);
        var result = await session.CallToolAsync("find_designs",
            new Dictionary<string, object?> { ["words"] = "outpost" }, cancellationToken: Ct);
        Assert.True(result.IsError != true);
        Assert.Contains("application « Outpost Tools » · project « Deckle »",
            Assert.IsType<TextContentBlock>(result.Content[0]).Text);
    }

    [Fact]
    public async Task A_thrown_exception_comes_back_as_is_error_with_what_to_do_next()
    {
        await using var host = await StartAsync(true);
        await using var session = await ConnectAsync(host, Session);
        var result = await session.CallToolAsync("open_exploration", new Dictionary<string, object?>
        {
            ["application"] = "Outpost Tools", ["task_id"] = "", ["task_title"] = "T",
        }, cancellationToken: Ct);
        Assert.True(result.IsError);
        Assert.Contains("Anytype", Assert.IsType<TextContentBlock>(result.Content[0]).Text);
    }

    [Fact]
    public async Task Show_boards_is_absent_when_export_through_the_api_is_off_and_the_instructions_say_where_images_come_from()
    {
        await using var host = await StartAsync(true);
        await using var session = await ConnectAsync(host, Session);
        var tools = await session.ListToolsAsync(cancellationToken: Ct);
        Assert.DoesNotContain(tools, t => t.Name == "show_boards");
        Assert.Contains("Images of boards come from export_shape", session.ServerInstructions);
    }
}

[Trait("Category", "unit")]
public class CatalogTests
{
    private static ToolContext Context(bool draw, bool export = true) =>
        new(new FakePenpot().Api(), new NotProvenBoardImages(), draw, export);

    [Fact]
    public void Change_and_draw_descriptions_list_every_change_and_per_shape_option_at_the_start()
    {
        var tools = ToolCatalog.Build(ClientProfile.Session, Context(true));
        var change = tools.Single(t => t.Name == "change_shapes").Description;
        foreach (var word in new[] { "text", "font", "runs", "color", "place", "size", "corners", "border", "opacity", "order", "name", "variant", "texts", "glyph", "hidden" })
            Assert.Contains(word, change[..change.IndexOf(". ", StringComparison.Ordinal)]);
        var draw = tools.Single(t => t.Name == "draw_shapes").Description;
        var options = draw[draw.IndexOf("Per-shape options", StringComparison.Ordinal)..];
        foreach (var word in new[] { "behind", "repeat", "replace", "inside", "stroke_align", "path" })
            Assert.Contains(word, options[..options.IndexOf(". ", StringComparison.Ordinal)]);
    }

    [Fact]
    public void Copy_and_change_descriptions_say_that_a_copy_takes_a_new_name_and_place_and_name_renames()
    {
        var tools = ToolCatalog.Build(ClientProfile.Session, Context(true));
        var copy = tools.Single(t => t.Name == "copy_board");
        var first = copy.Description[..copy.Description.IndexOf(" to start", StringComparison.Ordinal)];
        Assert.Contains("new name (name) and place (x, y, inside", first);
        var properties = copy.InputSchema["properties"]!;
        Assert.Contains("New name of the copy", properties["name"]!["description"]!.GetValue<string>());
        Assert.Contains("x, y and inside", properties["name"]!["description"]!.GetValue<string>());
        var change = tools.Single(t => t.Name == "change_shapes");
        Assert.Contains("name (rename)", change.Description[..change.Description.IndexOf(". ", StringComparison.Ordinal)]);
        var item = change.InputSchema["properties"]!["changes"]!["items"]!["properties"]!;
        Assert.StartsWith("Renames the shape", item["name"]!["description"]!.GetValue<string>());
    }

    [Fact]
    public void Draw_and_change_descriptions_say_how_to_center_a_text_on_a_shape()
    {
        foreach (var tool in ToolCatalog.Build(ClientProfile.Session, Context(true)).Where(t => t.Name is "draw_shapes" or "change_shapes"))
            Assert.Contains("to center a text on a shape, give the text the shape's y and height and vertical_align center", tool.Description);
    }

    [Theory]
    [InlineData(ClientProfile.Session)]
    [InlineData(ClientProfile.Manager)]
    public void The_tool_set_is_exactly_the_known_names_and_every_schema_closes_additional_properties(ClientProfile profile)
    {
        var tools = ToolCatalog.Build(profile, Context(true));
        string[] expected = profile == ClientProfile.Manager
            ? ["find_designs", "open_exploration", "draw_shapes", "make_component", "change_shapes", "show_boards", "copy_board", "put_in_reference", "new_application"]
            : ["find_designs", "open_exploration", "draw_shapes", "change_shapes", "show_boards", "copy_board", "put_in_reference", "new_application"];
        Assert.Equal(expected, tools.Select(t => t.Name).ToArray());
        foreach (var tool in tools)
        {
            Assert.False(tool.InputSchema["additionalProperties"]!.GetValue<bool>(), tool.Name);
            Assert.False(tool.Destructive, tool.Name);
        }
        var draw = tools.Single(t => t.Name == "draw_shapes");
        Assert.False(draw.InputSchema["properties"]!["shapes"]!["items"]!["additionalProperties"]!.GetValue<bool>());
        Assert.Equal(1, draw.InputSchema["properties"]!["shapes"]!["minItems"]!.GetValue<int>());
    }

    [Theory]
    [InlineData(ClientProfile.Session)]
    [InlineData(ClientProfile.Manager)]
    public void Draw_and_make_component_are_not_mounted_when_drawing_through_the_api_is_off(ClientProfile profile)
    {
        var names = ToolCatalog.Build(profile, Context(false)).Select(t => t.Name).ToArray();
        Assert.Equal(["find_designs", "open_exploration", "show_boards", "put_in_reference", "new_application"], names);
    }

    [Fact]
    public void Show_boards_is_not_mounted_when_export_through_the_api_is_off()
    {
        var names = ToolCatalog.Build(ClientProfile.Session, Context(true, false)).Select(t => t.Name).ToArray();
        Assert.Equal(["find_designs", "open_exploration", "draw_shapes", "change_shapes", "copy_board", "put_in_reference", "new_application"], names);
    }

    [Fact]
    public void Only_find_designs_and_show_boards_are_read_only()
    {
        var readOnly = ToolCatalog.Build(ClientProfile.Session, Context(true)).Where(t => t.ReadOnly).Select(t => t.Name).Order();
        Assert.Equal(["find_designs", "show_boards"], readOnly.ToArray());
    }
}
