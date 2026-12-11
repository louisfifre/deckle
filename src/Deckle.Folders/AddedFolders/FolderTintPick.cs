using Deckle.Core;

namespace Deckle.Folders;

public static class FolderTintPick
{
    private static readonly IconTint[] Palette = Enum.GetValues<IconTint>();

    public static IconTint For(IEnumerable<AddedFolder> added)
    {
        int[] counts = new int[Palette.Length];
        foreach (AddedFolder folder in added)
        {
            int at = Array.IndexOf(Palette, folder.Icon.Tint);
            if (at >= 0) counts[at]++;
        }

        int best = 0;
        for (int i = 1; i < counts.Length; i++)
        {
            if (counts[i] < counts[best]) best = i;
        }
        return Palette[best];
    }
}
