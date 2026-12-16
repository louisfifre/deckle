namespace Deckle.Llm.Rewrite;

internal static class SentenceBoundary
{
    internal static (string Complete, string Carry) SplitUnfinishedTail(string text)
    {
        string body = text.TrimEnd();

        for (int i = body.Length - 1; i >= 0; i--)
        {
            if (!IsTerminator(body[i])) continue;

            int end = EndOfClosers(body, i + 1);
            if (end < body.Length && !char.IsWhiteSpace(body[end])) continue;

            if (end == body.Length) return (body, "");
            return (body[..end], body[end..].TrimStart());
        }

        return (body, "");
    }

    static bool IsTerminator(char c) => c is '.' or '!' or '?' or '…';

    static bool IsAdjacentCloser(char c) => c is '»' or '”' or '"' or ')' or ']';

    static bool IsSpaceBeforeGuillemet(char c) => c is ' ' or ' ' or ' ';

    static int EndOfClosers(string body, int start)
    {
        int end = start;
        while (end < body.Length)
        {
            if (IsAdjacentCloser(body[end]))
            {
                end++;
                continue;
            }

            int j = end;
            while (j < body.Length && IsSpaceBeforeGuillemet(body[j])) j++;
            if (j > end && j < body.Length && body[j] == '»')
            {
                end = j + 1;
                continue;
            }

            break;
        }
        return end;
    }
}
