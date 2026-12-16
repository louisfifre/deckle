using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using Deckle.Autocorrect;

namespace Deckle.Autocorrect.Lab;

public static partial class LexiconBuilder
{
    internal static void WriteLexicon(string outPath, Dictionary<string, double> map)
    {
        var forms = new List<string>(map.Keys);
        forms.Sort(StringComparer.Ordinal);

        using var file = File.Create(outPath);
        using var gz = new GZipStream(file, CompressionLevel.Optimal);
        using var writer = new StreamWriter(gz, new UTF8Encoding(false));
        foreach (string form in forms)
            writer.Write($"{form}\t{map[form].ToString("0.####", CultureInfo.InvariantCulture)}\n");
    }

    private static void SelfCheck(string frenchOut, string englishOut, string globishOut)
    {
        Console.WriteLine();
        Console.WriteLine("Self-check (reload via FrequencyLexicon.LoadTsvGz):");

        var fr = FrequencyLexicon.LoadTsvGz(frenchOut);
        Console.WriteLine($"  French  count           {fr.Count,12:N0}");
        Console.WriteLine($"    freq(français)        {fr.FrequencyOf("français"),12:N4}");
        Console.WriteLine($"    freq(école)           {fr.FrequencyOf("école"),12:N4}");
        Console.WriteLine($"    freq(captes)          {fr.FrequencyOf("captes"),12:N4}");
        Console.WriteLine($"    freq(renommes)        {fr.FrequencyOf("renommes"),12:N4}");

        var en = FrequencyLexicon.LoadTsvGz(englishOut);
        Console.WriteLine($"  English count           {en.Count,12:N0}");
        Console.WriteLine($"    freq(the)             {en.FrequencyOf("the"),12:N4}");

        if (File.Exists(globishOut))
        {
            var globish = FrequencyLexicon.LoadTsvGz(globishOut);
            Console.WriteLine($"  Globish count           {globish.Count,12:N0}");
            Console.WriteLine($"    freq(greenwashing)    {globish.FrequencyOf("greenwashing"),12:N4}");
            Console.WriteLine($"    freq(the)             {globish.FrequencyOf("the"),12:N4}");
        }
        else
        {
            Console.WriteLine("  Globish count                    absent");
        }

        Console.WriteLine();
        Console.WriteLine("File sizes:");
        Console.WriteLine($"  {Path.GetFileName(frenchOut),-24}{new FileInfo(frenchOut).Length,12:N0} bytes");
        Console.WriteLine($"  {Path.GetFileName(englishOut),-24}{new FileInfo(englishOut).Length,12:N0} bytes");
        if (File.Exists(globishOut))
            Console.WriteLine($"  {Path.GetFileName(globishOut),-24}{new FileInfo(globishOut).Length,12:N0} bytes");
    }

    private static bool IsAcceptedForm(string form)
    {
        if (form.Length == 0) return false;
        foreach (char c in form)
            if (!char.IsLetter(c) && c is not '\'' and not '’' and not '-')
                return false;
        return true;
    }

    private static bool IsPureAsciiLower(string word)
    {
        if (word.Length == 0) return false;
        foreach (char c in word)
            if (c is < 'a' or > 'z')
                return false;
        return true;
    }

    private static double ParseFreq(string s) =>
        double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : 0.0;

    private static int IndexOf(string[] cols, string name)
    {
        int i = Array.IndexOf(cols, name);
        if (i < 0) throw new InvalidOperationException($"Lexique header has no '{name}' column.");
        return i;
    }
}
