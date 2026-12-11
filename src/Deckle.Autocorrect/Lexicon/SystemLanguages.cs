using System.Globalization;
using Deckle.Diagnostics;

namespace Deckle.Autocorrect;

public static class SystemLanguages
{
    private static readonly Lazy<IReadOnlySet<string>> _current = new(Detect);

    public static IReadOnlySet<string> Current => _current.Value;

    private static IReadOnlySet<string> Detect()
    {
        var languages = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        Exception? failure = null;
        try
        {
            foreach (string tag in Windows.System.UserProfile.GlobalizationPreferences.Languages)
                Add(languages, tag);
        }
        catch (Exception ex)
        {
            languages.Clear();
            failure = ex;
        }

        if (languages.Count == 0)
        {
            Add(languages, CultureInfo.CurrentUICulture.Name);
            Add(languages, CultureInfo.InstalledUICulture.Name);
        }

        if (failure is not null)
            DeckleAutocorrectSource.Log.SystemLanguagesFallback(
                string.Join(',', languages.Order(StringComparer.OrdinalIgnoreCase)),
                ExceptionTypeName.Of(failure),
                failure.Message);
        return languages;
    }

    private static void Add(HashSet<string> languages, string? tag)
    {
        if (string.IsNullOrWhiteSpace(tag)) return;
        int dash = tag.IndexOf('-');
        string primary = dash < 0 ? tag : tag[..dash];
        if (primary.Length > 0) languages.Add(primary);
    }
}
