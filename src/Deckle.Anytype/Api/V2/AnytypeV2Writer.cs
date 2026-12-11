using System.Net.Http;
using System.Text.Json.Nodes;

namespace Deckle.Anytype;

public sealed class AnytypeV2Writer(AnytypeV2Client client)
{
    private readonly AnytypeV2Client _client = client ?? throw new ArgumentNullException(nameof(client));

    public Task<AnytypeV2WriteReceipt> ApplyObjectOpsAsync(
        string objectId,
        IReadOnlyList<AnytypeV2Op> ops,
        AnytypeV2WriteOptions? options = null,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(objectId);
        return SendAsync(
            HttpMethod.Patch,
            $"objects/{AnytypeObjectId.Segment(objectId, nameof(objectId))}",
            AnytypeV2OpBatch.ToBody(ops, AnytypeV2OpScope.Object),
            options,
            ct);
    }

    public Task<AnytypeV2WriteReceipt> ApplyTypeOpsAsync(
        string typeKey,
        IReadOnlyList<AnytypeV2Op> ops,
        AnytypeV2WriteOptions? options = null,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(typeKey);
        return SendAsync(
            HttpMethod.Patch,
            $"types/{AnytypeObjectId.Escape(typeKey, nameof(typeKey))}",
            AnytypeV2OpBatch.ToBody(ops, AnytypeV2OpScope.Type),
            options,
            ct);
    }

    public Task<AnytypeV2WriteReceipt> CreateObjectAsync(
        JsonObject body,
        AnytypeV2WriteOptions? options = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (options?.IfMatch is not null)
            throw new ArgumentException("A create has no earlier version to match.", nameof(options));

        return SendAsync(HttpMethod.Post, "objects", body.DeepClone(), options, ct);
    }

    private async Task<AnytypeV2WriteReceipt> SendAsync(
        HttpMethod method,
        string path,
        JsonNode body,
        AnytypeV2WriteOptions? options,
        CancellationToken ct)
    {
        AnytypeV2Response response = await _client.SendAsync(
                new AnytypeV2Request(
                    method,
                    path,
                    body,
                    options?.ToQuery(),
                    options?.IfMatch,
                    options?.IdempotencyKey ?? Guid.NewGuid().ToString("N")),
                ct)
            .ConfigureAwait(false);

        return new AnytypeV2WriteReceipt(
            response.Status,
            response.Body as JsonObject,
            response.ETag,
            response.Replayed,
            response.RateLimitRemaining);
    }
}
