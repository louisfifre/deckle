using System.Globalization;

namespace Deckle.Autocorrect;

internal readonly record struct PlannedKey(ushort VirtualKey, ushort Unit, bool Release)
{
    public bool IsUnicode => VirtualKey == 0;
}

internal static class ParagraphReplacementPlan
{
    public const ushort VkBack = 0x08;
    public const ushort VkReturn = 0x0D;
    public const ushort VkShift = 0x10;

    public static IReadOnlyList<PlannedKey> Compute(string original, string replacement)
    {
        int backspaces = StringInfo.ParseCombiningCharacters(original).Length + 1;
        var keys = new List<PlannedKey>((backspaces + replacement.Length) * 2 + 4);

        for (int b = 0; b < backspaces; b++)
        {
            keys.Add(new PlannedKey(VkBack, 0, false));
            keys.Add(new PlannedKey(VkBack, 0, true));
        }

        foreach (char unit in replacement)
        {
            keys.Add(new PlannedKey(0, unit, false));
            keys.Add(new PlannedKey(0, unit, true));
        }

        keys.Add(new PlannedKey(VkShift, 0, false));
        keys.Add(new PlannedKey(VkReturn, 0, false));
        keys.Add(new PlannedKey(VkReturn, 0, true));
        keys.Add(new PlannedKey(VkShift, 0, true));
        return keys;
    }
}
