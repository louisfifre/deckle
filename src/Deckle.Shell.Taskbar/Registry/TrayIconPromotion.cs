namespace Deckle.Shell.Taskbar;

public sealed record TrayIconRestoreStep(string Subkey, uint? Value);

public static class TrayIconPromotion
{
    public const string ValueName = "IsPromoted";

    public const uint Promoted = 1;

    public static IReadOnlyList<string> SubkeysToPromote(IReadOnlyDictionary<string, uint?> current) =>
        current
            .Where(pair => pair.Value != Promoted)
            .Select(pair => pair.Key)
            .OrderBy(subkey => subkey, StringComparer.OrdinalIgnoreCase)
            .ToArray();

    public static IReadOnlyList<TrayIconRestoreStep> PlanRestore(
        IReadOnlyDictionary<string, uint?> snapshot,
        IReadOnlyDictionary<string, uint?> current)
    {
        var known = new Dictionary<string, uint?>(snapshot, StringComparer.OrdinalIgnoreCase);
        var steps = new List<TrayIconRestoreStep>();
        foreach ((string subkey, uint? value) in current.OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase))
        {
            uint? target = known.TryGetValue(subkey, out uint? prior) ? prior : null;
            if (value != target) steps.Add(new TrayIconRestoreStep(subkey, target));
        }
        return steps;
    }
}
