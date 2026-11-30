namespace Deckle.Hud;

// Why: the Arrangement rewrite profile marks a change of subject with a line
// that holds only `---` (specs/dictation, "Changing subject": the text keeps
// each subject apart). The live transcript panel shows that line as three
// subdued dots; the copied text keeps `---`. This splitter is the pure part of
// that: it cuts the text into text blocks and break blocks without losing a
// line, so the panel's line arithmetic is unchanged.
public readonly record struct TranscriptBlock(bool IsBreak, IReadOnlyList<string> Lines);

public static class TranscriptSubjectBreaks
{
    // True when the line, spaces and tabs trimmed (and a trailing '\r'
    // removed), is three or more '-' and nothing else.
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
