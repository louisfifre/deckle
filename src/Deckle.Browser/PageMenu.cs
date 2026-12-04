namespace Deckle.Browser;

/// <summary>What an entry of the page's right-click menu does.</summary>
public enum PageMenuCommand
{
    // The engine's own, for the target that was clicked: the window answers by the engine's item.
    OpenLinkInNewTab,
    CopyLink,
    Cut,
    Copy,
    Paste,
    SelectAll,
    CopyImage,
    SaveImage,

    // The browser's own, which run the paths of its buttons and shortcuts.
    Back,
    Reload,
    SavePage,
    Print,

    // A video's: the window's own, run on the video the click reached.
    LoopVideo,
    ShowVideoControls,
    SaveVideoFrame,
    CopyVideoFrame,
    PictureInPicture,
}

/// <summary>One line of the menu: a command, or a separator when <see cref="Command"/> is null.</summary>
public readonly record struct PageMenuEntry(PageMenuCommand? Command, bool Enabled = true)
{
    public static PageMenuEntry Separator => new(null);

    public bool IsSeparator => Command is null;
}

/// <summary>What was right-clicked in the page, as the engine reports its target.</summary>
public readonly record struct PageMenuTarget(
    bool Link = false, bool Selection = false, bool Editable = false, bool Image = false, bool Video = false,
    bool CanGoBack = false);

// The browser's own right-click menu as data (spec: "Watching a video" and
// "Keeping history, bookmarks and downloads"). From what was clicked, the rule
// gives the ordered entries; the window draws them and answers each.
//
//   page:           Back, Reload, —, Save page as, Print
//   link, selection, editable field, image: the engine's entries for that
//                   target first, —, then the page's
//   video:          the page's, —, then the video's (Loop, Show controls,
//                   Save video frame, Copy video frame, Picture in picture)
//
// "Open link in new window" is never offered: the link opens in a new tab
// (spec rule 12). The engine does the work of its entries (the window sets the
// engine item's id as the answer); the names below are the engine's own
// CoreWebView2ContextMenuItem.Name, the English label in lower camel case.
public static class PageMenu
{
    /// <summary>The entries of the menu for a target, in order.</summary>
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
        // An editable field has the whole set, with or without a selection (the engine
        // disables what does not apply); other text offers Copy once selected.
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

    /// <summary>The names the engine gives its own item for a command (several, as the engine's wording is its
    /// own and may differ between versions); empty for a command that is not the engine's.</summary>
    public static IReadOnlyList<string> EngineNames(PageMenuCommand command) => command switch
    {
        // The engine's item opens a window; the window's handler of the request makes it a tab.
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

    /// <summary>Whether the engine does the command.</summary>
    public static bool IsEngine(PageMenuCommand command) => command <= PageMenuCommand.SaveImage;

    /// <summary>The shortcut the entry states on its right, when the browser has one for it.</summary>
    public static ShortcutCommand? ShortcutOf(PageMenuCommand command) => command switch
    {
        PageMenuCommand.Back => ShortcutCommand.Back,
        PageMenuCommand.Reload => ShortcutCommand.Reload,
        PageMenuCommand.SavePage => ShortcutCommand.SavePage,
        PageMenuCommand.Print => ShortcutCommand.Print,
        _ => null,
    };

    /// <summary>The shortcut text an entry shows on its right, read from the table so the menu never states a
    /// shortcut that does not work: the gesture with Ctrl or Alt when the command has several (F5 and Ctrl+R,
    /// Ctrl+R shows). Empty when the entry has no shortcut.</summary>
    public static string ShortcutText(PageMenuCommand command)
    {
        if (ShortcutOf(command) is not { } shortcut) return "";
        List<KeyGesture> gestures = [.. Shortcuts.All.Where(s => s.Command == shortcut).Select(s => s.Gesture)];
        return (gestures.FirstOrDefault(g => g.Ctrl || g.Alt) is { Key: not null } modified ? modified
            : gestures.FirstOrDefault()).ToString();
    }

    /// <summary>The entries without the lines the window could not draw (the engine did not offer its item): no
    /// separator leads, ends or follows another.</summary>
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
