using PenpotMcp.Layout;
using PenpotMcp.Penpot;

namespace PenpotMcp.Work;

public sealed class ShowBoards(PenpotApi api, IBoardImages images)
{
    private readonly Workspace _ws = new(api);

    public async Task<(string Text, IReadOnlyList<byte[]> Images)> RunAsync(
        string application, string page, string? board, CancellationToken ct)
    {
        var app = await _ws.FindApplicationAsync(application, ct);
        var (file, layout) = await _ws.LoadAsync(app, ct);
        var slot = Workspace.FindPage(app.File.Name, layout, page);
        var boards = Workspace.TopBoards(file, slot.Page.Id);
        if (board is not null)
        {
            boards = boards.Where(b => PlainText.Same(b.Name, board)).ToList();
            if (boards.Count == 0)
                throw new InvalidOperationException(
                    $"{Workspace.Q(slot.Page.Name)} has no board named {Workspace.Q(board)}. " +
                    $"Boards: {Workspace.Names(Workspace.TopBoards(file, slot.Page.Id).Select(b => b.Name))}.");
        }
        if (boards.Count == 0)
            throw new InvalidOperationException($"{Workspace.Q(slot.Page.Name)} has no board to show: draw one first.");

        var pngs = await images.ExportAsync(file, slot.Page.Id, boards.Select(b => b.Id).ToList(), ct);
        var objects = file.Objects(slot.Page.Id);
        var text = string.Join("\n", pngs.Zip(boards).Select(p =>
            $"board {Workspace.Q(p.First.Board)} · {Workspace.Box(file, slot.Page.Id, p.Second.Id)} · page {Workspace.Q(slot.Page.Name)} · {Workspace.Q(app.File.Name)}" +
            ShapeNames(objects, p.Second.Id)));
        return (text, pngs.Select(p => p.Png).ToList());
    }

    private const int MaxNames = 80;

    /// <summary>« shapes: … » of a board: the names of the visible shapes inside it, each once, nearest first.</summary>
    private static string ShapeNames(IReadOnlyDictionary<Guid, System.Text.Json.Nodes.JsonObject> objects, Guid board)
    {
        var names = ChangeShapes.Within(objects, board).Where(kv => !Workspace.IsHidden(kv.Value))
            .Select(kv => Workspace.Str(kv.Value["name"]) ?? "").Where(n => n.Length > 0).Distinct().ToList();
        if (names.Count == 0) return "";
        var more = names.Count > MaxNames ? $" and {names.Count - MaxNames} more" : "";
        return $"\n  shapes: {string.Join(", ", names.Take(MaxNames).Select(Workspace.Q))}{more}";
    }
}
