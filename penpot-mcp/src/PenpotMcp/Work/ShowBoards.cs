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
        var text = string.Join("\n", pngs.Zip(boards).Select(p =>
            $"board {Workspace.Q(p.First.Board)} · {Workspace.Box(file, slot.Page.Id, p.Second.Id)} · page {Workspace.Q(slot.Page.Name)} · {Workspace.Q(app.File.Name)}"));
        return (text, pngs.Select(p => p.Png).ToList());
    }
}
