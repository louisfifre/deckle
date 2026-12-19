using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Deckle.Catalog;

namespace Deckle.Settings;

// ── LexiconPage ───────────────────────────────────────────────────────────────
//
// The words Deckle keeps, at the root of the rail because they serve dictation
// and autocorrect alike: each present module lends its sections through
// LexiconRegistry. A section reloads its own model each time it enters the
// tree, so this cached page needs no reload of its own. No Reset all: the
// words are the person's data, and each switch carries its own reset.
public sealed partial class LexiconPage : Page
{
    public LexiconPage()
    {
        InitializeComponent();
        NavigationCacheMode = NavigationCacheMode.Required;

        // The sections sit beside the header in its own panel: a section's top
        // gap reads its preceding sibling there.
        foreach (LexiconContribution contribution in LexiconRegistry.Contributions)
            Sections.Children.Add(contribution.Create());
    }
}
