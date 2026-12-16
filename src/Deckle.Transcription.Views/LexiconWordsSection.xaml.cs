using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Deckle.Catalog;

namespace Deckle.Transcription.Views;

// The person's own words and the switch of the boost, the first section of the
// Lexicon page. Its own view model reloads from the persisted settings each
// time the section enters the tree, so an edit made on another page is picked
// up and this section never writes a stale copy.
public sealed partial class LexiconWordsSection : UserControl
{
    public static LexiconContribution Contribution(int order) =>
        new("transcription-words", order, () => new LexiconWordsSection());

    public TranscriptionViewModel ViewModel { get; } = new();

    // Held so it lives as long as the section.
    private readonly SettingsComposer _composer;

    public LexiconWordsSection()
    {
        InitializeComponent();

        // Composed before the first Load() so its subscription catches
        // Load()'s refresh.
        _composer = new SettingsComposer(BoostHost, ViewModel);
        _composer.Compose(ViewModel.LexiconSettingsManifest);

        Loaded += (_, _) => ViewModel.Load();
    }

    // Enter adds what is in the box, the gesture a field with an add button
    // promises. The command owns the empty and duplicate cases.
    private void WordBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != Windows.System.VirtualKey.Enter) return;
        e.Handled = true;
        ViewModel.AddLexiconWordCommand.Execute(null);
    }
}
