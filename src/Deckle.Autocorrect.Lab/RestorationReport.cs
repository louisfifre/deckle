using System.Text;
using Deckle.Autocorrect;

namespace Deckle.Autocorrect.Lab;

public sealed class RestorationReport
{
    public long TotalTokens { get; set; }

    public long AccentedRef { get; set; }
    public long Restored { get; set; }
    public long Missed { get; set; }
    public long WrongForm { get; set; }

    public long BareRef { get; set; }
    public long Untouched { get; set; }
    public long FalseCorrections { get; set; }

    public IReadOnlyDictionary<CorrectionReason, StageTally> ByStage { get; set; } =
        new Dictionary<CorrectionReason, StageTally>();

    public IReadOnlyList<(string Word, long Count)> TopMissed { get; set; } =
        Array.Empty<(string, long)>();
    public IReadOnlyList<(string Word, long Count)> TopWrongForm { get; set; } =
        Array.Empty<(string, long)>();
    public IReadOnlyList<(string Word, long Count)> TopFalseCorrections { get; set; } =
        Array.Empty<(string, long)>();

    public long EmittedCorrections => Restored + WrongForm + FalseCorrections;

    public long Corruptions => WrongForm + FalseCorrections;

    public double Precision =>
        EmittedCorrections == 0 ? double.NaN : (double)Restored / EmittedCorrections;

    public double RestorationRecall =>
        AccentedRef == 0 ? double.NaN : (double)Restored / AccentedRef;

    public double FalseCorrectionRate =>
        BareRef == 0 ? double.NaN : (double)FalseCorrections / BareRef;

    public double WordAccuracy =>
        TotalTokens == 0 ? double.NaN : (double)(Restored + Untouched) / TotalTokens;

    public string FormatConsole()
    {
        var sb = new StringBuilder();
        sb.AppendLine("Restoration evaluation");
        sb.AppendLine("──────────────────────────────────────────────");
        sb.AppendLine($"  total tokens          {TotalTokens,12:N0}");
        sb.AppendLine();
        sb.AppendLine($"  PRECISION             {Pct(Precision),12}   when it acts, share correct — target ~100%");
        sb.AppendLine($"    emitted corrections {EmittedCorrections,12:N0}");
        sb.AppendLine($"      restored          {Restored,12:N0}");
        sb.AppendLine($"      wrong form        {WrongForm,12:N0}");
        sb.AppendLine($"      false correction  {FalseCorrections,12:N0}");
        sb.AppendLine();
        sb.AppendLine($"  RECALL                {Pct(RestorationRecall),12}   of accents needed, share restored");
        sb.AppendLine($"    accented reference  {AccentedRef,12:N0}");
        sb.AppendLine($"      restored          {Restored,12:N0}");
        sb.AppendLine($"      missed (bare)      {Missed,12:N0}");
        sb.AppendLine($"      wrong form        {WrongForm,12:N0}");
        sb.AppendLine();
        sb.AppendLine($"  FALSE-CORR. RATE      {Pct(FalseCorrectionRate),12}   correct words wrecked — drive to 0");
        sb.AppendLine($"    bare reference      {BareRef,12:N0}");
        sb.AppendLine($"      untouched         {Untouched,12:N0}");
        sb.AppendLine($"      false corrections {FalseCorrections,12:N0}");
        sb.AppendLine("──────────────────────────────────────────────");

        AppendStages(sb);

        sb.AppendLine();
        sb.AppendLine($"  (diagnostic) word accuracy {Pct(WordAccuracy),12}   blends recall + harm — not a verdict");

        AppendTop(sb, "Top missed", TopMissed);
        AppendTop(sb, "Top wrong form", TopWrongForm);
        AppendTop(sb, "Top false corrections", TopFalseCorrections);
        return sb.ToString();
    }

    private void AppendStages(StringBuilder sb)
    {
        if (ByStage.Count == 0)
            return;
        sb.AppendLine();
        sb.AppendLine("  by correction stage         acted     correct       wrong");
        foreach (var (reason, t) in ByStage)
            sb.AppendLine($"    {reason,-22}{t.Acted,8:N0}{t.Correct,12:N0}{t.Wrong,12:N0}");
    }

    private static string Pct(double v) =>
        double.IsNaN(v) ? "N/A" : v.ToString("P2");

    private static void AppendTop(StringBuilder sb, string title, IReadOnlyList<(string Word, long Count)> list)
    {
        if (list.Count == 0)
            return;
        sb.AppendLine();
        sb.AppendLine($"{title}:");
        foreach (var (word, count) in list)
            sb.AppendLine($"  {count,6:N0}  {word}");
    }
}

public sealed class StageTally
{
    public long Acted { get; set; }
    public long Correct { get; set; }
    public long Wrong { get; set; }
}
