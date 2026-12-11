using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Navigation;
using Deckle.Catalog;

namespace Deckle.Transcription.Views;

public sealed partial class LexiconPage : Page
{
    public TranscriptionViewModel ViewModel { get; } = new();

    private readonly SettingsComposer _composer;

    public LexiconPage()
    {
        InitializeComponent();
        NavigationCacheMode = NavigationCacheMode.Required;

        _composer = new SettingsComposer(BoostHost, ViewModel);
        _composer.Compose(ViewModel.LexiconSettingsManifest);
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        ViewModel.Load();
    }

    private void WordBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != Windows.System.VirtualKey.Enter) return;
        e.Handled = true;
        ViewModel.AddLexiconWordCommand.Execute(null);
    }
}
