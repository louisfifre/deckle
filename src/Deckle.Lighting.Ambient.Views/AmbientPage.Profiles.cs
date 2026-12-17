using System.Collections.Generic;
using System.Linq;
using Deckle.Catalog;
using Deckle.Localization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace Deckle.Lighting.Ambient.Views;

public sealed partial class AmbientPage
{
    private const string ViewsLibrary = "Deckle.Lighting.Ambient.Views";

    private readonly List<ToggleButton> _badges = new();
    private TextBox? _profileNameBox;

    private void SaveProfile_Click(object sender, RoutedEventArgs e)
    {
        if (_profileNameBox is not null)
        {
            _profileNameBox.Focus(FocusState.Programmatic);
            return;
        }
        _profileNameBox = CreateProfileNameBox();
        RebuildProfiles();
    }

    private TextBox CreateProfileNameBox()
    {
        var box = new TextBox
        {
            PlaceholderText = Loc.GetFrom(ViewsLibrary, "AmbientTuningProfileNamePlaceholder"),
            MinWidth = 160,
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(box, box.PlaceholderText);
        box.Loaded += (_, _) => box.Focus(FocusState.Programmatic);
        box.KeyDown += ProfileNameBox_KeyDown;
        box.LostFocus += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(box.Text)) CloseProfileNameBox();
        };
        return box;
    }

    private void ProfileNameBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Escape)
        {
            e.Handled = true;
            CloseProfileNameBox();
        }
        else if (e.Key == VirtualKey.Enter)
        {
            e.Handled = true;
            var settings = AmbientSettingsService.Instance.Current;
            if (!AmbientTuningProfiles.Save(settings, _profileNameBox!.Text)) return;
            AmbientSettingsService.Instance.Save();
            DeckleAmbientSource.Log.TuningProfileSaved(settings.TuningProfiles.Count);
            CloseProfileNameBox();
        }
    }

    private void CloseProfileNameBox()
    {
        if (_profileNameBox is null) return;
        _profileNameBox = null;
        RebuildProfiles();
    }

    private void RebuildProfiles()
    {
        _badges.Clear();
        var items = new List<UIElement>();
        foreach (var profile in AmbientSettingsService.Instance.Current.TuningProfiles)
        {
            var badge = new ToggleButton { Content = profile.Name, Tag = profile };
            badge.Click += ProfileBadge_Click;

            var delete = new MenuFlyoutItem { Text = Loc.GetFrom(ViewsLibrary, "AmbientTuningProfileDelete") };
            delete.Click += (_, _) => DeleteProfile(profile);
            var menu = new MenuFlyout();
            menu.Items.Add(delete);
            badge.ContextFlyout = menu;

            _badges.Add(badge);
            items.Add(badge);
        }
        if (_profileNameBox is not null) items.Add(_profileNameBox);

        ProfilesRow.ItemsSource = items;
        ProfilesRow.Visibility = items.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        SyncSelectedProfile();
    }

    private void SyncProfiles()
    {
        var profiles = AmbientSettingsService.Instance.Current.TuningProfiles;
        if (profiles.SequenceEqual(_badges.Select(b => b.Tag))) SyncSelectedProfile();
        else RebuildProfiles();
    }

    private void SyncSelectedProfile()
    {
        var selected = AmbientTuningProfiles.Selected(AmbientSettingsService.Instance.Current);
        foreach (var badge in _badges)
            badge.IsChecked = Equals(badge.Tag, selected);
    }

    private async void ProfileBadge_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not ToggleButton { Tag: AmbientTuningProfile profile }) return;
        SyncSelectedProfile();

        var settings = AmbientSettingsService.Instance.Current;
        if (AmbientTuningProfiles.ApplyLosesTuning(settings))
        {
            bool confirmed = await ConfirmationService.RequestAsync(
                XamlRoot,
                new ConfirmationRequest(
                    Loc.GetFrom(ViewsLibrary, "AmbientTuningProfileReplaceTitle"),
                    Loc.GetFrom(ViewsLibrary, "AmbientTuningProfileReplaceBody"),
                    Loc.Get("Common_Replace"),
                    IsDestructive: true));
            if (!confirmed) return;
        }

        AmbientTuningProfiles.Apply(settings, profile);
        AmbientSettingsService.Instance.Save();
        DeckleAmbientSource.Log.TuningProfileApplied(settings.TuningProfiles.Count);
        ViewModel.Load();
        SyncSelectedProfile();
    }

    private void DeleteProfile(AmbientTuningProfile profile)
    {
        var settings = AmbientSettingsService.Instance.Current;
        if (!AmbientTuningProfiles.Delete(settings, profile)) return;
        AmbientSettingsService.Instance.Save();
        DeckleAmbientSource.Log.TuningProfileDeleted(settings.TuningProfiles.Count);
        RebuildProfiles();
    }
}
