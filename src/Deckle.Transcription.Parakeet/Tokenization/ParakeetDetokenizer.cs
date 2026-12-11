using System.Text;

namespace Deckle.Transcription.Parakeet.Tokenization;

internal sealed class ParakeetDetokenizer(ParakeetVocabulary vocabulary)
{
    public IReadOnlyList<TokenPiece> Pieces(IReadOnlyList<int> tokenIds)
    {
        var pieces = new List<TokenPiece>(tokenIds.Count);
        for (int i = 0; i < tokenIds.Count; i++)
        {
            string text = vocabulary.TextOf(tokenIds[i]);
            if (text.Length > 0)
            {
                pieces.Add(new TokenPiece(i, text));
            }
        }

        return pieces;
    }

    public string Decode(IReadOnlyList<int> tokenIds) => Normalize(Pieces(tokenIds));

    public static string Normalize(IEnumerable<TokenPiece> pieces)
    {
        var builder = new StringBuilder();
        foreach (TokenPiece piece in pieces)
        {
            builder.Append(piece.Text);
        }

        return CollapseSpaces(builder.ToString());
    }

    private static string CollapseSpaces(string text)
    {
        var builder = new StringBuilder(text.Length);
        bool previousWasSpace = true;
        foreach (char c in text)
        {
            bool isSpace = char.IsWhiteSpace(c);
            if (isSpace)
            {
                if (!previousWasSpace)
                {
                    builder.Append(' ');
                }
            }
            else
            {
                builder.Append(c);
            }

            previousWasSpace = isSpace;
        }

        if (builder.Length > 0 && builder[^1] == ' ')
        {
            builder.Length--;
        }

        return builder.ToString();
    }
}

internal readonly record struct TokenPiece(int TokenIndex, string Text)
{
    public bool EndsSentence => Text.AsSpan().TrimEnd() is [.., '.' or '!' or '?' or '…'];
}
