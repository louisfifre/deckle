namespace Deckle.Folders;

public sealed record ShellImage(int Width, int Height, byte[] Bgra)
{
    public long Bytes => Bgra.LongLength;
}
