using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using PenpotMcp.Layout;
using PenpotMcp.Penpot;

namespace PenpotMcp.Work;

/// <summary>
/// What exists, by name: applications, pages with their section, top-level boards, and the
/// components of each file with their variants. Without words, everything.
/// </summary>
public sealed class FindDesigns(PenpotApi api)
{
    private readonly Workspace _ws = new(api);

    public static string Fold(string text)
    {
        var decomposed = text.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder();
        foreach (var c in decomposed)
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
        return PlainText.Of(sb.ToString().Normalize(NormalizationForm.FormC)).ToLowerInvariant();
    }

    public async Task<string> RunAsync(string? words, CancellationToken ct)
    {
        var wanted = Fold(words ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        bool Matches(string name) { var f = Fold(name); return wanted.All(f.Contains); }

        var apps = await _ws.ApplicationsAsync(ct);
        var lines = new List<string>();
        foreach (var app in apps)
        {
            var appName = Workspace.Q(app.File.Name);
            if (Matches(app.File.Name))
                lines.Add(app.File.IsShared ? $"design system {appName} · project {Workspace.Q(app.Project.Name)}" : $"application {appName} · project {Workspace.Q(app.Project.Name)}");
            var file = await api.GetFileAsync(app.File.Id, ct);
            var layout = new FileLayout(file.Pages);
            foreach (var slot in Workspace.Slots(layout))
            {
                var where = $"{Workspace.SectionWords(slot.Section)} · {appName}";
                if (Matches(slot.Page.Name))
                    lines.Add($"page {Workspace.Q(slot.Page.Name)} · {where}");
                foreach (var (boardId, boardName) in Workspace.TopBoards(file, slot.Page.Id))
                    if (Matches(boardName))
                        lines.Add($"board {Workspace.Q(boardName)} · {Workspace.Box(file, slot.Page.Id, boardId)} · page {Workspace.Q(slot.Page.Name)} · {where}");
            }
            foreach (var set in file.Components.Select(kv => kv.Value).OfType<JsonObject>()
                         .Where(c => !ComponentChanges.IsDeleted(c))
                         .GroupBy(c => ComponentChanges.FullName(Workspace.Str(c["path"]), Workspace.Str(c["name"])))
                         .Where(g => Matches(g.Key)))
            {
                var variants = set.Where(c => c["variantId"] is not null).Select(ComponentChanges.DescribeVariant).ToList();
                lines.Add($"component {Workspace.Q(set.Key)}" +
                          (variants.Count > 0 ? $" · variants {string.Join("; ", variants)}" : "") + $" · {appName}");
            }
        }
        lines = lines.Distinct().ToList();
        if (lines.Count == 0)
            return $"Nothing is named like {Workspace.Q(words ?? "")}. Applications: {Workspace.Names(apps.Select(a => a.File.Name))}. " +
                   "Call find_designs without words to list everything.";
        return string.Join("\n", lines);
    }
}
