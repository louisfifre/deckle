using System.Net;

namespace Deckle.Llm;

public static class LocalEndpoint
{
    public static bool IsLoopback(string? endpoint)
    {
        if (string.IsNullOrWhiteSpace(endpoint)) return false;
        if (!Uri.TryCreate(endpoint.Trim(), UriKind.Absolute, out Uri? uri)) return false;
        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) return false;
        if (!string.IsNullOrEmpty(uri.UserInfo)) return false;

        if (string.Equals(uri.IdnHost, "localhost", StringComparison.OrdinalIgnoreCase)) return true;
        if (IPAddress.TryParse(uri.IdnHost, out IPAddress? address))
        {
            if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
            return IPAddress.IsLoopback(address);
        }
        return false;
    }

    public static void RequireForImage(GenerationRequest request, string url)
    {
        if (request.Image is not null && !IsLoopback(url))
            throw new LocalEndpointRequiredException();
    }
}

public sealed class LocalEndpointRequiredException()
    : InvalidOperationException("A request carrying an image is sent only to a server on this machine.");

public sealed class ImageInputNotSupportedException(string serverMessage)
    : InvalidOperationException("The model cannot read images: " + serverMessage);
