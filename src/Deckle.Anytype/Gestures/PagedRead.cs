using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;

namespace Deckle.Anytype;

internal static class PagedRead
{
    public static async IAsyncEnumerable<JsonObject> PagesAsync(
        string read,
        Func<int, CancellationToken, Task<JsonObject>> readPage,
        [EnumeratorCancellation] CancellationToken ct)
    {
        int offset = 0;
        while (true)
        {
            JsonObject root = await readPage(offset, ct).ConfigureAwait(false);
            yield return root;

            int returned = root["data"] is JsonArray data ? data.Count : 0;
            bool hasMore = root["pagination"]?["has_more"]?.GetValue<bool>() == true;
            if (returned == 0)
            {
                if (hasMore) DeckleAnytypeSource.Log.PagedReadEndedOnEmptyPage(read, offset);
                yield break;
            }
            if (!hasMore) yield break;
            offset += returned;
        }
    }
}
