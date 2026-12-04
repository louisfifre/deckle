using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using PenpotMcp.Layout;
using PenpotMcp.Penpot;

namespace PenpotMcp.Work;

/// <summary>
/// What exists, by name: applications, pages with their section, top-level boards, and the
/// components of each file with their variants, texts, icon and note. Without words, everything; words that
/// name an application list everything in it.
/// </summary>
public sealed class FindDesigns(PenpotApi api)
{
    private readonly Workspace _ws = new(api);

    private static IEnumerable<JsonObject> Subtree(IReadOnlyDictionary<Guid, JsonObject> objects, Guid root)
    {
        var queue = new Queue<Guid>([root]);
        var seen = new HashSet<Guid>();
        while (queue.Count > 0)
        {
            var id = queue.Dequeue();
            if (!seen.Add(id) || !objects.TryGetValue(id, out var o)) continue;
            yield return o;
            if (o["shapes"] is JsonArray kids)
                foreach (var k in kids) if (Guid.TryParse(Workspace.Str(k), out var kid)) queue.Enqueue(kid);
        }
    }

    public static string Fold(string text)
    {
        var decomposed = text.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder();
        foreach (var c in decomposed)
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
        return PlainText.Of(sb.ToString().Normalize(NormalizationForm.FormC)).ToLowerInvariant();
    }

    public async Task<string> RunAsync(string? words, CancellationToken ct, bool hidden = false)
    {
        var wanted = Fold(words ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        bool Matches(string name) { var f = Fold(name); return wanted.All(f.Contains); }

        var apps = await _ws.ApplicationsAsync(ct);
        var lines = new List<string>();
        var summary = new List<string>();
        foreach (var app in apps)
        {
            var pageLines = new List<string>();
            var componentLines = new List<string>();
            var componentCount = 0;
            var appName = Workspace.Q(app.File.Name);
            var whole = wanted.Length > 0 && Matches(app.File.Name);
            bool Shows(string name) => whole || Matches(name);
            if (Matches(app.File.Name))
            {
                var line = app.File.IsShared ? $"design system {appName}" : $"application {appName}";
                if (!app.File.IsShared)
                {
                    var linked = await api.CallAsync("get-file-libraries", new JsonObject { ["fileId"] = app.File.Id.ToString() }, ct) as JsonArray ?? [];
                    var libs = linked.Select(l => Workspace.Str(l?["name"]) ?? "").Where(n => n.Length > 0).ToList();
                    if (libs.Count > 0) line += $" · design system {Workspace.Names(libs)}";
                }
                lines.Add(line + $" · project {Workspace.Q(app.Project.Name)}");
            }
            var file = await api.GetFileAsync(app.File.Id, ct);
            var layout = new FileLayout(file.Pages);
            foreach (var slot in Workspace.Slots(layout))
            {
                var where = $"{Workspace.SectionWords(slot.Section)} · {appName}";
                var pageShown = Shows(slot.Page.Name);
                if (pageShown)
                    lines.Add($"page {Workspace.Q(slot.Page.Name)} · {where}");
                foreach (var isHidden in new[] { false, true })
                {
                    var boards = Workspace.TopBoards(file, slot.Page.Id, isHidden).Where(b => Shows(b.Name)).ToList();
                    if (!isHidden && (pageShown || boards.Count > 0))
                        pageLines.Add($"page {Workspace.Q(slot.Page.Name)} · {where} · {Count(boards.Count, "board")}");
                    if (isHidden && !hidden)
                    {
                        if (boards.Count > 0)
                            lines.Add($"{boards.Count} hidden boards (replaced or hidden); find_designs with hidden: true lists them · page {Workspace.Q(slot.Page.Name)} · {where}");
                        continue;
                    }
                    foreach (var (boardId, boardName) in boards)
                        lines.Add($"board {Workspace.Q(boardName)}{(isHidden ? " (hidden)" : "")} · {Workspace.Box(file, slot.Page.Id, boardId)} · page {Workspace.Q(slot.Page.Name)} · {where}");
                }
            }
            foreach (var set in file.Components.Select(kv => kv.Value).OfType<JsonObject>()
                         .Where(c => !ComponentChanges.IsDeleted(c))
                         .GroupBy(c => ComponentChanges.FullName(Workspace.Str(c["path"]), Workspace.Str(c["name"])))
                         .Where(g => Shows(g.Key)))
            {
                componentCount++;
                var variants = set.Where(c => c["variantId"] is not null).Select(ComponentChanges.DescribeVariant).ToList();
                var first = set.First();
                var inside = set.Select(c =>
                        Guid.TryParse(Workspace.Str(c["mainInstancePage"]), out var mainPage)
                        && Guid.TryParse(Workspace.Str(c["mainInstanceId"]), out var mainId)
                        && file.Pages.Any(p => p.Id == mainPage)
                            ? Subtree(file.Objects(mainPage), mainId).ToList()
                            : []).ToList();
                var texts = inside.SelectMany(ComponentInstance.TextSlots).Distinct().ToList();
                var icons = inside.SelectMany(ComponentInstance.Icons).Distinct().ToList();
                var note = Workspace.Str(first["annotation"]);
                componentLines.Add($"component {Workspace.Q(set.Key)}{(variants.Count > 0 ? $" · variants {string.Join("; ", variants)}" : "")} · {appName}");
                lines.Add($"component {Workspace.Q(set.Key)}" +
                          (variants.Count > 0 ? $" · variants {string.Join("; ", variants)}" : "") +
                          (texts.Count > 0 ? $" · texts {Workspace.Names(texts)}" : "") +
                          (icons.Count > 0 ? $" · icon {string.Join(", ", icons)}" : "") +
                          (note is { Length: > 0 } ? $" · note {Workspace.Q(note)}" : " · no note") + $" · {appName}");
            }
            if (Matches(app.File.Name) || pageLines.Count > 0 || componentCount > 0)
                summary.Add($"{(app.File.IsShared ? "design system" : "application")} {appName} · {Count(pageLines.Count, "page")} · {Count(componentCount, "component")}");
            summary.AddRange(componentLines);
            summary.AddRange(pageLines);
        }
        lines = lines.Distinct().ToList();
        if (lines.Count == 0)
            return $"Nothing is named like {Workspace.Q(words ?? "")}. Applications: {Workspace.Names(apps.Select(a => a.File.Name))}. " +
                   "Call find_designs without words to list everything.";
        var full = string.Join("\n", lines);
        if (full.Length <= TooLong) return full;
        summary.Add($"Too long to list boards and components (about {full.Length} characters); the components are listed with their variants only: call find_designs with words that name a page, a board or a component for their texts, notes and boards");
        return string.Join("\n", summary.Distinct());
    }

    private const int TooLong = 20000;

    private static string Count(int n, string what) => $"{n} {what}{(n == 1 ? "" : "s")}";
}
