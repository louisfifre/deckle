using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Deckle.Anytype;

public sealed partial class AnytypeV2Exception : HttpRequestException
{
    public const string EtagMismatchCode = "etag_mismatch";
    public const string IdempotencyConflictCode = "idempotency_conflict";

    public AnytypeV2Exception(
        string message,
        HttpStatusCode status,
        string? code,
        string? apiMessage,
        string? hint,
        IReadOnlyList<AnytypeV2Issue> issues)
        : base(message, null, status)
    {
        Status = (int)status;
        Code = code;
        ApiMessage = apiMessage;
        Hint = hint;
        Issues = issues;
        OpIndex = FirstOpIndex(issues);
    }

    public int Status { get; }

    public string? Code { get; }

    public string LogCode => ApiFailureIncidents.BoundedCode(Code);

    public string? ApiMessage { get; }

    public string? Hint { get; }

    public IReadOnlyList<AnytypeV2Issue> Issues { get; }

    public int? OpIndex { get; }

    public bool IsStaleEtag => Status == 409 && Code == EtagMismatchCode;

    public bool IsIdempotencyConflict => Status == 409 && Code == IdempotencyConflictCode;

    public bool IsRateLimited => Status == 429;

    internal static AnytypeV2Exception From(
        string method, string path, HttpStatusCode status, string body)
    {
        string? code = null, apiMessage = null, hint = null;
        var issues = new List<AnytypeV2Issue>();

        if (TryParseEnvelope(body) is { } envelope)
        {
            code = envelope["code"]?.GetValueKind() == JsonValueKind.String
                ? envelope["code"]!.GetValue<string>() : null;
            apiMessage = ReadString(envelope, "message");
            hint = ReadString(envelope, "hint");
            if (envelope["issues"] is JsonArray array)
            {
                foreach (JsonNode? node in array)
                {
                    if (node is not JsonObject issue) continue;
                    issues.Add(new AnytypeV2Issue(
                        ReadString(issue, "path") ?? "",
                        ReadString(issue, "message") ?? "",
                        ReadString(issue, "hint")));
                }
            }
        }

        string detail = apiMessage ?? Excerpt(body);
        string label = code is null ? $"{(int)status}" : $"{(int)status} {code}";
        string message = $"Anytype API {method} {path} failed with {label}: {detail}";
        foreach (AnytypeV2Issue issue in issues.Take(MaxIssuesInMessage))
        {
            message += $"; {issue.Path}: {issue.Message}";
            if (!string.IsNullOrEmpty(issue.Hint)) message += $" ({issue.Hint})";
        }
        if (!string.IsNullOrEmpty(hint)) message += $"; hint: {hint}";

        return new AnytypeV2Exception(message, status, code, apiMessage, hint, issues);
    }

    private const int MaxIssuesInMessage = 3;

    private static JsonObject? TryParseEnvelope(string body)
    {
        if (string.IsNullOrWhiteSpace(body)) return null;
        try
        {
            return JsonNode.Parse(body) as JsonObject;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? ReadString(JsonObject node, string key) =>
        node[key]?.GetValueKind() == JsonValueKind.String
            ? node[key]!.GetValue<string>()
            : null;

    private static int? FirstOpIndex(IReadOnlyList<AnytypeV2Issue> issues)
    {
        foreach (AnytypeV2Issue issue in issues)
        {
            Match match = OpPathPattern().Match(issue.Path);
            if (match.Success) return int.Parse(match.Groups[1].Value);
        }
        return null;
    }

    private static string Excerpt(string text)
    {
        text = text.Replace('\n', ' ').Replace('\r', ' ');
        return text.Length > 200 ? text[..200] + "…" : text;
    }

    [GeneratedRegex(@"^ops\[(\d+)\]")]
    private static partial Regex OpPathPattern();
}
