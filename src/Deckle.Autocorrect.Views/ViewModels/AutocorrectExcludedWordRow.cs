using System;
using System.Globalization;
using CommunityToolkit.Mvvm.Input;
using Deckle.Localization;

namespace Deckle.Autocorrect.Views;

public sealed partial class AutocorrectExcludedWordRow
{
    private readonly Action<AutocorrectExcludedWordRow> _onIncluded;

    public string Word { get; }

    public string IncludeLabel { get; }

    public AutocorrectExcludedWordRow(string word, Action<AutocorrectExcludedWordRow> onIncluded)
    {
        Word = word;
        IncludeLabel = string.Format(
            CultureInfo.CurrentCulture,
            Loc.GetFrom(AutocorrectSettingsModule.ResourceLibrary, "AutocorrectPage_IncludeButton_NameFormat"),
            word);
        _onIncluded = onIncluded;
    }

    [RelayCommand]
    private void Include() => _onIncluded(this);
}
