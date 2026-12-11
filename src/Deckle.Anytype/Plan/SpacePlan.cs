using System.Text.Json.Nodes;

namespace Deckle.Anytype;

internal sealed record SpacePlan(
    JsonObject ManifestNode,
    SchemaManifest Manifest,
    IReadOnlyDictionary<string, PlanTypeExtras> TypeExtras,
    IReadOnlyList<JsonObject> Templates,
    IReadOnlyList<JsonObject> Collections,
    IReadOnlyList<JsonObject> Queries,
    IReadOnlyList<JsonObject> Pages,
    IReadOnlyList<JsonObject> Widgets,
    IReadOnlyList<JsonObject> Objects,
    IReadOnlySet<string> Declared)
{
    public const int CurrentVersion = 1;

    public bool States(string section) => Declared.Contains(section);

    internal static readonly string[] PlanOnlyMembers =
        ["plan_version", "reader_notes", "templates", "collections", "queries", "pages", "widgets", "objects"];

    private static readonly string[] TypeOnlyMembers = ["panel", "default_template", "views", "display"];

    public static SpacePlan Parse(JsonObject root)
    {
        ArgumentNullException.ThrowIfNull(root);
        int version = root["plan_version"]?.GetValue<int>() ?? CurrentVersion;
        if (version != CurrentVersion)
            throw new ArgumentException($"plan_version {version} inconnue : cette version lit la version {CurrentVersion}.");

        JsonObject manifestNode = (JsonObject)root.DeepClone();
        foreach (string member in PlanOnlyMembers) manifestNode.Remove(member);

        var extras = new Dictionary<string, PlanTypeExtras>(StringComparer.Ordinal);
        if (manifestNode["types"] is JsonArray types)
            foreach (JsonObject type in types.OfType<JsonObject>())
            {
                string key = type["key"]?.GetValue<string>() ?? "";
                PlanTypeExtras typeExtras = PlanTypeExtras.Parse(key, type);
                extras[key] = typeExtras;
                foreach (string member in TypeOnlyMembers) type.Remove(member);
                if (typeExtras.Hidden.Count > 0 && type["properties"] is JsonArray regular)
                    for (int i = regular.Count - 1; i >= 0; i--)
                        if (typeExtras.Hidden.Contains(regular[i]?.GetValue<string>() ?? "")) regular.RemoveAt(i);
                if (typeExtras.Featured.Count > 0 && type["properties"] is JsonArray listed)
                {
                    var keys = listed.Select(n => n?.GetValue<string>() ?? "").ToList();
                    var ordered = typeExtras.Featured.Where(keys.Contains)
                        .Concat(keys.Where(k => !typeExtras.Featured.Contains(k))).ToList();
                    if (!ordered.SequenceEqual(keys))
                    {
                        listed.Clear();
                        foreach (string k in ordered) listed.Add(k);
                    }
                }
            }

        JsonObject schemaOnly = manifestNode;
        SchemaManifest manifest = SchemaManifest.Parse(schemaOnly);

        return new SpacePlan(
            schemaOnly,
            manifest,
            extras,
            Section(root, "templates"),
            Section(root, "collections"),
            Section(root, "queries"),
            Section(root, "pages"),
            Section(root, "widgets"),
            Section(root, "objects"),
            root.Where(kv => kv.Value is not null).Select(kv => kv.Key).ToHashSet(StringComparer.Ordinal));
    }

    private static List<JsonObject> Section(JsonObject root, string name)
    {
        if (root[name] is null) return [];
        if (root[name] is not JsonArray array)
            throw new ArgumentException($"Le champ « {name} » doit être un tableau.");
        var result = new List<JsonObject>();
        foreach (JsonNode? node in array)
            result.Add(node as JsonObject ?? throw new ArgumentException($"Chaque entrée de « {name} » doit être un objet."));
        return result;
    }
}

internal sealed record PlanTypeExtras(
    IReadOnlyList<string> Featured,
    IReadOnlyList<string> Hidden,
    string? DefaultTemplate,
    JsonArray? Views,
    IReadOnlyList<string> AllProperties,
    PlanTypeDisplay? Display = null)
{
    public static PlanTypeExtras Parse(string typeKey, JsonObject type)
    {
        var featured = new List<string>();
        var hidden = new List<string>();
        if (type["panel"] is JsonObject panel)
        {
            JsonShape.RequireOnly(panel, ["featured", "hidden"], $"panel du type {typeKey}");
            featured.AddRange(Keys(panel["featured"], $"type {typeKey}.panel.featured"));
            hidden.AddRange(Keys(panel["hidden"], $"type {typeKey}.panel.hidden"));
        }
        else if (type["panel"] is not null)
            throw new ArgumentException($"Le champ « panel » du type « {typeKey} » doit être un objet.");

        string? template = type["default_template"]?.GetValue<string>();
        if (type["views"] is not null and not JsonArray)
            throw new ArgumentException($"Le champ « views » du type « {typeKey} » doit être un tableau.");

        var all = Keys(type["properties"], $"type {typeKey}.properties").ToList();
        return new PlanTypeExtras(featured, hidden, template, type["views"] as JsonArray, all, PlanTypeDisplay.Parse(typeKey, type["display"]));
    }

    private static IEnumerable<string> Keys(JsonNode? node, string label)
    {
        if (node is null) yield break;
        if (node is not JsonArray array) throw new ArgumentException($"« {label} » doit être un tableau de clés.");
        foreach (JsonNode? item in array)
            yield return KeyRules.Validate(item?.GetValue<string>() ?? "", label);
    }
}

internal sealed record PlanTypeDisplay(string? Header, double? Width)
{
    public const string HeaderProperty = "header_relations_layout";
    public const string WidthProperty = "layout_width";

    private const double WidthTolerance = 1e-6;

    public static PlanTypeDisplay? Parse(string typeKey, JsonNode? node)
    {
        if (node is null) return null;
        if (node is not JsonObject obj)
            throw new ArgumentException($"Le champ « display » du type « {typeKey} » doit être un objet.");
        JsonShape.RequireOnly(obj, ["header", "width"], $"display du type {typeKey}");
        string? header = null;
        if (obj["header"] is { } headerNode
            && !(headerNode is JsonValue hv && hv.TryGetValue(out header) && header is "list" or "inline"))
            throw new ArgumentException($"type {typeKey} : display.header vaut « list » ou « inline », pas {headerNode.ToJsonString()}.");
        double? width = null;
        if (obj["width"] is { } widthNode)
        {
            if (!(widthNode is JsonValue wv && wv.TryGetValue(out double w) && w is >= 0 and <= 1))
                throw new ArgumentException($"type {typeKey} : display.width est un nombre de 0 (automatique) à 1, pas {widthNode.ToJsonString()}.");
            width = w;
        }
        return new PlanTypeDisplay(header, width);
    }

    public static PlanTypeDisplay FromWire(JsonObject? properties)
    {
        double header = Number(properties?[HeaderProperty]);
        return new PlanTypeDisplay(header == 1 ? "list" : "inline", Number(properties?[WidthProperty]));
    }

    public JsonObject ToPlan()
    {
        var node = new JsonObject();
        if (Header is not null) node["header"] = Header;
        if (Width is not null) node["width"] = Width;
        return node;
    }

    public JsonObject Differences(PlanTypeDisplay live)
    {
        var set = new JsonObject();
        if (Header is not null && Header != live.Header) set[HeaderProperty] = Header == "list" ? 1 : 0;
        if (Width is not null && Math.Abs(Width.Value - (live.Width ?? 0)) > WidthTolerance) set[WidthProperty] = Width.Value;
        return set;
    }

    private static double Number(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue(out double d) ? d : 0;
}
