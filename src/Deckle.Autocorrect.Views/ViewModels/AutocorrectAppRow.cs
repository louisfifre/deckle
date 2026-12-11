using System;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Deckle.Localization;

namespace Deckle.Autocorrect.Views;

public sealed partial class AutocorrectAppRow : ObservableObject
{
    private readonly Action<AutocorrectAppRow, bool> _onToggled;
    private readonly Action<AutocorrectAppRow> _onForgotten;

    private bool _syncing;

    public string ProcessName { get; }

    public string DisplayName { get; }

    public string ForgetLabel { get; }

    [ObservableProperty]
    public partial bool Enabled { get; set; }

    public AutocorrectAppRow(
        string processName,
        string displayName,
        bool enabled,
        Action<AutocorrectAppRow, bool> onToggled,
        Action<AutocorrectAppRow> onForgotten)
    {
        ProcessName = processName;
        DisplayName = displayName;
        ForgetLabel = string.Format(
            CultureInfo.CurrentCulture,
            Loc.GetFrom(AutocorrectSettingsModule.ResourceLibrary, "AppsEnrolledPage_ForgetButton_NameFormat"),
            displayName);
        _onToggled = onToggled;
        _onForgotten = onForgotten;

        _syncing = true;
        Enabled = enabled;
        _syncing = false;
    }

    partial void OnEnabledChanged(bool value)
    {
        if (_syncing) return;
        _onToggled(this, value);
    }

    [RelayCommand]
    private void Forget() => _onForgotten(this);
}
