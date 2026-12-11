using System;
using System.Collections.Generic;
using Deckle.Modules;
using Deckle.Transcription;
using Deckle.Transcription.Lexicon;

namespace Deckle.App;

public partial class App
{
    private static IEnumerable<string> DeclaredLexiconTerms() =>
        ModulePresence.IsPresent(ModuleIds.Transcription)
            ? LexiconTerms.Merge(TranscriptionSettingsService.Instance.Current.Lexicon?.Terms)
            : Array.Empty<string>();
}
