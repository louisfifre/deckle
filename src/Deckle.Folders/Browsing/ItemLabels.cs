using System.Collections.Immutable;

namespace Deckle.Folders;

// Where the bar's label filter and label grouping read an item's labels
// (spec, "Giving labels and properties" 4): the Labels properties it may
// filter or group by, and the labels an item path carries under one of them.
// Tools build it from the properties store; a tool with no labels passes None.
public sealed record ItemLabels(IReadOnlyList<string> PropertyIds, Func<string, string, IReadOnlyList<string>> Of)
{
    public static readonly ItemLabels None = new([], (_, _) => []);
}

// What the bar's label choices do to one view's items. The labels offered are
// those the items carry, per property, in alphabetical order. A filter keeps
// an item that carries at least one of the labels ticked under a property
// (OR) and does so for every property with a tick (AND). A tick on a label no
// item of the view carries is ignored, so a choice made in one folder never
// empties another where its label is unknown.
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

    // The labels the items carry, per Labels property that has some.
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
