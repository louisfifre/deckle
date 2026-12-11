namespace Deckle.Projects;

public static class ScriptMenuParser
{
    private const int Fields = 5;

    public static IReadOnlyList<ScriptMenuEntry> Parse(string text)
    {
        var order = new List<string>();
        var first = new Dictionary<string, string[]>(StringComparer.Ordinal);
        var variants = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        foreach (string raw in text.Split('\n'))
        {
            string line = raw.TrimEnd('\r');
            string[] fields = line.Split('\t');
            if (fields.Length != Fields) continue;

            string id = fields[0].Trim();
            if (id.Length == 0) continue;

            if (!first.ContainsKey(id))
            {
                order.Add(id);
                first[id] = fields;
                variants[id] = [];
            }
            string variant = fields[4].Trim();
            if (variant.Length > 0 && !variants[id].Contains(variant, StringComparer.Ordinal)) variants[id].Add(variant);
        }

        return [.. order.Select(id => new ScriptMenuEntry(
            id, first[id][1].Trim(), first[id][2].Trim(), first[id][3].Trim(), variants[id]))];
    }
}
