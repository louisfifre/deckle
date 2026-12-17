using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Deckle.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using Deckle.Catalog;
using Deckle.Llm;
using Deckle.Security;
using Deckle.Localization;

namespace Deckle.Llm.Rewrite.Views;

public sealed partial class LlmPage : Page, ISettingsSubpageSample
{
    public SettingsSubpage? SampleSubpage() => ProfilesSection.SampleSubpage();

    private static readonly TimeSpan ProviderAdminTimeout = TimeSpan.FromSeconds(5);

    private readonly LlmOllamaContext _context = new();

    public LlmPage()
    {
        InitializeComponent();

        Header.ResetDetail = Loc.Get("Settings_ResetLlmDialog_Detail");

        Header.IsResetAllEnabled = true;

        IsTabStop = true;
        NavigationCacheMode = NavigationCacheMode.Required;

        ModelsSection.Initialize(_context);

        ProvidersSection.ProviderNamesChanged += OnProviderNamesChanged;
        ProvidersSection.ProvidersChanged += OnProvidersChanged;
        ProfilesSection.ProfilesChanged += OnProfilesChanged;
        ModelsSection.RefreshRequested += OnRefreshRequested;
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        base.OnNavigatedFrom(e);
        LlmSettingsService.Instance.Changed -= OnSettingsChanged;
    }

    private void OnSettingsChanged() =>
        DispatcherQueue.TryEnqueue(ProfilesSection.RefreshUsers);

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        try
        {
            LlmSettingsService.Instance.Changed -= OnSettingsChanged;
            LlmSettingsService.Instance.Changed += OnSettingsChanged;
            Hydrate();
            await RefreshProvidersAsync();
        }
        catch (Exception ex)
        {
            DeckleLlmSource.Log.PageNavigatedToFailed(ExceptionTypeName.Of(ex), ex.Message);
        }
    }

    private void OnProviderNamesChanged(object? sender, EventArgs e)
    {
        ProfilesSection.SetProviders();
        TypedTextSection.Reload();
    }

    private async void OnProvidersChanged(object? sender, EventArgs e)
    {
        try
        {
            ProfilesSection.SetProviders();
            PhotoDescriptionSection.Reload();
            await RefreshProvidersAsync();
        }
        catch (Exception ex)
        {
            DeckleLlmSource.Log.EndpointRefreshFailed(ExceptionTypeName.Of(ex), ex.Message);
        }
    }

    private async void OnRefreshRequested(object? sender, EventArgs e)
    {
        try { await RefreshProvidersAsync(); }
        catch (Exception ex)
        {
            DeckleLlmSource.Log.ManualRefreshFailed(ExceptionTypeName.Of(ex), ex.Message);
        }
    }

    private void OnProfilesChanged(object? sender, EventArgs e)
    {
        DictationSection.Reload();
    }

    private void Hydrate()
    {
        ProvidersSection.Reload();
        ProfilesSection.Reload();
        DictationSection.Reload();
        TypedTextSection.Reload();
        PhotoDescriptionSection.Reload();
    }

    private readonly Dictionary<string, string> _providerProblems = new();

    private int _refreshGeneration;

    private async Task RefreshProvidersAsync()
    {
        _ = RefreshParagraphAvailabilityAsync();

        int generation = ++_refreshGeneration;
        var settings = LlmSettingsService.Instance.Current;

        LlmProvider[] enabled = settings.Providers.Where(p => p.Enabled).ToArray();

        foreach (string id in _providerProblems.Keys.ToArray())
        {
            if (!enabled.Any(p => p.Id == id)) _providerProblems.Remove(id);
        }
        ShowProviderProblems();

        LlmProvider? ollama = enabled.FirstOrDefault(p => p.Kind == LlmProviderKind.Ollama);
        if (ollama is null) ApplyOllamaState(null, available: false, Array.Empty<OllamaModel>());

        ISecretVault vault = SecretVault.CreateDefault();
        string?[] apiKeys = enabled.Select(p => ReadApiKey(vault, p)).ToArray();

        var work = new List<Task>(enabled.Length + 1);
        if (ollama is not null) work.Add(RefreshOllamaStateAsync(ollama, generation));
        for (int i = 0; i < enabled.Length; i++)
            work.Add(RefreshListingAsync(enabled[i], apiKeys[i], generation));

        await Task.WhenAll(work);
    }

    private static string? ReadApiKey(ISecretVault vault, LlmProvider provider)
    {
        try
        {
            vault.TryGet(LlmProviderSecrets.ApiKeyName(provider.Id), out string? apiKey);
            return apiKey;
        }
        catch (SecretVaultException ex)
        {
            DeckleLlmSource.Log.ProviderKeyReadFailedDetail(provider.Name, ExceptionTypeName.Of(ex), ex.Message);
            return null;
        }
    }

    private async Task RefreshListingAsync(LlmProvider provider, string? apiKey, int generation)
    {
        using var cts = new CancellationTokenSource(ProviderAdminTimeout);
        ProviderListing listing = await ProviderModelCatalog.ListAsync(provider, apiKey, cts.Token);
        if (generation != _refreshGeneration) return;

        ProfilesSection.SetAvailableModelNames(provider.Id, listing.Names);

        if (listing.Failure is not null && provider.Kind != LlmProviderKind.Ollama)
            _providerProblems[provider.Id] = RewriteFailureMessage.ForProviderListing(provider, listing.Failure);
        else
            _providerProblems.Remove(provider.Id);
        ShowProviderProblems();
    }

    private void ShowProviderProblems()
    {
        var lines = LlmSettingsService.Instance.Current.Providers
            .Where(p => _providerProblems.ContainsKey(p.Id))
            .Select(p => _providerProblems[p.Id])
            .ToList();
        ProviderStatusBar.Message = string.Join(Environment.NewLine, lines);
        ProviderStatusBar.IsOpen = lines.Count > 0;
    }

    private async Task RefreshOllamaStateAsync(LlmProvider ollama, int generation)
    {
        bool available = false;
        IReadOnlyList<OllamaModel> models = Array.Empty<OllamaModel>();
        string endpoint = ollama.Endpoint;
        var service = new OllamaService(() => endpoint);

        try
        {
            available = await service.IsAvailableAsync();
            if (available)
            {
                using var cts = new CancellationTokenSource(ProviderAdminTimeout);
                models = await service.ListModelsAsync(cts.Token);
            }
        }
        catch (Exception ex)
        {
            DeckleLlmSource.Log.OllamaRefreshSkipped(ExceptionTypeName.Of(ex), ex.Message);
            available = false;
            models = Array.Empty<OllamaModel>();
        }

        if (generation != _refreshGeneration) return;
        ApplyOllamaState(ollama, available, models, service);
    }

    private void ApplyOllamaState(LlmProvider? ollama, bool available,
        IReadOnlyList<OllamaModel> models, OllamaService? service = null)
    {
        if (ollama is not null)
            OllamaStatusBar.Message = Loc.Get("Settings_OllamaStatusMessage");

        _context.Service = service;
        _context.Available = available;
        _context.Models = models;

        OllamaStatusBar.IsOpen = ollama is not null && !available;
        GateModelsSection();

        _context.RaiseStateChanged();
    }

    private void GateModelsSection()
    {
        bool shown = _context.Service is not null && _context.Available;
        ModelsSection.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
    }

    private static async Task RefreshParagraphAvailabilityAsync()
    {
        try { await ParagraphRewriteAvailabilityMonitor.Instance.RefreshAsync(); }
        catch (Exception ex)
        {
            DeckleLlmSource.Log.EndpointRefreshFailed(ExceptionTypeName.Of(ex), ex.Message);
        }
    }

    private void OnBackgroundTapped(object sender, TappedRoutedEventArgs e)
    {
        if (e.OriginalSource is DependencyObject obj && IsInsideComboBox(obj))
            return;
        this.Focus(FocusState.Programmatic);
    }

    private static bool IsInsideComboBox(DependencyObject node)
    {
        while (node is not null)
        {
            if (node is ComboBox) return true;
            node = VisualTreeHelper.GetParent(node);
        }
        return false;
    }

    private async void ResetAll_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            LlmSettingsService.Instance.Replace(LlmResetDefaults.From(LlmSettingsService.Instance.Current));
            Hydrate();
            await RefreshProvidersAsync();
        }
        catch (Exception ex)
        {
            DeckleLlmSource.Log.ResetAllFailed(ExceptionTypeName.Of(ex), ex.Message);
        }
    }
}
