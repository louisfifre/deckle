using System.Globalization;
using System.Text;

namespace Deckle.Autocorrect;

public sealed class CorrectionTrace
{
    private readonly List<StageTrace> _stages = new();
    private bool _suppressed;

    public StageTrace Open(string stage)
    {
        var entry = new StageTrace(stage);
        _stages.Add(entry);
        return entry;
    }

    public IReadOnlyList<StageTrace> Stages => _stages;

    public void MarkSuppressed() => _suppressed = true;

    public string Outcome =>
        _suppressed                    ? Outcomes.Suppressed
        : _stages.Exists(s => s.Fired) ? Outcomes.Corrected
        :                                Outcomes.Literal;

    public StageTrace? Primary
    {
        get
        {
            if (_stages.Count == 0) return null;
            StageTrace? fired = _stages.Find(s => s.Fired);
            if (fired is not null) return fired;

            StageTrace? richest = null;
            foreach (StageTrace s in _stages)
                if (s.Candidates.Count > 0 && (richest is null || s.Candidates.Count > richest.Candidates.Count))
                    richest = s;
            return richest ?? _stages[^1];
        }
    }

    public string PrimaryStage  => Primary?.Stage  ?? StageNames.None;
    public string PrimaryReason => Primary?.Reason ?? Reasons.NotEvaluated;

    public string RenderCandidates() => RenderCandidates(Primary);

    public string RenderGauges() => RenderGauges(Primary);

    public string RenderTrail()
    {
        var sb = new StringBuilder();
        foreach (StageTrace s in _stages)
        {
            if (sb.Length > 0) sb.Append('|');
            sb.Append(s.Stage).Append(':').Append(s.Reason ?? Reasons.NotEvaluated);
        }
        return sb.ToString();
    }

    internal static string RenderCandidates(StageTrace? stage)
    {
        if (stage is null || stage.Candidates.Count == 0) return "";
        var sb = new StringBuilder();
        foreach (TraceCandidate c in stage.Candidates)
        {
            if (sb.Length > 0) sb.Append('|');
            sb.Append(c.Form).Append('@').Append(Num(c.FrequencyPerMillion)).Append('@').Append(c.Source);
        }
        return sb.ToString();
    }

    internal static string RenderGauges(StageTrace? stage)
    {
        if (stage is null || stage.Gauges.Count == 0) return "";
        var sb = new StringBuilder();
        foreach ((string name, double value) in stage.Gauges)
        {
            if (sb.Length > 0) sb.Append('|');
            sb.Append(name).Append('=').Append(Num(value));
        }
        return sb.ToString();
    }

    internal static string Num(double value)
    {
        if (double.IsPositiveInfinity(value)) return "∞";
        if (double.IsNaN(value)) return "nan";
        return value.ToString("0.###", CultureInfo.InvariantCulture);
    }

    public static class Outcomes
    {
        public const string Corrected  = "corrected";
        public const string Literal    = "literal";
        public const string Suppressed = "suppressed";
    }

    public static class StageNames
    {
        public const string Diacritics = "diacritics";
        public const string Typo       = "typo";
        public const string None       = "none";
    }

    public static class Sources
    {
        public const string Index       = "index";
        public const string Literal     = "literal";
        public const string Personal    = "personal";
    }

    public static class Reasons
    {
        public const string NotEvaluated = "not_evaluated";

        public const string TooShort          = "too_short";
        public const string HasDigit          = "has_digit";
        public const string NonWordChar       = "non_word_char";
        public const string InternalCaps      = "internal_caps";
        public const string TrailingApostrophe = "trailing_apostrophe";
        public const string AlreadyAccented   = "already_accented";
        public const string ProperNounGuard   = "proper_noun_guard";

        public const string ValidFrench  = "valid_french";
        public const string ValidEnglish = "valid_english";
        public const string UserAdopted  = "user_adopted";

        public const string NoCandidates       = "no_candidates";
        public const string LiteralSingleton   = "literal_singleton";
        public const string LexicalGate        = "lexical_gate";
        public const string PersonalWord       = "personal_word";
        public const string ContextPair        = "context_pair";
        public const string ContextKeptLiteral = "context_kept_literal";
        public const string BelowMargin        = "below_margin";
        public const string FrequencyDominance = "frequency_dominance";
        public const string NotDominant        = "not_dominant";

        public const string NoNeighbour = "no_neighbour";
        public const string TooRare   = "too_rare";
        public const string TypoNear  = "typo_near";
        public const string TypoFar   = "typo_far";
        public const string AccentFoldPreferred = "accent_fold_preferred";
    }
}

public sealed class StageTrace
{
    internal StageTrace(string stage) => Stage = stage;

    public string Stage { get; }
    public string? Reason { get; private set; }
    public bool Fired { get; private set; }
    public List<TraceCandidate> Candidates { get; } = new();
    public List<(string Name, double Value)> Gauges { get; } = new();

    public StageTrace Abstain(string reason)
    {
        Reason = reason;
        Fired = false;
        return this;
    }

    public StageTrace Fire(string reason)
    {
        Reason = reason;
        Fired = true;
        return this;
    }

    public StageTrace WithCandidates(IEnumerable<AccentVariant> candidates, Func<AccentVariant, string> source)
    {
        foreach (AccentVariant v in candidates)
            Candidates.Add(new TraceCandidate(v.Form, v.FrequencyPerMillion, source(v)));
        return this;
    }

    public StageTrace AddCandidate(string form, double frequencyPerMillion, string source)
    {
        Candidates.Add(new TraceCandidate(form, frequencyPerMillion, source));
        return this;
    }

    public StageTrace Gauge(string name, double value)
    {
        Gauges.Add((name, value));
        return this;
    }
}

public readonly record struct TraceCandidate(string Form, double FrequencyPerMillion, string Source);
