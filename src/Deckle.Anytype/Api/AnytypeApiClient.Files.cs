using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json.Nodes;

namespace Deckle.Anytype;

public sealed partial class AnytypeApiClient
{
    public async Task<JsonObject> UploadFileAsync(
        string spaceId,
        string fileName,
        byte[] content,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(spaceId);
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        ArgumentNullException.ThrowIfNull(content);

        return await SendContentAsync(
            HttpMethod.Post,
            $"{SpacePath(spaceId)}/files",
            () =>
            {
                var part = new ByteArrayContent(content);
                part.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
                part.Headers.ContentDisposition = new ContentDispositionHeaderValue("form-data")
                {
                    Name = "\"file\"",
                    FileName = "\"" + fileName.Replace("\"", "") + "\"",
                };
                return new MultipartFormDataContent { part };
            },
            ct).ConfigureAwait(false);
    }
}
