using Deckle.Core;

namespace Deckle.Folders;

// The colour a folder takes when it is added: from the palette the icon
// picker offers (IconTint, in the order it draws them), the one the fewest
// added folders wear, the first in palette order on a tie, so that folders
// added one after another differ until the palette is used up.
//
// Pure: it reads the icons of the folders already added.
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
