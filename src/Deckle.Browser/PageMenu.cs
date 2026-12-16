namespace Deckle.Browser;

public enum PageMenuCommand
{
    OpenLinkInNewTab,
    CopyLink,
    Cut,
    Copy,
    Paste,
    SelectAll,
    CopyImage,
    SaveImage,

    Back,
    Reload,
    SavePage,
    Print,

    LoopVideo,
    ShowVideoControls,
    SaveVideoFrame,
    CopyVideoFrame,
    PictureInPicture,
}

public readonly record struct PageMenuEntry(PageMenuCommand? Command, bool Enabled = true)
{
    public static PageMenuEntry Separator => new(null);

    public bool IsSeparator => Command is null;
}

public readonly record struct PageMenuTarget(
    bool Link = false, bool Selection = false, bool Editable = false, bool Image = false, bool Video = false,
    bool CanGoBack = false);

public static class PageMenu
{
    public static IReadOnlyList<PageMenuEntry> For(PageMenuTarget target)
    {
        List<PageMenuEntry> entries = [];

        if (target.Link)
        {
            entries.Add(new(PageMenuCommand.OpenLinkInNewTab));
            entries.Add(new(PageMenuCommand.CopyLink));
        }
        if (target.Image)
        {
            entries.Add(new(PageMenuCommand.CopyImage));
            entries.Add(new(PageMenuCommand.SaveImage));
        }
        if (target.Editable)
        {
            entries.Add(new(PageMenuCommand.Cut));
            entries.Add(new(PageMenuCommand.Copy));
            entries.Add(new(PageMenuCommand.Paste));
            entries.Add(new(PageMenuCommand.SelectAll));
        }
        else if (target.Selection)
        {
            entries.Add(new(PageMenuCommand.Copy));
        }
        if (entries.Count > 0) entries.Add(PageMenuEntry.Separator);

        entries.Add(new(PageMenuCommand.Back, target.CanGoBack));
        entries.Add(new(PageMenuCommand.Reload));
        entries.Add(PageMenuEntry.Separator);
        entries.Add(new(PageMenuCommand.SavePage));
        entries.Add(new(PageMenuCommand.Print));

        if (target.Video)
        {
            entries.Add(PageMenuEntry.Separator);
            entries.Add(new(PageMenuCommand.LoopVideo));
            entries.Add(new(PageMenuCommand.ShowVideoControls));
            entries.Add(new(PageMenuCommand.SaveVideoFrame));
            entries.Add(new(PageMenuCommand.CopyVideoFrame));
            entries.Add(new(PageMenuCommand.PictureInPicture));
        }
        return entries;
    }

    public static IReadOnlyList<string> EngineNames(PageMenuCommand command) => command switch
    {
        PageMenuCommand.OpenLinkInNewTab => ["openLinkInNewWindow", "openLinkInNewTab"],
        PageMenuCommand.CopyLink => ["copyLinkLocation", "copyLinkAddress", "copyLink"],
        PageMenuCommand.Cut => ["cut"],
        PageMenuCommand.Copy => ["copy"],
        PageMenuCommand.Paste => ["paste"],
        PageMenuCommand.SelectAll => ["selectAll"],
        PageMenuCommand.CopyImage => ["copyImage"],
        PageMenuCommand.SaveImage => ["saveImageAs"],
        _ => [],
    };

    public static bool IsEngine(PageMenuCommand command) => command <= PageMenuCommand.SaveImage;

    public static ShortcutCommand? ShortcutOf(PageMenuCommand command) => command switch
    {
        PageMenuCommand.Back => ShortcutCommand.Back,
        PageMenuCommand.Reload => ShortcutCommand.Reload,
        PageMenuCommand.SavePage => ShortcutCommand.SavePage,
        PageMenuCommand.Print => ShortcutCommand.Print,
        _ => null,
    };

    public static string ShortcutText(PageMenuCommand command)
    {
        if (ShortcutOf(command) is not { } shortcut) return "";
        List<KeyGesture> gestures = [.. Shortcuts.All.Where(s => s.Command == shortcut).Select(s => s.Gesture)];
        return (gestures.FirstOrDefault(g => g.Ctrl || g.Alt) is { Key: not null } modified ? modified
            : gestures.FirstOrDefault()).ToString();
    }

    public static IReadOnlyList<PageMenuEntry> Tidy(IEnumerable<PageMenuEntry> entries)
    {
        List<PageMenuEntry> kept = [];
        foreach (PageMenuEntry entry in entries)
        {
            if (entry.IsSeparator && (kept.Count == 0 || kept[^1].IsSeparator)) continue;
            kept.Add(entry);
        }
        if (kept.Count > 0 && kept[^1].IsSeparator) kept.RemoveAt(kept.Count - 1);
        return kept;
    }
}
