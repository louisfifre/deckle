using Microsoft.UI.Xaml.Controls;

namespace Deckle.Browser.Views;

// ─── The browser's Settings page ─────────────────────────────────────────────
//
// The page card shows this in place of the web page (BrowserWindow.Settings).
// It holds no setting itself: it lists the sections, in the order the XAML
// gives, and hands each the window's settings (BrowserSettingsContext) once.
public sealed partial class BrowserSettingsPage : UserControl
{
    public BrowserSettingsPage()
    {
        InitializeComponent();
    }

    /// <summary>The sections the page lists, in order.</summary>
    internal IEnumerable<ISettingsSection> SectionList => Sections.Children.OfType<ISettingsSection>();

    /// <summary>Gives every section the window's settings.</summary>
    internal void Bind(BrowserSettingsContext context)
    {
        foreach (ISettingsSection section in SectionList) section.Bind(context);
    }
}

// A section of the Settings page: a file of its own, handed the window's
// settings once, when the page is made.
internal interface ISettingsSection
{
    /// <summary>The section's title, as the page shows it.</summary>
    string Title { get; }

    void Bind(BrowserSettingsContext context);
}
