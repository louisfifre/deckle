using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Deckle.Catalog;
using Deckle.Transcription.Lexicon;

namespace Deckle.Transcription.Views;

public partial class TranscriptionViewModel
{
    public ObservableCollection<LexiconWordRow> LexiconWords { get; } = new();

    [ObservableProperty]
    public partial string NewLexiconWord { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool LexiconBoostEnabled { get; set; }

    private void SeedLexicon()
    {
        LexiconBoostEnabled = new LexiconSettings().BoostEnabled;
    }

    partial void OnLexiconBoostEnabledChanged(bool value)
    {
        if (_isSyncing) return;
        PushToSettings();
    }

    public IReadOnlyList<SettingDescriptor> LexiconSettingsManifest =>
    [
        Setting.Toggle("LexiconBoostCard",
            () => LexiconBoostEnabled,
            value => LexiconBoostEnabled = value,
            defaultValue: () => new LexiconSettings().BoostEnabled),
    ];

    [RelayCommand]
    private void AddLexiconWord()
    {
        var merged = LexiconTerms.Merge(LexiconWords.Select(row => row.Word), [NewLexiconWord ?? ""]);
        NewLexiconWord = string.Empty;
        if (merged.Count == LexiconWords.Count) return;

        LexiconWords.Add(new LexiconWordRow(merged[^1], null, OnLexiconWordRemoved, OnLexiconHeardAsChanged));
        PushToSettings();
    }

    private void OnLexiconWordRemoved(LexiconWordRow row)
    {
        LexiconWords.Remove(row);
        PushToSettings();
    }

    private void OnLexiconHeardAsChanged(LexiconWordRow row)
    {
        if (_isSyncing) return;
        PushToSettings();
    }

    private void LoadLexicon(TranscriptionSettings s)
    {
        LexiconSettings lexicon = s.Lexicon ?? new LexiconSettings();
        LexiconWords.Clear();
        foreach (string word in LexiconTerms.Merge(lexicon.Terms))
            LexiconWords.Add(new LexiconWordRow(word, lexicon.HeardForms?.GetValueOrDefault(word), OnLexiconWordRemoved, OnLexiconHeardAsChanged));
        LexiconBoostEnabled = lexicon.BoostEnabled;
    }

    private void PushLexicon(TranscriptionSettings s)
    {
        s.Lexicon ??= new LexiconSettings();
        s.Lexicon.Terms = [.. LexiconWords.Select(row => row.Word)];
        s.Lexicon.HeardForms = LexiconWords
            .Select(row => (row.Word, Forms: row.HeardForms))
            .Where(entry => entry.Forms.Count > 0)
            .ToDictionary(entry => entry.Word, entry => entry.Forms);
        s.Lexicon.BoostEnabled = LexiconBoostEnabled;
    }
}
