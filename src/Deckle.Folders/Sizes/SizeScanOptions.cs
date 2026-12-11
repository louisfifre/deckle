namespace Deckle.Folders;

public sealed record SizeScanOptions
{
    public int Workers { get; init; } = Math.Clamp(Environment.ProcessorCount / 2, 1, 8);

    public int HeaviestCount { get; init; } = 6;

    public int NavigableDepth { get; init; } = 1;

    public int BufferSize { get; init; }

    public SizeScanGate? Gate { get; init; }
}
