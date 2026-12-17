using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json.Nodes;
using Deckle.Anytype;
using Deckle.Anytype.Mcp;
using Deckle.Diagnostics;
using Deckle.TestSupport;
using ModelContextProtocol;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Xunit;

namespace Deckle.Anytype.Mcp.Tests;

[Trait("Category", "integration")]
public class McpHttpHostTests
{
    private const string ModernProtocol = "2026-07-28";
    private const string DownLevelProtocol = "2025-11-25";
    private const string LegacyJuneProtocol = "2025-06-18";
    private const string LegacyMarchProtocol = "2025-03-26";

    private static readonly McpClientProfile CustomClient = new(
        "custom",
        new McpSurface(
            "custom-project-management",
            api => McpToolset.Build(api, ToolProfile.ProjectManagement, management: false)),
        "mcp-token-custom",
        "DECKLE_MCP_TOKEN_CUSTOM");

    private static readonly McpClientProfile StructuredClient = new(
        "structured",
        new McpSurface(
            "structured",
            _ => new McpSurfaceBinding(
                [
                    new ToolDescriptor(
                        "inspect",
                        "Returns a schema-backed inspection result.",
                        new JsonObject
                        {
                            ["type"] = "object",
                            ["properties"] = new JsonObject
                            {
                                ["mode"] = new JsonObject
                                {
                                    ["type"] = "string",
                                    ["enum"] = new JsonArray { "safe" },
                                },
                                ["count"] = new JsonObject
                                {
                                    ["type"] = "integer",
                                    ["minimum"] = 1,
                                    ["maximum"] = 2,
                                },
                            },
                            ["additionalProperties"] = false,
                        },
                        (_, _) => Task.FromResult(new ToolOutput(
                            "Inspection complete.",
                            new JsonObject { ["status"] = "complete", ["count"] = 2 })),
                        ToolExecutionContract.ReadOnly)
                    {
                        OutputSchema = new JsonObject
                        {
                            ["type"] = "object",
                            ["properties"] = new JsonObject
                            {
                                ["status"] = new JsonObject { ["type"] = "string" },
                                ["count"] = new JsonObject { ["type"] = "integer" },
                            },
                            ["required"] = new JsonArray { "status", "count" },
                            ["additionalProperties"] = false,
                        },
                    },
                    new ToolDescriptor(
                        "broken_output",
                        "Returns structured content that violates its schema.",
                        new JsonObject { ["type"] = "object", ["additionalProperties"] = false },
                        (_, _) => Task.FromResult(new ToolOutput(
                            "Broken output.",
                            new JsonObject { ["status"] = 7 })),
                        ToolExecutionContract.ReadOnly)
                    {
                        OutputSchema = new JsonObject
                        {
                            ["type"] = "object",
                            ["properties"] = new JsonObject
                            {
                                ["status"] = new JsonObject { ["type"] = "string" },
                            },
                            ["required"] = new JsonArray { "status" },
                            ["additionalProperties"] = false,
                        },
                    },
                    new ToolDescriptor(
                        "boom",
                        "Always fails with a model-facing tool error.",
                        new JsonObject { ["type"] = "object", ["additionalProperties"] = false },
                        (_, _) => Task.FromException<string>(new McpException("tool exploded")),
                        ToolExecutionContract.ReadOnly),
                    new ToolDescriptor(
                        "flood",
                        "Returns a text far above the former 8 000-character cap.",
                        new JsonObject { ["type"] = "object", ["additionalProperties"] = false },
                        (_, _) => Task.FromResult(new string('x', 20_000) + "end"),
                        ToolExecutionContract.ReadOnly),
                ],
                new McpSurfaceDescriptor("structured", "Structured", "Test surface."))),
        "mcp-token-structured",
        "DECKLE_MCP_TOKEN_STRUCTURED");

    private sealed class Harness : IAsyncDisposable
    {
        private const int FirstEphemeralPort = 49152;
        private const int EphemeralPortCount = 16384;
        private const int MaxBindAttempts = 32;

        private readonly AnytypeApiClient _api;
        private readonly McpClientTokens _tokens;
        private readonly McpRequestRateLimit _requestRateLimit;
        private bool _disposed;

        public McpHttpHost Host { get; private set; }
        public HttpClient Http { get; } = new();
        public int Port { get; }
        public string BaseUrl => Host.BaseUrl;
        public IReadOnlyDictionary<string, string> Bearers { get; }

        private Harness(
            McpHttpHost host,
            AnytypeApiClient api,
            McpClientTokens tokens,
            int port,
            IReadOnlyDictionary<string, string> bearers,
            McpRequestRateLimit requestRateLimit)
        {
            Host = host;
            _api = api;
            _tokens = tokens;
            _requestRateLimit = requestRateLimit;
            Port = port;
            Bearers = bearers;
        }

        public static Harness Start(
            McpClientProfile? additionalClient = null,
            McpRequestRateLimit? requestRateLimit = null)
        {
            requestRateLimit ??= McpRequestRateLimit.Default;
            McpClientProfile[] clients = additionalClient is null
                ? [.. McpClients.All]
                : [.. McpClients.All, additionalClient];
            var vault = new FakeSecretVault();
            var tokens = new McpClientTokens(vault, clients);
            tokens.EnsureMinted();

            var bearers = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (McpClientProfile client in clients)
            {
                Assert.True(vault.TryGet(client.TokenSecretName, out string? bearer));
                bearers.Add(client.Id, bearer!);
            }

            var api = new AnytypeApiClient(new AnytypeCredentials(
                "http://127.0.0.1:1", "2025-11-08", "dummy-key", "dummy-space"));

            for (int attempt = 0; attempt < MaxBindAttempts; attempt++)
            {
                int port = Random.Shared.Next(FirstEphemeralPort, FirstEphemeralPort + EphemeralPortCount);
                var host = new McpHttpHost(api, tokens, port, requestRateLimit);
                if (host.Start())
                    return new Harness(host, api, tokens, port, bearers, requestRateLimit);
                host.DisposeAsync().AsTask().GetAwaiter().GetResult();
            }

            api.Dispose();
            throw new InvalidOperationException("No free loopback port found for the MCP test host.");
        }

        public async Task RestartAsync()
        {
            Assert.True(await Host.StopAsync(Ct));
            await Host.DisposeAsync();

            Host = new McpHttpHost(_api, _tokens, Port, _requestRateLimit);
            Assert.True(Host.Start());
        }

        public async ValueTask DisposeAsync()
        {
            if (_disposed)
                return;
            _disposed = true;
            Http.Dispose();
            await Host.DisposeAsync();
            _api.Dispose();
        }
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static HttpRequestMessage Post(
        string url,
        string? bearer,
        string body,
        string? origin = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        };
        if (bearer is not null)
            request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {bearer}");
        if (origin is not null)
            request.Headers.TryAddWithoutValidation("Origin", origin);
        return request;
    }

    private static async Task<McpClient> ConnectAsync(
        Harness harness,
        string clientId,
        string protocolVersion)
    {
        var transport = new HttpClientTransport(new HttpClientTransportOptions
        {
            Endpoint = new Uri(harness.BaseUrl),
            TransportMode = HttpTransportMode.StreamableHttp,
            EnableStandaloneGetStream = false,
            AdditionalHeaders = new Dictionary<string, string>
            {
                ["Authorization"] = $"Bearer {harness.Bearers[clientId]}",
            },
        });
        return await McpClient.CreateAsync(
            transport,
            new McpClientOptions { ProtocolVersion = protocolVersion },
            cancellationToken: Ct);
    }

    [Fact]
    public async Task RequestWithoutBearerIsChallengedWith401()
    {
        await using var harness = Harness.Start();

        using HttpResponseMessage response = await harness.Http.SendAsync(
            Post(harness.BaseUrl, bearer: null, "{}"), Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Contains(response.Headers.WwwAuthenticate, value => value.Scheme == "Bearer");
    }

    [Fact]
    public async Task RequestWithUnknownBearerIs401()
    {
        await using var harness = Harness.Start();

        using HttpResponseMessage response = await harness.Http.SendAsync(
            Post(harness.BaseUrl, "not-a-real-token", "{}"), Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ForeignOriginIs403WhileAbsentOriginPassesTheSecurityBoundary()
    {
        await using var harness = Harness.Start();
        string bearer = harness.Bearers[McpClients.Claude.Id];

        using HttpResponseMessage foreign = await harness.Http.SendAsync(
            Post(harness.BaseUrl, bearer, "{}", "http://evil.example"), Ct);
        Assert.Equal(HttpStatusCode.Forbidden, foreign.StatusCode);

        using HttpResponseMessage absent = await harness.Http.SendAsync(
            Post(harness.BaseUrl, bearer, "{}"), Ct);
        Assert.NotEqual(HttpStatusCode.Forbidden, absent.StatusCode);
        Assert.NotEqual(HttpStatusCode.Unauthorized, absent.StatusCode);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("http://localhost.evil.example")]
    [InlineData("http://evil.example/localhost")]
    [InlineData("http://127.0.0.1.evil.example")]
    [InlineData("ftp://localhost")]
    [InlineData("localhost")]
    public async Task LookalikeAndOpaqueOriginsAre403(string origin)
    {
        await using var harness = Harness.Start();

        using HttpResponseMessage response = await harness.Http.SendAsync(
            Post(harness.BaseUrl, harness.Bearers[McpClients.Claude.Id], "{}", origin), Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [InlineData("http://localhost")]
    [InlineData("http://LOCALHOST:3000")]
    [InlineData("https://127.0.0.1:8443")]
    public async Task LocalOriginsPassTheSecurityBoundary(string origin)
    {
        await using var harness = Harness.Start();

        using HttpResponseMessage response = await harness.Http.SendAsync(
            Post(harness.BaseUrl, harness.Bearers[McpClients.Claude.Id], "{}", origin), Ct);

        Assert.NotEqual(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.NotEqual(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("DELETE")]
    public async Task GetAndDeleteMethodsAre405(string method)
    {
        await using var harness = Harness.Start();
        using var request = new HttpRequestMessage(new HttpMethod(method), harness.BaseUrl);

        using HttpResponseMessage response = await harness.Http.SendAsync(request, Ct);

        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
        Assert.Contains("POST", response.Content.Headers.Allow);
    }

    [Fact]
    public async Task AnotherPathIs404BeforeAuthentication()
    {
        await using var harness = Harness.Start();
        string wrongPath = harness.BaseUrl.Replace(McpHttpHost.EndpointPath, "/nope");

        using HttpResponseMessage response = await harness.Http.SendAsync(
            Post(wrongPath, bearer: null, "{}"), Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    [Trait("Category", "regression")]
    public async Task AClientAwaitingContinueLearnsItsBodyIsPastTheHostLimitWithoutSendingIt()
    {
        await using var harness = Harness.Start();
        using var http = new HttpClient(new SocketsHttpHandler
        {
            Expect100ContinueTimeout = Timeout.InfiniteTimeSpan,
        });
        string body = new('x', checked((int)McpHttpHost.MaxRequestBodyBytes + 1));
        using HttpRequestMessage request = Post(harness.BaseUrl, harness.Bearers[McpClients.Claude.Id], body);
        request.Headers.ExpectContinue = true;

        using HttpResponseMessage response = await http.SendAsync(request, Ct);

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
    }

    [Theory]
    [InlineData(ModernProtocol)]
    [InlineData(DownLevelProtocol)]
    [InlineData(LegacyJuneProtocol)]
    [InlineData(LegacyMarchProtocol)]
    public async Task OfficialClientListsToolsAtCurrentAndDownLevelProtocols(string protocolVersion)
    {
        await using var harness = Harness.Start();
        await using McpClient client = await ConnectAsync(harness, McpClients.Claude.Id, protocolVersion);

        IList<McpClientTool> tools = await client.ListToolsAsync(cancellationToken: Ct);

        Assert.Equal(protocolVersion, client.NegotiatedProtocolVersion);
        Assert.Contains(tools, tool => tool.Name == "create_task");
    }

    [Fact]
    public async Task EachBearerGetsOnlyItsConfiguredSurface()
    {
        await using var harness = Harness.Start(CustomClient);
        await using McpClient claude = await ConnectAsync(
            harness, McpClients.Claude.Id, ModernProtocol);
        await using McpClient custom = await ConnectAsync(
            harness, CustomClient.Id, ModernProtocol);

        string[] claudeTools = (await claude.ListToolsAsync(cancellationToken: Ct))
            .Select(tool => tool.Name).ToArray();
        string[] customTools = (await custom.ListToolsAsync(cancellationToken: Ct))
            .Select(tool => tool.Name).ToArray();

        Assert.Contains("create_task", claudeTools);
        Assert.Contains("delete", claudeTools);
        Assert.Contains("create_task", customTools);
        Assert.DoesNotContain("delete", customTools);
    }

    [Fact]
    public async Task ExecutionContractsAreProjectedIntoProtocolAnnotationsAndMetadata()
    {
        await using var harness = Harness.Start();
        await using McpClient client = await ConnectAsync(
            harness, McpClients.Claude.Id, ModernProtocol);
        IList<McpClientTool> tools = await client.ListToolsAsync(cancellationToken: Ct);

        Tool read = tools.Single(tool => tool.Name == "task_properties").ProtocolTool;
        Assert.True(read.Annotations!.ReadOnlyHint);
        Assert.False(read.Annotations.DestructiveHint);
        Assert.True(read.Annotations.IdempotentHint);
        Assert.Equal("safeToRetry", read.Meta!["deckle/ambiguousOutcome"]!.GetValue<string>());

        Tool create = tools.Single(tool => tool.Name == "create_task").ProtocolTool;
        Assert.False(create.Annotations!.ReadOnlyHint);
        Assert.False(create.Annotations.DestructiveHint);
        Assert.False(create.Annotations.IdempotentHint);
        Assert.Equal("requiresDeduplication",
            create.Meta!["deckle/ambiguousOutcome"]!.GetValue<string>());

        Tool overwrite = tools.Single(tool => tool.Name == "complete").ProtocolTool;
        Assert.False(overwrite.Annotations!.ReadOnlyHint);
        Assert.True(overwrite.Annotations.DestructiveHint);
        Assert.True(overwrite.Annotations.IdempotentHint);

        Tool delete = tools.Single(tool => tool.Name == "delete").ProtocolTool;
        Assert.True(delete.Annotations!.DestructiveHint);
        Assert.True(delete.Meta!["deckle/requiresStableTarget"]!.GetValue<bool>());
    }

    [Fact]
    public async Task StructuredResultsKeepTheirTextFallbackAndAdvertisedSchema()
    {
        await using var harness = Harness.Start(StructuredClient);
        await using McpClient client = await ConnectAsync(
            harness, StructuredClient.Id, ModernProtocol);

        Tool tool = (await client.ListToolsAsync(cancellationToken: Ct))
            .Single(value => value.Name == "inspect").ProtocolTool;
        Assert.NotNull(tool.OutputSchema);

        CallToolResult result = await client.CallToolAsync(
            "inspect", new Dictionary<string, object?>(), cancellationToken: Ct);

        TextContentBlock text = Assert.IsType<TextContentBlock>(Assert.Single(result.Content));
        Assert.Equal("Inspection complete.", text.Text);
        Assert.NotEqual(true, result.IsError);
        Assert.Equal("complete", result.StructuredContent!.Value
            .GetProperty("status").GetString());
        Assert.Equal(2, result.StructuredContent.Value.GetProperty("count").GetInt32());
    }

    [Fact]
    public async Task ToolInputsAreValidatedAgainstTheirAdvertisedSchemaBeforeDispatch()
    {
        await using var harness = Harness.Start(StructuredClient);
        await using McpClient client = await ConnectAsync(
            harness, StructuredClient.Id, ModernProtocol);
        Dictionary<string, object?>[] invalidInputs =
        [
            new() { ["unexpected"] = true },
            new() { ["mode"] = "unsafe" },
            new() { ["count"] = 3 },
        ];

        foreach (Dictionary<string, object?> input in invalidInputs)
        {
            CallToolResult result = await client.CallToolAsync(
                "inspect", input, cancellationToken: Ct);

            Assert.True(result.IsError);
            TextContentBlock text = Assert.IsType<TextContentBlock>(Assert.Single(result.Content));
            Assert.Contains("input", text.Text, StringComparison.OrdinalIgnoreCase);
            Assert.Null(result.StructuredContent);
        }
    }

    [Fact]
    public async Task InvalidStructuredOutputIsRefusedBeforeItCrossesTheProtocolBoundary()
    {
        await using var harness = Harness.Start(StructuredClient);
        await using McpClient client = await ConnectAsync(
            harness, StructuredClient.Id, ModernProtocol);

        CallToolResult result = await client.CallToolAsync(
            "broken_output", new Dictionary<string, object?>(), cancellationToken: Ct);

        Assert.True(result.IsError);
        TextContentBlock text = Assert.IsType<TextContentBlock>(Assert.Single(result.Content));
        Assert.Contains("output", text.Text, StringComparison.OrdinalIgnoreCase);
        Assert.Null(result.StructuredContent);
    }

    [Fact]
    public async Task HandlerFailureIsReturnedAsAModelFacingToolError()
    {
        await using var harness = Harness.Start(StructuredClient);
        await using McpClient client = await ConnectAsync(
            harness, StructuredClient.Id, ModernProtocol);

        CallToolResult result = await client.CallToolAsync(
            "boom", new Dictionary<string, object?>(), cancellationToken: Ct);

        Assert.True(result.IsError);
        TextContentBlock text = Assert.IsType<TextContentBlock>(Assert.Single(result.Content));
        Assert.Equal("tool exploded", text.Text);
    }

    [Fact]
    public async Task LongToolTextReachesTheModelWholeWithItsTail()
    {
        await using var harness = Harness.Start(StructuredClient);
        await using McpClient client = await ConnectAsync(
            harness, StructuredClient.Id, ModernProtocol);

        CallToolResult result = await client.CallToolAsync(
            "flood", new Dictionary<string, object?>(), cancellationToken: Ct);

        Assert.NotEqual(true, result.IsError);
        TextContentBlock text = Assert.IsType<TextContentBlock>(Assert.Single(result.Content));
        Assert.Equal(new string('x', 20_000) + "end", text.Text);
    }

    [Fact]
    public async Task UnknownToolIsAnInvalidParamsProtocolError()
    {
        await using var harness = Harness.Start(StructuredClient);
        await using McpClient client = await ConnectAsync(
            harness, StructuredClient.Id, ModernProtocol);

        McpProtocolException error = await Assert.ThrowsAsync<McpProtocolException>(() =>
            client.CallToolAsync(
                "missing", new Dictionary<string, object?>(), cancellationToken: Ct).AsTask());

        Assert.Equal(McpErrorCode.InvalidParams, error.ErrorCode);
    }

    [Fact]
    public async Task EachAuthenticatedBearerHasAnIndependentRequestLimit()
    {
        var requestLimit = new McpRequestRateLimit(permitLimit: 2, window: TimeSpan.FromHours(1));
        await using var harness = Harness.Start(requestRateLimit: requestLimit);
        string claudeBearer = harness.Bearers[McpClients.Claude.Id];

        for (int request = 0; request < requestLimit.PermitLimit + 1; request++)
        {
            using HttpResponseMessage unauthenticated = await harness.Http.SendAsync(
                Post(harness.BaseUrl, bearer: null, "{}"), Ct);
            Assert.Equal(HttpStatusCode.Unauthorized, unauthenticated.StatusCode);
        }

        for (int request = 0; request < requestLimit.PermitLimit; request++)
        {
            using HttpResponseMessage accepted = await harness.Http.SendAsync(
                Post(harness.BaseUrl, claudeBearer, "{}"), Ct);
            Assert.NotEqual(HttpStatusCode.TooManyRequests, accepted.StatusCode);
        }

        using HttpResponseMessage rejected = await harness.Http.SendAsync(
            Post(harness.BaseUrl, claudeBearer, "{}"), Ct);
        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);

        using HttpResponseMessage independent = await harness.Http.SendAsync(
            Post(harness.BaseUrl, harness.Bearers[McpClients.SchemaAdmin.Id], "{}"), Ct);
        Assert.NotEqual(HttpStatusCode.TooManyRequests, independent.StatusCode);
    }

    [Fact]
    [Trait("Category", "regression")]
    public async Task ABurstAboveTheBudgetWaitsForItsTurnInsteadOfBeingRefused()
    {
        var requestLimit = new McpRequestRateLimit(
            permitLimit: 2, window: TimeSpan.FromSeconds(1), queueLimit: 4);
        await using var harness = Harness.Start(requestRateLimit: requestLimit);
        string claudeBearer = harness.Bearers[McpClients.Claude.Id];
        int burst = requestLimit.PermitLimit + requestLimit.QueueLimit;

        HttpResponseMessage[] responses = await Task.WhenAll(
            Enumerable.Range(0, burst).Select(_ => harness.Http.SendAsync(
                Post(harness.BaseUrl, claudeBearer, "{}"), Ct)));
        try
        {
            Assert.All(responses, response =>
                Assert.NotEqual(HttpStatusCode.TooManyRequests, response.StatusCode));
        }
        finally
        {
            foreach (HttpResponseMessage response in responses)
                response.Dispose();
        }
    }

    [Fact]
    [Trait("Category", "regression")]
    public async Task TenAgentsOfOneSessionCallingTogetherAllFinishWithoutAFailure()
    {
        const int agents = 10;
        const int callsPerAgent = 3;
        var requestLimit = new McpRequestRateLimit(
            permitLimit: 5, window: TimeSpan.FromMilliseconds(500), queueLimit: 30);
        Assert.True(agents * callsPerAgent > requestLimit.PermitLimit);
        await using var harness = Harness.Start(StructuredClient, requestLimit);

        CallToolResult[][] results = await Task.WhenAll(
            Enumerable.Range(0, agents).Select(async _ =>
            {
                await using McpClient agent = await ConnectAsync(
                    harness, StructuredClient.Id, ModernProtocol);
                var calls = new List<CallToolResult>();
                for (int call = 0; call < callsPerAgent; call++)
                {
                    calls.Add(await agent.CallToolAsync(
                        "inspect", new Dictionary<string, object?>(), cancellationToken: Ct));
                }
                return calls.ToArray();
            }));

        Assert.Equal(agents * callsPerAgent, results.Sum(calls => calls.Length));
        Assert.All(results.SelectMany(calls => calls), result =>
            Assert.NotEqual(true, result.IsError));
    }

    [Fact]
    [Trait("Category", "regression")]
    public async Task ARequestThatFindsTheQueueFullIsRefusedWithARetryDelay()
    {
        var requestLimit = new McpRequestRateLimit(
            permitLimit: 1, window: TimeSpan.FromHours(1), queueLimit: 1);
        await using var harness = Harness.Start(requestRateLimit: requestLimit);
        string claudeBearer = harness.Bearers[McpClients.Claude.Id];

        using (HttpResponseMessage first = await harness.Http.SendAsync(
            Post(harness.BaseUrl, claudeBearer, "{}"), Ct))
        {
            Assert.NotEqual(HttpStatusCode.TooManyRequests, first.StatusCode);
        }

        using var waiting = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        Task<HttpResponseMessage>[] overBudget =
        [
            harness.Http.SendAsync(Post(harness.BaseUrl, claudeBearer, "{}"), waiting.Token),
            harness.Http.SendAsync(Post(harness.BaseUrl, claudeBearer, "{}"), waiting.Token),
        ];
        Task<HttpResponseMessage> answered = await Task.WhenAny(overBudget)
            .WaitAsync(TimeSpan.FromSeconds(10), Ct);
        using HttpResponseMessage refused = await answered;

        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.NotNull(refused.Headers.RetryAfter?.Delta);
        Assert.True(refused.Headers.RetryAfter!.Delta > TimeSpan.Zero);
        string body = await refused.Content.ReadAsStringAsync(Ct);
        Assert.Contains("busy", body, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(
            $"Retry in {refused.Headers.RetryAfter.Delta!.Value.TotalSeconds:0} s",
            body, StringComparison.Ordinal);

        Task<HttpResponseMessage> queued = overBudget.Single(task => task != answered);
        Assert.False(queued.IsCompleted);
        await waiting.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => queued);
    }

    [Theory]
    [InlineData(ModernProtocol)]
    [InlineData(DownLevelProtocol)]
    [InlineData(LegacyJuneProtocol)]
    [InlineData(LegacyMarchProtocol)]
    [Trait("Category", "regression")]
    public async Task FreshRequestWorksAtTheSameUrlAndBearerAfterHostRestart(string protocolVersion)
    {
        await using var harness = Harness.Start();

        await using (McpClient before = await ConnectAsync(
            harness, McpClients.Claude.Id, protocolVersion))
        {
            Assert.Contains(await before.ListToolsAsync(cancellationToken: Ct),
                tool => tool.Name == "create_task");
        }

        string url = harness.BaseUrl;
        string bearer = harness.Bearers[McpClients.Claude.Id];
        await harness.RestartAsync();

        Assert.Equal(url, harness.BaseUrl);
        Assert.Equal(bearer, harness.Bearers[McpClients.Claude.Id]);
        await using McpClient after = await ConnectAsync(
            harness, McpClients.Claude.Id, protocolVersion);
        Assert.Contains(await after.ListToolsAsync(cancellationToken: Ct),
            tool => tool.Name == "create_task");
    }

    [Fact]
    public async Task StopReportsDrainedOnlyAfterTheActiveToolCallCompletes()
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        McpClientProfile blockingClient = BlockingClient(entered, release);

        await using var harness = Harness.Start(blockingClient);
        await using McpClient client = await ConnectAsync(
            harness, blockingClient.Id, ModernProtocol);
        Task<CallToolResult> call = client.CallToolAsync(
            "block", new Dictionary<string, object?>(), cancellationToken: Ct).AsTask();

        await entered.Task.WaitAsync(Ct);
        Task<bool> stop = harness.Host.StopAsync(Ct);
        try
        {
            Assert.False(stop.IsCompleted);
        }
        finally
        {
            release.TrySetResult();
        }

        CallToolResult result = await call;
        Assert.True(await stop);
        Assert.NotEqual(true, result.IsError);
    }

    [Fact]
    public async Task StopReportsNotDrainedWhenTheShutdownBudgetIsCancelled()
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        McpClientProfile blockingClient = BlockingClient(entered, release);

        await using var harness = Harness.Start(blockingClient);
        await using McpClient client = await ConnectAsync(
            harness, blockingClient.Id, ModernProtocol);
        Task<CallToolResult> call = client.CallToolAsync(
            "block", new Dictionary<string, object?>(), cancellationToken: Ct).AsTask();

        await entered.Task.WaitAsync(Ct);
        using var shutdown = new CancellationTokenSource();
        Task<bool> stop = harness.Host.StopAsync(shutdown.Token);
        try
        {
            Assert.False(stop.IsCompleted);
            shutdown.Cancel();
            Assert.False(await stop);
        }
        finally
        {
            release.TrySetResult();
        }

        try { await call; }
        catch (McpException) { }
        catch (HttpRequestException) { }
        catch (OperationCanceledException) { }
    }

    private static bool Detail(
        TestEventListener listener, string operation, string? reason = null) =>
        listener.Events.Any(e =>
            e.EventId == DeckleCancellationSource.EvtOperationCancelledDetail
            && e.Payload?[0] as string == operation
            && (reason is null || e.Payload?[1] as string == reason));

    [Fact]
    public async Task ACancelledShutdownBudgetEmitsTheHostDrainCancellationDetail()
    {
        using var listener = new TestEventListener("Deckle-Cancellation");
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        McpClientProfile blockingClient = BlockingClient(entered, release);

        await using var harness = Harness.Start(blockingClient);
        await using McpClient client = await ConnectAsync(
            harness, blockingClient.Id, ModernProtocol);
        Task<CallToolResult> call = client.CallToolAsync(
            "block", new Dictionary<string, object?>(), cancellationToken: Ct).AsTask();

        await entered.Task.WaitAsync(Ct);
        using var shutdown = new CancellationTokenSource();
        Task<bool> stop = harness.Host.StopAsync(shutdown.Token);
        try
        {
            shutdown.Cancel();
            Assert.False(await stop);
        }
        finally
        {
            release.TrySetResult();
        }

        Assert.True(Detail(listener, CancelledOperations.McpHostDrain, CancellationReasons.Timeout));
        try { await call; }
        catch (McpException) { }
        catch (HttpRequestException) { }
        catch (OperationCanceledException) { }
    }

    [Fact]
    public async Task AToolCallCancelledByItsTokenEmitsTheCancellationDetail()
    {
        using var listener = new TestEventListener("Deckle-Cancellation");
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        McpClientProfile blockingClient = BlockingClient(entered, release);

        await using var harness = Harness.Start(blockingClient);
        await using McpClient client = await ConnectAsync(
            harness, blockingClient.Id, ModernProtocol);
        using var callCts = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        Task<CallToolResult> call = client.CallToolAsync(
            "block", new Dictionary<string, object?>(), cancellationToken: callCts.Token).AsTask();

        await entered.Task.WaitAsync(Ct);
        await callCts.CancelAsync();
        try { await call; }
        catch (OperationCanceledException) { }
        catch (McpException) { }

        Assert.True(SpinWait.SpinUntil(
            () => Detail(listener, CancelledOperations.McpToolCall, CancellationReasons.Upstream),
            TimeSpan.FromSeconds(10)));
        release.TrySetResult();
    }

    private static McpClientProfile BlockingClient(
        TaskCompletionSource entered,
        TaskCompletionSource release) =>
        new(
            "blocking",
            new McpSurface("blocking", _ => new McpSurfaceBinding(
                [new ToolDescriptor(
                    "block",
                    "Waits until the test releases it.",
                    new JsonObject { ["type"] = "object", ["additionalProperties"] = false },
                    async (_, ct) =>
                    {
                        entered.TrySetResult();
                        await release.Task.WaitAsync(ct);
                        return "done";
                    },
                    ToolExecutionContract.ReadOnly)],
                new McpSurfaceDescriptor("blocking", "Blocking", "Test surface."))),
            "mcp-token-blocking",
            "DECKLE_MCP_TOKEN_BLOCKING");
}
