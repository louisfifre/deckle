using System.Net;
using System.Net.Http.Headers;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using PenpotMcp.Hosting;
using PenpotMcp.Penpot;
using PenpotMcp.Work;
using Xunit;

namespace PenpotMcp.Tests;

/// <summary>show_boards with a renderer that asks the server for work, as the one on win-serv does.</summary>
[Trait("Category", "integration")]
public class RenderTests
{
    private const string Session = "session-secret-token";
    private const string Render = "render-secret-token";
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 1, 2, 3];
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class Running(WebApplication app, FakePenpot fake, FakePenpot.FakeFile file) : IAsyncDisposable
    {
        public FakePenpot Fake { get; } = fake;
        public FakePenpot.FakeFile File { get; } = file;
        public string BaseUrl => app.Urls.First();
        public ValueTask DisposeAsync() => app.DisposeAsync();
    }

    private static async Task<Running> StartAsync()
    {
        var fake = new FakePenpot();
        var project = fake.AddProject("Deckle");
        var file = fake.AddApplication(project, "Outpost Tools");
        var page = fake.AddPageAfter(file, PenpotMcp.Layout.PageNames.WorkInProgress, "Stats");
        fake.AddBoard(file, page, "Card A", new Rect(0, 0, 300, 120));
        fake.AddBoard(file, page, "Card B", new Rect(400, 0, 300, 120));
        var settings = new PenpotMcpSettings
        {
            BaseUrl = "http://penpot.test", PenpotToken = "penpot-token", SessionToken = Session,
            ManagerToken = "manager-secret-token", DrawThroughApi = true, ExportThroughApi = false, RenderToken = Render,
        };
        var app = PenpotMcpHost.Build([], settings, fake, urls: "http://127.0.0.1:0");
        await app.StartAsync(Ct);
        return new Running(app, fake, file);
    }

    private static HttpClient Client(Running host, string? bearer)
    {
        var http = new HttpClient { BaseAddress = new Uri(host.BaseUrl) };
        if (bearer is not null) http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        return http;
    }

    private static Task<McpClient> ConnectAsync(Running host) =>
        McpClient.CreateAsync(new HttpClientTransport(new HttpClientTransportOptions
        {
            Endpoint = new Uri(host.BaseUrl + "/mcp"),
            TransportMode = HttpTransportMode.StreamableHttp,
            EnableStandaloneGetStream = false,
            AdditionalHeaders = new Dictionary<string, string> { ["Authorization"] = $"Bearer {Session}" },
        }), cancellationToken: Ct);

    /// <summary>Asks for work until it gets a job; returns it as JSON.</summary>
    private static async Task<JsonObject> NextJobAsync(HttpClient renderer)
    {
        while (true)
        {
            using var reply = await renderer.GetAsync("/render/next?wait=1", Ct);
            if (reply.StatusCode == HttpStatusCode.OK) return JsonNode.Parse(await reply.Content.ReadAsStringAsync(Ct))!.AsObject();
            Assert.Equal(HttpStatusCode.NoContent, reply.StatusCode);
        }
    }

    [Fact]
    public async Task Show_boards_returns_one_image_per_board_drawn_by_the_renderer_with_its_reads_proxied_with_the_penpot_token()
    {
        await using var host = await StartAsync();
        using var renderer = Client(host, Render);
        using (var first = await renderer.GetAsync("/render/next?wait=0", Ct)) Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);

        var rendering = Task.Run(async () =>
        {
            var boards = new List<string>();
            for (var i = 0; i < 2; i++)
            {
                var job = await NextJobAsync(renderer);
                boards.Add(job["board"]!.GetValue<string>());
                var id = job["id"]!.GetValue<string>();
                using var read = await renderer.GetAsync(
                    $"/render/{id}/api/main/methods/get-page?file-id={job["fileId"]}&page-id={job["pageId"]}", Ct);
                Assert.Equal(HttpStatusCode.OK, read.StatusCode);
                using var sent = await renderer.PostAsync($"/render/{id}/result",
                    new ByteArrayContent(Png) { Headers = { ContentType = new MediaTypeHeaderValue("image/png") } }, Ct);
                Assert.Equal(HttpStatusCode.NoContent, sent.StatusCode);
            }
            return boards;
        }, Ct);

        await using var session = await ConnectAsync(host);
        var result = await session.CallToolAsync("show_boards",
            new Dictionary<string, object?> { ["application"] = "Outpost Tools", ["page"] = "Stats" }, cancellationToken: Ct);

        Assert.True(result.IsError != true, (result.Content[0] as TextContentBlock)?.Text);
        Assert.Contains("call show_boards", session.ServerInstructions);
        Assert.Equal(["Card A", "Card B"], await rendering);
        Assert.Equal(2, result.Content.OfType<ImageContentBlock>().Count());
        Assert.Contains("board « Card B » · 300×120 at 400,0 · page « Stats »", Assert.IsType<TextContentBlock>(result.Content[0]).Text);
        Assert.Equal("Token penpot-token", host.Fake.Authorizations[host.Fake.Commands.LastIndexOf("get-page")]);
    }

    [Fact]
    public async Task The_renderer_reads_only_the_render_page_commands_of_the_job_file_while_it_holds_the_job()
    {
        await using var host = await StartAsync();
        using var renderer = Client(host, Render);
        var rendering = Task.Run(async () =>
        {
            var job = await NextJobAsync(renderer);
            var id = job["id"]!.GetValue<string>();
            var file = job["fileId"]!.GetValue<string>();
            var codes = new List<HttpStatusCode>();
            foreach (var path in new[]
                     {
                         $"/render/{id}/api/main/methods/update-file?file-id={file}",
                         $"/render/{id}/api/main/methods/get-page?file-id={Guid.NewGuid()}",
                         $"/render/{id}/api/main/methods/get-page",
                         $"/render/{Guid.NewGuid()}/api/main/methods/get-page?file-id={file}",
                         $"/render/{id}/api/main/methods/get-font-variants?file-id={file}",
                     })
            {
                using var reply = await renderer.GetAsync(path, Ct);
                codes.Add(reply.StatusCode);
            }
            using var failed = await renderer.PostAsync($"/render/{id}/result", new StringContent("the canvas stayed empty"), Ct);
            using var after = await renderer.GetAsync($"/render/{id}/api/main/methods/get-page?file-id={file}", Ct);
            codes.Add(after.StatusCode);
            return codes;
        }, Ct);

        await using var session = await ConnectAsync(host);
        var result = await session.CallToolAsync("show_boards", new Dictionary<string, object?>
            { ["application"] = "Outpost Tools", ["page"] = "Stats", ["board"] = "Card A" }, cancellationToken: Ct);

        Assert.Equal(
            [HttpStatusCode.Forbidden, HttpStatusCode.Forbidden, HttpStatusCode.Forbidden, HttpStatusCode.NotFound,
             HttpStatusCode.OK, HttpStatusCode.NotFound],
            await rendering);
        Assert.True(result.IsError);
        Assert.Contains("the canvas stayed empty", Assert.IsType<TextContentBlock>(result.Content[0]).Text);
        Assert.DoesNotContain("update-file", host.Fake.Commands);
    }

    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 9, 8, 7];

    [Fact]
    public async Task The_renderer_gets_the_images_of_the_job_file_from_the_assets_route_and_never_those_of_another_file_or_without_a_job()
    {
        await using var host = await StartAsync();
        var page = host.File.Pages.Single(p => p.Name == "Stats");
        var board = host.Fake.AddBoard(host.File, page, "Gallery", new Rect(0, 0, 300, 200));
        var mine = host.Fake.AddImage(page, "Photo", new Rect(0, 0, 100, 80), board, Jpeg, "image/jpeg");
        var other = host.Fake.AddFile(host.Fake.Projects.Keys.First(), "Other app");
        var otherPage = host.Fake.AddPage(other, "Page 1");
        var foreign = host.Fake.AddImage(otherPage, "Elsewhere", new Rect(0, 0, 10, 10), Shapes.Root, Png, "image/png");

        using var renderer = Client(host, Render);
        var rendering = Task.Run(async () =>
        {
            var job = await NextJobAsync(renderer);
            var id = job["id"]!.GetValue<string>();
            var answers = new List<(HttpStatusCode, string?, byte[])>();
            foreach (var path in new[]
                     {
                         $"/render/{id}/assets/by-file-media-id/{mine}",
                         $"/render/{id}/assets/by-file-media-id/{mine}/thumbnail",
                         $"/render/{id}/assets/by-file-media-id/{foreign}",
                         $"/render/{id}/assets/by-file-media-id/{Guid.NewGuid()}",
                         $"/render/{Guid.NewGuid()}/assets/by-file-media-id/{mine}",
                     })
            {
                using var reply = await renderer.GetAsync(path, Ct);
                answers.Add((reply.StatusCode, reply.Content.Headers.ContentType?.MediaType, await reply.Content.ReadAsByteArrayAsync(Ct)));
            }
            using var sent = await renderer.PostAsync($"/render/{id}/result",
                new ByteArrayContent(Png) { Headers = { ContentType = new MediaTypeHeaderValue("image/png") } }, Ct);
            using var after = await renderer.GetAsync($"/render/{id}/assets/by-file-media-id/{mine}", Ct);
            answers.Add((after.StatusCode, null, []));
            return answers;
        }, Ct);

        await using var session = await ConnectAsync(host);
        var result = await session.CallToolAsync("show_boards", new Dictionary<string, object?>
            { ["application"] = "Outpost Tools", ["page"] = "Stats", ["board"] = "Gallery" }, cancellationToken: Ct);
        Assert.True(result.IsError != true, (result.Content[0] as TextContentBlock)?.Text);

        var answers = await rendering;
        Assert.Equal(
            [HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.NotFound, HttpStatusCode.NotFound, HttpStatusCode.NotFound, HttpStatusCode.NotFound],
            answers.Select(a => a.Item1));
        foreach (var served in answers.Take(2))
        {
            Assert.Equal("image/jpeg", served.Item2);
            Assert.Equal(Jpeg, served.Item3);
        }
        Assert.Equal(2, host.Fake.Commands.Count(c => c == "asset"));
        Assert.Equal("Token penpot-token", host.Fake.Authorizations[host.Fake.Commands.IndexOf("asset")]);
    }

    [Fact]
    public async Task The_images_of_a_board_cost_one_read_of_the_file_for_the_whole_job()
    {
        await using var host = await StartAsync();
        var page = host.File.Pages.Single(p => p.Name == "Stats");
        var board = host.Fake.AddBoard(host.File, page, "Gallery", new Rect(0, 0, 300, 200));
        var media = Enumerable.Range(0, 12)
            .Select(i => host.Fake.AddImage(page, $"Photo {i}", new Rect(0, 0, 10, 10), board, Jpeg, "image/jpeg")).ToList();

        using var renderer = Client(host, Render);
        var rendering = Task.Run(async () =>
        {
            var job = await NextJobAsync(renderer);
            var id = job["id"]!.GetValue<string>();
            var reads = host.Fake.Commands.Count(c => c == "get-file");
            var statuses = new List<HttpStatusCode>();
            foreach (var m in media)
            {
                using var reply = await renderer.GetAsync($"/render/{id}/assets/by-file-media-id/{m}", Ct);
                statuses.Add(reply.StatusCode);
            }
            var readsForImages = host.Fake.Commands.Count(c => c == "get-file") - reads;
            using var sent = await renderer.PostAsync($"/render/{id}/result",
                new ByteArrayContent(Png) { Headers = { ContentType = new MediaTypeHeaderValue("image/png") } }, Ct);
            return (statuses, readsForImages);
        }, Ct);

        await using var session = await ConnectAsync(host);
        var result = await session.CallToolAsync("show_boards", new Dictionary<string, object?>
            { ["application"] = "Outpost Tools", ["page"] = "Stats", ["board"] = "Gallery" }, cancellationToken: Ct);
        Assert.True(result.IsError != true, (result.Content[0] as TextContentBlock)?.Text);

        var (statuses, readsForImages) = await rendering;
        Assert.All(statuses, s => Assert.Equal(HttpStatusCode.OK, s));
        Assert.Equal(1, readsForImages);
    }

    [Fact]
    public async Task The_render_endpoints_refuse_any_bearer_but_the_renderers()
    {
        await using var host = await StartAsync();
        foreach (var bearer in new string?[] { null, Session, "manager-secret-token", "wrong" })
        {
            using var http = Client(host, bearer);
            using var reply = await http.GetAsync("/render/next?wait=0", Ct);
            Assert.Equal(HttpStatusCode.Unauthorized, reply.StatusCode);
        }
    }

    [Fact]
    public async Task Without_a_running_renderer_show_boards_says_so_at_once()
    {
        await using var host = await StartAsync();
        await using var session = await ConnectAsync(host);
        var result = await session.CallToolAsync("show_boards",
            new Dictionary<string, object?> { ["application"] = "Outpost Tools", ["page"] = "Stats" }, cancellationToken: Ct);
        Assert.True(result.IsError);
        Assert.Contains("No renderer is running", Assert.IsType<TextContentBlock>(result.Content[0]).Text);
    }
}
