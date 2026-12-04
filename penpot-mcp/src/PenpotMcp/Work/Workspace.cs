using FileInfo = PenpotMcp.Penpot.FileInfo;
using System.Text.Json.Nodes;
using PenpotMcp.Layout;
using PenpotMcp.Penpot;

namespace PenpotMcp.Work;

public sealed record Application(ProjectInfo Project, FileInfo File);

public sealed record PageSlot(PageInfo Page, Section Section);

/// <summary>What every gesture shares: finding applications and pages, and the quote and section words of the replies.</summary>
public sealed class Workspace(PenpotApi api)
{
    public PenpotApi Api { get; } = api;

    public static string Q(string name) => $"« {name} »";

    public static string SectionWords(Section section) => section switch
    {
        Section.Cover => "cover and announcements",
        Section.References => "references",
        Section.WorkInProgress => "work in progress",
        _ => "archives",
    };

    public static string Names(IEnumerable<string> names)
    {
        var list = names.Select(Q).ToList();
        return list.Count == 0 ? "none" : string.Join(", ", list);
    }

    public static string NormalPath(string path) => string.Join("/", path.Split('/').Select(part => PlainText.Of(part.Trim())));

    public static List<T> Match<T>(IEnumerable<T> items, Func<T, string> name, Func<T, string> path, string wanted)
    {
        var all = items.ToList();
        var byName = all.Where(i => PlainText.Same(name(i).Trim(), wanted.Trim())).ToList();
        if (byName.Count > 0 || !wanted.Contains('/')) return byName;
        return all.Where(i => PathEnds(path(i), wanted)).ToList();
    }

    public static bool PathEnds(string path, string asked)
    {
        var (p, a) = (NormalPath(path), NormalPath(asked));
        return string.Equals(p, a, StringComparison.OrdinalIgnoreCase) || p.EndsWith("/" + a, StringComparison.OrdinalIgnoreCase);
    }

    public static List<(Guid Id, string Name, string Path)> VisibleBoards(IReadOnlyDictionary<Guid, JsonObject> objects)
    {
        var found = new List<(Guid, string, string)>();
        void Walk(Guid parent, string prefix)
        {
            foreach (var kid in objects[parent]["shapes"] as JsonArray ?? [])
            {
                if (!Guid.TryParse(Str(kid), out var id) || !objects.TryGetValue(id, out var shape) || IsHidden(shape)) continue;
                var isBoard = Str(shape["type"]) == "frame";
                var name = Str(shape["name"]) ?? "";
                var path = prefix + name;
                if (isBoard) found.Add((id, name, path));
                Walk(id, isBoard ? path + "/" : prefix);
            }
        }
        if (objects.ContainsKey(Shapes.Root)) Walk(Shapes.Root, "");
        return found;
    }

    public static bool IsHiddenIn(IReadOnlyDictionary<Guid, JsonObject> objects, Guid id)
    {
        var seen = new HashSet<Guid>();
        while (seen.Add(id) && objects.TryGetValue(id, out var shape))
        {
            if (IsHidden(shape)) return true;
            if (!Guid.TryParse(Str(shape["parentId"]), out id)) break;
        }
        return false;
    }

    public static string HiddenWords(IReadOnlyDictionary<Guid, JsonObject> objects, Guid id) => IsHiddenIn(objects, id) ? " (hidden)" : "";

    /// <summary>The boards that a name reaches among those hidden, or inside a hidden board: what is taken when no visible board has the name.</summary>
    public static List<(Guid Id, string Name, string Path)> HiddenMatches(PenpotFile file, IReadOnlyDictionary<Guid, JsonObject> objects, string wanted)
    {
        var found = new List<(Guid Id, string Name, string Path)>();
        void Walk(Guid parent, string prefix)
        {
            foreach (var kid in objects[parent]["shapes"] as JsonArray ?? [])
            {
                if (!Guid.TryParse(Str(kid), out var id) || !objects.TryGetValue(id, out var shape)) continue;
                var isBoard = Str(shape["type"]) == "frame";
                var path = prefix + (Str(shape["name"]) ?? "");
                if (isBoard && IsHiddenIn(objects, id)) found.Add((id, Str(shape["name"]) ?? "", path));
                Walk(id, isBoard ? path + "/" : prefix);
            }
        }
        if (objects.ContainsKey(Shapes.Root)) Walk(Shapes.Root, "");
        try { return MatchBoards(file, objects, found, b => b.Id, b => b.Name, b => b.Path, wanted); }
        catch (InvalidOperationException) { return []; }
    }

    public sealed record VariantHead(Guid Id, string Head, string? Rest);

    private static readonly System.Text.RegularExpressions.Regex VariantName =
        new(@"^(?<head>(?<component>[^\[\]]+?)\s*\[(?<props>[^\[\]]*)\])(?:/(?<rest>.+))?$", System.Text.RegularExpressions.RegexOptions.Compiled | System.Text.RegularExpressions.RegexOptions.Singleline);

    private static string FoldPath(string path) => FindDesigns.Fold(string.Join("/", path.Split('/').Select(p => p.Trim())));

    /// <summary>
    /// The main board of the variant that « Component [Prop=Value, Prop2=Value2] » names, when the text has that form and a
    /// component of that name has variants; null for any other text. A text that names a variant set but no single variant is refused.
    /// </summary>
    public static VariantHead? FindVariantHead(PenpotFile file, IReadOnlyDictionary<Guid, JsonObject> objects, string text)
    {
        var m = VariantName.Match(text.Trim());
        if (!m.Success) return null;
        var given = new List<(string Name, string Value)>();
        foreach (var piece in m.Groups["props"].Value.Split(','))
        {
            var cut = piece.IndexOf('=');
            if (cut <= 0) return null;
            given.Add((piece[..cut].Trim(), piece[(cut + 1)..].Trim()));
        }
        var wantedName = FoldPath(m.Groups["component"].Value);
        var set = file.Components.Select(kv => kv.Value).OfType<JsonObject>()
            .Where(c => !ComponentChanges.IsDeleted(c) && c["variantId"] is not null
                        && FoldPath(ComponentChanges.FullName(Str(c["path"]), Str(c["name"]))) == wantedName).ToList();
        if (set.Count == 0) return null;
        var title = Q(ComponentChanges.FullName(Str(set[0]["path"]), Str(set[0]["name"])));
        var lines = string.Join("; ", set.Select(ComponentChanges.DescribeVariant));
        var hits = set.Where(c =>
        {
            var props = ComponentChanges.VariantProperties(c);
            return given.All(g => props.Any(p => FindDesigns.Fold(p.Key) == FindDesigns.Fold(g.Name) && FindDesigns.Fold(p.Value) == FindDesigns.Fold(g.Value)));
        }).ToList();
        if (hits.Count > 1) hits = hits.Where(c => ComponentChanges.VariantProperties(c).Count == given.Count).ToList();
        if (hits.Count != 1)
            throw new InvalidOperationException(
                $"{(hits.Count == 0 ? "No variant" : "Several variants")} of {title} has {Q(string.Join(", ", given.Select(g => $"{g.Name}={g.Value}")))}: give every property of one of: {lines}");
        if (!Guid.TryParse(Str(hits[0]["mainInstanceId"]), out var id) || !objects.ContainsKey(id))
            throw new InvalidOperationException($"The main of {Q(m.Groups["head"].Value)} is not on this page: name it on the page of the design system that holds the variant set.");
        return new VariantHead(id, m.Groups["head"].Value, m.Groups["rest"].Success ? m.Groups["rest"].Value : null);
    }

    /// <summary>Match for boards, where « Component [Prop=Value] » (then /Child) names a variant main.</summary>
    public static List<T> MatchBoards<T>(PenpotFile file, IReadOnlyDictionary<Guid, JsonObject> objects, IEnumerable<T> items,
        Func<T, Guid> id, Func<T, string> name, Func<T, string> path, string wanted)
    {
        var all = items.ToList();
        if (FindVariantHead(file, objects, wanted) is not { } head) return Match(all, name, path, wanted);
        var main = all.Where(b => id(b) == head.Id).ToList();
        if (main.Count == 0)
            throw new InvalidOperationException($"{Q(head.Head)} is hidden or is not a board of this page.");
        if (head.Rest is null) return main;
        var prefix = path(main[0]) + "/";
        return Match(all.Where(b => path(b).StartsWith(prefix, StringComparison.Ordinal)), name, b => path(b)[prefix.Length..], head.Rest);
    }

    public static bool HasWords(string name, string words)
    {
        var folded = FindDesigns.Fold(name);
        var wanted = FindDesigns.Fold(words).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        return wanted.Length > 0 && wanted.All(folded.Contains);
    }

    public async Task<IReadOnlyList<Application>> ApplicationsAsync(CancellationToken ct)
    {
        var result = new List<Application>();
        foreach (var project in await Api.GetAllProjectsAsync(ct))
            foreach (var file in await Api.GetProjectFilesAsync(project.Id, ct))
                result.Add(new Application(project, file));
        return result;
    }

    public async Task<Application> FindApplicationAsync(string name, CancellationToken ct)
    {
        var all = await ApplicationsAsync(ct);
        var found = all.Where(a => PlainText.Same(a.File.Name, name)).ToList();
        if (found.Count == 1) return found[0];
        if (found.Count > 1)
            throw new InvalidOperationException(
                $"Several applications are named {Q(name)}, in the projects {Names(found.Select(a => a.Project.Name))}: " +
                "ask the person which one is meant.");
        var near = all.Where(a => HasWords(a.File.Name, name)).ToList();
        if (near.Count == 1) return near[0];
        if (near.Count > 1)
            throw new InvalidOperationException(
                $"Several applications contain the words of {Q(name)}: {Names(near.Select(a => a.File.Name).Distinct())}. Give the full name of one.");
        throw new InvalidOperationException(
            $"No application is named {Q(name)}. Applications: {Names(all.Select(a => a.File.Name).Distinct())}. " +
            "Use find_designs to see them.");
    }

    /// <summary>A fresh get-file, with the layout checked: the file must have been made by new_application.</summary>
    public async Task<(PenpotFile File, FileLayout Layout)> LoadAsync(Application app, CancellationToken ct)
    {
        var file = await Api.GetFileAsync(app.File.Id, ct);
        var layout = new FileLayout(file.Pages);
        if (!layout.IsWellFormed)
        {
            var missing = layout.MissingTitles;
            var what = missing.Count > 0 ? $"lacks the section pages {Names(missing)}" : "has its section pages out of order";
            throw new InvalidOperationException(
                $"{Q(app.File.Name)} {what}: it was not made by new_application; ask the person how to arrange it.");
        }
        return (file, layout);
    }

    public static IReadOnlyList<PageSlot> Slots(FileLayout layout) =>
        Enum.GetValues<Section>().SelectMany(s => layout.PagesIn(s).Select(p => new PageSlot(p, s))).ToList();

    /// <summary>
    /// The page of that name. When several sections hold one, the first of work in progress, references,
    /// cover, archives wins; two in one section is an ambiguity the person must settle.
    /// </summary>
    public static PageSlot FindPage(string app, FileLayout layout, string name, params Section[] among)
    {
        var scope = Slots(layout).Where(s => among.Length == 0 || among.Contains(s.Section)).ToList();
        var all = scope.Where(s => PlainText.Same(s.Page.Name, name)).ToList();
        foreach (var section in new[] { Section.WorkInProgress, Section.References, Section.Cover, Section.Archives })
        {
            var inSection = all.Where(s => s.Section == section).ToList();
            if (inSection.Count == 1) return inSection[0];
            if (inSection.Count > 1)
                throw new InvalidOperationException(
                    $"Several pages of {Q(app)} are named {Q(name)} in {SectionWords(section)}: ask the person which one is meant.");
        }
        var near = scope.Where(s => HasWords(s.Page.Name, name)).ToList();
        if (near.Count == 1) return near[0];
        if (near.Count > 1)
        {
            var live = near.Where(s => s.Section != Section.Archives).ToList();
            if (live.Count == 1) return live[0];
            throw new InvalidOperationException(
                $"Several pages of {Q(app)} contain the words of {Q(name)}: " +
                $"{string.Join(", ", near.Select(s => $"{Q(s.Page.Name)} ({SectionWords(s.Section)})"))}. Give the full name of one.");
        }
        var known = scope.Select(s => s.Page.Name);
        throw new InvalidOperationException(
            $"{Q(app)} has no page named {Q(name)}" +
            (among.Length > 0 ? $" in {string.Join(" or ", among.Select(SectionWords))}" : " in any section (references, work in progress, cover, archives)") +
            $". Pages: {Names(known)}. Use find_designs to see them.");
    }

    /// <summary>« W×H at X,Y » of a shape, in page coordinates.</summary>
    public static string Box(PenpotFile file, Guid pageId, Guid id)
    {
        if (!file.Objects(pageId).TryGetValue(id, out var s)) return "";
        static string N(JsonNode? n) => (n?.GetValue<double>() ?? 0).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        return $"{N(s["width"])}×{N(s["height"])} at {N(s["x"])},{N(s["y"])}";
    }

    /// <summary>The name of the main component the shape is, or lies inside, or null.</summary>
    public static string? MainComponentOf(IReadOnlyDictionary<Guid, JsonObject> objects, Guid id)
    {
        var seen = new HashSet<Guid>();
        while (seen.Add(id) && objects.TryGetValue(id, out var shape))
        {
            if (shape["mainInstance"] is JsonValue m && m.TryGetValue<bool>(out var main) && main) return Str(shape["name"]);
            if (!Guid.TryParse(Str(shape["parentId"]), out id)) break;
        }
        return null;
    }

    public const string LibraryUpdateNote =
        "is the main of a component: the files that use it show the change once the person opens them in Penpot and accepts the library update.";

    public static string Num(double n) => n.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

    public static bool IsHidden(JsonObject shape) => shape["hidden"] is JsonValue v && v.TryGetValue<bool>(out var hidden) && hidden;

    public static string? Str(JsonNode? node) => node is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;

    /// <summary>The name a board takes when replace hides it: the old name, and when it was replaced, in Paris time.</summary>
    public static string ReplacedName(string name) => ReplacedName(name, DateTimeOffset.UtcNow);

    public static string ReplacedName(string name, DateTimeOffset now) =>
        $"{name} (replaced {TimeZoneInfo.ConvertTime(now, TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris")).ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture)})";

    /// <summary>The visible top-level boards of a page, in the order the root frame lists them; with hidden, the hidden ones instead (those a replace hid, among others).</summary>
    public static IReadOnlyList<(Guid Id, string Name)> TopBoards(PenpotFile file, Guid pageId, bool hidden = false)
    {
        var objects = file.Objects(pageId);
        var result = new List<(Guid, string)>();
        if (!objects.TryGetValue(Shapes.Root, out var root) || root["shapes"] is not JsonArray kids) return result;
        foreach (var kid in kids)
        {
            if (!Guid.TryParse(Str(kid), out var id) || !objects.TryGetValue(id, out var shape)) continue;
            if (Str(shape["type"]) == "frame" && IsHidden(shape) == hidden) result.Add((id, Str(shape["name"]) ?? ""));
        }
        return result;
    }
}
