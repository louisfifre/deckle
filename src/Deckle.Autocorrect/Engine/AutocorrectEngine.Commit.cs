using Deckle.Autocorrect;
using Deckle.Diagnostics;
using Deckle.Input;
using System.Diagnostics.Tracing;

namespace Deckle.Autocorrect;

public sealed partial class AutocorrectEngine
{
    private void OnWordCommitted(WordCommit commit)
    {
        bool rollupEnabled = IsActivityRollupEnabled();
        if (rollupEnabled) _rollupCommits++;

        var surface = _surface;
        var settings = _settings();

        if (!settings.Enabled || !surface.IsTextEditable || surface.IsPassword)
        {
            if (rollupEnabled) _rollupGated++;
            MaybeRollup(commit.TimestampMs, rollupEnabled);
            return;
        }

        bool enabledHere = IsEnabledFor(settings, surface.ProcessName);
        bool undecided = !IsDecided(settings, surface.ProcessName);

        if (!enabledHere && !undecided)
        {
            if (rollupEnabled) _rollupGated++;
            MaybeRollup(commit.TimestampMs, rollupEnabled);
            return;
        }

        var leftContext = commit.PreviousWord is null
            ? Array.Empty<string>()
            : commit.PreviousPreviousWord is null
                ? new[] { commit.PreviousWord }
                : new[] { commit.PreviousPreviousWord, commit.PreviousWord };

        var decision = commit.Reopened ? null : _policy.Evaluate(commit.Word, leftContext);

        if (decision is not null
            && _dictionary?.IsSuppressed(decision.Original, decision.Replacement) == true)
        {
            decision = null;
        }

        if (enabledHere)
        {
            bool surfaceKnown = true;

            if (decision is null)
                RecordCommitLearning(commit.Word);
            else
                surfaceKnown = ApplyCorrection(commit, decision);

            if (decision is null && surfaceKnown)
            {
                surfaceKnown = TryApplyMistouchRepair(commit);
            }

            if (!surfaceKnown)
            {
                _tracker.NotifyExternalMutation();
                MaybeRollup(commit.TimestampMs, rollupEnabled);
                return;
            }
        }
        else
        {
            if (decision is not null)
                MaybeSuggestEnrollment(surface.ProcessName);
            if (rollupEnabled) _rollupGated++;
        }

        MaybeRollup(commit.TimestampMs, rollupEnabled);
    }

    private bool ApplyCorrection(WordCommit commit, CorrectionDecision decision)
    {
        string boundary = WordBoundaries.DisplaySeparator(commit.Boundary);
        string current = decision.Original + boundary;
        string target = decision.Replacement + boundary;
        var plan = InjectionPlan.Compute(current, target);

        if (_injector.Replace(current, target))
        {
            OnInjectionSucceeded();
            _tracker.ReplaceLastCommitted(decision.Replacement);
            if (IsActivityRollupEnabled()) _rollupCorrections++;
            DeckleAutocorrectSource.Log.CorrectionApplied();
            LogCorrectionDetail(decision, plan.Backspaces);
            CorrectionApplied?.Invoke(decision);
            return true;
        }

        OnInjectionFailed(plan.Backspaces, plan.Text.Length);
        InjectionFailed?.Invoke(decision.Original, decision.Replacement);
        return false;
    }

    private bool TryApplyMistouchRepair(WordCommit commit)
    {
        if (_mistouch is null) return true;
        MistouchFamilyCorrector.SpanRepair? repair = _mistouch.Evaluate(commit);
        if (repair is null) return true;
        if (_dictionary?.IsSuppressed(repair.Original, repair.Replacement) == true) return true;

        string boundary = WordBoundaries.DisplaySeparator(commit.Boundary);
        string current = repair.Original + boundary;
        string target = repair.Replacement + boundary;
        var plan = InjectionPlan.Compute(current, target);
        var decision = new CorrectionDecision(
            repair.Original, repair.Replacement, CorrectionReason.MistouchFamily);

        if (_injector.Replace(current, target))
        {
            OnInjectionSucceeded();
            if (IsActivityRollupEnabled()) _rollupCorrections++;
            DeckleAutocorrectSource.Log.CorrectionApplied();
            LogCorrectionDetail(decision, plan.Backspaces);
            CorrectionApplied?.Invoke(decision);
            return true;
        }

        OnInjectionFailed(plan.Backspaces, plan.Text.Length);
        InjectionFailed?.Invoke(repair.Original, repair.Replacement);
        return false;
    }

    private void OnInjectionFailed(int backspaces, int textLength)
    {
        _injectionFailures++;
        _lastInjectionBackspaces = backspaces;
        _lastInjectionTextLength = textLength;
        if (_injectionIncidentOpen) return;

        _injectionIncidentOpen = true;
        DeckleAutocorrectSource.Log.InjectionFailing(_injector.LastWin32Error);
        DeckleAutocorrectSource.Log.InjectionEpisodeDetail(
            "opened", _injectionFailures, backspaces, textLength);
    }

    private void OnInjectionSucceeded()
    {
        if (!_injectionIncidentOpen) return;

        DeckleAutocorrectSource.Log.InjectionRecovered();
        DeckleAutocorrectSource.Log.InjectionEpisodeDetail(
            "recovered", _injectionFailures,
            _lastInjectionBackspaces, _lastInjectionTextLength);
        _injectionIncidentOpen = false;
        _injectionFailures = 0;
        _lastInjectionBackspaces = 0;
        _lastInjectionTextLength = 0;
    }

    private bool IsProtectedWord(string lowerForm) =>
        _french?.Contains(lowerForm) == true
        || _english?.Contains(lowerForm) == true
        || _adopted?.IsAdopted(lowerForm) == true;

    private void OnWordEdited(WordEdit edit)
    {
        var surface = _surface;
        var settings = _settings();
        if (!settings.Enabled || !surface.IsTextEditable || surface.IsPassword)
            return;

        if (!IsEnabledFor(settings, surface.ProcessName))
            return;

        if (IsActivityRollupEnabled()) _rollupReEdited++;

        string o = edit.Original, r = edit.Replacement;
        _dictionary?.RecordReEdit(o);

        if (!string.Equals(o, r, StringComparison.Ordinal)
            && AccentFolding.Fold(o) == AccentFolding.Fold(r)
            && AccentFolding.HasDiacritics(r)
            && !AccentFolding.HasDiacritics(o))
        {
            _dictionary?.RecordManualAccentFix(o.ToLowerInvariant(), r.ToLowerInvariant());
            if (IsActivityRollupEnabled()) _rollupLearning++;
            DeckleAutocorrectSource.Log.LearningSignal("manual_accent_fix");
        }

    }

    private void RecordCommitLearning(string word)
    {
        if (_dictionary is null) return;
        if (word.Length < 2 || word.Length > 30) return;
        if (word.EndsWith('\'')) return;
        foreach (char c in word)
            if (!char.IsLetter(c) && c != '-' && c != '\'') return;

        string lower = word.ToLowerInvariant();
        if (_french?.Contains(lower) == true) return;
        if (_english?.Contains(lower) == true) return;

        if (!_dictionary.RecordCommit(word))
            return;
        if (IsActivityRollupEnabled()) _rollupLearning++;
        DeckleAutocorrectSource.Log.LearningSignal("commit");
    }
}
