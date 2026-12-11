using Deckle.Autocorrect;

namespace Deckle.Autocorrect;

public sealed class DiacriticsRestorer : ICorrectionPolicy
{
    private readonly IFrequencyLexicon _french;
    private readonly IFrequencyLexicon? _english;
    private readonly AccentIndex _index;
    private readonly IPairDisambiguator? _context;
    private readonly IPersonalLexicon? _personal;
    private readonly Func<string, IReadOnlyList<AccentVariant>>? _personalVariants;

    private const int MinWordLength = 2;

    private const double DominanceRatio = 20.0;

    private const double MinDominantFrequencyPerMillion = 1.0;

    public DiacriticsRestorer(
        IFrequencyLexicon french,
        IFrequencyLexicon? english,
        AccentIndex index,
        IPairDisambiguator? context = null,
        IPersonalLexicon? personal = null,
        Func<string, IReadOnlyList<AccentVariant>>? personalVariants = null)
    {
        _french = french;
        _english = english;
        _index = index;
        _context = context;
        _personal = personal;
        _personalVariants = personalVariants;
    }

    public CorrectionDecision? Evaluate(string word, IReadOnlyList<string> leftContext, CorrectionTrace? trace = null)
    {
        StageTrace? st = trace?.Open(CorrectionTrace.StageNames.Diacritics);

        if (word.Length < MinWordLength)
            return Abstain(st, CorrectionTrace.Reasons.TooShort);

        foreach (char c in word)
        {
            if (char.IsDigit(c))
                return Abstain(st, CorrectionTrace.Reasons.HasDigit);

            if (!char.IsLetter(c) && c is not '\'' and not '’' and not '-')
                return Abstain(st, CorrectionTrace.Reasons.NonWordChar);
        }

        if (WordShape.HasInternalUpper(word))
            return Abstain(st, CorrectionTrace.Reasons.InternalCaps);

        if (word[^1] is '\'' or '’')
            return Abstain(st, CorrectionTrace.Reasons.TrailingApostrophe);

        if (AccentFolding.HasDiacritics(word))
            return Abstain(st, CorrectionTrace.Reasons.AlreadyAccented);

        string lower = word.ToLowerInvariant();

        bool literalValid = _french.Contains(lower);
        bool allowDominantValidLiteral = lower == "voila";
        if (literalValid && !allowDominantValidLiteral)
            return Abstain(st, CorrectionTrace.Reasons.ValidFrench);


        if (_english?.Contains(lower) == true)
            return Abstain(st, CorrectionTrace.Reasons.ValidEnglish);

        if (_personal?.IsAdopted(lower) == true)
            return Abstain(st, CorrectionTrace.Reasons.UserAdopted);

        var candidates = BuildCandidates(lower, literalValid, out var fromPersonal);
        st?.WithCandidates(candidates, v =>
            fromPersonal.Contains(v.Form) ? CorrectionTrace.Sources.Personal
            : v.Form == lower             ? CorrectionTrace.Sources.Literal
            :                               CorrectionTrace.Sources.Index);

        if (candidates.Count == 0)
            return Abstain(st, CorrectionTrace.Reasons.NoCandidates);

        if (candidates.Count == 1)
        {
            string form = candidates[0].Form;
            if (form == lower)
                return Abstain(st, CorrectionTrace.Reasons.LiteralSingleton);
            bool personal = fromPersonal.Contains(form);
            st?.Fire(personal ? CorrectionTrace.Reasons.PersonalWord : CorrectionTrace.Reasons.LexicalGate);
            return new CorrectionDecision(word, CasePattern.Apply(word, form),
                personal ? CorrectionReason.PersonalWord : CorrectionReason.LexicalGate);
        }

        if (_context is not null)
        {
            string? chosen = _context.Choose(LowercaseContext(leftContext), candidates, st);
            if (chosen is not null && chosen != lower)
            {
                bool personal = fromPersonal.Contains(chosen);
                st?.Fire(personal ? CorrectionTrace.Reasons.PersonalWord : CorrectionTrace.Reasons.ContextPair);
                return new CorrectionDecision(word, CasePattern.Apply(word, chosen),
                    personal ? CorrectionReason.PersonalWord : CorrectionReason.ContextPair);
            }
            if (chosen is not null)
                return Abstain(st, CorrectionTrace.Reasons.ContextKeptLiteral);
        }

        if (literalValid && !allowDominantValidLiteral)
            return Abstain(st, CorrectionTrace.Reasons.ContextKeptLiteral);

        AccentVariant top = candidates[0];
        AccentVariant second = candidates[1];
        double ratio = second.FrequencyPerMillion > 0.0
            ? top.FrequencyPerMillion / second.FrequencyPerMillion
            : double.PositiveInfinity;
        st?.Gauge("dominance", ratio)
          .Gauge("dominance_min", DominanceRatio)
          .Gauge("top_freq", top.FrequencyPerMillion)
          .Gauge("top_freq_min", MinDominantFrequencyPerMillion);
        bool dominant =
            second.FrequencyPerMillion > 0.0
            && ratio >= DominanceRatio
            && top.FrequencyPerMillion >= MinDominantFrequencyPerMillion;
        if (dominant)
        {
            st?.Fire(CorrectionTrace.Reasons.FrequencyDominance);
            return new CorrectionDecision(
                word,
                CasePattern.Apply(word, top.Form),
                CorrectionReason.FrequencyDominance);
        }

        return Abstain(st, CorrectionTrace.Reasons.NotDominant);
    }

    private static CorrectionDecision? Abstain(StageTrace? st, string reason)
    {
        st?.Abstain(reason);
        return null;
    }

    private List<AccentVariant> BuildCandidates(
        string lower, bool literalValid, out HashSet<string> fromPersonal)
    {
        fromPersonal = new HashSet<string>(StringComparer.Ordinal);

        var merged = new List<AccentVariant>(_index.VariantsOf(lower));
        if (literalValid)
            merged.Add(new AccentVariant(lower, _french.FrequencyOf(lower)));

        if (_personalVariants is not null)
        {
            foreach (var pv in _personalVariants(lower))
            {
                int existing = merged.FindIndex(v => v.Form == pv.Form);
                if (existing >= 0)
                    merged[existing] = pv;
                else
                    merged.Add(pv);
                fromPersonal.Add(pv.Form);
            }
        }

        var kept = new List<AccentVariant>(merged.Count);
        foreach (var v in merged)
        {
            if (_personal?.IsSuppressed(lower, v.Form.ToLowerInvariant()) == true)
            {
                fromPersonal.Remove(v.Form);
                continue;
            }
            kept.Add(v);
        }

        kept.Sort(static (a, b) => b.FrequencyPerMillion.CompareTo(a.FrequencyPerMillion));
        return kept;
    }

    private static IReadOnlyList<string> LowercaseContext(IReadOnlyList<string> context)
    {
        if (context.Count == 0)
            return context;
        var lower = new string[context.Count];
        for (int i = 0; i < context.Count; i++)
            lower[i] = context[i].ToLowerInvariant();
        return lower;
    }
}
