using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using Deckle.Autocorrect;

namespace Deckle.Autocorrect.Lab;

public static partial class LexiconBuilder
{
    private static void BuildFrench(string sourcePath, string morphalouPath, string outPath)
    {
        using var reader = new StreamReader(sourcePath, Encoding.UTF8);

        string? header = reader.ReadLine()
            ?? throw new InvalidOperationException($"Empty Lexique file: {sourcePath}");
        string[] cols = header.Split('\t');
        int iOrtho = IndexOf(cols, "ortho");
        int iFilms = IndexOf(cols, "freqfilms2");
        int iLivres = IndexOf(cols, "freqlivres");
        var sumFilms = new Dictionary<string, double>(StringComparer.Ordinal);
        var sumLivres = new Dictionary<string, double>(StringComparer.Ordinal);

        long rows = 0, skippedForm = 0;
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            if (line.Length == 0) continue;
            string[] f = line.Split('\t');
            if (f.Length <= Math.Max(iOrtho, Math.Max(iFilms, iLivres))) continue;

            string ortho = f[iOrtho];
            if (!IsAcceptedForm(ortho)) { skippedForm++; continue; }

            double films = ParseFreq(f[iFilms]);
            double livres = ParseFreq(f[iLivres]);

            sumFilms[ortho] = sumFilms.TryGetValue(ortho, out double pf) ? pf + films : films;
            sumLivres[ortho] = sumLivres.TryGetValue(ortho, out double pl) ? pl + livres : livres;
            rows++;
        }

        var final = new Dictionary<string, double>(sumFilms.Count, StringComparer.Ordinal);
        foreach (var (form, films) in sumFilms)
            final[form] = Math.Max(films, sumLivres.GetValueOrDefault(form, 0.0));

        int lexiqueCount = final.Count;
        int morphalouAdded = OverlayMorphalou(final, morphalouPath);

        WriteLexicon(outPath, final);

        Console.WriteLine($"French: kept {lexiqueCount:N0} Lexique forms from {rows:N0} rows "
                        + $"({skippedForm:N0} filtered out).");
        Console.WriteLine(morphalouAdded >= 0
            ? $"        + {morphalouAdded:N0} Morphalou-only forms (epsilon freq) = {final.Count:N0} total."
            : "        Morphalou source not present — French lexicon is Lexique-only.");
    }

    private static int OverlayMorphalou(Dictionary<string, double> french, string morphalouPath)
    {
        if (!File.Exists(morphalouPath))
            return -1;

        var lexiqueFolds = new HashSet<string>(StringComparer.Ordinal);
        foreach (string form in french.Keys)
            lexiqueFolds.Add(AccentFolding.Fold(form));

        var byFold = new Dictionary<string, string?>(StringComparer.Ordinal);
        using (var reader = new StreamReader(morphalouPath, Encoding.UTF8))
        {
            foreach (string graphie in MorphalouReader.ReadInflectedForms(reader))
            {
                string form = graphie.ToLowerInvariant();
                if (!IsAcceptedForm(form) || french.ContainsKey(form))
                    continue;
                string fold = AccentFolding.Fold(form);
                if (lexiqueFolds.Contains(fold))
                    continue;

                if (byFold.TryGetValue(fold, out string? sole))
                {
                    if (sole is not null && sole != form)
                        byFold[fold] = null;
                }
                else
                {
                    byFold[fold] = form;
                }
            }
        }

        int added = 0;
        foreach (var (_, form) in byFold)
        {
            if (form is null)
                continue;
            french[form] = MorphalouEpsilonPerMillion;
            added++;
        }
        return added;
    }
}
