using System.Collections.Generic;
using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Deckle.Catalog;
using Deckle.Diagnostics;
using Deckle.Localization;

namespace Deckle.Settings;

public sealed partial class HotkeysPage : Page
{
    public GeneralViewModel ViewModel { get; } = new();

    private readonly SettingsComposer _dictationComposer;
    private readonly SettingsComposer _inputComposer;
    private readonly SettingsComposer _displayComposer;

    public HotkeysPage()
    {
        InitializeComponent();
        NavigationCacheMode = NavigationCacheMode.Required;

        _dictationComposer = ComposeSection(DictationSection, DictationHost, ViewModel.DictationHotkeys);
        _inputComposer = ComposeSection(InputSection, InputHost, ViewModel.InputHotkeys);
        _displayComposer = ComposeSection(DisplaySection, DisplayHost, ViewModel.DisplayHotkeys);
    }

    private SettingsComposer ComposeSection(
        SettingsSection section, Panel host, IReadOnlyList<SettingDescriptor> settings)
    {
        var composer = new SettingsComposer(host, ViewModel);
        composer.DirtyChanged += (_, _) =>
        {
            section.IsResetEnabled = composer.IsDirty();
            GateResetAll();
        };
        composer.Compose(settings);
        return composer;
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        LoadAndSync();
    }

    private void LoadAndSync()
    {
        ViewModel.LoadHotkeys();
        bool anyProfileHotkey = LoadProfileHotkeys();
        DictationSection.Visibility = anyProfileHotkey
            ? Visibility.Visible
            : SectionVisibility(GeneralViewModel.DictationHotkeyIds);
        InputSection.Visibility = SectionVisibility(GeneralViewModel.InputHotkeyIds);
        DisplaySection.Visibility = SectionVisibility(GeneralViewModel.DisplayHotkeyIds);
        GateResetAll();
    }

    private bool LoadProfileHotkeys()
    {
        ProfileHotkeysHost.Children.Clear();
        IReadOnlyList<ProfileHotkey> hotkeys = SettingsHost.ProfileHotkeys?.Invoke() ?? [];
        foreach (ProfileHotkey hotkey in hotkeys)
        {
            ProfileHotkeysHost.Children.Add(new SettingsCard
            {
                Header = GeneralViewModel.ProfileHotkeyHeader(hotkey.ProfileName),
                Content = new TextBlock
                {
                    Text = HotkeyChordText.Format(hotkey.Chord) ?? "",
                    VerticalAlignment = VerticalAlignment.Center,
                },
            });
        }
        return hotkeys.Count > 0;
    }

    private static Visibility SectionVisibility(IReadOnlyList<string> ids)
        => GeneralViewModel.AnyHotkeyAvailable(ids) ? Visibility.Visible : Visibility.Collapsed;

    private void GateResetAll()
    {
        Header.IsResetAllEnabled =
            (_dictationComposer?.IsDirty() ?? false) ||
            (_inputComposer?.IsDirty() ?? false) ||
            (_displayComposer?.IsDirty() ?? false);
    }

    private void ResetAll_Click(object sender, RoutedEventArgs e)
    {
        _dictationComposer.ResetAll();
        _inputComposer.ResetAll();
        _displayComposer.ResetAll();
        DeckleSettingsUxSource.Log.SectionReset();
        DeckleSettingsUxSource.Log.SectionResetDetail("Shortcuts (all)");
    }

    private void ResetDictation_Click(object sender, RoutedEventArgs e)
    {
        _dictationComposer.ResetAll();
        DeckleSettingsUxSource.Log.SectionReset();
        DeckleSettingsUxSource.Log.SectionResetDetail("Shortcuts: dictation");
    }

    private void ResetInput_Click(object sender, RoutedEventArgs e)
    {
        _inputComposer.ResetAll();
        DeckleSettingsUxSource.Log.SectionReset();
        DeckleSettingsUxSource.Log.SectionResetDetail("Shortcuts: input");
    }

    private void ResetDisplay_Click(object sender, RoutedEventArgs e)
    {
        _displayComposer.ResetAll();
        DeckleSettingsUxSource.Log.SectionReset();
        DeckleSettingsUxSource.Log.SectionResetDetail("Shortcuts: display and lights");
    }
}
