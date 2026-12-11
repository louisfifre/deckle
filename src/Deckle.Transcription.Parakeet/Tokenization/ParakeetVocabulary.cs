using System.Globalization;

namespace Deckle.Transcription.Parakeet.Tokenization;

internal sealed class ParakeetVocabulary
{
    internal const char WordStartMarker = '▁';

    private const string BlankToken = "<blk>";

    private readonly string?[] _pieces;

    private ParakeetVocabulary(string?[] pieces, int blankId)
    {
        _pieces = pieces;
        BlankId = blankId;
    }

    public int BlankId { get; }

    public int Count => _pieces.Length;

    public static ParakeetVocabulary Load(string path) => Parse(File.ReadLines(path));

    public static ParakeetVocabulary Parse(IEnumerable<string> lines)
    {
        var entries = new List<(string Token, int Id)>();
        int lineNumber = 0;
        foreach (string raw in lines)
        {
            lineNumber++;
            string line = raw.TrimEnd('\r', '\n');
            if (line.Length == 0)
            {
                continue;
            }

            int separator = line.LastIndexOf(' ');
            if (separator <= 0
                || !int.TryParse(line.AsSpan(separator + 1), NumberStyles.None, CultureInfo.InvariantCulture, out int id))
            {
                throw new FormatException($"Vocabulary line {lineNumber} is not of the form \"token id\".");
            }

            entries.Add((line[..separator], id));
        }

        if (entries.Count == 0)
        {
            throw new FormatException("The vocabulary is empty.");
        }

        var pieces = new string?[entries.Max(e => e.Id) + 1];
        int blankId = -1;
        foreach ((string token, int id) in entries)
        {
            if (pieces[id] is not null)
            {
                throw new FormatException($"Vocabulary id {id} is defined twice.");
            }

            pieces[id] = token;
            if (token == BlankToken)
            {
                blankId = id;
            }
        }

        if (blankId < 0)
        {
            throw new FormatException($"The vocabulary has no {BlankToken} token.");
        }

        return new ParakeetVocabulary(pieces, blankId);
    }

    public bool IsSilent(int id)
    {
        if (id == BlankId)
        {
            return true;
        }

        string? piece = PieceOrNull(id);
        return piece is null || IsControlToken(piece);
    }

    public string TextOf(int id)
    {
        if (IsSilent(id))
        {
            return string.Empty;
        }

        return _pieces[id]!.Replace(WordStartMarker, ' ');
    }

    private string? PieceOrNull(int id) => (uint)id < (uint)_pieces.Length ? _pieces[id] : null;

    private static bool IsControlToken(string piece) =>
        piece.Length >= 3 && piece[0] == '<' && piece[^1] == '>';
}
