using System.Globalization;

namespace Deckle.Folders;

public static class EntryFormat
{
    private const char NoBreakSpace = ' ';
    private const double Kilo = 1024;

    public static string Size(long bytes, CultureInfo culture)
    {
        if (bytes <= 0) return $"0{NoBreakSpace}{Unit("Ko", culture)}";
        double kb = bytes / Kilo;
        if (kb < Kilo) return $"{Math.Ceiling(kb).ToString("0", culture)}{NoBreakSpace}{Unit("Ko", culture)}";
        double mb = kb / Kilo;
        if (mb < Kilo) return $"{mb.ToString("0.#", culture)}{NoBreakSpace}{Unit("Mo", culture)}";
        double gb = mb / Kilo;
        if (gb < Kilo) return $"{gb.ToString("0.#", culture)}{NoBreakSpace}{Unit("Go", culture)}";
        return $"{(gb / Kilo).ToString("0.#", culture)}{NoBreakSpace}{Unit("To", culture)}";
    }

    public static string NameShown(string name, bool isFolder, bool hideExtension)
    {
        if (!hideExtension || isFolder) return name;
        string bare = Path.GetFileNameWithoutExtension(name);
        return bare.Length == 0 ? name : bare;
    }

    public static string Date(DateTime local, CultureInfo culture) =>
        local.ToString(culture.DateTimeFormat.ShortDatePattern, culture);

    public static string? TypeExtension(string name)
    {
        string extension = Path.GetExtension(name).TrimStart('.');
        return extension.Length == 0 ? null : extension.ToUpperInvariant();
    }

    public static string Summary(string type, long? bytes, DateTime modified, string separator, CultureInfo culture)
    {
        string date = Date(modified, culture);
        return bytes is long size
            ? string.Join(separator, type, Size(size, culture), date)
            : string.Join(separator, type, date);
    }

    public static string Count(int count, string oneFormat, string manyFormat, CultureInfo culture)
    {
        bool singular = culture.TwoLetterISOLanguageName == "fr" ? count is 0 or 1 : count == 1;
        return string.Format(culture, singular ? oneFormat : manyFormat, count.ToString("N0", culture));
    }

    private static string Unit(string french, CultureInfo culture) =>
        culture.TwoLetterISOLanguageName == "fr" ? french : french.Replace('o', 'B');
}
