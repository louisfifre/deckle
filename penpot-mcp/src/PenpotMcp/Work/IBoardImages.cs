using PenpotMcp.Penpot;

namespace PenpotMcp.Work;

public interface IBoardImages
{
    Task<IReadOnlyList<(string Board, byte[] Png)>> ExportAsync(
        PenpotFile file, Guid pageId, IReadOnlyList<Guid> boardIds, CancellationToken ct);
}

/// <summary>The only implementation for now: export through the API is proof 3, not passed.</summary>
public sealed class NotProvenBoardImages : IBoardImages
{
    public Task<IReadOnlyList<(string Board, byte[] Png)>> ExportAsync(
        PenpotFile file, Guid pageId, IReadOnlyList<Guid> boardIds, CancellationToken ct) =>
        throw new InvalidOperationException(
            "Export through the API is not proven yet: use export_shape of Penpot's own MCP, with the file open in a tab.");
}
