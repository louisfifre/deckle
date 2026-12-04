using System.Text.Json.Nodes;
using PenpotMcp.Penpot;

namespace PenpotMcp.Work;

internal sealed record FoundComponent(
    Guid LibraryId, Guid Id, Guid MainInstanceId, IReadOnlyDictionary<Guid, JsonObject> Objects, string Variant = "");

internal sealed class Library(List<(Guid LibraryId, string LibraryName, PenpotFile File, JsonObject Components)> libs)
{
    public static async Task<Library> LoadAsync(PenpotApi api, PenpotFile file, CancellationToken ct)
    {
        var libs = new List<(Guid, string, PenpotFile, JsonObject)>();
        if (file.Components.Count > 0) libs.Add((file.Id, file.Name, file, file.Components));
        var linked = await api.CallAsync("get-file-libraries", new JsonObject { ["fileId"] = file.Id.ToString() }, ct) as JsonArray
                     ?? new JsonArray();
        foreach (var entry in linked)
        {
            var id = Guid.Parse(Workspace.Str(entry!["id"])!);
            if (id == file.Id) continue;
            var raw = await api.CallAsync("get-file", new JsonObject { ["id"] = id.ToString() }, ct);
            var components = raw?["data"]?["components"] as JsonObject ?? new JsonObject();
            libs.Add((id, Workspace.Str(entry["name"]) ?? "", PenpotFile.From(raw), components));
        }
        if (libs.Count == 0)
            throw new InvalidOperationException("This file has no component of its own and no design system linked as a library: ask the person to link it, then call again.");
        return new Library(libs);
    }

    public FoundComponent Find(string name, IReadOnlyDictionary<string, string>? variant)
    {
        var candidates = new List<(Guid LibraryId, PenpotFile File, string Key, JsonObject C)>();
        foreach (var (libraryId, _, file, components) in libs)
            foreach (var (key, value) in components)
            {
                if (value is not JsonObject c || ComponentChanges.IsDeleted(c)) continue;
                if (!string.Equals(ComponentChanges.FullName(Workspace.Str(c["path"]), Workspace.Str(c["name"])), name, StringComparison.OrdinalIgnoreCase)) continue;
                candidates.Add((libraryId, file, key, c));
            }
        if (candidates.Count == 0)
        {
            var known = libs.SelectMany(l => l.Components).Select(kv => ComponentChanges.FullName(Workspace.Str(kv.Value?["path"]), Workspace.Str(kv.Value?["name"]))).Distinct();
            throw new InvalidOperationException(
                $"The design system has no component named {Workspace.Q(name)}. Components: {Workspace.Names(known)}.");
        }
        var variants = candidates.Where(k => k.C["variantId"] is not null).ToList();
        if (variants.Count == 0)
        {
            if (variant is not null)
                throw new InvalidOperationException($"{Workspace.Q(name)} is not a variant set: omit variant.");
            return Found(candidates[0]);
        }
        var lines = string.Join("\n", variants.Select(k => ComponentChanges.DescribeVariant(k.C)));
        if (variant is null)
            throw new InvalidOperationException(
                $"{Workspace.Q(name)} is a variant set: give variant, one of\n{lines}");
        var given = variant.ToDictionary(kv => kv.Key.Trim(), kv => kv.Value.Trim());
        var hits = variants.Where(k => SameProperties(ComponentChanges.VariantProperties(k.C), given)).ToList();
        if (hits.Count != 1)
            throw new InvalidOperationException(
                $"No single variant of {Workspace.Q(name)} has {Workspace.Q(string.Join(", ", given.Select(g => $"{g.Key}={g.Value}")))}: give every property of one of\n{lines}");
        return Found(hits[0]);
    }

    public FoundComponent Switch(Guid libraryId, Guid componentId, IReadOnlyDictionary<string, string> given)
    {
        var (_, _, file, components) = libs.FirstOrDefault(l => l.LibraryId == libraryId);
        if (components is null || components[componentId.ToString()] is not JsonObject current || ComponentChanges.IsDeleted(current))
            throw new InvalidOperationException("the component of this instance is no longer in a linked library: place it again with draw_shapes.");
        var name = ComponentChanges.FullName(Workspace.Str(current["path"]), Workspace.Str(current["name"]));
        if (current["variantId"] is not JsonValue setId)
            throw new InvalidOperationException($"{Workspace.Q(name)} is not a variant set: omit variant.");
        var siblings = components.Where(kv => kv.Value is JsonObject c && !ComponentChanges.IsDeleted(c) && c["variantId"]?.ToJsonString() == setId.ToJsonString())
            .Select(kv => (Key: kv.Key, C: (JsonObject)kv.Value!)).ToList();
        var wanted = ComponentChanges.VariantProperties(current);
        foreach (var (property, value) in given)
        {
            if (!wanted.ContainsKey(property.Trim()))
                throw new InvalidOperationException($"{Workspace.Q(name)} has no property {Workspace.Q(property)}: its properties are {string.Join("; ", wanted.Keys.Select(k => $"{k} ({string.Join(", ", siblings.Select(x => ComponentChanges.VariantProperties(x.C).GetValueOrDefault(k)).OfType<string>().Distinct())})"))}.");
            wanted[property.Trim()] = value.Trim();
        }
        var hits = siblings.Where(k => SameProperties(ComponentChanges.VariantProperties(k.C), wanted)).ToList();
        if (hits.Count != 1)
            throw new InvalidOperationException(
                $"No single variant of {Workspace.Q(name)} has {Workspace.Q(string.Join(", ", wanted.Select(g => $"{g.Key}={g.Value}")))}: the variants are\n{string.Join("\n", siblings.Select(k => ComponentChanges.DescribeVariant(k.C)))}");
        return Found((libraryId, file, hits[0].Key, hits[0].C));
    }

    private static bool SameProperties(Dictionary<string, string> props, IReadOnlyDictionary<string, string> given) =>
        props.Count == given.Count && given.All(g => props.TryGetValue(g.Key, out var v) && string.Equals(v, g.Value, StringComparison.OrdinalIgnoreCase));

    private static FoundComponent Found((Guid LibraryId, PenpotFile File, string Key, JsonObject C) k)
    {
        var pageId = Guid.Parse(Workspace.Str(k.C["mainInstancePage"])!);
        return new FoundComponent(k.LibraryId, Guid.Parse(Workspace.Str(k.C["id"]) ?? k.Key),
            Guid.Parse(Workspace.Str(k.C["mainInstanceId"])!), k.File.Objects(pageId), ComponentChanges.DescribeVariant(k.C));
    }
}
