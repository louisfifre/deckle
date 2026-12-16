using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Deckle.Localization;

namespace Deckle.Llm.Rewrite.Views;

public sealed partial class LlmPhotoDescriptionSection : UserControl
{
    private const string Module = "Deckle.Llm.Rewrite.Views";

    private static readonly TimeSpan ListingTimeout = TimeSpan.FromSeconds(5);

    private PhotoDescriptionModelSetting? _setting;
    private List<string> _modelNames = [];
    private bool _loading;
    private int _listingVersion;

    public LlmPhotoDescriptionSection()
    {
        InitializeComponent();
    }

    public void Reload()
    {
        _setting = LlmSettingsModule.PhotoDescriptionModel;
        Visibility = _setting is null ? Visibility.Collapsed : Visibility.Visible;
        if (_setting is null) return;

        _loading = true;
        try
        {
            PhotoDescriptionModelPick? pick = _setting.Read();
            List<LlmProvider> local = [.. LlmSettingsService.Instance.Current.Providers
                .Where(p => p.Enabled && p.Kind != LlmProviderKind.Claude && LocalEndpoint.IsLoopback(p.Endpoint))];

            ProviderBox.ItemsSource = local;
            ProviderBox.SelectedItem = local.FirstOrDefault(p => p.Id == pick?.ProviderId);
            ProviderCardDescription(local.Count == 0);
            ModelBox.Text = pick?.Model ?? "";
            ShowModelCard();
            Section.IsResetEnabled = pick is not null;
        }
        finally
        {
            _loading = false;
        }
        _ = ListModelsAsync();
    }

    private void ProviderCardDescription(bool none)
    {
        ProviderCard.Description = none ? Loc.GetFrom(Module, "LlmPhotoDescription_NoLocalProvider") : null!;
    }

    private void ShowModelCard() =>
        ModelCard.Visibility = ProviderBox.SelectedItem is null ? Visibility.Collapsed : Visibility.Visible;

    private void ProviderBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        ShowModelCard();
        if (_loading) return;
        Save();
        _ = ListModelsAsync();
    }

    private async Task ListModelsAsync()
    {
        int version = ++_listingVersion;
        _modelNames = [];
        if (ProviderBox.SelectedItem is not LlmProvider provider) return;
        using var cts = new CancellationTokenSource(ListingTimeout);
        ProviderListing listing = await ProviderModelCatalog.ListAsync(provider, null, cts.Token);
        if (version != _listingVersion) return;
        _modelNames = [.. listing.Names];
    }

    private List<string> Filter(string? query) =>
        string.IsNullOrWhiteSpace(query)
            ? _modelNames
            : [.. _modelNames.Where(n => n.Contains(query.Trim(), StringComparison.OrdinalIgnoreCase))];

    private void ModelBox_GotFocus(object sender, RoutedEventArgs e)
    {
        ModelBox.ItemsSource = Filter(null);
        ModelBox.IsSuggestionListOpen = _modelNames.Count > 0;
    }

    private void ModelBox_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason != AutoSuggestionBoxTextChangeReason.UserInput) return;
        sender.ItemsSource = Filter(sender.Text);
    }

    private void ModelBox_SuggestionChosen(AutoSuggestBox sender, AutoSuggestBoxSuggestionChosenEventArgs args)
    {
        if (args.SelectedItem is string selected) sender.Text = selected;
    }

    private void ModelBox_QuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        sender.Text = args.ChosenSuggestion as string ?? args.QueryText ?? "";
        Save();
    }

    private void ModelBox_LostFocus(object sender, RoutedEventArgs e) => Save();

    private void Save()
    {
        if (_setting is null) return;
        string model = ModelBox.Text?.Trim() ?? "";
        PhotoDescriptionModelPick? pick = ProviderBox.SelectedItem is LlmProvider provider && model.Length > 0
            ? new PhotoDescriptionModelPick(provider.Id, model)
            : null;
        if (pick == _setting.Read()) return;
        _setting.Write(pick);
        Section.IsResetEnabled = pick is not null;
    }

    private void Reset_Click(object sender, RoutedEventArgs e)
    {
        _setting?.Write(null);
        Reload();
    }
}
