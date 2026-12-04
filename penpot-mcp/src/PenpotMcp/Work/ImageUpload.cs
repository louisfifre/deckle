using System.Text.Json.Nodes;
using PenpotMcp.Penpot;

namespace PenpotMcp.Work;

public sealed record MediaObject(Guid Id, double Width, double Height, string MediaType);

/// <summary>
/// Puts the image of an address into the media of a file. Penpot fetches it first
/// (create-file-media-object-from-url); when it cannot, the MCP downloads the image itself and uploads it.
/// </summary>
public static class ImageUpload
{
    private static readonly string[] Types = ["image/png", "image/jpeg", "image/webp", "image/gif"];

    public static bool IsWebAddress(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https";

    public static async Task<MediaObject> UploadAsync(PenpotApi api, Guid fileId, string name, string url, CancellationToken ct)
    {
        var label = PlainText.Of(name);
        if (label.Length > 250) label = label[..250];
        string reason;
        try
        {
            var reply = await api.CallAsync("create-file-media-object-from-url",
                new JsonObject { ["fileId"] = fileId.ToString(), ["url"] = url, ["name"] = label, ["isLocal"] = true }, ct);
            return Check(reply);
        }
        catch (PenpotApiException e) { reason = $"Penpot could not fetch it ({e.Status} {e.Code})"; }
        catch (InvalidOperationException e) { throw new InvalidOperationException($"the image of {url}: {e.Message}"); }

        byte[] bytes;
        string type;
        try { (bytes, type) = await api.DownloadImageAsync(url, ct); }
        catch (Exception e) when (e is InvalidOperationException or HttpRequestException or TaskCanceledException)
        {
            throw new InvalidOperationException($"the image of {url} cannot be had: {reason}; the MCP could not download it either: {e.Message}.");
        }
        try { return Check(await api.UploadMediaAsync(fileId, label, bytes, type, ct)); }
        catch (PenpotApiException e)
        {
            throw new InvalidOperationException($"the image of {url} cannot be had: {reason}; Penpot refused the upload ({e.Status} {e.Code}).");
        }
    }

    private static MediaObject Check(JsonNode? reply)
    {
        var type = Workspace.Str(reply?["mtype"]);
        if (type is null || !Guid.TryParse(Workspace.Str(reply?["id"]), out var id))
            throw new InvalidOperationException("Penpot gave no image");
        if (!Types.Contains(type))
            throw new InvalidOperationException($"it is {type}: only PNG, JPEG, WebP and GIF are placed");
        return new MediaObject(id, reply!["width"]?.GetValue<double>() ?? 0, reply["height"]?.GetValue<double>() ?? 0, type);
    }
}
