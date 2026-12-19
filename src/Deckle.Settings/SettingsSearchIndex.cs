using System;
using System.Collections.Generic;
using System.Linq;
using Deckle.Catalog;
using Deckle.Localization;

namespace Deckle.Settings;

public static class SettingsSearchIndex
{
    private static readonly object _gate = new();
    private static readonly List<SettingSearchHit> _entries = new();

    public static void Register(SettingsModuleDescriptor page, IReadOnlyList<SettingSearchEntry> entries)
    {
        string pageLabel = Loc.GetFrom(page.OwningAssembly, page.LabelKey);
        RegisterPage(page.PageTag, page.OwningAssembly, page.Glyph, pageLabel, entries);
    }

    public static void RegisterPage(
        string pageTag, string owningAssembly, string glyph, string pageLabel,
        IReadOnlyList<SettingSearchEntry> entries)
    {
        var resolved = new List<SettingSearchHit>(entries.Count);
        foreach (SettingSearchEntry entry in entries)
        {
            string? label = entry.LiteralLabel
                ?? Loc.GetFromOptional(owningAssembly, $"{entry.LabelKey}/Header");
            if (string.IsNullOrEmpty(label))
            {
                DeckleSettingsSource.Log.SearchEntrySkipped(pageTag, entry.LabelKey);
                continue;
            }

            string? description = entry.LiteralDescription
                ?? Loc.GetFromOptional(owningAssembly, $"{entry.LabelKey}/Description");

            resolved.Add(new SettingSearchHit
            {
                PageTag = pageTag,
                PageGlyph = glyph,
                PageLabel = pageLabel,
                OwningAssembly = owningAssembly,
                CardTag = entry.LabelKey,
                Label = label,
                Description = description,
                Keywords = entry.Keywords,
            });
        }

        lock (_gate)
        {
            _entries.RemoveAll(h => h.PageTag == pageTag && h.OwningAssembly == owningAssembly);
            _entries.AddRange(resolved);
        }
    }

    public static (IReadOnlyList<SettingSearchHit> Hits, int Total) Search(string query, int max)
    {
        string[] tokens = query?.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries) ?? [];
        if (tokens.Length == 0 || max <= 0)
            return (Array.Empty<SettingSearchHit>(), 0);

        SettingSearchHit[] snapshot;
        lock (_gate) snapshot = _entries.ToArray();

        var scored = new List<(SettingSearchHit Hit, int Min, int Best, int Sum, int Order)>();
        for (int i = 0; i < snapshot.Length; i++)
        {
            SettingSearchHit hit = snapshot[i];
            int min = int.MaxValue, best = -1, sum = 0;
            bool qualifies = true;

            foreach (string token in tokens)
            {
                int strength = TokenStrength(hit, token);
                if (strength < 0) { qualifies = false; break; }
                if (strength < min) min = strength;
                if (strength > best) best = strength;
                sum += strength;
            }

            if (qualifies) scored.Add((hit, min, best, sum, i));
        }

        int total = scored.Count;

        List<SettingSearchHit> hits = scored
            .OrderByDescending(e => e.Min)
            .ThenByDescending(e => e.Best)
            .ThenByDescending(e => e.Sum)
            .ThenBy(e => e.Order)
            .Take(max)
            .Select(e => e.Hit)
            .ToList();

        return (hits, total);
    }

    private static int TokenStrength(SettingSearchHit hit, string token)
    {
        if (hit.Label.StartsWith(token, StringComparison.OrdinalIgnoreCase)) return 3;
        if (hit.Label.Contains(token, StringComparison.OrdinalIgnoreCase)) return 2;

        foreach (string keyword in hit.Keywords)
            if (keyword.Contains(token, StringComparison.OrdinalIgnoreCase)) return 1;

        if (hit.Description is not null &&
            hit.Description.Contains(token, StringComparison.OrdinalIgnoreCase)) return 0;

        return -1;
    }
}
