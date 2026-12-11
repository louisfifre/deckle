namespace Deckle.Anytype;

internal static class LinkedNames
{
    internal const int MaxReads = 8;

    internal static async Task<string?> JoinAsync(
        AnytypeV2ObjectReader reader, IReadOnlyList<string> ids, CancellationToken ct)
    {
        string[] distinct = ids.Distinct(StringComparer.Ordinal).ToArray();
        if (distinct.Length == 0) return null;

        var names = new List<string>(Math.Min(distinct.Length, MaxReads) + 1);
        foreach (string id in distinct.Take(MaxReads))
        {
            AnytypeV2ObjectDocument linked = await reader.ReadAsync(
                id, new AnytypeV2ObjectReadOptions { Parts = AnytypeV2ObjectParts.Properties }, ct);
            string name = AnytypeV2PropertyMap.Of(linked).Name;
            names.Add(name.Length > 0 ? name : "(sans titre)");
        }
        if (distinct.Length > MaxReads) names.Add($"+{distinct.Length - MaxReads}");
        return string.Join(", ", names);
    }
}
