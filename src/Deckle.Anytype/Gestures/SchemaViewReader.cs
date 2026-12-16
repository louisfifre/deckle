using System.Globalization;
using System.Net.Http;
using System.Text.Json.Nodes;

namespace Deckle.Anytype;

public sealed record SchemaViewColumn(string Property, bool Hidden);

public sealed record SchemaViewGroup(string Id, string? Color, bool Hidden);

public sealed record SchemaViewInfo(
    string Name,
    string Layout,
    string? GroupBy,
    IReadOnlyList<string> Filters,
    IReadOnlyList<string> Sorts,
    IReadOnlyList<SchemaViewColumn> Columns,
    IReadOnlyList<SchemaViewGroup> Groups,
    IReadOnlyList<KeyValuePair<string, string>> Settings,
    int ManualOrderGroups);

public sealed record SchemaViewsRead(
    IReadOnlyList<SchemaViewInfo> Views, string? Failure, bool Denied = false, string? ObjectId = null)
{
    internal static SchemaViewsRead Failed(AnytypeV2Exception ex) => new(
        [],
        ex.Code is { Length: > 0 } code
            ? string.Create(CultureInfo.InvariantCulture, $"HTTP {ex.Status} {code}")
            : string.Create(CultureInfo.InvariantCulture, $"HTTP {ex.Status}"),
        ex.Status is 401 or 403);
}

public sealed record SchemaViewSource(string Id, string Name, string Kind, SchemaViewsRead Views);

public sealed record SchemaSetsRead(IReadOnlyList<SchemaViewSource> Sources, string? Failure);

public sealed record SchemaV2TypeRow(string Key, string Name);

public sealed record SchemaV2TypeList(IReadOnlyList<SchemaV2TypeRow> Types, string? Failure, bool Denied);

internal sealed class SchemaViewReader(AnytypeV2Client client)
{
    private const int PageLimit = 100;

    private static readonly HashSet<string> StructuredFields = new(StringComparer.Ordinal)
    {
        "id", "name", "type", "group_by", "filters", "filter", "sorts", "columns",
        "groups", "object_orders",
    };

    public async Task<SchemaV2TypeList> ListTypesAsync(string spaceId, CancellationToken ct)
    {
        var types = new List<SchemaV2TypeRow>();
        try
        {
            for (int offset = 0; ;)
            {
                AnytypeV2Response response = await client.SendAsync(
                        new AnytypeV2Request(HttpMethod.Get, "types", Query: Page(offset), SpaceId: spaceId), ct)
                    .ConfigureAwait(false);

                JsonObject? body = response.Body as JsonObject;
                JsonArray page = body?["data"] as JsonArray ?? [];
                foreach (JsonObject row in page.OfType<JsonObject>())
                    if (SchemaApiJson.Str(row, "key") is { Length: > 0 } key)
                        types.Add(new SchemaV2TypeRow(key, SchemaApiJson.Str(row, "name")));
                if (body?["has_more"]?.GetValue<bool>() != true || page.Count == 0) break;
                offset += page.Count;
            }
        }
        catch (AnytypeV2Exception ex)
        {
            SchemaViewsRead failed = SchemaViewsRead.Failed(ex);
            return new SchemaV2TypeList(types, failed.Failure, failed.Denied);
        }
        return new SchemaV2TypeList(types, null, false);
    }

    public async Task<SchemaViewsRead> ReadTypeViewsAsync(string spaceId, string typeKey, CancellationToken ct)
    {
        try
        {
            AnytypeV2Response response = await client.SendAsync(
                    new AnytypeV2Request(
                        HttpMethod.Get, $"types/{Uri.EscapeDataString(typeKey)}", SpaceId: spaceId),
                    ct)
                .ConfigureAwait(false);

            JsonObject? document = response.Body as JsonObject;
            JsonObject? dataview = (document?["blocks"] as JsonArray)?
                .OfType<JsonObject>()
                .FirstOrDefault(block => SchemaApiJson.Str(block, "type") == "dataview");
            return new SchemaViewsRead(
                ParseViews(dataview?["views"] as JsonArray),
                null,
                ObjectId: document is null ? null : SchemaApiJson.Id(document) is { Length: > 0 } id ? id : null);
        }
        catch (AnytypeV2Exception ex)
        {
            return SchemaViewsRead.Failed(ex);
        }
    }

    public async Task<SchemaSetsRead> ReadSetsAsync(string spaceId, CancellationToken ct)
    {
        var searcher = new AnytypeV2Searcher(client, spaceId);
        var sources = new List<SchemaViewSource>();
        try
        {
            foreach ((string kind, string route) in new[] { ("query", "queries"), ("collection", "collections") })
            {
                IReadOnlyList<AnytypeV2SearchRow> rows = await searcher
                    .SearchAllAsync(new AnytypeV2SearchRequest { Type = kind }, ct)
                    .ConfigureAwait(false);
                foreach (AnytypeV2SearchRow row in rows.Where(r => r.Type == kind))
                    sources.Add(new SchemaViewSource(
                        row.Id, row.Name, kind, await ReadListViewsAsync(spaceId, route, row.Id, ct).ConfigureAwait(false)));
            }
        }
        catch (AnytypeV2Exception ex)
        {
            return new SchemaSetsRead(sources, SchemaViewsRead.Failed(ex).Failure);
        }
        return new SchemaSetsRead(sources, null);
    }

    private async Task<SchemaViewsRead> ReadListViewsAsync(
        string spaceId, string route, string id, CancellationToken ct)
    {
        var views = new JsonArray();
        try
        {
            for (int offset = 0; ;)
            {
                AnytypeV2Response response = await client.SendAsync(
                        new AnytypeV2Request(
                            HttpMethod.Get,
                            $"{route}/{AnytypeObjectId.Escape(id, nameof(id))}/views",
                            Query: Page(offset),
                            SpaceId: spaceId),
                        ct)
                    .ConfigureAwait(false);

                JsonObject? body = response.Body as JsonObject;
                JsonArray page = body?["data"] as JsonArray ?? [];
                foreach (JsonNode? view in page) views.Add(view?.DeepClone());
                if (body?["has_more"]?.GetValue<bool>() != true || page.Count == 0) break;
                offset += page.Count;
            }
        }
        catch (AnytypeV2Exception ex)
        {
            return SchemaViewsRead.Failed(ex);
        }
        return new SchemaViewsRead(ParseViews(views), null);
    }

    private static KeyValuePair<string, string>[] Page(int offset) =>
    [
        new("offset", offset.ToString(CultureInfo.InvariantCulture)),
        new("limit", PageLimit.ToString(CultureInfo.InvariantCulture)),
    ];

    internal static IReadOnlyList<SchemaViewInfo> ParseViews(JsonArray? views)
    {
        if (views is null) return [];
        var result = new List<SchemaViewInfo>();
        foreach (JsonObject view in views.OfType<JsonObject>())
            result.Add(ParseView(view));
        return result;
    }

    private static SchemaViewInfo ParseView(JsonObject view)
    {
        var settings = new List<KeyValuePair<string, string>>();
        foreach ((string key, JsonNode? value) in view)
        {
            if (StructuredFields.Contains(key) || value is null) continue;
            settings.Add(new(key, value is JsonValue scalar ? Scalar(scalar) : value.ToJsonString()));
        }

        string? groupBy = SchemaApiJson.Str(view, "group_by") is { Length: > 0 } g ? g : null;
        return new SchemaViewInfo(
            SchemaApiJson.Str(view, "name"),
            SchemaApiJson.Str(view, "type") is { Length: > 0 } layout ? layout : "table",
            groupBy,
            Filters(view),
            (view["sorts"] as JsonArray ?? []).OfType<JsonObject>().Select(Sort).ToArray(),
            (view["columns"] as JsonArray ?? []).OfType<JsonObject>()
                .Select(c => new SchemaViewColumn(SchemaApiJson.Str(c, "property"), Bool(c, "hidden")))
                .Where(c => c.Property.Length > 0)
                .ToArray(),
            (view["groups"] as JsonArray ?? []).OfType<JsonObject>()
                .Select(gr => new SchemaViewGroup(
                    SchemaApiJson.Id(gr),
                    SchemaApiJson.Str(gr, "background_color") is { Length: > 0 } color ? color : null,
                    Bool(gr, "hidden")))
                .ToArray(),
            settings,
            (view["object_orders"] as JsonArray)?.Count ?? 0);
    }

    private static IReadOnlyList<string> Filters(JsonObject view)
    {
        var result = (view["filters"] as JsonArray ?? []).OfType<JsonObject>().Select(Filter).ToList();
        if (SchemaApiJson.Str(view, "filter") is { Length: > 0 } compact) result.Add(compact);
        return result;
    }

    internal static string Filter(JsonObject node)
    {
        if (node["filters"] is JsonArray inner)
        {
            string op = SchemaApiJson.Str(node, "operator") is { Length: > 0 } o ? o : "and";
            return "(" + string.Join($" {op} ", inner.OfType<JsonObject>().Select(Filter)) + ")";
        }

        string text = $"{SchemaApiJson.Str(node, "property")} {SchemaApiJson.Str(node, "condition")}";
        if (node["value"] is JsonNode value) text += " " + Value(value);
        if (SchemaApiJson.Str(node, "date_preset") is { Length: > 0 } preset) text += $" ({preset})";
        return text;
    }

    internal static string Sort(JsonObject sort)
    {
        string direction = SchemaApiJson.Str(sort, "direction") is { Length: > 0 } d ? d : "asc";
        string text = $"{SchemaApiJson.Str(sort, "property")} {direction}";
        if (sort["custom_order"] is JsonArray custom)
            text += " [" + string.Join(", ", custom.Select(v => v is null ? "" : Value(v))) + "]";
        string empty = SchemaApiJson.Str(sort, "empty_placement");
        if (empty == "end") text += ", vides en fin";
        else if (empty == "start") text += ", vides en tête";
        return text;
    }

    private static string Value(JsonNode value) => value switch
    {
        JsonArray array => "[" + string.Join(", ", array.Select(v => v is null ? "null" : Value(v))) + "]",
        JsonValue scalar => Scalar(scalar),
        _ => value.ToJsonString(),
    };

    private static string Scalar(JsonValue value) =>
        value.TryGetValue<string>(out string? s) ? s
        : value.TryGetValue<bool>(out bool b) ? (b ? "true" : "false")
        : value.ToJsonString();

    private static bool Bool(JsonObject obj, string key) =>
        obj[key] is JsonValue value && value.TryGetValue<bool>(out bool b) && b;
}
