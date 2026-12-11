using System;
using CommunityToolkit.Mvvm.ComponentModel;
using Deckle.Llm;
using Deckle.Localization;

namespace Deckle.Llm.Rewrite.Views;

public partial class ProviderViewModel : ObservableObject
{
    internal static readonly LlmProviderKind[] Kinds =
        [LlmProviderKind.Ollama, LlmProviderKind.OpenAiCompatible, LlmProviderKind.Claude];

    private bool _isSyncing;

    public int ProviderIndex { get; set; }

    public string Id { get; private set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Summary), nameof(RemoveName))]
    public partial string Name { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Summary), nameof(ShowsEndpoint), nameof(ShowsKey), nameof(EndpointPlaceholder))]
    public partial int KindIndex { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Summary))]
    public partial string Endpoint { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Summary))]
    public partial bool Enabled { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(KeyStatus))]
    public partial bool HasKeyStored { get; set; }

    [ObservableProperty]
    public partial bool IsNew { get; set; }

    public LlmProviderKind Kind => Kinds[Math.Clamp(KindIndex, 0, Kinds.Length - 1)];

    public bool ShowsEndpoint => Kind != LlmProviderKind.Claude;
    public bool ShowsKey => Kind != LlmProviderKind.Ollama;

    public string EndpointPlaceholder => Kind switch
    {
        LlmProviderKind.Ollama => "http://localhost:11434/api/generate",
        _                      => "http://localhost:1234/v1",
    };

    public string KeyStatus => Loc.Get(HasKeyStored ? "Settings_KeyStored" : "Settings_NoKeyStored");

    public string RemoveName => Loc.Format("LlmProvider_RemoveName_Format", Name);

    public string Summary
    {
        get
        {
            string kind = Loc.Get($"LlmProviderKind_{Kind}");
            bool showKind = !string.Equals(kind, Name?.Trim(), StringComparison.OrdinalIgnoreCase);
            string address = ShowsEndpoint ? Endpoint?.Trim() ?? "" : "";
            string summary = address.Length == 0
                ? (showKind ? kind : "")
                : (showKind ? $"{kind}  ·  {address}" : address);

            if (UsedByParagraphCorrection())
            {
                string also = Loc.GetFrom("Deckle.Llm.Rewrite.Views", "LlmProvider_AlsoUsedByParagraphCorrection");
                summary = summary.Length == 0 ? also : $"{summary}  ·  {also}";
            }
            return summary;
        }
    }

    private bool UsedByParagraphCorrection()
    {
        if (LlmSettingsModule.ParagraphCorrectionOn?.Invoke() != true) return false;

        var providers = LlmSettingsService.Instance.Current.Providers;
        LlmProvider? self = providers.Find(p => p.Id == Id);
        return self is not null && ProfileUsers.ParagraphCorrectionUses(self, providers, true);
    }

    partial void OnNameChanged(string value)     { if (!_isSyncing) PushToSettings(); }
    partial void OnKindIndexChanged(int value)   { if (!_isSyncing) PushToSettings(); }
    partial void OnEndpointChanged(string value) { if (!_isSyncing) PushToSettings(); }
    partial void OnEnabledChanged(bool value)    { if (!_isSyncing) PushToSettings(); }

    public ProviderViewModel()
    {
        _isSyncing = true;
        Name = "";
        KindIndex = 1;
        Endpoint = "";
        Enabled = true;
        _isSyncing = false;
    }

    public void LoadFrom(int index, LlmProvider provider, bool isNew, bool hasKeyStored)
    {
        _isSyncing = true;
        ProviderIndex = index;
        IsNew = isNew;
        Id = provider.Id;
        Name = provider.Name;
        KindIndex = Math.Max(0, Array.IndexOf(Kinds, provider.Kind));
        Endpoint = provider.Endpoint;
        Enabled = provider.Enabled;
        HasKeyStored = hasKeyStored;
        _isSyncing = false;
    }

    private void PushToSettings()
    {
        var providers = LlmSettingsService.Instance.Current.Providers;
        if (ProviderIndex >= providers.Count) return;

        var p = providers[ProviderIndex];
        p.Name = Name.Trim();
        p.Kind = Kind;
        p.Endpoint = Endpoint.Trim();
        p.Enabled = Enabled;
        LlmSettingsService.Instance.Save();
    }
}
