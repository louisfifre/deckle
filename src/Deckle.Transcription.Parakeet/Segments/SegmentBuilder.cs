using System.Text;

namespace Deckle.Transcription.Parakeet.Segments;

internal static class SegmentBuilder
{
    public const int CentisecondsPerFrame = 8;

    public const long DefaultMaxSegmentCs = 3000;

    private const char WordMarker = '\u2581';

    public static IReadOnlyList<TranscriptionSegment> Build(
        IReadOnlyList<DecodedToken> tokens,
        long offsetCs = 0,
        long maxSegmentCs = DefaultMaxSegmentCs)
    {
        ArgumentNullException.ThrowIfNull(tokens);
        ArgumentOutOfRangeException.ThrowIfNegative(offsetCs);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxSegmentCs);

        var segments = new List<TranscriptionSegment>();
        var text = new StringBuilder();
        int count = 0;
        int firstFrame = 0, lastFrame = 0;
        double probSum = 0;
        float probMin = 1f;

        void Flush()
        {
            string trimmed = text.ToString().Trim();
            if (count > 0 && trimmed.Length > 0)
            {
                segments.Add(new TranscriptionSegment(
                    trimmed,
                    offsetCs + (long)firstFrame * CentisecondsPerFrame,
                    offsetCs + (long)(lastFrame + 1) * CentisecondsPerFrame,
                    (float)(probSum / count),
                    NoSpeechProb: 0f,
                    TextTokens: count,
                    MinTokenProbability: probMin));
            }
            text.Clear();
            count = 0;
            probSum = 0;
            probMin = 1f;
        }

        for (int i = 0; i < tokens.Count; i++)
        {
            DecodedToken token = tokens[i];
            string piece = token.Text.Replace(WordMarker, ' ');
            bool startsWord = piece.Length > 0 && piece[0] == ' ';

            if (count > 0 && startsWord &&
                (long)(token.Frame + 1 - firstFrame) * CentisecondsPerFrame > maxSegmentCs)
            {
                Flush();
            }

            if (count == 0) firstFrame = token.Frame;
            lastFrame = token.Frame;
            text.Append(piece);
            count++;
            probSum += token.Probability;
            probMin = Math.Min(probMin, token.Probability);

            if (EndsSentence(piece) && (i + 1 == tokens.Count || StartsWord(tokens[i + 1].Text)))
            {
                Flush();
            }
        }

        Flush();
        return segments;
    }

    private static bool StartsWord(string rawPiece) =>
        rawPiece.Length > 0 && (rawPiece[0] == WordMarker || rawPiece[0] == ' ');

    private static bool EndsSentence(string piece)
    {
        string trimmed = piece.TrimEnd();
        return trimmed.Length > 0 && trimmed[^1] is '.' or '?' or '!' or '\u2026';
    }
}
