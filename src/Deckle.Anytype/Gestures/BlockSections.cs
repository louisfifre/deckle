using System.Text.Json.Nodes;

namespace Deckle.Anytype;

internal static class BlockSections
{
    internal enum Outcome { Found, NotFound, Ambiguous }

    internal sealed record Located(
        Outcome Outcome,
        int MatchCount,
        IReadOnlyList<string> Headings,
        string HeadingId,
        IReadOnlyList<string> RootIds,
        IReadOnlyList<string> KeptHeadings);

    private readonly record struct Entry(string Id, string Type, string Text, int Indent, int Level);

    internal static Located Locate(JsonArray? blocks, string heading)
    {
        List<Entry> entries = Parse(blocks);
        string target = MarkdownBody.Unescape(heading).Trim();

        var headings = new List<string>();
        var matches = new List<int>();
        for (int i = 0; i < entries.Count; i++)
        {
            if (entries[i].Level == 0) continue;
            headings.Add(entries[i].Text);
            if (entries[i].Text.Equals(target, StringComparison.OrdinalIgnoreCase)) matches.Add(i);
        }

        if (matches.Count == 0) return new(Outcome.NotFound, 0, headings, "", [], []);
        if (matches.Count > 1) return new(Outcome.Ambiguous, matches.Count, headings, "", [], []);

        int h = matches[0];
        Entry head = entries[h];

        int end = entries.Count;
        bool endsAtHeading = false;
        for (int j = h + 1; j < entries.Count; j++)
        {
            Entry e = entries[j];
            if (e.Indent < head.Indent) { end = j; break; }
            if (e.Indent == head.Indent && e.Level is > 0 && e.Level <= head.Level)
            {
                end = j;
                endsAtHeading = true;
                break;
            }
        }

        int keepFrom = end;
        if (endsAtHeading)
        {
            while (keepFrom - 1 > h
                && entries[keepFrom - 1].Type == "divider"
                && entries[keepFrom - 1].Indent == head.Indent)
                keepFrom--;
        }

        var roots = new List<string>();
        var ancestors = new Stack<int>();
        ancestors.Push(h);
        for (int j = h + 1; j < keepFrom; j++)
        {
            while (ancestors.Count > 0 && entries[ancestors.Peek()].Indent >= entries[j].Indent)
                ancestors.Pop();
            int parent = ancestors.Count > 0 ? ancestors.Peek() : -1;
            ancestors.Push(j);
            if (parent <= h) roots.Add(entries[j].Id);
        }

        var kept = new List<string>();
        for (int i = 0; i < entries.Count; i++)
            if (entries[i].Level > 0 && (i <= h || i >= keepFrom))
                kept.Add(entries[i].Text);

        return new(Outcome.Found, 1, headings, head.Id, roots, kept);
    }

    private static List<Entry> Parse(JsonArray? blocks)
    {
        var entries = new List<Entry>();
        foreach (JsonNode? node in blocks ?? [])
        {
            if (node is not JsonObject block || StringOf(block, "id") is not { Length: > 0 } id)
                continue;

            string type = StringOf(block, "type") ?? "";
            string text = MarkdownBody.Unescape(StringOf(block, "text") ?? "").Trim();
            int indent = block["indent"] is JsonValue v && v.TryGetValue(out int n) ? n : 0;
            entries.Add(new Entry(id, type, text, indent, HeadingLevel(type)));
        }
        return entries;
    }

    private static int HeadingLevel(string type)
    {
        if (type == "header_4") return 4;
        return type.StartsWith("heading_", StringComparison.Ordinal)
            && int.TryParse(type.AsSpan("heading_".Length), out int level)
            && level > 0
                ? level
                : 0;
    }

    private static string? StringOf(JsonObject block, string name)
        => block[name] is JsonValue value && value.TryGetValue(out string? text) ? text : null;
}
