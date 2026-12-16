using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.UI.Xaml;

namespace Deckle.Catalog;

// ── LexiconContribution ───────────────────────────────────────────────────────
//
// A module's section of the shared Lexicon page, which gathers every word list
// Deckle keeps, for dictation and for autocorrect alike. A module keeps the model
// and the strings of its section; Create builds the section when the page
// composes, never at registration, since a section's model may read its store.
public sealed record LexiconContribution(string Id, int Order, Func<UIElement> Create);

// ── LexiconRegistry ───────────────────────────────────────────────────────────
//
// Lives on the Catalog floor like DiagnosticsRegistry, so a module contributes
// without a reference to the Settings shell and the Lexicon page composes
// without a reference to any module. The composition root registers one
// contribution per section of a present module.
public static class LexiconRegistry
{
    private static readonly object _gate = new();
    private static readonly List<LexiconContribution> _contributions = new();

    public static IReadOnlyList<LexiconContribution> Contributions
    {
        get { lock (_gate) return _contributions.OrderBy(c => c.Order).ToList(); }
    }

    public static void Register(LexiconContribution contribution)
    {
        lock (_gate)
        {
            int existing = _contributions.FindIndex(c => c.Id == contribution.Id);
            if (existing >= 0) _contributions[existing] = contribution;
            else _contributions.Add(contribution);
        }
    }
}
