namespace Deckle.Hud;

public readonly record struct TranscriptBlock(bool IsBreak, IReadOnlyList<string> Lines);

public static class TranscriptSubjectBreaks
{
    public static bool IsBreakLine(string line)
    {
        ReadOnlySpan<char> s = line.AsSpan().TrimEnd('\r').Trim(" \t");
        if (s.Length < 3) return false;
        foreach (char c in s)
            if (c != '-') return false;
        return true;
    }

    public static IReadOnlyList<TranscriptBlock> Split(string text)
    {
        var blocks = new List<TranscriptBlock>();
        var current = new List<string>();

        foreach (string raw in text.Split('\n'))
        {
            string line = raw.TrimEnd('\r');
            if (IsBreakLine(line))
            {
                if (current.Count > 0)
                {
                    blocks.Add(new TranscriptBlock(false, current));
                    current = new List<string>();
                }
                blocks.Add(new TranscriptBlock(true, Array.Empty<string>()));
            }
            else
            {
                current.Add(line);
            }
        }

        if (current.Count > 0)
            blocks.Add(new TranscriptBlock(false, current));
        return blocks;
    }
}
