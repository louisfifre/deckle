using System.IO;

namespace Deckle.Autocorrect.Lab;

public static class MorphalouReader
{
    public static IEnumerable<string> ReadInflectedForms(TextReader reader)
    {
        int formColumn = LocateInflectedFormColumn(reader);

        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            if (line.Length == 0)
                continue;

            string[] fields = line.Split(';');
            if (fields.Length <= formColumn)
                continue;

            string form = fields[formColumn];
            if (form.Length > 0)
                yield return form;
        }
    }

    private static int LocateInflectedFormColumn(TextReader reader)
    {
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            string[] fields = line.Split(';');
            int first = Array.IndexOf(fields, "GRAPHIE");
            int last = Array.LastIndexOf(fields, "GRAPHIE");
            if (first >= 0 && last > first)
                return last;
        }

        throw new InvalidOperationException(
            "Morphalou header not found: no line carries two 'GRAPHIE' columns.");
    }
}
