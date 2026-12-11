namespace Deckle.Folders;

public static class ShellImagePixels
{
    public static void OpaqueIfNoAlpha(Span<byte> bgra)
    {
        bool anyColor = false;
        for (int i = 0; i + 3 < bgra.Length; i += 4)
        {
            if (bgra[i + 3] != 0) return;
            if ((bgra[i] | bgra[i + 1] | bgra[i + 2]) != 0) anyColor = true;
        }
        if (!anyColor) return;
        for (int i = 3; i < bgra.Length; i += 4) bgra[i] = 255;
    }
}
