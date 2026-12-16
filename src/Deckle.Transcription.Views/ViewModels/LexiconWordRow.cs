using System;
using System.Globalization;
using CommunityToolkit.Mvvm.Input;
using Deckle.Localization;

namespace Deckle.Transcription.Views;

public sealed partial class LexiconWordRow
{
    private readonly Action<LexiconWordRow> _onRemoved;

    public string Word { get; }

    public string RemoveAutomationName { get; }

    public LexiconWordRow(string word, Action<LexiconWordRow> onRemoved)
    {
        Word = word;
        _onRemoved = onRemoved;
        string? format = Loc.GetFromOptional("Deckle.Transcription.Views", "LexiconRemoveButton_Format");
        RemoveAutomationName = format is null ? word : string.Format(CultureInfo.CurrentCulture, format, word);
    }

    [RelayCommand]
    private void Remove() => _onRemoved(this);
}
