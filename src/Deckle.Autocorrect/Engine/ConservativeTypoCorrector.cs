namespace Deckle.Autocorrect;

public sealed class ConservativeTypoCorrector : ICorrectionPolicy
{
    private readonly IFrequencyLexicon _french;
    private readonly IFrequencyLexicon? _english;
    private readonly IPersonalLexicon? _personal;
    private readonly AccentIndex? _accentIndex;

    private const int MinWordLength = 3;

    private const double MinFrequencyPerMillion = 2.0;

    private const double DominanceRatio = 5.0;

    private const int Edits2MinWordLength = 6;

    private const double Edits2MinFrequencyPerMillion = 30.0;

    private const double Edits2DominanceRatio = 12.0;

    public ConservativeTypoCorrector(
        IFrequencyLexicon french,
        IFrequencyLexicon? english = null,
        IPersonalLexicon? personal = null,
        AccentIndex? accentIndex = null)
    {
        _french = french;
        _english = english;
        _personal = personal;
        _accentIndex = accentIndex;
    }

    public CorrectionDecision? Evaluate(
        string word,
        IReadOnlyList<string> leftContext,
        CorrectionTrace? trace = null)
    {
        StageTrace? st = trace?.Open(CorrectionTrace.StageNames.Typo);

        if (word.Length < MinWordLength)
            return Abstain(st, CorrectionTrace.Reasons.TooShort);

        foreach (char c in word)
            if (!char.IsLetter(c))
                return Abstain(st, CorrectionTrace.Reasons.NonWordChar);

        if (WordShape.HasInternalUpper(word))
            return Abstain(st, CorrectionTrace.Reasons.InternalCaps);
        if (AccentFolding.HasDiacritics(word))
            return Abstain(st, CorrectionTrace.Reasons.AlreadyAccented);

        if (leftContext.Count > 0 && WordShape.IsTitleCase(word))
            return Abstain(st, CorrectionTrace.Reasons.ProperNounGuard);

        string lower = word.ToLowerInvariant();

        if (_english?.Contains(lower) == true)
            return Abstain(st, CorrectionTrace.Reasons.ValidEnglish);
        if (_personal?.IsAdopted(lower) == true)
            return Abstain(st, CorrectionTrace.Reasons.UserAdopted);

        if (_french.Contains(lower))
            return Abstain(st, CorrectionTrace.Reasons.ValidFrench);

        var near = ValidNeighbours(lower, twoEdits: false);
        if (near.Count > 0)
        {
            if (_accentIndex is not null
                && _accentIndex.VariantsOf(lower) is { Count: > 0 } accents
                && near[0].Frequency < accents[0].FrequencyPerMillion * DominanceRatio)
                return Abstain(st, CorrectionTrace.Reasons.AccentFoldPreferred);

            return Decide(word, near, MinFrequencyPerMillion, DominanceRatio,
                st, CorrectionTrace.Reasons.TypoNear);
        }

        if (lower.Length >= Edits2MinWordLength
            && lower.Length <= Edits2MaxWordLength)
        {
            var far = ValidNeighbours(lower, twoEdits: true);
            if (far.Count > 0)
                return Decide(
                    word, far, Edits2MinFrequencyPerMillion, Edits2DominanceRatio,
                    st, CorrectionTrace.Reasons.TypoFar);
        }

        return Abstain(st, CorrectionTrace.Reasons.NoNeighbour);
    }

    private static CorrectionDecision? Abstain(StageTrace? st, string reason)
    {
        st?.Abstain(reason);
        return null;
    }
    private const int Edits2MaxWordLength = 14;

    private readonly record struct Candidate(string Form, double Frequency);

    private CorrectionDecision? Decide(
        string word, List<Candidate> candidates, double minFrequency, double dominanceRatio,
        StageTrace? st, string fireReason)
    {
        Candidate top = candidates[0];
        TraceEvidence(candidates, minFrequency, dominanceRatio, st);

        if (top.Frequency < minFrequency)
            return Abstain(st, CorrectionTrace.Reasons.TooRare);

        if (candidates.Count >= 2 && top.Frequency < candidates[1].Frequency * dominanceRatio)
            return Abstain(st, CorrectionTrace.Reasons.NotDominant);

        st?.Fire(fireReason);
        return new CorrectionDecision(
            word, CasePattern.Apply(word, top.Form), CorrectionReason.TypoCorrection);
    }

    private static void TraceEvidence(
        List<Candidate> candidates,
        double minFrequency,
        double dominanceRatio,
        StageTrace? st)
    {
        if (st is null)
            return;

        foreach (Candidate candidate in candidates)
            st.AddCandidate(candidate.Form, candidate.Frequency, CorrectionTrace.Sources.Index);

        double ratio = candidates.Count >= 2 && candidates[1].Frequency > 0.0
            ? candidates[0].Frequency / candidates[1].Frequency
            : double.PositiveInfinity;
        st.Gauge("top_freq", candidates[0].Frequency)
          .Gauge("top_freq_min", minFrequency)
          .Gauge("dominance", ratio)
          .Gauge("dominance_min", dominanceRatio);
    }

    private List<Candidate> ValidNeighbours(string w, bool twoEdits)
    {
        var generated = new HashSet<string>(StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var found = new List<Candidate>();

        void Add(string form, double frequency)
        {
            if (form.Length == 0 || form == w || !seen.Add(form)) return;
            found.Add(new Candidate(form, frequency));
        }

        void Consider(string candidate)
        {
            if (candidate.Length == 0 || candidate == w || !generated.Add(candidate)) return;
            if (_french.Contains(candidate))
                Add(candidate, _french.FrequencyOf(candidate));

            if (_accentIndex is null) return;
            foreach (AccentVariant variant in _accentIndex.VariantsOf(candidate))
                Add(variant.Form, variant.FrequencyPerMillion);
        }

        if (!twoEdits)
        {
            foreach (string e in Edits1(w))
                Consider(e);
        }
        else
        {
            foreach (string e1 in Edits1(w))
                foreach (string e2 in Edits1(e1))
                    Consider(e2);
        }

        found.Sort(static (x, y) => y.Frequency.CompareTo(x.Frequency));
        return found;
    }
    private static IEnumerable<string> Edits1(string w)
    {
        int n = w.Length;

        for (int i = 0; i < n; i++)
            yield return w.Remove(i, 1);

        for (int i = 0; i < n - 1; i++)
        {
            char[] a = w.ToCharArray();
            (a[i], a[i + 1]) = (a[i + 1], a[i]);
            yield return new string(a);
        }

        for (int i = 0; i < n; i++)
        {
            foreach (char c in QwertyAdjacency.Neighbours(w[i]))
            {
                char[] a = w.ToCharArray();
                a[i] = c;
                yield return new string(a);
            }
        }

        for (int i = 0; i <= n; i++)
            for (char c = 'a'; c <= 'z'; c++)
                yield return w.Insert(i, c.ToString());
    }
}
