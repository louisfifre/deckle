using PenpotMcp.Layout;
using PenpotMcp.Penpot;

namespace PenpotMcp.Work;

public sealed class ShowBoards(PenpotApi api, IBoardImages images)
{
    private readonly Workspace _ws = new(api);

    public async Task<(string Text, IReadOnlyList<byte[]> Images)> RunAsync(
        string application, string page, string? board, CancellationToken ct, bool listShapes = true)
    {
        var app = await _ws.FindApplicationAsync(application, ct);
        var (file, layout) = await _ws.LoadAsync(app, ct);
        var slot = Workspace.FindPage(app.File.Name, layout, page);
        var boards = Workspace.TopBoards(file, slot.Page.Id);
        if (board is not null)
        {
            var top = boards.Where(b => PlainText.Same(b.Name, board)).ToList();
            if (top.Count == 0)
            {
                var all = Workspace.VisibleBoards(file.Objects(slot.Page.Id));
                var objects0 = file.Objects(slot.Page.Id);
                List<(Guid Id, string Name, string Path)> nested;
                try { nested = Workspace.MatchBoards(file, objects0, all, b => b.Id, b => b.Name, b => b.Path, board); }
                catch (InvalidOperationException) when (Workspace.HiddenMatches(file, objects0, board).Count > 0) { nested = []; }
                if (nested.Count == 0) nested = Workspace.HiddenMatches(file, objects0, board);
                if (nested.Count == 0)
                    throw new InvalidOperationException(
                        $"{Workspace.Q(slot.Page.Name)} has no board named {Workspace.Q(board)}. " +
                        $"Boards: {Workspace.Names(boards.Select(b => b.Name))}; a nested board is named by its name or Parent/Child.");
                if (nested.Count > 1)
                    throw new InvalidOperationException(
                        $"Several boards of {Workspace.Q(slot.Page.Name)} are named {Workspace.Q(board)}: {Workspace.Names(nested.Select(b => b.Path))}; write Parent/Child to choose.");
                top = [(nested[0].Id, nested[0].Name)];
            }
            boards = top;
        }
        if (boards.Count == 0)
            throw new InvalidOperationException($"{Workspace.Q(slot.Page.Name)} has no board to show: draw one first.");

        var objects = file.Objects(slot.Page.Id);
        var notes = new List<string>();
        var big = boards.Where(b => objects[b.Id]["width"]?.GetValue<double>() > MaxSide || objects[b.Id]["height"]?.GetValue<double>() > MaxSide).ToList();
        foreach (var b in big)
            notes.Add($"board {Workspace.Q(b.Name)} is {Workspace.Box(file, slot.Page.Id, b.Id)}, over the renderer's limit of {MaxSide} px on a side: it is not rendered; call show_boards with board for its sub-boards (Parent/Child).");
        if (big.Count == boards.Count) throw new InvalidOperationException(notes[0]);
        boards = boards.Except(big).ToList();

        var pngs = new List<(string Board, byte[] Png)>();
        var drawn = new List<(Guid Id, string Name)>();
        foreach (var b in boards)
        {
            try
            {
                pngs.Add((await images.ExportAsync(file, slot.Page.Id, [b.Id], ct))[0]);
                drawn.Add(b);
            }
            catch (InvalidOperationException e) when (boards.Count > 1)
            {
                notes.Add($"board {Workspace.Q(b.Name)} not rendered: {e.Message}");
            }
        }
        if (pngs.Count == 0) throw new InvalidOperationException(string.Join("\n", notes));
        var used = 0;
        var text = string.Join("\n", pngs.Zip(drawn).Select(p =>
        {
            var head = $"board {Workspace.Q(p.First.Board)}{Workspace.HiddenWords(objects, p.Second.Id)} · {Workspace.Box(file, slot.Page.Id, p.Second.Id)} · page {Workspace.Q(slot.Page.Name)} in {Workspace.SectionWords(slot.Section)} · {Workspace.Q(app.File.Name)}";
            if (!listShapes) return head;
            var names = ShapeNames(objects, p.Second.Id, board is null ? ReplyBudget - used - head.Length : null, board is not null);
            used += head.Length + names.Length + 1;
            return head + names;
        }));
        var left = board is null ? Workspace.TopBoards(file, slot.Page.Id, hidden: true).Count : 0;
        if (left > 0) text += $"\n{left} hidden boards left out (find_designs lists them).";
        foreach (var note in notes) text += "\n" + note;
        return (text, pngs.Select(p => p.Png).ToList());
    }

    private const int MaxSide = 4096;
    private const int MaxNames = 250;
    private const int ReplyBudget = 20000;

    /// <summary>
    /// The visible shapes inside a board, nearest first, one per line: name, role, size and place
    /// from the corner of the board that holds it (as change_shapes takes them), and a text's font.
    /// </summary>
    private static string ShapeNames(IReadOnlyDictionary<Guid, System.Text.Json.Nodes.JsonObject> objects, Guid board, int? room, bool values)
    {
        static double D(System.Text.Json.Nodes.JsonNode? n) => n?.GetValue<double>() ?? 0;
        static bool IsInstance(System.Text.Json.Nodes.JsonObject s) => Role(s) == " (instance)";
        // A shape under a hidden shape or inside a placed instance is not listed on its own:
        // the instance line names its texts instead.
        bool Listed(Guid id)
        {
            var seen = new HashSet<Guid>();
            while (seen.Add(id) && objects.TryGetValue(id, out var s) && Guid.TryParse(Workspace.Str(s["parentId"]), out var parent) && parent != board)
            {
                if (!objects.TryGetValue(parent, out var p) || Workspace.IsHidden(p) || IsInstance(p)) return false;
                id = parent;
            }
            return true;
        }
        var inside = ChangeShapes.Within(objects, board).ToList();
        var hidden = inside.Count(kv => Workspace.IsHidden(kv.Value) && Listed(kv.Key));
        var lines = inside.Where(kv => !Workspace.IsHidden(kv.Value) && Listed(kv.Key))
            .Where(kv => (Workspace.Str(kv.Value["name"]) ?? "").Length > 0)
            .Select(kv =>
            {
                var s = kv.Value;
                var frame = Guid.TryParse(Workspace.Str(s["frameId"]), out var f) && f != kv.Key && objects.TryGetValue(f, out var fo) ? fo : null;
                var (ox, oy) = frame is null ? (0.0, 0.0) : (D(frame["x"]), D(frame["y"]));
                var line = $"  {Workspace.Q(Workspace.Str(s["name"])!)}{Role(s)} {Workspace.Str(s["type"])} " +
                           $"{Workspace.Num(D(s["width"]))}×{Workspace.Num(D(s["height"]))} at {Workspace.Num(D(s["x"]) - ox)},{Workspace.Num(D(s["y"]) - oy)}" +
                           (frame is not null && f != board ? $" in {Workspace.Q(Workspace.Str(frame["name"]) ?? "")}" : "");
                var leaf = (s["content"] as System.Text.Json.Nodes.JsonObject)?["children"]?[0]?["children"]?[0]?["children"]?[0];
                if (leaf is not null)
                    line += $" · {(leaf["fontId"] is null ? "default font" : Workspace.Str(leaf["fontFamily"]))} {Workspace.Str(leaf["fontSize"])} {Workspace.Str(leaf["fontWeight"])}"
                            + (values && Hex(leaf["fills"]?[0], "fillColor", "fillOpacity") is { } ink ? " " + ink : "");
                if (values && leaf is null)
                    line += Values(s);
                if (TextFit.Warning(s) is { } overflow) line += "\n  " + overflow;
                if (IsInstance(s))
                {
                    var texts = ChangeShapes.Within(objects, kv.Key).Where(t => Workspace.Str(t.Value["type"]) == "text" && !Workspace.IsHidden(t.Value))
                        .Select(t => Workspace.Q(Workspace.Str(t.Value["name"]) ?? "")).Distinct().ToList();
                    if (texts.Count > 0) line += $" · texts {string.Join(", ", texts)}";
                }
                return line;
            }).ToList();
        var left = hidden > 0 ? $"\n  and {hidden} hidden shapes, left out" : "";
        if (lines.Count > 0 && room is { } r && string.Join("\n", lines).Length + 1 + left.Length > r)
            return $"\n  {lines.Count} shapes; call show_boards with board for the list{left}";
        if (hidden > 0) lines.Add($"  and {hidden} hidden shapes, left out");
        if (lines.Count == 0) return "";
        var more = lines.Count > MaxNames ? $"\n  and {lines.Count - MaxNames} more" : "";
        return "\n" + string.Join("\n", lines.Take(MaxNames)) + more;
    }

    private static string? Hex(System.Text.Json.Nodes.JsonNode? paint, string color, string opacity)
    {
        if (paint?[color] is null) return null;
        var alpha = (int)Math.Round((paint[opacity]?.GetValue<double>() ?? 1) * 255);
        return $"#{alpha:X2}{(Workspace.Str(paint[color]) ?? "").TrimStart('#').ToUpperInvariant()}";
    }

    private static string Values(System.Text.Json.Nodes.JsonObject s)
    {
        var parts = new List<string>();
        if (Hex((s["fills"] as System.Text.Json.Nodes.JsonArray)?.FirstOrDefault(), "fillColor", "fillOpacity") is { } fill) parts.Add($"fill {fill}");
        else if ((s["fills"] as System.Text.Json.Nodes.JsonArray)?.FirstOrDefault()?["fillColorGradient"] is not null) parts.Add("fill gradient");
        if ((s["strokes"] as System.Text.Json.Nodes.JsonArray)?.FirstOrDefault() is { } stroke)
            parts.Add($"stroke {Hex(stroke, "strokeColor", "strokeOpacity") ?? "gradient"} {Workspace.Num(stroke["strokeWidth"]?.GetValue<double>() ?? 1)}px");
        var corners = new[] { "r1", "r2", "r3", "r4" }.Select(k => s[k]?.GetValue<double>() ?? 0).ToList();
        if (corners.Any(c => c > 0)) parts.Add($"radius {(corners.Distinct().Count() == 1 ? Workspace.Num(corners[0]) : string.Join("/", corners.Select(Workspace.Num)))}");
        return parts.Count == 0 ? "" : " · " + string.Join(", ", parts);
    }

    /// <summary>« (component) » for the main of a component, « (instance) » for a placed one.</summary>
    private static string Role(System.Text.Json.Nodes.JsonObject shape) =>
        shape["componentRoot"] is System.Text.Json.Nodes.JsonValue r && r.TryGetValue<bool>(out var root) && root
            ? shape["mainInstance"] is System.Text.Json.Nodes.JsonValue m && m.TryGetValue<bool>(out var main) && main ? " (component)" : " (instance)"
            : "";
}
