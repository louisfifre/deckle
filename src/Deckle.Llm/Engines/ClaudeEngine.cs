using System.Net.Http;
using System.Text.Json;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Messages;

namespace Deckle.Llm;

public sealed class ClaudeEngine : IGenerationEngine
{
    const int FallbackMaxOutputTokens = 128_000;

    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, int> _outputCaps = new();

    public const string MissingApiKeyMessage = "No API key is stored for this Claude provider.";

    public const string RefusalMessage = "Claude declined the request (refusal).";

    private readonly Func<string?> _apiKey;
    private readonly object _lock = new();
    private AnthropicClient? _client;
    private string? _clientKey;

    public ClaudeEngine(Func<string?> apiKey) => _apiKey = apiKey;

    public GenerationResult Generate(GenerationRequest request, CancellationToken cancellationToken)
    {
        if (request.Image is not null) throw new LocalEndpointRequiredException();

        var sw = System.Diagnostics.Stopwatch.StartNew();

        string? key = _apiKey();
        if (string.IsNullOrWhiteSpace(key))
            throw new InvalidOperationException(MissingApiKeyMessage);

        AnthropicClient client = ClientFor(key);

        ClaudeReasoning reasoning = ReasoningFor(request.Model, request.Reasoning);
        DeckleLlmSource.Log.GenerationStartedDetail(
            request.UserText.Length, request.Model, request.Label, "claude", reasoning.Detail);

        int maxTokens = request.MaxOutputTokens ?? ModelOutputCap(client, request.Model, cancellationToken);
        MessageCreateParams parameters = BuildParameters(request, reasoning, maxTokens);

        var text = new System.Text.StringBuilder();
        string? stopReason = null;
        bool refused = false, stoppedForLength = false;
        int promptTokens = 0, evalTokens = 0, cacheWriteTokens = 0, cacheReadTokens = 0;
        try
        {
            var events = client.Messages.CreateStreaming(parameters, cancellationToken: cancellationToken)
                .GetAsyncEnumerator(cancellationToken);
            try
            {
                while (events.MoveNextAsync().AsTask().GetAwaiter().GetResult())
                {
                    RawMessageStreamEvent e = events.Current;
                    if (e.TryPickStart(out var start))
                    {
                        promptTokens     = (int)start.Message.Usage.InputTokens;
                        cacheWriteTokens = (int)(start.Message.Usage.CacheCreationInputTokens ?? 0);
                        cacheReadTokens  = (int)(start.Message.Usage.CacheReadInputTokens ?? 0);
                    }
                    else if (e.TryPickContentBlockDelta(out var blockDelta))
                    {
                        if (blockDelta.Delta.TryPickText(out var textDelta))
                            text.Append(textDelta.Text);
                    }
                    else if (e.TryPickDelta(out var messageDelta))
                    {
                        if (messageDelta.Delta.StopReason is { } reason)
                        {
                            stopReason       = $"{reason}";
                            refused          = reason == "refusal";
                            stoppedForLength = reason == "max_tokens";
                        }
                        evalTokens = (int)messageDelta.Usage.OutputTokens;
                    }
                }
            }
            finally
            {
                events.DisposeAsync().AsTask().GetAwaiter().GetResult();
            }
        }
        catch (AnthropicApiException ex)
        {
            throw new HttpRequestException(ex.Message, inner: ex, statusCode: ex.StatusCode);
        }

        if (refused)
            throw new InvalidOperationException(RefusalMessage);

        sw.Stop();
        string trimmed = text.ToString().Trim();
        DeckleLlmSource.Log.GenerationResponseDetail(
            sw.ElapsedMilliseconds, request.UserText.Length, trimmed.Length, request.Label,
            0, 0, sw.ElapsedMilliseconds, promptTokens, evalTokens, stopReason ?? "",
            cacheWriteTokens, cacheReadTokens);

        return new GenerationResult(
            Text:         trimmed,
            TotalMs:      sw.ElapsedMilliseconds,
            LoadMs:       0,
            PromptEvalMs: 0,
            EvalMs:       sw.ElapsedMilliseconds,
            PromptTokens: promptTokens,
            EvalTokens:   evalTokens,
            CacheWriteTokens: cacheWriteTokens,
            CacheReadTokens:  cacheReadTokens,
            StoppedForLength: stoppedForLength);
    }

    private long ModelOutputCapLookup(AnthropicClient client, string model, CancellationToken cancellationToken)
        => client.Models.Retrieve(model, cancellationToken: cancellationToken).GetAwaiter().GetResult().MaxTokens ?? 0;

    private int ModelOutputCap(AnthropicClient client, string model, CancellationToken cancellationToken)
    {
        if (_outputCaps.TryGetValue(model, out int cached)) return cached;
        try
        {
            long cap = ModelOutputCapLookup(client, model, cancellationToken);
            if (cap <= 0) return FallbackMaxOutputTokens;
            return _outputCaps[model] = (int)Math.Min(cap, int.MaxValue);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return FallbackMaxOutputTokens;
        }
    }

    internal static MessageCreateParams BuildParameters(GenerationRequest request, ClaudeReasoning reasoning, int maxTokens)
    {
        var parameters = new MessageCreateParams
        {
            Model = request.Model,
            MaxTokens = maxTokens,
            System = request.SystemPrompt,
            OutputConfig = new OutputConfig { Effort = reasoning.Effort },
            Messages = [new() { Role = Role.User, Content = request.UserText }],
        };
        if (request.JsonSchema is { } schema)
        {
            parameters = parameters with
            {
                OutputConfig = parameters.OutputConfig! with
                {
                    Format = new JsonOutputFormat
                    {
                        Schema = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(schema)!,
                    },
                },
            };
        }
        if (reasoning.Thinking is { } thinking)
            parameters = parameters with { Thinking = thinking };

        return request.Cache switch
        {
            PromptCacheScope.SystemPrompt => parameters with
            {
                System = new List<TextBlockParam>
                {
                    new() { Text = request.SystemPrompt, CacheControl = new CacheControlEphemeral() },
                },
            },
            PromptCacheScope.WholeRequest => parameters with { CacheControl = new CacheControlEphemeral() },
            _ => parameters,
        };
    }

    internal readonly record struct ClaudeReasoning(Effort Effort, ThinkingConfigParam? Thinking, string Detail);

    sealed record ThinkingOff(string Prefix, string Name, Func<ThinkingConfigParam> Build);

    static readonly ThinkingOff[] ModelsThatTurnThinkingOff =
    [
        new("claude-haiku-5-5", "disabled", () => new ThinkingConfigDisabled()),
        new("claude-sonnet-5-5", "between_tools", () => new ThinkingConfigBetweenTools()),
    ];

    public static bool AcceptsOff(string? model) => OffFor(model) is not null;

    static ThinkingOff? OffFor(string? model) =>
        string.IsNullOrWhiteSpace(model)
            ? null
            : ModelsThatTurnThinkingOff.FirstOrDefault(
                m => model.Trim().StartsWith(m.Prefix, StringComparison.OrdinalIgnoreCase));

    internal static ClaudeReasoning ReasoningFor(string model, ReasoningLevel? level) => level switch
    {
        null                  => new(Effort.Low, null, "effort=low"),
        ReasoningLevel.Low    => new(Effort.Low, null, "effort=low reasoning=low"),
        ReasoningLevel.Medium => new(Effort.Medium, null, "effort=medium reasoning=medium"),
        ReasoningLevel.Off when OffFor(model) is { } off
                              => new(Effort.Low, off.Build(), $"effort=low reasoning=off thinking={off.Name}"),
        ReasoningLevel.Off    => new(Effort.Low, null, "effort=low reasoning=off_unsupported"),
        _ => throw new ArgumentOutOfRangeException(nameof(level), level, null),
    };

    private AnthropicClient ClientFor(string key)
    {
        lock (_lock)
        {
            if (_client is null || _clientKey != key)
            {
                _client = new AnthropicClient { ApiKey = key, Timeout = GenerationDeadline.HardCap };
                _clientKey = key;
            }
            return _client;
        }
    }
}
