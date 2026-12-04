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
