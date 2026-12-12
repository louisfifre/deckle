using Deckle.Diagnostics;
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

    internal void Refresh()
    {
        foreach (IRefreshableSection section in SectionList.OfType<IRefreshableSection>()) section.Refresh();
    }

    /// <summary>Gives every section the window's settings.</summary>
    internal void Bind(BrowserSettingsContext context)
    {
        foreach (ISettingsSection section in SectionList) section.Bind(context);

        // Reset all: every value of the page back to its default, active once one differs. The
        // engines added are a list the person authors, not a value: they stay.
        Header.ResetDetail = BrowserText.Get("SettingsPage_ResetDetail");
        Header.ResetAllRequested += (_, _) =>
        {
            using var gesture = new GestureScope(BrowserGesture.SettingsResetAll);
            context.Engines.ResetDefault();
            context.Settings.Reset();
            context.SaveEngines();
            context.SaveSettings();
        };
        void Update() => Header.IsResetAllEnabled = context.Engines.DefaultDiffers || context.Settings.Differs;
        context.Engines.Changed += (_, _) => Update();
        context.Settings.Changed += (_, _) => Update();
        Update();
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

internal interface IRefreshableSection
{
    void Refresh();
}
