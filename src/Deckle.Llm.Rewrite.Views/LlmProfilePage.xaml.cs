using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Deckle.Catalog;
using Deckle.Localization;

namespace Deckle.Llm.Rewrite.Views;

public sealed record LlmProfilePageArgs(LlmProfilesSection Owner, ProfileViewModel Profile);

public sealed partial class LlmProfilePage : Page
{
    private LlmProfilesSection? _owner;

    public ProfileViewModel Profile { get; private set; } = new();

    public LlmProfilePage()
    {
        InitializeComponent();
        Header.ParentPageTag = LlmSettingsModule.PageTag;
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (e.Parameter is not LlmProfilePageArgs args) return;

        _owner = args.Owner;
        Profile = args.Profile;
        Bindings.Update();

        ShowName();
        Profile.PropertyChanged += OnProfilePropertyChanged;

        ProviderBox.ItemsSource = _owner.ProviderOptions;
        ProviderBox.SelectedValue = Profile.ProviderId;

        ComposeCards();

        if (Profile.IsNew)
            Loaded += FocusNameOnce;
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        base.OnNavigatedFrom(e);
        Profile.PropertyChanged -= OnProfilePropertyChanged;
    }

    private void FocusNameOnce(object sender, RoutedEventArgs e)
    {
        Loaded -= FocusNameOnce;
        NameBox.Focus(FocusState.Programmatic);
    }

    private void OnProfilePropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ProfileViewModel.Name)) ShowName();
    }

    private void ShowName() =>
        Header.Title = string.IsNullOrWhiteSpace(Profile.Name)
            ? Loc.GetFrom("Deckle.Llm.Rewrite.Views", "LlmProfilePage_UntitledTitle")
            : Profile.Name.Trim();

    private void ComposeCards()
    {
        if (_owner is null) return;
        var host = new StackPanel();
        new SettingsComposer(host, Profile).Compose(_owner.ProfileCards(Profile));

        int at = Cards.Children.IndexOf(RemoveCard);
        while (host.Children.Count > 0)
        {
            UIElement card = host.Children[0];
            host.Children.RemoveAt(0);
            Cards.Children.Insert(at++, card);
        }
    }

    private void NameBox_TextChanged(object sender, TextChangedEventArgs e) =>
        Profile.Name = ((TextBox)sender).Text;

    private void PromptBox_TextChanged(object sender, TextChangedEventArgs e) =>
        Profile.SystemPrompt = ((TextBox)sender).Text.ReplaceLineEndings("\n");

    private void ProviderBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ProviderBox.SelectedItem is not ProviderOption option || option.Id == Profile.ProviderId) return;
        Profile.ProviderId = option.Id;
        LlmProfilesSection.ApplyProvider(Profile);
    }

    private void ModelBox_GotFocus(object sender, RoutedEventArgs e)
    {
        if (_owner is null) return;
        var box = (AutoSuggestBox)sender;
        box.ItemsSource = _owner.FilterModels(Profile, box.Text);
        box.IsSuggestionListOpen = true;
    }

    private void ModelBox_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason != AutoSuggestionBoxTextChangeReason.UserInput || _owner is null) return;
        Profile.Model = sender.Text ?? string.Empty;
        sender.ItemsSource = _owner.FilterModels(Profile, sender.Text);
    }

    private void ModelBox_SuggestionChosen(AutoSuggestBox sender, AutoSuggestBoxSuggestionChosenEventArgs args)
    {
        if (args.SelectedItem is string selected) Profile.Model = selected;
    }

    private void ModelBox_QuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args) =>
        Profile.Model = (args.ChosenSuggestion as string ?? args.QueryText) ?? string.Empty;

    private async void RemoveButton_Click(object sender, RoutedEventArgs e)
    {
        if (_owner is null) return;
        if (await _owner.RemoveProfileAsync(Profile, XamlRoot))
            SettingsNavigation.GoToPage?.Invoke(LlmSettingsModule.PageTag);
    }
}
