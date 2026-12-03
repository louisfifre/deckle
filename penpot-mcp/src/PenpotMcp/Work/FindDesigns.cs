using System.Globalization;
using System.Text;
using PenpotMcp.Layout;
using PenpotMcp.Penpot;

namespace PenpotMcp.Work;

public sealed class FindDesigns(PenpotApi api)
{
    private readonly Workspace _ws = new(api);

    public static string Fold(string text)
    {
        var decomposed = text.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder();
        foreach (var c in decomposed)
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
        return sb.ToString().Normalize(NormalizationForm.FormC).ToLowerInvariant();
    }

    public async Task<string> RunAsync(string words, CancellationToken ct)
    {
        var wanted = Fold(words).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (wanted.Length == 0)
            throw new ArgumentException("Give at least one word to look for, taken from an application name, a screen or a task title.");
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
                if (Matches(slot.Page.Name))
                    lines.Add($"page {Workspace.Q(slot.Page.Name)} · {Workspace.SectionWords(slot.Section)} · {appName}");
                foreach (var (_, boardName) in Workspace.TopBoards(file, slot.Page.Id))
                    if (Matches(boardName))
                        lines.Add($"board {Workspace.Q(boardName)} · page {Workspace.Q(slot.Page.Name)} · {appName}");
            }
        }
        if (lines.Count == 0)
            return $"Nothing is named like {Workspace.Q(words)}. Applications: {Workspace.Names(apps.Select(a => a.File.Name))}.";
        return string.Join("\n", lines);
    }
}
