namespace Deckle.Autocorrect;

public static class DomainActivation
{
    public static bool IsActive(
        AutocorrectSettings settings, DomainPack pack, IReadOnlySet<string> systemLanguages)
        => settings.DomainPacks.TryGetValue(pack.Id, out bool stored)
            ? stored
            : systemLanguages.Contains(pack.Language);

    public static IReadOnlyList<DomainPack> ActiveIn(
        AutocorrectSettings settings, IReadOnlySet<string> systemLanguages)
    {
        List<DomainPack>? active = null;
        foreach (DomainPack pack in DomainPack.Shipped)
            if (IsActive(settings, pack, systemLanguages))
                (active ??= new List<DomainPack>()).Add(pack);
        return active ?? (IReadOnlyList<DomainPack>)Array.Empty<DomainPack>();
    }

    public static string EffectiveLexiconKey(
        AutocorrectSettings settings, IReadOnlySet<string> systemLanguages)
    {
        var packs = ActiveIn(settings, systemLanguages)
            .Select(pack => pack.Id)
            .OrderBy(id => id, StringComparer.Ordinal);
        var exclusions = settings.ExcludedWords.OrderBy(word => word, StringComparer.Ordinal);
        return $"packs:{string.Join(',', packs)}|excluded:{string.Join(',', exclusions)}";
    }
}
