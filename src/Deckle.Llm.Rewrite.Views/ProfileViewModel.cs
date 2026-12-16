using System;
using System.Collections.Generic;
using CommunityToolkit.Mvvm.ComponentModel;
using Deckle.Catalog;
using Deckle.Core;
using Microsoft.UI.Xaml.Data;
using Deckle.Localization;
namespace Deckle.Llm.Rewrite.Views;

public partial class ProfileViewModel : ObservableObject
{
    internal static readonly int[] CtxKSteps = { 1, 2, 4, 8, 16, 32, 64, 128, 256 };
    private const double DefaultTemperature = 0.5;
    private const int DefaultNumCtxK = 2;

    private bool _isSyncing;

    public int ProfileIndex { get; set; }

    public string ProfileId { get; private set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Summary))]
    public partial string Name { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Summary))]
    public partial string ProviderId { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Summary))]
    public partial string ProviderName { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Summary))]
    public partial bool ShowsGenerationHints { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Summary), nameof(OffersReasoningOff), nameof(ShownReasoning))]
    public partial string Model { get; set; }

    [ObservableProperty]
    public partial string SystemPrompt { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Summary), nameof(TempDisplay))]
    public partial double Temperature { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Summary), nameof(CtxDisplay))]
    public partial double CtxIndex { get; set; }

    [ObservableProperty]
    public partial double TopP { get; set; }

    [ObservableProperty]
    public partial double RepeatPenalty { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShownReasoning))]
    public partial ReasoningLevel Reasoning { get; set; }

    [ObservableProperty]
    public partial bool ShowsReasoning { get; set; }

    public bool OffersReasoningOff => ClaudeEngine.AcceptsOff(Model);

    public ReasoningLevel ShownReasoning =>
        Reasoning == ReasoningLevel.Off && !OffersReasoningOff ? ReasoningLevel.Low : Reasoning;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Summary))]
    public partial bool HotkeyEnabled { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Summary))]
    public partial HotkeyChord? Hotkey { get; set; }

    [ObservableProperty]
    public partial bool IsNew { get; set; }

    public string Summary
    {
        get
        {
            string model = string.IsNullOrWhiteSpace(Model) ? Loc.Get("LlmProfile_NoModel") : Model;
            string provider = string.IsNullOrWhiteSpace(ProviderName) ? Loc.Get("LlmProfile_NoProvider") : ProviderName;
            string summary = $"{provider}  ·  {model}";
            if (ShowsGenerationHints)
            {
                int idx = Math.Clamp((int)CtxIndex, 0, CtxKSteps.Length - 1);
                summary += "  ·  " + Loc.Format("LlmProfile_Hints_Format", CtxKSteps[idx], Temperature.ToString("F2"));
            }
            foreach (string user in UserTexts())
                summary += $"  ·  {user}";
            return summary;
        }
    }

    private IEnumerable<string> UserTexts()
    {
        LlmSettings settings = LlmSettingsService.Instance.Current;
        RewriteProfile? profile = settings.Profiles.Find(p => p.Id == ProfileId);
        if (profile is null) yield break;

        foreach (ProfileUser user in ProfileUsers.Of(profile, settings))
        {
            if (user.Kind == ProfileUserKind.Dictation)
                yield return Loc.GetFrom("Deckle.Llm.Rewrite.Views", "LlmProfile_UsedByDictation");
            else if (HotkeyChordText.Format(user.Chord) is { } chord)
                yield return chord;
        }
    }

    internal void RefreshSummary() => OnPropertyChanged(nameof(Summary));

    public string TempDisplay => Temperature.ToString("F2");

    public string CtxDisplay
    {
        get
        {
            int idx = Math.Clamp((int)CtxIndex, 0, CtxKSteps.Length - 1);
            return $"{CtxKSteps[idx]}K";
        }
    }

    partial void OnNameChanged(string value) { if (!_isSyncing) PushToSettings(); }
    partial void OnProviderIdChanged(string value) { if (!_isSyncing) PushToSettings(); }
    partial void OnModelChanged(string value) { if (!_isSyncing) PushToSettings(); }
    partial void OnSystemPromptChanged(string value) { if (!_isSyncing) PushToSettings(); }
    partial void OnTemperatureChanged(double value) { if (!_isSyncing) PushToSettings(); }
    partial void OnCtxIndexChanged(double value) { if (!_isSyncing) PushToSettings(); }
    partial void OnTopPChanged(double value) { if (!_isSyncing) PushToSettings(); }
    partial void OnRepeatPenaltyChanged(double value) { if (!_isSyncing) PushToSettings(); }
    partial void OnReasoningChanged(ReasoningLevel value) { if (!_isSyncing) PushToSettings(); }
    partial void OnHotkeyEnabledChanged(bool value) { if (!_isSyncing) PushToSettings(); }
    partial void OnHotkeyChanged(HotkeyChord? value) { if (!_isSyncing) PushToSettings(); }

    public ProfileViewModel()
    {
        _isSyncing = true;
        Name = "";
        ProviderId = "";
        ProviderName = "";
        ShowsGenerationHints = true;
        Model = "";
        SystemPrompt = "";
        Temperature = DefaultTemperature;
        CtxIndex = Array.IndexOf(CtxKSteps, DefaultNumCtxK);
        TopP = double.NaN;
        RepeatPenalty = double.NaN;
        Reasoning = ReasoningLevel.Low;
        ShowsReasoning = false;
        HotkeyEnabled = false;
        Hotkey = null;
        _isSyncing = false;
    }

    public void LoadFrom(int index, RewriteProfile profile, bool isNew)
    {
        _isSyncing = true;
        ProfileIndex = index;
        ProfileId = profile.Id;
        IsNew = isNew;

        Name = profile.Name;
        ProviderId = profile.ProviderId;
        Model = profile.Model;
        SystemPrompt = profile.SystemPrompt;
        Temperature = profile.Temperature ?? DefaultTemperature;

        int ctxIdx = Array.IndexOf(CtxKSteps, profile.NumCtxK ?? DefaultNumCtxK);
        CtxIndex = ctxIdx >= 0 ? ctxIdx : Array.IndexOf(CtxKSteps, DefaultNumCtxK);

        TopP = profile.TopP ?? double.NaN;
        RepeatPenalty = profile.RepeatPenalty ?? double.NaN;
        Reasoning = profile.Reasoning ?? ReasoningLevel.Low;

        HotkeyEnabled = profile.HotkeyEnabled;
        Hotkey = profile.Hotkey;

        _isSyncing = false;
    }

    private void PushToSettings()
    {
        var profiles = LlmSettingsService.Instance.Current.Profiles;
        if (ProfileIndex >= profiles.Count) return;

        var p = profiles[ProfileIndex];
        p.Name = Name.Trim();
        p.ProviderId = ProviderId;
        p.Model = Model.Trim();
        p.SystemPrompt = SystemPrompt;
        p.Temperature = Temperature;
        p.NumCtxK = CtxKSteps[Math.Clamp((int)CtxIndex, 0, CtxKSteps.Length - 1)];
        p.TopP = double.IsNaN(TopP) ? null : (double?)TopP;
        p.RepeatPenalty = double.IsNaN(RepeatPenalty) ? null : (double?)RepeatPenalty;
        p.Reasoning = Reasoning;
        p.HotkeyEnabled = HotkeyEnabled;
        p.Hotkey = Hotkey;
        LlmSettingsService.Instance.Save();
    }
}

public sealed class CtxTooltipConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        int idx = value is double d ? (int)d : 0;
        if (idx >= 0 && idx < ProfileViewModel.CtxKSteps.Length)
            return $"{ProfileViewModel.CtxKSteps[idx]}K";
        return value;
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language)
        => throw new NotImplementedException();
}

public sealed class TempTooltipConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
        => value is double d ? d.ToString("F2") : (value?.ToString() ?? "");

    public object ConvertBack(object value, Type targetType, object parameter, string language)
        => throw new NotImplementedException();
}
