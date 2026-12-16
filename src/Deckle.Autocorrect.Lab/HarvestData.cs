namespace Deckle.Autocorrect.Lab;

public sealed class HarvestData
{
    public List<HarvestedEdit> Edits { get; set; } = new();
    public List<HarvestedWord> UnknownWords { get; set; } = new();

    public void RecordEdit(string original, string replacement, DateTimeOffset now)
    {
        var entry = Edits.FirstOrDefault(e =>
            string.Equals(e.Original, original, StringComparison.Ordinal) &&
            string.Equals(e.Replacement, replacement, StringComparison.Ordinal));

        if (entry is null)
        {
            Edits.Add(new HarvestedEdit
            {
                Original = original,
                Replacement = replacement,
                Count = 1,
                FirstSeenUtc = now,
                LastSeenUtc = now,
            });
            return;
        }

        entry.Count++;
        entry.LastSeenUtc = now;
    }

    public void RecordUnknownWord(string word, DateTimeOffset now)
    {
        var entry = UnknownWords.FirstOrDefault(w =>
            string.Equals(w.Word, word, StringComparison.Ordinal));

        if (entry is null)
        {
            UnknownWords.Add(new HarvestedWord
            {
                Word = word,
                Count = 1,
                FirstSeenUtc = now,
                LastSeenUtc = now,
            });
            return;
        }

        entry.Count++;
        entry.LastSeenUtc = now;
    }
}

public sealed class HarvestedEdit
{
    public string Original { get; set; } = string.Empty;
    public string Replacement { get; set; } = string.Empty;
    public int Count { get; set; }
    public DateTimeOffset FirstSeenUtc { get; set; }
    public DateTimeOffset LastSeenUtc { get; set; }
}

public sealed class HarvestedWord
{
    public string Word { get; set; } = string.Empty;
    public int Count { get; set; }
    public DateTimeOffset FirstSeenUtc { get; set; }
    public DateTimeOffset LastSeenUtc { get; set; }
}
