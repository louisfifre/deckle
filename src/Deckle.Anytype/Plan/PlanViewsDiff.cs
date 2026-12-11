using System.Text.Json.Nodes;

namespace Deckle.Anytype;

internal static class PlanViewsDiff
{
    private static readonly string[] SetMembers =
    [
        "type", "group_by", "filters", "sorts", "alternate_rows", "card_size", "colored_groups",
        "cover_fit", "cover_property", "end_property", "hide_icon", "list_size", "page_size", "wrap_content",
    ];

    public static JsonObject Normalize(JsonObject view)
    {
        var copy = (JsonObject)view.DeepClone();
        copy["type"] ??= "table";
        var sorts = new JsonArray();
        foreach (JsonObject sort in (view["sorts"] as JsonArray ?? []).OfType<JsonObject>())
        {
            var s = (JsonObject)sort.DeepClone();
            s["direction"] ??= "asc";
            sorts.Add(s);
        }
        copy["sorts"] = sorts;
        copy["filters"] ??= new JsonArray();
        copy["columns"] = new JsonArray(
            (view["columns"] as JsonArray ?? []).OfType<JsonObject>()
                .Where(c => !PlanViews.IsUnreachableColumn(c["property"]?.GetValue<string>() ?? ""))
                .Select(c => c.DeepClone()).ToArray());
        return copy;
    }

    public static List<string> Differences(JsonObject wanted, JsonObject live)
    {
        JsonObject normalized = Normalize(wanted);
        var differences = PlanJson.Differences(normalized, live);
        if (normalized["group_by"] is null && live["group_by"] is not null)
            differences.Add($"group_by : attendu aucun, vu {live["group_by"]}");
        return differences;
    }

    public static bool SetDiffers(JsonObject wanted, JsonObject live)
    {
        JsonObject normalized = Normalize(wanted);
        var shape = new JsonObject();
        foreach (string member in SetMembers)
            if (normalized[member] is { } value) shape[member] = value.DeepClone();
        if (PlanJson.Differences(shape, live).Count > 0) return true;
        return normalized["group_by"] is null && live["group_by"] is not null;
    }

    public static bool ColumnsDiffer(JsonObject wanted, JsonObject live) =>
        PlanJson.Differences(Normalize(wanted)["columns"], live["columns"]).Count > 0;

    public static JsonObject SetPayload(JsonObject wanted, JsonObject live, IPlanRefs refs, string? selfValue = null)
    {
        JsonObject wire = PlanViews.ToWire(Normalize(wanted), refs, selfValue);
        var set = new JsonObject();
        foreach (string member in SetMembers)
            if (wire[member] is { } value) set[member] = value.DeepClone();
        if (wire["group_by"] is null && live["group_by"] is not null) set["group_by"] = null;
        return set;
    }

    public static List<JsonObject> ColumnOps(string viewId, JsonObject wanted, JsonObject live)
    {
        var want = (Normalize(wanted)["columns"] as JsonArray ?? []).OfType<JsonObject>().ToList();
        var have = (live["columns"] as JsonArray ?? []).OfType<JsonObject>()
            .Where(c => !PlanViews.IsUnreachableColumn(c["property"]?.GetValue<string>() ?? "")).ToList();

        int keep = 0;
        while (keep < want.Count && keep < have.Count
            && Property(want[keep]) == Property(have[keep])
            && Matches(want[keep], have[keep]))
            keep++;
        var ops = new List<JsonObject>();
        var removal = new JsonObject();
        foreach (JsonObject column in have.Skip(keep)) removal[Property(column)] = null;
        if (removal.Count > 0)
            ops.Add(new JsonObject { ["op"] = "update_view", ["view"] = viewId, ["columns"] = removal });
        foreach (JsonObject column in want.Skip(keep))
        {
            var patch = Patch(column);
            ops.Add(new JsonObject
            {
                ["op"] = "update_view",
                ["view"] = viewId,
                ["columns"] = new JsonObject { [Property(column)] = patch },
            });
        }
        return ops;
    }

    private static bool Matches(JsonObject want, JsonObject have)
    {
        bool wantHidden = want["hidden"]?.GetValue<bool>() == true;
        bool haveHidden = have["hidden"]?.GetValue<bool>() == true;
        if (wantHidden != haveHidden) return false;
        if (want["width"] is { } width && (have["width"] is null || width.GetValue<int>() != have["width"]!.GetValue<int>())) return false;
        return true;
    }
    private static string Property(JsonObject column) => column["property"]?.GetValue<string>() ?? "";

    private static JsonObject Patch(JsonObject column)
    {
        var patch = new JsonObject();
        foreach (string member in new[] { "hidden", "width", "aggregation", "align" })
            if (column[member] is { } value) patch[member] = value.DeepClone();
        return patch;
    }
}
