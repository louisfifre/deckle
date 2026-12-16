using System;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Deckle.Autocorrect.Views;

public sealed partial class AutocorrectViewModel : ObservableObject
{
    private bool _isSyncing;

    [ObservableProperty]
    public partial bool Enabled { get; set; }

    [ObservableProperty]
    public partial bool ParagraphCorrection { get; set; }

    public ObservableCollection<AutocorrectExcludedWordRow> ExcludedWords { get; } = new();

    [ObservableProperty]
    public partial string NewExclusion { get; set; } = string.Empty;

    public AutocorrectViewModel()
    {
        _isSyncing = true;
        Load();
    }

    public void Load()
    {
        _isSyncing = true;
        try
        {
            var settings = AutocorrectSettingsService.Instance.Current;
            Enabled = settings.Enabled;
            ParagraphCorrection = settings.ParagraphCorrection;

            ExcludedWords.Clear();
            foreach (string word in settings.ExcludedWords)
                ExcludedWords.Add(new AutocorrectExcludedWordRow(word, OnWordIncluded));
        }
        finally
        {
            _isSyncing = false;
        }
    }

    partial void OnEnabledChanged(bool value)
    {
        if (_isSyncing) return;
        AutocorrectSettingsService.Instance.SetEnabled(value);
    }

    partial void OnParagraphCorrectionChanged(bool value)
    {
        if (_isSyncing) return;
        AutocorrectSettingsService.Instance.SetParagraphCorrection(value);
    }

    [RelayCommand]
    private void ExcludeWord()
    {
        string? excluded = AutocorrectSettingsService.Instance.ExcludeWord(NewExclusion);
        NewExclusion = string.Empty;
        if (excluded is null) return;

        if (ExcludedWords.Any(row => string.Equals(row.Word, excluded, StringComparison.Ordinal)))
            return;

        int index = 0;
        while (index < ExcludedWords.Count
               && string.CompareOrdinal(ExcludedWords[index].Word, excluded) < 0)
            index++;
        ExcludedWords.Insert(index, new AutocorrectExcludedWordRow(excluded, OnWordIncluded));
    }

    private void OnWordIncluded(AutocorrectExcludedWordRow row)
    {
        AutocorrectSettingsService.Instance.IncludeWord(row.Word);
        ExcludedWords.Remove(row);
    }
}
