namespace Deckle.Projects;

// Reads what `scripts/menu.ps1 -List` prints: one line per action and per
// variant, tab-separated: id, label, script (relative to scripts/), arguments,
// variant (empty when the action has none). The current launcher adds two
// fields, role (`danger` or empty) and confirmation (the script header's
// sentence, or empty); the earlier launcher prints the first five only, and both
// shapes are read.
//
//   self-check.0        Self-check        self-check.ps1       (empty)  Debug
//   self-check.0        Self-check        self-check.ps1       (empty)  Release
//   deploy-prod.1       Roll back prod    deploy-prod.ps1      -Rollback (empty)
//
// Rows of one id are one entry; the order of an entry is the order of its first
// row, and so is the order of its variants (the first is the one `-Run` takes
// without `-Variant`, and the menu's own default); role and confirmation are
// the first row's, like the label. A line that does not have five or seven
// fields, or whose id is empty, is not a row: a banner or a warning the
// shell printed before the listing is skipped, never an error.
public static class ScriptMenuParser
{
    private const int Fields = 5;
    private const int FieldsWithRole = 7;

    public static IReadOnlyList<ScriptMenuEntry> Parse(string text)
    {
        var order = new List<string>();
        var first = new Dictionary<string, string[]>(StringComparer.Ordinal);
        var variants = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        foreach (string raw in text.Split('\n'))
        {
            string line = raw.TrimEnd('\r');
            string[] fields = line.Split('\t');
            if (fields.Length != Fields && fields.Length != FieldsWithRole) continue;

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

        return [.. order.Select(id =>
        {
            string[] f = first[id];
            bool danger = f.Length == FieldsWithRole && string.Equals(f[5].Trim(), "danger", StringComparison.Ordinal);
            string? confirmation = f.Length == FieldsWithRole && f[6].Trim().Length > 0 ? f[6].Trim() : null;
            return new ScriptMenuEntry(id, f[1].Trim(), f[2].Trim(), f[3].Trim(), variants[id], danger, confirmation);
        })];
    }
}
