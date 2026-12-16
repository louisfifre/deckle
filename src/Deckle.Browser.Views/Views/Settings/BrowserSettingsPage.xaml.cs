using Deckle.Diagnostics;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Browser.Views;

public sealed partial class BrowserSettingsPage : UserControl
{
    public BrowserSettingsPage()
    {
        InitializeComponent();
    }

    internal IEnumerable<ISettingsSection> SectionList => Sections.Children.OfType<ISettingsSection>();

    internal void Refresh()
    {
        foreach (IRefreshableSection section in SectionList.OfType<IRefreshableSection>()) section.Refresh();
    }

    internal void Bind(BrowserSettingsContext context)
    {
        foreach (ISettingsSection section in SectionList) section.Bind(context);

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

internal interface ISettingsSection
{
    string Title { get; }

    void Bind(BrowserSettingsContext context);
}

internal interface IRefreshableSection
{
    void Refresh();
}
