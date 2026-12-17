using Deckle.Diagnostics;
using Deckle.Transcription.Lexicon;
using Deckle.Transcription.Parakeet.Decoding;

namespace Deckle.Transcription.Parakeet;

public sealed partial class ParakeetBackend
{
    private const float BoostStrength = 2.0f;

    private LexiconSnapshot? _lexicon;

    private sealed record LexiconSnapshot(
        IReadOnlyList<string> Terms,
        bool BoostEnabled,
        ParakeetLoadedModel Model,
        LexiconBoostTree? Boost,
        LexiconRecaser Recaser,
        LexiconHeardForms HeardForms)
    {
        public string Apply(string text, ref int replacements)
        {
            string heard = HeardForms.Apply(text, out int count);
            replacements += count;
            return Recaser.Apply(heard);
        }
    }

    private LexiconSnapshot? TryResolveLexicon(ParakeetLoadedModel model)
    {
        try
        {
            return ResolveLexicon(model);
        }
        catch (Exception ex)
        {
            _lexicon = null;
            DeckleParakeetSource.Log.LexiconUnavailable(ExceptionTypeName.Of(ex), ex.Message);
            return null;
        }
    }

    private LexiconSnapshot ResolveLexicon(ParakeetLoadedModel model)
    {
        LexiconSettings settings = _host.Transcription.Lexicon ?? new LexiconSettings();
        IReadOnlyList<string> terms = LexiconTerms.Merge(settings.Terms);
        var heardForms = new LexiconHeardForms(terms, settings.HeardForms);

        if (_lexicon is { } current
            && ReferenceEquals(current.Model, model)
            && current.BoostEnabled == settings.BoostEnabled
            && current.Terms.SequenceEqual(terms, StringComparer.Ordinal)
            && current.HeardForms.Forms.SequenceEqual(heardForms.Forms))
        {
            return current;
        }

        LexiconBoostTree? boost = settings.BoostEnabled && terms.Count > 0
            ? LexiconBoostTree.Build(terms, TokenTexts(model), BoostStrength)
            : null;
        _lexicon = new LexiconSnapshot(terms, settings.BoostEnabled, model, boost, new LexiconRecaser(terms), heardForms);
        return _lexicon;
    }

    private static string[] TokenTexts(ParakeetLoadedModel model)
    {
        var texts = new string[model.Vocabulary.Count];
        for (int id = 0; id < texts.Length; id++)
        {
            texts[id] = model.Vocabulary.TextOf(id);
        }
        return texts;
    }
}
