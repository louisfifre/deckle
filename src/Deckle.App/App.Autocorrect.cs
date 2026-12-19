using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using Deckle.Core;
using Deckle.Autocorrect;
using Deckle.Diagnostics;
using Deckle.Input;
using Deckle.Notifications;

namespace Deckle.App;

public partial class App
{
    private async Task<AutocorrectRuntime?> BuildAutocorrectRuntimeAsync()
    {
        AutocorrectEngine? engine = null;
        PersonalDictionary? dictionary = null;

        try
        {
            var host = _keyboardMouseHost;
            if (host is null)
            {
                DeckleAppSource.Log.AutocorrectUnavailable("input_host_missing");
                return null;
            }

            string dataDir = AutocorrectLexiconArtifacts.DataDirectory;
            string frenchPath = Path.Combine(dataDir, AutocorrectLexiconArtifacts.FrenchFileName);
            string pairPath = Path.Combine(dataDir, AutocorrectLexiconArtifacts.PairBigramsFrenchFileName);

            if (!File.Exists(frenchPath))
            {
                DeckleAppSource.Log.AutocorrectUnavailable("lexicon_missing");
                return null;
            }

            var autocorrectSettings = AutocorrectSettingsService.Instance.Current;
            var systemLanguages = SystemLanguages.Current;
            string lexiconKey =
                DomainActivation.EffectiveLexiconKey(autocorrectSettings, systemLanguages);
            IReadOnlyList<DomainPack> activePacks =
                DomainActivation.ActiveIn(autocorrectSettings, systemLanguages);
            IReadOnlyCollection<string> excludedWords = autocorrectSettings.ExcludedWords;

            var loadStopwatch = Stopwatch.StartNew();
            var (french, english, index, context) = await Task.Run(() =>
            {
                var fr = ComposeEffectiveLexicon(frenchPath, dataDir, activePacks, excludedWords);
                var en = new GlobalEnglishLexicon(
                    AutocorrectLexiconArtifacts.LoadGlobalEnglishSeed(dataDir));
                var idx = AccentIndex.Build(fr);
                var ctx = File.Exists(pairPath)
                    ? BigramPairDisambiguator.LoadTsvGz(pairPath, null)
                    : null;
                if (ctx is null)
                    DeckleAppSource.Log.AutocorrectAssetSkipped("pair_bigrams", "file_missing");
                return (fr, en, idx, ctx);
            }).ConfigureAwait(false);
            loadStopwatch.Stop();
            DeckleAutocorrectSource.Log.LexiconLoadComplete(
                loadStopwatch.ElapsedMilliseconds, french.Count);

            string dictPath = Path.Combine(
                AppPaths.GetModuleDirectory("autocorrect"), "personal-dictionary.json");
            var personalWordAdmission = new PersonalWordAdmission(french, index, english);
            dictionary = new PersonalDictionary(
                dictPath,
                wordAdmission: personalWordAdmission.Allows);
            if (dictionary.RemovedOnLoad > 0)
                DeckleAutocorrectSource.Log.PersonalDictionarySanitized(dictionary.RemovedOnLoad);

            var mistouchFamilies = MistouchFamilyStore.Load(Path.Combine(
                AppPaths.GetModuleDirectory("autocorrect"), MistouchFamilyStore.FileName));

            var personal = new PersonalLexiconWithTerms(dictionary, DeclaredLexiconTerms);

            AutocorrectPolicySet policies = AutocorrectPolicySet.Create(
                french,
                english,
                index,
                context,
                personal,
                BuildAutocorrectPersonalVariants(personal));

            engine = new AutocorrectEngine(
                host: host,
                decoder: new KeyDecoder(),
                tracker: new TypedWordTracker(),
                prober: new SurfaceProber(),
                policy: policies.Policy,
                injector: new TextInjector(),
                settings: () => AutocorrectSettingsService.Instance.Current,
                dictionary: dictionary,
                french: french,
                english: english,
                mistouchFamilies: mistouchFamilies,
                adopted: personal);

            engine.EnrollmentSuggested += p => _ = PromptAutocorrectEnrollmentAsync(p);

            var runtime = new AutocorrectRuntime(engine, dictionary, lexiconKey);
            engine = null;
            dictionary = null;
            return runtime;
        }
        catch (Exception ex)
        {
            DeckleAppSource.Log.AutocorrectFailed("build", ExceptionTypeName.Of(ex), ex.Message);
            try
            {
                engine?.Dispose();
            }
            finally
            {
                dictionary?.Dispose();
            }
            return null;
        }
    }

    private static async Task PromptAutocorrectEnrollmentAsync(string process)
    {
        var dispatcher = NotificationDispatcher.Instance;
        if (dispatcher is null) return;

        NotificationResponse? response;
        try
        {
            response = await dispatcher.PromptAsync(
                AutocorrectNotifications.Enroll, bodyArgs: new object?[] { process });
        }
        catch (Exception ex)
        {
            DeckleAppSource.Log.AutocorrectEnrollmentPromptFailed(ExceptionTypeName.Of(ex), ex.Message);
            return;
        }

        if (response is null) return;

        bool enable = response.ActionId == AutocorrectNotifications.EnableAction;

        AutocorrectSettingsService.Instance.SetDecision(process, enable);
    }

    private static FrequencyLexicon ComposeEffectiveLexicon(
        string frenchPath,
        string dataDir,
        IReadOnlyList<DomainPack> activePacks,
        IReadOnlyCollection<string> excludedWords)
    {
        var baseLexicon = FrequencyLexicon.LoadTsvGz(frenchPath);

        var packLexicons = new List<FrequencyLexicon>(activePacks.Count);
        foreach (DomainPack pack in activePacks)
        {
            FrequencyLexicon? forms = pack.TryLoad(dataDir);
            if (forms is null)
            {
                DeckleAppSource.Log.AutocorrectAssetSkipped($"pack:{pack.Id}", "file_missing");
                continue;
            }
            DeckleAutocorrectSource.Log.DomainPackMerged(pack.Id, forms.Count);
            packLexicons.Add(forms);
        }

        return EffectiveLexicon.Compose(baseLexicon, packLexicons, excludedWords);
    }

    private static Func<string, IReadOnlyList<AccentVariant>> BuildAutocorrectPersonalVariants(
        IPersonalLexicon personal)
    {
        return key =>
        {
            List<AccentVariant>? match = null;
            foreach (string word in personal.AdoptedWords)
            {
                if (AccentFolding.Fold(word) != key)
                    continue;
                (match ??= new List<AccentVariant>()).Add(new AccentVariant(word, double.MaxValue));
            }
            return match ?? (IReadOnlyList<AccentVariant>)Array.Empty<AccentVariant>();
        };
    }
}
