using System.IO;

namespace Deckle.Autocorrect;

public sealed record DomainPack(string Id, string DomainId, string Language)
{
    public string FileName => $"pack-{Id}.tsv.gz";

    public string ManifestFileName => $"pack-{Id}.manifest.json";

    public static IReadOnlyList<DomainPack> Shipped { get; } =
    [
        new DomainPack("fr-it", "computing", "fr"),
        new DomainPack("en-it", "computing", "en"),
    ];

    public static IReadOnlyList<DomainPack> InDomain(string domainId)
    {
        List<DomainPack>? packs = null;
        foreach (DomainPack pack in Shipped)
            if (string.Equals(pack.DomainId, domainId, StringComparison.Ordinal))
                (packs ??= new List<DomainPack>()).Add(pack);
        return packs ?? (IReadOnlyList<DomainPack>)Array.Empty<DomainPack>();
    }

    public FrequencyLexicon? TryLoad(string dataDir)
    {
        string path = Path.Combine(dataDir, FileName);
        return File.Exists(path) ? FrequencyLexicon.LoadTsvGz(path) : null;
    }
}
