using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Deckle.Catalog;

namespace Deckle.Transcription.Views;

public sealed partial class LexiconWordsSection : UserControl
{
    public static LexiconContribution Contribution(int order) =>
        new("transcription-words", order, () => new LexiconWordsSection());

    public TranscriptionViewModel ViewModel { get; } = new();

    private readonly SettingsComposer _composer;

    public LexiconWordsSection()
    {
        InitializeComponent();

        _composer = new SettingsComposer(BoostHost, ViewModel);
        _composer.Compose(ViewModel.LexiconSettingsManifest);

        Loaded += (_, _) => ViewModel.Load();
    }

    private void WordBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != Windows.System.VirtualKey.Enter) return;
        e.Handled = true;
        ViewModel.AddLexiconWordCommand.Execute(null);
    }
}
