namespace Deckle.Hosting.SelfCheck;

public sealed record SelfCheckWindows(
    IReadOnlyList<string> Windows, IReadOnlyList<string> WithViews, IReadOnlyList<string>? OnDemand = null)
{
    public IReadOnlyList<string> OnDemand { get; init; } = OnDemand ?? [];
}

public sealed record SelfCheckTarget(string Window, string? View)
{
    public const string Flag = "--only";

    public string Name => View is null ? Window : $"{Window}/{View}";

    public static string? ReadArgument(string[] args)
    {
        int flag = Array.IndexOf(args, Flag);
        if (flag < 0) return null;
        return flag + 1 < args.Length ? args[flag + 1] : "";
    }

    public static SelfCheckTarget? Parse(string text, SelfCheckWindows catalog, out string reason)
    {
        reason = "";
        string[] parts = text.Trim().ToLowerInvariant().Split('/');
        string window = parts[0];
        if (parts.Length > 2 || !(catalog.Windows.Contains(window) || catalog.OnDemand.Contains(window)))
        {
            reason = $"'{text}' names no window of the self-check. A target is one of "
                + $"{string.Join(", ", catalog.Windows.Concat(catalog.OnDemand))}, or <window>/<view> in {string.Join(", ", catalog.WithViews)}.";
            return null;
        }
        if (parts.Length == 1) return new SelfCheckTarget(window, null);

        if (!catalog.WithViews.Contains(window) || parts[1].Length == 0)
        {
            reason = $"'{text}' names no view. A view is <window>/<view> in {string.Join(", ", catalog.WithViews)}; "
                + $"{window} alone is walked whole.";
            return null;
        }
        return new SelfCheckTarget(window, parts[1]);
    }
}

public sealed class SelfCheckWalkGate(string? view)
{
    public List<string> Offered { get; } = [];

    public bool Reached { get; private set; }

    public bool Done => view is not null && Reached;

    public bool Photographs(string state)
    {
        Offered.Add(state);
        if (view is null) return true;
        if (state != view) return false;
        Reached = true;
        return true;
    }

    public void ThrowIfDone()
    {
        if (Done) throw new OperationCanceledException("The self-check's target has its picture.");
    }
}
