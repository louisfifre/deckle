namespace Deckle.Autocorrect;

public sealed class PersonalDictionaryData
{
    public List<WordEntry> Words { get; set; } = new();
    public List<SuppressionEntry> Suppressions { get; set; } = new();
}

public enum PersonalWordCategory
{
    Other,
    Anglicism,
    ProperNoun,
}

public sealed class WordEntry
{
    public string Word { get; set; } = string.Empty;
    public PersonalWordCategory Category { get; set; } = PersonalWordCategory.Other;
    public int CleanOccurrences { get; set; }
    public Dictionary<string, int> CleanDays { get; set; } = new(StringComparer.Ordinal);
    public int DirtyOccurrences { get; set; }
    public DateTimeOffset FirstSeenUtc { get; set; }
    public DateTimeOffset LastSeenUtc { get; set; }
}

public sealed class SuppressionEntry
{
    public string Original { get; set; } = string.Empty;
    public string Replacement { get; set; } = string.Empty;
    public DateTimeOffset CreatedUtc { get; set; }
}
