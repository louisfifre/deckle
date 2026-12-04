using CommunityToolkit.WinUI.Controls;
using Deckle.Browser;
using Deckle.Catalog;
using Deckle.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.System;

namespace Deckle.Browser.Views;

public sealed partial class AppsSettings : UserControl, ISettingsSection, IRefreshableSection
{
    private sealed class Tile(InstalledApp app, SettingsExpander expander, SettingsCard nameCard, TextBox nameBox, Button open, SettingsCard removeCard, Button remove)
    {
        public InstalledApp App { get; set; } = app;
        public SettingsExpander Expander { get; } = expander;
        public SettingsCard NameCard { get; } = nameCard;
        public TextBox NameBox { get; } = nameBox;
        public Button Open { get; } = open;
        public SettingsCard RemoveCard { get; } = removeCard;
        public Button Remove { get; } = remove;
    }

    private readonly List<Tile> _tiles = [];

    public AppsSettings()
    {
        InitializeComponent();
    }

    public string Title => Section.Title;

    void ISettingsSection.Bind(BrowserSettingsContext context) => Rebuild();

    void IRefreshableSection.Refresh() => Rebuild();

    private static string DomainOf(Uri address) => SiteName.Display(address) is { Length: > 0 } name ? name : address.IdnHost;

    private static IconElement IconOf(Uri address)
    {
        string path = BrowserWindow.IconPathOf(address);
        return File.Exists(path)
            ? new ImageIcon { Source = new BitmapImage(new Uri(path)) }
            : new FontIcon { Glyph = Glyphs.Browser.Globe };
    }

    private void Rebuild()
    {
        Tiles.Children.Clear();
        _tiles.Clear();
        IReadOnlyList<InstalledApp> apps = Environment.ProcessPath is { } exe
            ? InstalledApps.Read(BrowserWindow.ProgramsFolder, exe, WebAppShell.ReadShortcut)
            : [];
        foreach (InstalledApp app in apps) Tiles.Children.Add(MakeTile(app));
        EmptyNote.Visibility = _tiles.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private SettingsExpander MakeTile(InstalledApp app)
    {
        var nameBox = new TextBox { Text = app.Name, MinWidth = 240 };
        AutomationProperties.SetName(nameBox, BrowserText.Get("AppsSettings_Name"));
        var nameCard = new SettingsCard { Header = BrowserText.Get("AppsSettings_Name"), Content = nameBox };
        var open = new Button { Content = BrowserText.Get("AppsSettings_Open") };
        AutomationProperties.SetName(open, string.Format(System.Globalization.CultureInfo.CurrentCulture, BrowserText.Get("AppsSettings_Open_Format"), app.Name));
        var openCard = new SettingsCard { Header = BrowserText.Get("AppsSettings_Open"), Content = open };
        var remove = new Button { Content = BrowserText.Get("AppsSettings_Remove") };
        AutomationProperties.SetName(remove, string.Format(System.Globalization.CultureInfo.CurrentCulture, BrowserText.Get("AppsSettings_Remove_Format"), app.Name));
        var removeCard = new SettingsCard { Header = BrowserText.Get("AppsSettings_Remove"), Content = remove };
        var expander = new SettingsExpander
        {
            Header = app.Name,
            Description = DomainOf(app.Address),
            HeaderIcon = IconOf(app.Address),
        };
        AutomationProperties.SetName(expander, app.Name);
        expander.Items.Add(nameCard);
        expander.Items.Add(openCard);
        expander.Items.Add(removeCard);

        var tile = new Tile(app, expander, nameCard, nameBox, open, removeCard, remove);
        nameBox.KeyDown += (_, e) =>
        {
            if (e.Key == VirtualKey.Enter) Rename(tile, nameBox.Text);
        };
        nameBox.LostFocus += (_, _) => Rename(tile, nameBox.Text);
        open.Click += (_, _) => Open(tile);
        remove.Click += (_, _) => _ = ConfirmRemoveAsync(tile);
        _tiles.Add(tile);
        return expander;
    }

    private bool Rename(Tile tile, string typed)
    {
        InstalledApp app = tile.App;
        if (string.Equals(typed.Trim(), app.Name, StringComparison.Ordinal))
        {
            tile.NameCard.Description = string.Empty;
            return true;
        }
        string? name = WebApps.ValidShortcutName(typed);
        if (name is null) return Refuse(tile, "AppsSettings_NameRefused");

        string target = Path.Combine(Path.GetDirectoryName(app.LinkPath)!, name + ".lnk");
        if (string.Equals(target, app.LinkPath, StringComparison.Ordinal))
        {
            tile.NameBox.Text = app.Name;
            tile.NameCard.Description = string.Empty;
            return true;
        }
        bool sameFile = string.Equals(target, app.LinkPath, StringComparison.OrdinalIgnoreCase);
        if (!sameFile && File.Exists(target)) return Refuse(tile, "AppsSettings_NameTaken");

        using var gesture = new GestureScope(BrowserGesture.AppRename);
        try
        {
            File.Move(app.LinkPath, target);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            gesture.Outcome = "failed";
            return Refuse(tile, "AppsSettings_RenameFailed");
        }
        tile.App = app with { Name = name, LinkPath = target };
        tile.Expander.Header = name;
        AutomationProperties.SetName(tile.Expander, name);
        AutomationProperties.SetName(tile.Open, string.Format(System.Globalization.CultureInfo.CurrentCulture, BrowserText.Get("AppsSettings_Open_Format"), name));
        AutomationProperties.SetName(tile.Remove, string.Format(System.Globalization.CultureInfo.CurrentCulture, BrowserText.Get("AppsSettings_Remove_Format"), name));
        tile.NameBox.Text = name;
        tile.NameCard.Description = string.Empty;
        return true;
    }

    private static bool Refuse(Tile tile, string key)
    {
        tile.NameCard.Description = BrowserText.Get(key);
        return false;
    }

    private static void Open(Tile tile)
    {
        using var gesture = new GestureScope(BrowserGesture.AppOpen);
        if (BrowserWindow.OpenApp is { } open) open(tile.App.Address);
        else gesture.Outcome = "refused";
    }

    private async Task ConfirmRemoveAsync(Tile tile)
    {
        bool confirmed = await ConfirmationService.RequestAsync(
            XamlRoot,
            new ConfirmationRequest(
                string.Format(System.Globalization.CultureInfo.CurrentCulture, BrowserText.Get("AppsSettings_RemoveTitle"), tile.App.Name),
                BrowserText.Get("AppsSettings_RemoveBody"),
                BrowserText.Get("AppsSettings_Remove"),
                IsDestructive: true));
        if (confirmed) RemoveApp(tile);
    }

    private bool RemoveApp(Tile tile)
    {
        InstalledApp app = tile.App;
        using var gesture = new GestureScope(BrowserGesture.AppRemove);
        try
        {
            File.Delete(app.LinkPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            gesture.Outcome = "failed";
            tile.RemoveCard.Description = BrowserText.Get("AppsSettings_RemoveFailed");
            return false;
        }
        BrowserWindow.CloseApp?.Invoke(app.Address);
        Rebuild();
        string key = WebApps.Key(app.Address);
        if (!_tiles.Any(t => WebApps.Key(t.App.Address) == key))
        {
            try { File.Delete(BrowserWindow.IconPathOf(app.Address)); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                gesture.Outcome = "icon kept";
            }
        }
        return true;
    }

    private Tile? TileOf(string name) => _tiles.FirstOrDefault(t => t.App.Name == name);

    internal IReadOnlyList<(string Name, string Domain, bool HasIcon)> ShownForReview =>
        [.. _tiles.Select(t => (t.App.Name, t.Expander.Description as string ?? "", t.Expander.HeaderIcon is ImageIcon))];

    internal bool EmptyForReview => EmptyNote.Visibility == Visibility.Visible;

    internal string NameErrorForReview(string name) => TileOf(name)?.NameCard.Description as string ?? "";

    internal bool RenameForReview(string name, string typed)
    {
        if (TileOf(name) is not { } tile) return false;
        tile.NameBox.Text = typed;
        return Rename(tile, typed);
    }

    internal bool OpenForReview(string name)
    {
        if (TileOf(name) is not { } tile) return false;
        if (new ButtonAutomationPeer(tile.Open).GetPattern(PatternInterface.Invoke) is not IInvokeProvider invoke) return false;
        invoke.Invoke();
        return true;
    }

    internal bool RemoveForReview(string name) => TileOf(name) is { } tile && RemoveApp(tile);
}
