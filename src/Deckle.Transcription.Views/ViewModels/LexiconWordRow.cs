using System;
using System.Collections.Generic;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Deckle.Localization;
using Deckle.Transcription.Lexicon;

namespace Deckle.Transcription.Views;

public sealed partial class LexiconWordRow : ObservableObject
{
    private readonly Action<LexiconWordRow> _onRemoved;
    private readonly Action<LexiconWordRow> _onHeardAsChanged;

    public string Word { get; }

    public string RemoveAutomationName { get; }

    public string HeardAsAutomationName { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HeardAsSummary))]
    public partial string HeardAs { get; set; }

    public string? HeardAsSummary => string.IsNullOrWhiteSpace(HeardAs) ? null : HeardAs;

    public List<string> HeardForms => LexiconTerms.SplitForms(HeardAs);

    public LexiconWordRow(string word, IEnumerable<string>? heardForms, Action<LexiconWordRow> onRemoved, Action<LexiconWordRow> onHeardAsChanged)
    {
        Word = word;
        HeardAs = LexiconTerms.JoinForms(heardForms);
        _onRemoved = onRemoved;
        _onHeardAsChanged = onHeardAsChanged;
        RemoveAutomationName = Format("LexiconRemoveButton_Format", word);
        HeardAsAutomationName = Format("LexiconHeardAsBox_Format", word);
    }

    partial void OnHeardAsChanged(string value) => _onHeardAsChanged?.Invoke(this);

    [RelayCommand]
    private void Remove() => _onRemoved(this);

    private static string Format(string key, string word)
    {
        string? format = Loc.GetFromOptional("Deckle.Transcription.Views", key);
        return format is null ? word : string.Format(CultureInfo.CurrentCulture, format, word);
    }
}
