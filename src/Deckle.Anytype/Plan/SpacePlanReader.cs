using System.Net.Http;
using System.Text.Json.Nodes;

namespace Deckle.Anytype;

internal sealed class LivePlanRefs : IPlanRefs
{
    private readonly Dictionary<string, string> _typeIds = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _typeKeys = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _objectIds = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _objectNames = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _byKind = new(StringComparer.Ordinal);

    public void SetType(string key, string id) { _typeIds[key] = id; _typeKeys[id] = key; }

    public void SetObject(string name, string id) { _objectIds[name] = id; _objectNames[id] = name; }

    public void SetObject(string kind, string name, string id)
    {
        SetObject(name, id);
        _byKind[kind + "|" + name] = id;
    }

    public string ObjectIdOf(string kind, string name) =>
        _byKind.TryGetValue(kind + "|" + name, out string? id) ? id
        : throw new InvalidOperationException($"{kind} « {name} » inconnu de l'espace.");

    public bool HasType(string key) => _typeIds.ContainsKey(key);

    public string TypeId(string key) =>
        _typeIds.TryGetValue(key, out string? id) ? id : throw new InvalidOperationException($"Type « {key} » inconnu de l'espace.");

    public string? TypeKey(string id) => _typeKeys.GetValueOrDefault(id);

    public string ObjectId(string name) =>
        _objectIds.TryGetValue(name, out string? id) ? id : throw new InvalidOperationException($"Objet « {name} » inconnu de l'espace.");

    public string? ObjectName(string id) => _objectNames.GetValueOrDefault(id);
}

internal sealed record LiveTemplate(string Id, string Name, string For, bool IsDefault);

internal sealed record SpacePlanRead(
    JsonObject Plan,
    LivePlanRefs Refs,
    IReadOnlyDictionary<string, string> TypeIds,
    IReadOnlyList<LiveTemplate> Templates,
    IReadOnlyDictionary<string, string> PropertyIds,
    IReadOnlyDictionary<string, string> TagIds);

internal sealed class SpacePlanReader(AnytypeApiClient api)
{
    internal static readonly IReadOnlySet<string> SystemTypeKeys = new HashSet<string>(StringComparer.Ordinal)
    {
        "audio", "bookmark", "chat_derived", "collection", "dashboard", "date", "discussion", "file",
        "image", "note", "object_type", "page", "participant", "query", "set", "template", "video",
        "relation", "relation_option", "space", "space_view", "chat", "widget", "profile",
    };

    private static readonly HashSet<string> SystemHeader = new(StringComparer.Ordinal) { "type", "tag", "backlinks" };
    private static readonly HashSet<string> SystemHidden = new(StringComparer.Ordinal)
    {
        "last_modified_date", "last_modified_by", "lastOpenedDate", "last_opened_date",
        "backlinks", "created_date", "creator", "links",
    };

    internal static string LayoutToPlan(string v2Layout) => v2Layout switch { "todo" => "action", _ => v2Layout };

    public async Task<SpacePlanRead> ReadAsync(string spaceId, IReadOnlyCollection<string> pageNames, CancellationToken ct)
    {
        var v2 = new PlanApi(api.V2, spaceId);
        var refs = new LivePlanRefs();

        var snapshotReader = new SchemaSnapshotReader(api);
        SchemaSnapshot first = await snapshotReader.ReadAsync(spaceId, null, ct).ConfigureAwait(false);
        string[] tagKeys = first.Properties.Values
            .Where(p => SchemaPlanner.IsTagFormat(p.Format)).Select(p => p.Key).ToArray();
        SchemaSnapshot snapshot = await snapshotReader.ReadAsync(spaceId, tagKeys, ct).ConfigureAwait(false);

        var notes = new JsonArray();
        var properties = new JsonArray();
        foreach (SchemaPropertyInfo prop in snapshot.Properties.Values.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            if (KnownProperties.IsSystem(prop.Key)) continue;
            var node = new JsonObject { ["key"] = prop.Key, ["name"] = prop.Name, ["format"] = prop.Format };
            if (snapshot.TagsByProperty.TryGetValue(prop.Key, out var tags) && tags.Count > 0)
            {
                var list = new JsonArray();
                foreach (var byName in tags.Values.DistinctBy(t => t.Id).GroupBy(t => t.Name, StringComparer.Ordinal).OrderBy(g => g.Key, StringComparer.Ordinal))
                {
                    if (byName.Count() > 1)
                        notes.Add($"propriété {prop.Key} : l'option « {byName.Key} » existe {byName.Count()} fois ; une seule est lue");
                    list.Add(new JsonObject { ["name"] = byName.Key, ["color"] = byName.First().Color });
                }
                node["tags"] = list;
            }
            properties.Add(node);
        }

        var typeRows = await v2.ListAsync("types", null, ct).ConfigureAwait(false);
        var typeIds = new Dictionary<string, string>(StringComparer.Ordinal);
        var typeDocs = new Dictionary<string, JsonObject>(StringComparer.Ordinal);
        foreach (JsonObject row in typeRows)
        {
            string key = SchemaApiJson.Str(row, "key");
            if (key.Length == 0) continue;
            JsonObject doc = await v2.GetAsync($"types/{Uri.EscapeDataString(key)}", ct).ConfigureAwait(false);
            string id = SchemaApiJson.Id(doc);
            if (id.Length == 0) continue;
            typeIds[key] = id;
            typeDocs[key] = doc;
            refs.SetType(key, id);
        }

        var liveTemplates = new List<LiveTemplate>();
        var templates = new JsonArray();
        foreach (JsonObject row in await v2.ListAsync("templates", null, ct).ConfigureAwait(false))
        {
            string id = SchemaApiJson.Id(row);
            string name = SchemaApiJson.Str(row, "name");
            string forKey = SchemaApiJson.Str(row, "template_for");
            if (id.Length == 0 || name.Length == 0 || forKey.Length == 0) continue;
            liveTemplates.Add(new LiveTemplate(id, name, forKey, row["default"]?.GetValue<bool>() == true));
            if (SystemTypeKeys.Contains(forKey)) continue;
            if (templates.OfType<JsonObject>().Any(t => Str0(t, "name") == name && Str0(t, "for") == forKey))
            {
                notes.Add($"modèle « {name} » ({forKey}) existe plusieurs fois ; le premier est lu");
                continue;
            }
            JsonObject doc = await v2.GetAsync(PlanApi.ObjectPath(id), ct).ConfigureAwait(false);
            var template = new JsonObject { ["name"] = name, ["for"] = forKey };
            template["blocks"] = DropEmptyViews(PlanViews.BodyFromWire(doc["blocks"] as JsonArray, refs), $"modèle « {name} » ({forKey})", notes);
            templates.Add(template);
        }

        var types = new JsonArray();
        foreach ((string key, JsonObject doc) in typeDocs.OrderBy(kv => kv.Key, StringComparer.Ordinal))
        {
            if (SystemTypeKeys.Contains(key)) continue;
            JsonObject type = TypeToPlan(key, doc, snapshot, liveTemplates, refs);
            JsonObject? asObject = await v2.TryGetAsync(PlanApi.ObjectPath(typeIds[key]), ct).ConfigureAwait(false);
            if (asObject is not null)
                type["display"] = PlanTypeDisplay.FromWire(asObject["properties"] as JsonObject).ToPlan();
            types.Add(type);
        }

        var collections = new JsonArray();
        var queries = new JsonArray();
        var searcher = new AnytypeV2Searcher(api.V2, spaceId);
        foreach (string kind in new[] { "collection", "query" })
        {
            IReadOnlyList<AnytypeV2SearchRow> rows = await searcher
                .SearchAllAsync(new AnytypeV2SearchRequest { Type = kind }, ct).ConfigureAwait(false);
            foreach (AnytypeV2SearchRow row in rows.Where(r => r.Type == kind).OrderBy(r => r.Name, StringComparer.Ordinal))
            {
                refs.SetObject(kind, row.Name, row.Id);
                JsonObject doc = await v2.GetAsync(PlanApi.ObjectPath(row.Id), ct).ConfigureAwait(false);
                var item = new JsonObject { ["name"] = row.Name };
                if (kind == "query")
                {
                    var source = new JsonObject();
                    if (doc["query_source"]?["types"] is JsonArray st) source["types"] = TypeKeys(st, refs);
                    if (doc["query_source"]?["properties"] is JsonArray sp) source["properties"] = sp.DeepClone();
                    item["source"] = source;
                }
                else
                {
                    var items = new JsonArray();
                    foreach (JsonNode? member in doc["collection_items"] as JsonArray ?? [])
                    {
                        string memberId = member?.GetValue<string>() ?? "";
                        if (refs.TypeKey(memberId) is { } tk) items.Add("type:" + tk);
                        else if (refs.ObjectName(memberId) is { } on) items.Add("object:" + on);
                        else notes.Add($"collection « {row.Name} » : un membre qui n'est ni un type ni un objet connu est ignoré");
                    }
                    item["items"] = items;
                }
                item["views"] = ViewsOf(doc, refs);
                (kind == "query" ? queries : collections).Add(item);
            }
        }

        var pages = new JsonArray();
        foreach (string pageName in pageNames)
        {
            IReadOnlyList<AnytypeV2SearchRow> hits = await new AnytypeV2Searcher(api.V2, spaceId)
                .SearchAllAsync(new AnytypeV2SearchRequest { Type = "page", Query = pageName }, ct).ConfigureAwait(false);
            AnytypeV2SearchRow? hit = hits.FirstOrDefault(r => r.Name == pageName);
            if (hit is null) continue;
            refs.SetObject(hit.Name, hit.Id);
            JsonObject doc = await v2.GetAsync(PlanApi.ObjectPath(hit.Id), ct).ConfigureAwait(false);
            pages.Add(new JsonObject
            {
                ["name"] = pageName,
                ["blocks"] = DropEmptyViews(PlanViews.BodyFromWire(doc["blocks"] as JsonArray, refs), $"page « {pageName} »", notes),
            });
        }

        var widgets = new JsonArray();
        foreach (JsonObject row in await v2.ListAsync("widgets", [new("scope", "space")], ct).ConfigureAwait(false))
        {
            string target = SchemaApiJson.Str(row, "target");
            string symbol = refs.TypeKey(target) is { } tk ? "type:" + tk : refs.ObjectName(target) is { } on ? "object:" + on : target;
            var widget = new JsonObject { ["target"] = symbol };
            foreach (string field in new[] { "layout", "limit" })
                if (row[field] is { } value) widget[field] = value.DeepClone();
            if (SchemaApiJson.Str(row, "view_id") is { Length: > 0 } viewId
                && await ViewNameAsync(v2, target, viewId, typeDocs, refs, ct).ConfigureAwait(false) is { } viewName)
                widget["view"] = viewName;
            widgets.Add(widget);
        }

        var plan = new JsonObject { ["plan_version"] = SpacePlan.CurrentVersion };
        if (notes.Count > 0) plan["reader_notes"] = notes;
        plan["properties"] = properties;
        plan["types"] = types;
        plan["templates"] = templates;
        plan["collections"] = collections;
        plan["queries"] = queries;
        if (pages.Count > 0) plan["pages"] = pages;
        if (widgets.Count > 0) plan["widgets"] = widgets;

        var tagIds = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach ((string propertyKey, var byKey) in snapshot.TagsByProperty)
            foreach (SchemaTagInfo tag in byKey.Values.DistinctBy(t => t.Id))
                tagIds.TryAdd(propertyKey + "|" + tag.Name, tag.Id);

        return new SpacePlanRead(
            plan, refs, typeIds, liveTemplates,
            snapshot.Properties.ToDictionary(p => p.Key, p => p.Value.Id, StringComparer.Ordinal),
            tagIds);
    }

    private static JsonArray DropEmptyViews(JsonArray body, string label, JsonArray notes)
    {
        var kept = new JsonArray();
        foreach (JsonNode? block in body)
        {
            if (block is JsonObject obj && Str0(obj, "type") == "dataview" && Str0(obj, "source").Length == 0)
            {
                notes.Add($"{label} : un bloc de vues sans source est ignoré ({(obj["views"] as JsonArray)?.Count ?? 0} vue(s) vide(s))");
                continue;
            }
            kept.Add(block?.DeepClone());
        }
        return PruneEmptyContainers(kept);
    }

    private static JsonArray PruneEmptyContainers(JsonArray body)
    {
        var blocks = body.OfType<JsonObject>().ToList();
        bool removed;
        do
        {
            removed = false;
            for (int i = 0; i < blocks.Count; i++)
            {
                string type = Str0(blocks[i], "type");
                if (type is not ("row" or "column")) continue;
                int indent = blocks[i]["indent"]?.GetValue<int>() ?? 0;
                bool hasChild = i + 1 < blocks.Count && (blocks[i + 1]["indent"]?.GetValue<int>() ?? 0) > indent;
                if (hasChild) continue;
                blocks.RemoveAt(i);
                removed = true;
                break;
            }
        } while (removed);
        return new JsonArray(blocks.Select(b => (JsonNode?)b.DeepClone()).ToArray());
    }

    private static string Str0(JsonObject node, string key) => node[key]?.GetValue<string>() ?? "";

    private static async Task<string?> ViewNameAsync(
        PlanApi v2, string targetId, string viewId, Dictionary<string, JsonObject> typeDocs, LivePlanRefs refs, CancellationToken ct)
    {
        JsonObject? doc = refs.TypeKey(targetId) is { } typeKey && typeDocs.TryGetValue(typeKey, out JsonObject? typeDoc)
            ? typeDoc
            : await v2.TryGetAsync(PlanApi.ObjectPath(targetId), ct).ConfigureAwait(false);
        JsonObject? dataview = (doc?["blocks"] as JsonArray ?? []).OfType<JsonObject>()
            .FirstOrDefault(b => Str0(b, "type") == "dataview");
        JsonObject? view = (dataview?["views"] as JsonArray ?? []).OfType<JsonObject>()
            .FirstOrDefault(v => Str0(v, "id") is { Length: > 0 } id && (id == viewId || viewId.EndsWith(id, StringComparison.Ordinal)));
        return view is null ? null : Str0(view, "name");
    }

    private static JsonArray TypeKeys(JsonArray ids, LivePlanRefs refs)
    {
        var result = new JsonArray();
        foreach (JsonNode? id in ids)
        {
            string text = id?.GetValue<string>() ?? "";
            result.Add(refs.TypeKey(text) ?? (text.StartsWith("type-", StringComparison.Ordinal) ? text[5..] : text));
        }
        return result;
    }

    private static JsonArray ViewsOf(JsonObject doc, LivePlanRefs refs)
    {
        var dataview = (doc["blocks"] as JsonArray ?? []).OfType<JsonObject>()
            .FirstOrDefault(b => b["type"]?.GetValue<string>() == "dataview");
        var views = new JsonArray();
        foreach (JsonObject view in (dataview?["views"] as JsonArray ?? []).OfType<JsonObject>())
            views.Add(PlanViews.FromWire(view, refs));
        return views;
    }

    private static JsonObject TypeToPlan(
        string key, JsonObject doc, SchemaSnapshot snapshot, IReadOnlyList<LiveTemplate> templates, LivePlanRefs refs)
    {
        JsonObject settings = doc["type_settings"] as JsonObject ?? [];
        var type = new JsonObject
        {
            ["key"] = key,
            ["name"] = doc["properties"]?["name"]?.DeepClone(),
            ["plural_name"] = settings["plural_name"]?.DeepClone(),
            ["layout"] = LayoutToPlan(settings["layout"]?.GetValue<string>() ?? "basic"),
        };
        if (doc["properties"]?["description"]?.GetValue<string>() is { Length: > 0 } description)
            type["description"] = description;
        if (doc["icon"] is JsonObject icon) type["icon"] = icon.DeepClone();

        var regular = new JsonArray();
        if (snapshot.Types.TryGetValue(key, out SchemaTypeInfo? live))
            foreach (SchemaPropertyLinkInfo link in live.PropertyLinks)
            {
                string linkKey = link.Key.Length > 0
                    ? link.Key
                    : snapshot.Properties.Values.FirstOrDefault(p => p.Id == link.Id)?.Key ?? "";
                if (linkKey.Length > 0 && !SystemHeader.Contains(linkKey)) regular.Add(linkKey);
            }
        var featured = new JsonArray();
        var hidden = new JsonArray();
        foreach (JsonObject def in (settings["property_definitions"] as JsonArray ?? []).OfType<JsonObject>())
        {
            string property = SchemaApiJson.Str(def, "property");
            if (SystemHeader.Contains(property) || SystemHidden.Contains(property)) continue;
            string section = SchemaApiJson.Str(def, "section");
            if (section == "featured") featured.Add(property);
            else if (section == "hidden") hidden.Add(property);
        }
        foreach (JsonNode? hiddenKey in hidden) regular.Add(hiddenKey?.DeepClone());
        type["properties"] = regular;
        if (featured.Count > 0 || hidden.Count > 0)
            type["panel"] = new JsonObject { ["featured"] = featured, ["hidden"] = hidden };
        string defaultId = settings["default_template"]?.GetValue<string>() ?? "";
        LiveTemplate? defaultTemplate = templates.FirstOrDefault(t => t.Id == defaultId)
            ?? templates.FirstOrDefault(t => t.For == key && t.IsDefault);
        if (defaultTemplate is not null && defaultTemplate.Name.Length > 0) type["default_template"] = defaultTemplate.Name;

        type["views"] = ViewsOf(doc, refs);
        return type;
    }
}

internal static class KnownProperties
{
    private static readonly HashSet<string> Keys = new(StringComparer.Ordinal)
    {
        "name", "added_date", "audio_album", "artist", "assignee", "audio_genre", "backlinks", "aperture",
        "exposure", "camera", "creator", "created_in_context", "created_date", "description", "done",
        "due_date", "file_ext", "focal_ratio", "height_in_pixels", "import_type", "camera_iso",
        "last_message_date", "last_modified_by", "last_modified_date", "last_opened_date", "lastOpenedDate",
        "linked_projects", "links", "audio_lyrics", "notification_subscribers", "type", "origin",
        "released_year", "size_in_bytes", "source_object", "source", "status", "tag",
        "audio_album_track_number", "width_in_pixels",
    };

    private static readonly HashSet<string> Renamed = new(StringComparer.Ordinal) { "status", "done", "due_date" };

    public static bool IsSystem(string key) => Keys.Contains(key) && !Renamed.Contains(key);

    public static bool IsKnown(string key) => Keys.Contains(key);
}
