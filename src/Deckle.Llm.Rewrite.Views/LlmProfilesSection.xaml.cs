using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Deckle.Catalog;
using Deckle.Llm;
using Deckle.Localization;

namespace Deckle.Llm.Rewrite.Views;

public sealed partial class LlmProfilesSection : UserControl
{
    public ObservableCollection<ProfileViewModel> Profiles { get; } = new();

    public ObservableCollection<ProviderOption> ProviderOptions { get; } = new();

    private readonly Dictionary<string, List<string>> _modelNamesByProvider = new();

    public event EventHandler? ProfilesChanged;

    public LlmProfilesSection()
    {
        InitializeComponent();
    }

    public void Reload()
    {
        SetProviders();
        Profiles.Clear();
        var s = LlmSettingsService.Instance.Current;
        for (int i = 0; i < s.Profiles.Count; i++)
        {
            var vm = new ProfileViewModel();
            vm.LoadFrom(i, s.Profiles[i], isNew: false);
            ApplyProvider(vm);
            TrackProfile(vm);
            Profiles.Add(vm);
        }
    }

    internal void SetProviders()
    {
        var providers = LlmSettingsService.Instance.Current.Providers;

        for (int i = ProviderOptions.Count - 1; i >= 0; i--)
        {
            if (!providers.Exists(p => p.Id == ProviderOptions[i].Id))
                ProviderOptions.RemoveAt(i);
        }
        foreach (var p in providers)
        {
            string name = string.IsNullOrWhiteSpace(p.Name) ? p.Id : p.Name;
            var option = ProviderOptions.FirstOrDefault(o => o.Id == p.Id);
            if (option is null) ProviderOptions.Add(new ProviderOption(p.Id) { Name = name });
            else option.Name = name;
        }

        foreach (var vm in Profiles) ApplyProvider(vm);
    }

    internal void RefreshUsers()
    {
        foreach (var vm in Profiles) vm.RefreshSummary();
    }

    internal void SetAvailableModelNames(string providerId, IEnumerable<string> names)
    {
        _modelNamesByProvider[providerId] = names.ToList();
    }

    internal static void ApplyProvider(ProfileViewModel vm)
    {
        LlmProvider? provider = LlmSettingsService.Instance.Current.Providers
            .Find(p => p.Id == vm.ProviderId);
        vm.ProviderName = provider?.Name ?? "";
        vm.ShowsGenerationHints = provider is null || provider.Kind != LlmProviderKind.Claude;
        vm.ShowsReasoning = provider?.Kind == LlmProviderKind.Claude;
    }

    private void TrackProfile(ProfileViewModel vm)
    {
        vm.PropertyChanged += OnProfilePropertyChanged;
    }

    private void OnProfilePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ProfileViewModel.Name))
            ProfilesChanged?.Invoke(this, EventArgs.Empty);
    }

    private void ProfileCard_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: ProfileViewModel vm })
            OpenProfile(vm);
    }

    private void OpenProfile(ProfileViewModel vm) =>
        SettingsNavigation.OpenSubpage?.Invoke(typeof(LlmProfilePage), new LlmProfilePageArgs(this, vm));

    internal SettingsSubpage? SampleSubpage() =>
        Profiles.Count == 0
            ? null
            : new SettingsSubpage(typeof(LlmProfilePage), new LlmProfilePageArgs(this, Profiles[0]), Profiles[0].Name);

    internal async Task<bool> RemoveProfileAsync(ProfileViewModel vm, XamlRoot xamlRoot)
    {
        bool confirmed = await ConfirmationService.RequestAsync(
            xamlRoot,
            new ConfirmationRequest(
                Loc.Get("Settings_RemoveProfileDialog_Title"),
                Loc.Format("Settings_RemoveProfileDialog_Content_Format", vm.Name),
                Loc.Get("Common_Remove"),
                IsDestructive: true));
        if (!confirmed)
            return false;

        var settings = LlmSettingsService.Instance.Current;
        var profiles = settings.Profiles;
        if (vm.ProfileIndex < profiles.Count)
        {
            RewriteProfile removed = profiles[vm.ProfileIndex];
            LlmSettingsNormalizer.RemoveProfileFromSteps(settings, removed.Id);
            profiles.RemoveAt(vm.ProfileIndex);
            LlmSettingsNormalizer.RepairProfileReferences(LlmSettingsService.Instance.Current);
            LlmSettingsService.Instance.Save();
        }
        Reload();
        ProfilesChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    internal List<string> FilterModels(ProfileViewModel vm, string? query)
    {
        if (!_modelNamesByProvider.TryGetValue(vm.ProviderId, out var names))
            return new List<string>();

        if (string.IsNullOrWhiteSpace(query))
            return names.ToList();

        return names
            .Where(n => n.Contains(query, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    private static readonly IReadOnlyList<(ReasoningLevel Value, string LabelKey)> ReasoningOptionsWithOff =
    [
        (ReasoningLevel.Off, "LlmProfileReasoningOff"),
        (ReasoningLevel.Low, "LlmProfileReasoningLow"),
        (ReasoningLevel.Medium, "LlmProfileReasoningMedium"),
    ];

    private static readonly IReadOnlyList<(ReasoningLevel Value, string LabelKey)> ReasoningOptions =
    [
        (ReasoningLevel.Low, "LlmProfileReasoningLow"),
        (ReasoningLevel.Medium, "LlmProfileReasoningMedium"),
    ];

    internal IReadOnlyList<SettingDescriptor> ProfileCards(ProfileViewModel vm) =>
    [
        Setting.Choice("LlmProfileReasoningCard",
            () => vm.ShownReasoning, v => vm.Reasoning = v,
            ReasoningOptionsWithOff,
            visibleWhen: () => vm.ShowsReasoning && vm.OffersReasoningOff,
            defaultValue: () => ReasoningLevel.Low),
        Setting.Choice("LlmProfileReasoningNoOffCard",
            () => vm.ShownReasoning, v => vm.Reasoning = v,
            ReasoningOptions,
            visibleWhen: () => vm.ShowsReasoning && !vm.OffersReasoningOff,
            defaultValue: () => ReasoningLevel.Low),
        Setting.Toggle("LlmProfileHotkeyEnabledCard",
            () => vm.HotkeyEnabled, v => vm.HotkeyEnabled = v,
            defaultValue: () => false),
        Setting.Hotkey("LlmProfileHotkeyCard",
            () => vm.Hotkey, v => vm.Hotkey = v,
            new HotkeyArgs(AllowUnbound: false),
            visibleWhen: () => vm.HotkeyEnabled,
            advisory: () => HotkeyHeldByAnotherProfile(vm)),
    ];

    // Windows registers a chord once, so with two profiles on one chord only the first would ever start.
    private string? HotkeyHeldByAnotherProfile(ProfileViewModel vm)
    {
        if (!vm.HotkeyEnabled || vm.Hotkey is not { IsComplete: true } chord) return null;
        ProfileViewModel? other = Profiles.FirstOrDefault(p =>
            !ReferenceEquals(p, vm) && p.HotkeyEnabled && p.Hotkey == chord);
        return other is null
            ? null
            : string.Format(
                Loc.GetFrom("Deckle.Llm.Rewrite.Views", "LlmProfile_HotkeyUsedByProfile_Format"),
                other.Name);
    }

    private void AddProfile_Click(object sender, RoutedEventArgs e)
    {
        var s = LlmSettingsService.Instance.Current;
        s.Profiles.Add(new RewriteProfile
        {
            Id = Guid.NewGuid().ToString("N").Substring(0, 12),
            Name = "",
            ProviderId = s.Providers.Find(p => p.Enabled)?.Id ?? "",
            Model = "",
            SystemPrompt = ""
        });
        LlmSettingsService.Instance.Save();

        int index = s.Profiles.Count - 1;
        var vm = new ProfileViewModel();
        vm.LoadFrom(index, s.Profiles[index], isNew: true);
        ApplyProvider(vm);
        TrackProfile(vm);
        Profiles.Add(vm);

        ProfilesChanged?.Invoke(this, EventArgs.Empty);

        OpenProfile(vm);
    }
}

public sealed partial class ProviderOption : ObservableObject
{
    public string Id { get; }

    [ObservableProperty]
    public partial string Name { get; set; }

    public ProviderOption(string id)
    {
        Id = id;
        Name = "";
    }
}
