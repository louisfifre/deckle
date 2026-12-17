using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Deckle.Catalog;
using Deckle.Shell.WindowChrome;

namespace Deckle.Mail.Hub;

public sealed partial class MailWindow
{
    private readonly HashSet<string> _folded = new(StringComparer.Ordinal);

    private readonly List<(NavigationViewItem Item, RailEntry Entry)> _railItems = [];

    // Never release NavigationView items taken out of MenuItems: it still notifies them, and after GC setting IsPaneOpen throws E_FAIL.
    private readonly Stack<NavigationViewItem> _spareItems = new();
    private readonly NavigationViewItemSeparator _mailboxSeparator = new();

    private bool _syncingSelection;
    private string _railShape = "";

    private void RebuildRail()
    {
        _syncingSelection = true;
        try { Nav.SelectedItem = null; }
        finally { _syncingSelection = false; }
        Nav.MenuItems.Clear();
        Nav.FooterMenuItems.Clear();
        foreach ((NavigationViewItem item, _) in _railItems)
        {
            item.MenuItems.Clear();
            _spareItems.Push(item);
        }
        _railItems.Clear();

        IReadOnlyList<RailEntry> entries = MailRail.Build(Session, id => !_folded.Contains(id));
        _railShape = MailRail.Shape(entries);
        bool separated = false;
        foreach (RailEntry entry in entries)
        {
            if (entry.Kind == RailEntryKind.Settings)
            {
                Nav.FooterMenuItems.Add(BuildItem(entry));
                continue;
            }
            if (entry.MailboxId is not null && !separated)
            {
                Nav.MenuItems.Add(_mailboxSeparator);
                separated = true;
            }
            Nav.MenuItems.Add(BuildItem(entry));
        }

        FitPaneToLabels();
        if (_history.Current is { } current) SyncRailSelection(current);
    }

    private void RefreshRailCounts()
    {
        IReadOnlyList<RailEntry> fresh = MailRail.Build(Session, id => !_folded.Contains(id));
        var byKey = new Dictionary<string, RailEntry>(StringComparer.Ordinal);
        void Index(IEnumerable<RailEntry> list)
        {
            foreach (RailEntry e in list)
            {
                byKey[Key(e)] = e;
                Index(e.Children);
            }
        }
        Index(fresh);

        for (int i = 0; i < _railItems.Count; i++)
        {
            (NavigationViewItem item, RailEntry old) = _railItems[i];
            if (!byKey.TryGetValue(Key(old), out RailEntry? entry)) continue;
            _railItems[i] = (item, entry);
            ApplyBadge(item, entry);
        }
    }

    private static string Key(RailEntry e) => $"{e.Kind}|{e.MailboxId}|{e.AliasId}";

    private NavigationViewItem BuildItem(RailEntry entry)
    {
        NavigationViewItem item = _spareItems.Count > 0 ? _spareItems.Pop() : new NavigationViewItem();
        item.Content = LabelOf(entry);
        item.Tag = entry;
        item.Icon = entry.Kind switch
        {
            RailEntryKind.Triage => new FontIcon { Glyph = Glyphs.Home },
            RailEntryKind.Activity => new FontIcon { Glyph = Glyphs.Mail.Activity },
            RailEntryKind.Settings => new FontIcon { Glyph = Glyphs.Settings },
            RailEntryKind.Group or RailEntryKind.Mailbox => MailboxMark(LabelOf(entry)),
            _ => null,
        };

        bool group = entry.Kind == RailEntryKind.Group;
        item.SelectsOnInvoked = !group;
        item.IsExpanded = group && !_folded.Contains(entry.MailboxId!);
        if (group)
            foreach (RailEntry child in entry.Children)
                item.MenuItems.Add(BuildItem(child));

        ApplyBadge(item, entry);
        _railItems.Add((item, entry));
        return item;
    }

    private static string LabelOf(RailEntry entry) => entry.Kind switch
    {
        RailEntryKind.Triage => MailText.Get("Nav_Triage"),
        RailEntryKind.Activity => MailText.Get("Nav_Activity"),
        RailEntryKind.Settings => MailText.Get("Nav_Settings"),
        RailEntryKind.Inbox => MailText.Get("Nav_Inbox"),
        _ => entry.Label ?? "",
    };

    private static FontIcon MailboxMark(string label) => new()
    {
        Glyph = MailNames.Initial(label),
        FontFamily = (FontFamily)Application.Current.Resources["ContentControlThemeFontFamily"],
        FontSize = 16,
    };

    private void ApplyBadge(NavigationViewItem item, RailEntry entry)
    {
        string label = LabelOf(entry);
        if (entry.CannotConnect)
        {
            item.InfoBadge = entry.Count is { } failingCount
                ? new InfoBadge { Value = failingCount, Style = ThemeStyle("CautionValueInfoBadgeStyle") }
                : new InfoBadge { Style = ThemeStyle("CautionDotInfoBadgeStyle") };
            AutomationProperties.SetName(item, MailText.Format("Nav_CannotConnect_Format", label));
            ToolTipService.SetToolTip(item, MailText.Format("Nav_CannotConnect_Format", label));
            return;
        }

        item.InfoBadge = entry.Count is { } count ? new InfoBadge { Value = count } : null;
        AutomationProperties.SetName(item, entry.Count is { } n ? MailText.Format("Nav_Waiting_Format", label, n) : label);
        ToolTipService.SetToolTip(item, entry.MailboxId is null ? null : label);
    }

    private static Style? ThemeStyle(string key)
        => Application.Current.Resources.TryGetValue(key, out object? style) ? style as Style : null;

    private void OnNavExpanding(NavigationView sender, NavigationViewItemExpandingEventArgs args)
    {
        if (args.ExpandingItemContainer?.Tag is RailEntry { MailboxId: { } id })
        {
            _folded.Remove(id);
            RefreshRailCounts();
        }
    }

    private void OnNavCollapsed(NavigationView sender, NavigationViewItemCollapsedEventArgs args)
    {
        if (args.CollapsedItemContainer?.Tag is RailEntry { MailboxId: { } id })
        {
            _folded.Add(id);
            RefreshRailCounts();
        }
    }

    private void SyncRailSelection(MailDestination destination)
    {
        MailDestination? target = destination.Page switch
        {
            MailPage.Subject => null,
            MailPage.MailboxSettings or MailPage.AddMailbox => MailDestination.Settings,
            MailPage.Activity => MailDestination.Activity(),
            _ => destination,
        };
        if (target is null) return;

        foreach ((NavigationViewItem item, RailEntry entry) in _railItems)
        {
            if (entry.Destination is { } d && SameRailPlace(d, target))
            {
                _syncingSelection = true;
                try { Nav.SelectedItem = item; }
                finally { _syncingSelection = false; }
                return;
            }
        }
    }

    private static bool SameRailPlace(MailDestination a, MailDestination b)
        => a.Page == b.Page && a.MailboxId == b.MailboxId && a.AliasId == b.AliasId;

    private const double BadgeColumn = 24;

    private void FitPaneToLabels() => NavigationPane.FitToLabels(
        Nav, item => item.Tag is RailEntry { MailboxId: not null } ? BadgeColumn : 0);
}
