using System.Text.RegularExpressions;

namespace Deckle.Mail.Sorting.Extraction;

/// <summary>
/// Hides what identifies the owner before the text of a mail goes to a model.
/// Why (spec Need 15 and Rule 6): nothing that identifies the owner leaves the
/// machine with the text of a mail. A tag such as [OWNER_EMAIL] keeps the
/// sentence readable for the model; the values never leave, and come back
/// through <see cref="Unmask"/> in what is shown.
/// </summary>
public sealed class Masker
{
    // Two letters, two digits, then groups of four and a short last group: the
    // shape of an IBAN, whoever owns it. Upper case only: an IBAN is written so.
    private static readonly Regex Iban = new(
        @"\b[A-Z]{2}\d{2}(?:[  ]?[A-Z0-9]{4}){2,7}(?:[  ]?[A-Z0-9]{1,3})?\b",
        RegexOptions.CultureInvariant);

    private readonly List<(string Tag, Regex Pattern)> _patterns = [];
    private readonly Dictionary<string, string> _values = new(StringComparer.Ordinal);

    public Masker(IEnumerable<(string Tag, string Value)> owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        var entries = owner.Where(entry => !string.IsNullOrWhiteSpace(entry.Value)).ToList();

        // The first name alone identifies the owner ("Bonjour Camille,"), and the
        // family name alone identifies the owner and their family ("Madame Martin",
        // "Lucie Martin"). A full name, given first name first, also gives its first
        // word and the rest (a particle included: "de la Fontaine") under tags of
        // their own, so that Unmask brings each back alone.
        entries.AddRange(entries
            .Where(entry => IsFullName(entry.Tag))
            .Select(entry => (Words: entry.Value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries), entry.Tag))
            .Where(name => name.Words.Length > 1)
            .SelectMany(name => new[]
            {
                (PartTag(name.Tag, "FIRST_NAME"), name.Words[0]),
                (PartTag(name.Tag, "FAMILY_NAME"), string.Join(' ', name.Words[1..])),
            })
            .ToList());

        // The first value given for a tag is the one Unmask brings back.
        foreach (var (tag, value) in entries)
        {
            _values.TryAdd(tag, value.Trim());
        }

        // Longest first: the address "camille.martin@example.org" must go as one
        // piece before the name inside it is looked at.
        foreach (var (tag, value) in entries.OrderByDescending(entry => entry.Value.Length))
        {
            foreach (var pattern in PatternsOf(tag, value.Trim()))
            {
                _patterns.Add((tag, pattern));
            }
        }
    }

    public string Mask(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        foreach (var (tag, pattern) in _patterns)
        {
            text = pattern.Replace(text, "[" + tag + "]");
        }

        return Iban.Replace(text, "[IBAN]");
    }

    /// <summary>Puts the owner's values back for their tags.</summary>
    public string Unmask(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        foreach (var (tag, value) in _values)
        {
            text = text.Replace("[" + tag + "]", value, StringComparison.Ordinal);
        }

        return text;
    }

    private static IEnumerable<Regex> PatternsOf(string tag, string value)
    {
        const RegexOptions options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
        if (tag.Contains("PHONE", StringComparison.OrdinalIgnoreCase) && PhonePattern(value) is { } phone)
        {
            yield return new Regex(phone, options);
            yield break;
        }

        // Spaces match any run of white space, so a value cut across two lines still goes.
        var words = value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        yield return new Regex(Edge(string.Join(@"\s+", words.Select(Regex.Escape))), options);

        // A name is written both ways: "Martin Camille" as well as "Camille Martin".
        if (IsFullName(tag) && words.Length > 1)
        {
            yield return new Regex(Edge(string.Join(@"\s+", words.Reverse().Select(Regex.Escape))), options);
        }
    }

    private static bool IsFullName(string tag) =>
        tag.Contains("NAME", StringComparison.OrdinalIgnoreCase)
        && !tag.Contains("FIRST_NAME", StringComparison.OrdinalIgnoreCase)
        && !tag.Contains("FAMILY_NAME", StringComparison.OrdinalIgnoreCase);

    // OWNER_NAME gives OWNER_FIRST_NAME and OWNER_FAMILY_NAME.
    private static string PartTag(string fullNameTag, string part) =>
        fullNameTag.Replace("NAME", part, StringComparison.OrdinalIgnoreCase);

    // A letter or digit glued to the value means a longer word: leave that one alone.
    private static string Edge(string pattern) => @"(?<![\p{L}\p{N}])" + pattern + @"(?![\p{L}\p{N}])";

    private static string? PhonePattern(string value)
    {
        var digits = new string(value.Where(char.IsAsciiDigit).ToArray());
        if (digits.StartsWith("0033", StringComparison.Ordinal))
        {
            digits = "0" + digits[4..];
        }
        else if (digits.StartsWith("33", StringComparison.Ordinal) && value.TrimStart().StartsWith('+'))
        {
            digits = "0" + digits[2..];
        }

        if (digits.Length < 6)
        {
            return null;
        }

        const string Sep = @"[\s.\-]?";
        var national = digits.StartsWith('0') ? digits[1..] : digits;
        var rest = string.Join(Sep, national.Select(c => c.ToString()));
        // The leading 0 may be written +33 (with or without the 0 in brackets) or 0033.
        var lead = digits.StartsWith('0') ? @"(?:\+33" + Sep + @"(?:\(0\))?|0033" + Sep + @"|0)" : "";
        return @"(?<![\d+])" + lead + rest + @"(?!\d)";
    }
}
