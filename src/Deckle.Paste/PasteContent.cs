namespace Deckle.Paste;

public abstract record PasteContent;

public sealed record PastedText(string Text) : PasteContent;

public sealed record PastedImage(ReadOnlyMemory<byte> PngBytes) : PasteContent;

public sealed record PastedFiles(IReadOnlyList<string> Paths) : PasteContent;
