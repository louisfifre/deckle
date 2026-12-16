using System.Globalization;

namespace Deckle.TestSupport;

public static class TableTemplate
{
    public static string? Breach(string message, params object?[][] rows)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (rows.Length < 2) return "a table check needs at least two sample rows to compare";

        int[]? expected = null;
        string? expectedLine = null;
        foreach (object?[] row in rows)
        {
            string line = string.Format(CultureInfo.InvariantCulture, message, row);
            int[] separators = Separators(line);
            if (expected is null)
            {
                expected = separators;
                expectedLine = line;
                continue;
            }

            if (!separators.SequenceEqual(expected))
                return $"columns move between rows:\n  {expectedLine}\n  {line}";
        }
        return null;
    }

    private static int[] Separators(string line)
    {
        var positions = new List<int>();
        int index = 0;
        while ((index = line.IndexOf(" | ", index, StringComparison.Ordinal)) >= 0)
        {
            positions.Add(index);
            index += 3;
        }
        return positions.ToArray();
    }
}
