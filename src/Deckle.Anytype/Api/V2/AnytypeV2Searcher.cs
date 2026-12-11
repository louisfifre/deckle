using System.Net.Http;
using System.Text.Json.Nodes;

namespace Deckle.Anytype;

public sealed record AnytypeV2SearchFilter(string Property, string Condition, JsonNode? Value = null)
{
    public static AnytypeV2SearchFilter Equal(string property, string value) =>
        new(property, "equal", JsonValue.Create(value));

    public static AnytypeV2SearchFilter In(string property, IEnumerable<string> values) =>
        new(property, "in", new JsonArray(values.Select(v => (JsonNode)JsonValue.Create(v)!).ToArray()));

    internal JsonObject ToJson()
    {
        var node = new JsonObject { ["property"] = Property, ["condition"] = Condition };
        if (Value is not null) node["value"] = Value.DeepClone();
        return node;
    }
}

public sealed record AnytypeV2SearchSort(string Property, bool Descending = false)
{
    internal JsonObject ToJson() => new()
    {
        ["property"] = Property,
        ["direction"] = Descending ? "desc" : "asc",
    };
}

public sealed record AnytypeV2SearchRequest
{
    public string? Type { get; init; }

    public string? Query { get; init; }

    public IReadOnlyList<AnytypeV2SearchFilter>? Filters { get; init; }

    public IReadOnlyList<AnytypeV2SearchSort>? Sorts { get; init; }

    public IReadOnlyList<string>? Fields { get; init; }

    internal JsonObject ToBody()
    {
        var body = new JsonObject();
        if (!string.IsNullOrEmpty(Type)) body["type"] = Type;
        if (!string.IsNullOrEmpty(Query)) body["query"] = Query;
        if (Filters is { Count: > 0 })
            body["filters"] = new JsonArray(Filters.Select(f => (JsonNode)f.ToJson()).ToArray());
        if (Sorts is { Count: > 0 })
            body["sorts"] = new JsonArray(Sorts.Select(s => (JsonNode)s.ToJson()).ToArray());
        if (Fields is { Count: > 0 })
            body["fields"] = new JsonArray(Fields.Select(f => (JsonNode)JsonValue.Create(f)!).ToArray());
        return body;
    }
}

public sealed record AnytypeV2SearchRow(string Id, string Name, string Type, AnytypeV2PropertyMap Properties);

public sealed record AnytypeV2SearchPage(IReadOnlyList<AnytypeV2SearchRow> Rows, int Total, bool HasMore, int Returned);

public sealed class AnytypeV2Searcher(AnytypeV2Client client, string? spaceId = null)
{
    public const int PageSize = 100;

    private readonly AnytypeV2Client _client = client ?? throw new ArgumentNullException(nameof(client));

    public async Task<AnytypeV2SearchPage> SearchPageAsync(
        AnytypeV2SearchRequest request, int offset, int limit, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);

        AnytypeV2Response response = await _client.SendAsync(
                new AnytypeV2Request(
                    HttpMethod.Post,
                    "search",
                    request.ToBody(),
                    Query:
                    [
                        new("limit", limit.ToString(System.Globalization.CultureInfo.InvariantCulture)),
                        new("offset", offset.ToString(System.Globalization.CultureInfo.InvariantCulture)),
                    ],
                    ReadOnly: true,
                    SpaceId: spaceId),
                ct)
            .ConfigureAwait(false);

        if (response.Body is not JsonObject body)
            throw new HttpRequestException("Anytype API returned a non-object JSON root for a search.");

        var rows = new List<AnytypeV2SearchRow>();
        int returned = 0;
        foreach (JsonNode? node in body["data"] as JsonArray ?? [])
        {
            returned++;
            if (node is not JsonObject row) continue;
            string id = row["id"]?.GetValue<string>() ?? "";
            if (id.Length == 0) continue;
            rows.Add(new AnytypeV2SearchRow(
                id,
                row["name"]?.GetValue<string>() ?? "",
                row["type"]?.GetValue<string>() ?? "",
                new AnytypeV2PropertyMap(row["properties"] as JsonObject)));
        }

        return new AnytypeV2SearchPage(
            rows,
            body["total"]?.GetValue<int>() ?? rows.Count,
            body["has_more"]?.GetValue<bool>() == true,
            returned);
    }

    public async Task<IReadOnlyList<AnytypeV2SearchRow>> SearchAllAsync(
        AnytypeV2SearchRequest request, CancellationToken ct = default)
    {
        var rows = new List<AnytypeV2SearchRow>();
        int offset = 0;
        while (true)
        {
            AnytypeV2SearchPage page = await SearchPageAsync(request, offset, PageSize, ct).ConfigureAwait(false);
            rows.AddRange(page.Rows);
            if (!page.HasMore || page.Returned == 0) break;
            offset += page.Returned;
        }
        return rows;
    }
}
