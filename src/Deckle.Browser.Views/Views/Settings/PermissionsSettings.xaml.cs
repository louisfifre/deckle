using CommunityToolkit.WinUI.Controls;
using Deckle.Browser;
using Deckle.Catalog;
using Deckle.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Browser.Views;

public sealed partial class PermissionsSettings : UserControl, ISettingsSection, IRefreshableSection
{
    private BrowserSettingsContext? _context;
    private readonly Dictionary<(PermissionKind Kind, string Site), Button> _removeButtons = [];
    private readonly Dictionary<PermissionKind, int> _counts = [];

    public PermissionsSettings()
    {
        InitializeComponent();
    }

    public string Title => Section.Title;

    void ISettingsSection.Bind(BrowserSettingsContext context)
    {
        _context = context;
        Rebuild();
    }

    void IRefreshableSection.Refresh() => Rebuild();

    private static string GlyphOf(PermissionKind kind) => kind switch
    {
        PermissionKind.Camera => Glyphs.Browser.Camera,
        PermissionKind.Microphone => Glyphs.Browser.Microphone,
        PermissionKind.Geolocation => Glyphs.Browser.Location,
        PermissionKind.Notifications => Glyphs.Browser.Notifications,
        PermissionKind.ClipboardRead => Glyphs.Browser.Clipboard,
        _ => Glyphs.Browser.SiteSettings,
    };

    private static string SiteOf(string origin) =>
        Uri.TryCreate(origin, UriKind.Absolute, out Uri? uri) && SiteName.Display(uri) is { Length: > 0 } name ? name : origin;

    private void Rebuild()
    {
        if (_context is null) return;
        Tiles.Children.Clear();
        _removeButtons.Clear();
        _counts.Clear();
        foreach (IGrouping<(PermissionKind Kind, string Scheme), StoredPermission> group in _context.Permissions.All().GroupBy(p => (p.Kind, p.Scheme)))
        {
            string kindName = string.Format(System.Globalization.CultureInfo.CurrentCulture, BrowserText.Get("Permission_Name_" + group.Key.Kind), group.Key.Scheme);
            int count = group.Count();
            _counts[group.Key.Kind] = _counts.GetValueOrDefault(group.Key.Kind) + count;
            var tile = new SettingsExpander
            {
                Header = kindName,
                Description = count == 1
                    ? BrowserText.Get("PermissionsSettings_CountOne")
                    : string.Format(System.Globalization.CultureInfo.CurrentCulture, BrowserText.Get("PermissionsSettings_CountMany"), count),
                HeaderIcon = new FontIcon { Glyph = GlyphOf(group.Key.Kind) },
            };
            AutomationProperties.SetName(tile, kindName);
            foreach (StoredPermission permission in group)
            {
                string site = SiteOf(permission.Origin);
                var card = new SettingsCard
                {
                    Header = site,
                    Description = BrowserText.Get(permission.Decision == PermissionDecision.Allow ? "Permission_Allowed" : "Permission_Blocked"),
                };
                var button = new Button { Content = BrowserText.Get("Permission_Remove") };
                AutomationProperties.SetName(button, string.Format(System.Globalization.CultureInfo.CurrentCulture, BrowserText.Get("PermissionsSettings_Remove_Format"), kindName, site));
                StoredPermission taken = permission;
                button.Click += (_, _) => Remove(taken);
                card.Content = button;
                _removeButtons.TryAdd((group.Key.Kind, site), button);
                tile.Items.Add(card);
            }
            Tiles.Children.Add(tile);
        }
        EmptyNote.Visibility = Tiles.Children.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Remove(StoredPermission permission)
    {
        if (_context is null) return;
        using var gesture = new GestureScope(BrowserGesture.PermissionRemove);
        _context.RemovePermission(permission);
        Rebuild();
    }

    internal IReadOnlyDictionary<PermissionKind, int> TilesForReview => _counts;

    internal bool ShowsSiteForReview(PermissionKind kind, string site) => _removeButtons.ContainsKey((kind, site));

    internal bool EmptyForReview => EmptyNote.Visibility == Visibility.Visible;

    internal bool RemoveForReview(PermissionKind kind, string site)
    {
        if (!_removeButtons.TryGetValue((kind, site), out Button? button)) return false;
        if (new ButtonAutomationPeer(button).GetPattern(PatternInterface.Invoke) is not IInvokeProvider invoke) return false;
        invoke.Invoke();
        return true;
    }
}
