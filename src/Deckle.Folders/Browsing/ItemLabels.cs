using System.Collections.Immutable;

namespace Deckle.Folders;

public sealed record ItemLabels(IReadOnlyList<string> PropertyIds, Func<string, string, IReadOnlyList<string>> Of)
{
    public static readonly ItemLabels None = new([], (_, _) => []);
}

public sealed class LabelView
{
    private static readonly StringComparer Order = StringComparer.CurrentCultureIgnoreCase;

    private readonly ItemLabels _labels;
    private readonly List<(string PropertyId, ImmutableHashSet<string> Chosen)> _active = [];

    public LabelView(IEnumerable<string> paths, FolderViewOptions options, ItemLabels labels)
    {
        _labels = labels;
        string[] distinct = [.. paths.Distinct(StringComparer.OrdinalIgnoreCase)];
        var present = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        foreach (string id in labels.PropertyIds)
        {
            List<string> carried = [.. distinct.SelectMany(p => labels.Of(p, id)).Distinct(StringComparer.Ordinal)];
            carried.Sort(Order);
            if (carried.Count > 0) present[id] = carried;
        }
        Present = present;
        foreach ((string id, ImmutableHashSet<string> chosen) in options.RequiredLabels)
        {
            if (!present.TryGetValue(id, out IReadOnlyList<string>? here)) continue;
            ImmutableHashSet<string> effective = [.. chosen.Where(here.Contains)];
            if (effective.Count > 0) _active.Add((id, effective));
        }
    }

    public IReadOnlyDictionary<string, IReadOnlyList<string>> Present { get; }

    public bool Keeps(string path) =>
        _active.All(a => _labels.Of(path, a.PropertyId).Any(a.Chosen.Contains));

    public IReadOnlyList<string> LabelsOf(string path, string propertyId)
    {
        List<string> labels = [.. _labels.Of(path, propertyId)];
        labels.Sort(Order);
        return labels;
    }
}
