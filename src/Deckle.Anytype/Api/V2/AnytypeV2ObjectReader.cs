using System.Net.Http;
using System.Text.Json.Nodes;

namespace Deckle.Anytype;

public sealed class AnytypeV2ObjectReader(AnytypeV2Client client)
{
    private readonly AnytypeV2Client _client = client ?? throw new ArgumentNullException(nameof(client));

    public async Task<AnytypeV2ObjectDocument> ReadAsync(
        string objectId,
        AnytypeV2ObjectReadOptions? options = null,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(objectId);

        AnytypeV2Response response = await _client.SendAsync(
                new AnytypeV2Request(
                    HttpMethod.Get,
                    $"objects/{AnytypeObjectId.Segment(objectId, nameof(objectId))}",
                    Query: options?.ToQuery()),
                ct)
            .ConfigureAwait(false);

        if (response.Body is not JsonObject body)
            throw new HttpRequestException("Anytype API returned a non-object JSON root for an object read.");

        string? etag = response.ETag ?? body["etag"]?.GetValue<string>();
        return new AnytypeV2ObjectDocument(body, etag);
    }
}
