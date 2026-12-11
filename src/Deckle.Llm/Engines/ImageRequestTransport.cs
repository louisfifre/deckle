using System.Net;
using System.Net.Http;

namespace Deckle.Llm;

// HttpClient follows 307/308 redirects with the same body and uses the system proxy; both are off for images.
// Text-only servers refuse images in free words (Ollama "does not support images"); wording varies, match loosely.
internal static class ImageRequestTransport
{
    public static readonly HttpClient Client = new(new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        UseProxy = false,
    })
    { Timeout = Timeout.InfiniteTimeSpan };

    private static readonly string[] ImageRefusalWords =
        ["image", "vision", "multimodal", "mmproj"];

    public static void ThrowIfFailed(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode) return;

        string body = response.Content.ReadAsStringAsync(cancellationToken).GetAwaiter().GetResult();
        if (IsImageRefusal(response.StatusCode, body))
            throw new ImageInputNotSupportedException(Trim(body, 300));

        throw new HttpRequestException(
            $"{(int)response.StatusCode} {response.ReasonPhrase}: {Trim(body, 300)}",
            inner: null,
            statusCode: response.StatusCode);
    }

    internal static bool IsImageRefusal(HttpStatusCode status, string body)
    {
        if (status == HttpStatusCode.NotFound) return false;
        foreach (string word in ImageRefusalWords)
        {
            if (body.Contains(word, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    private static string Trim(string s, int max) => s.Length <= max ? s : s[..max] + "…";
}
