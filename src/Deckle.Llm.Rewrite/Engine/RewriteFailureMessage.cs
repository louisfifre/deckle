using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text.Json;
using Deckle.Diagnostics;
using Deckle.Llm;

namespace Deckle.Llm.Rewrite;

public readonly record struct RewriteFailureMessage(string Title, string Body)
{
    const string UnavailableTitle   = "Rewriter unavailable";
    const string NotConfiguredTitle = "Rewriter not configured";
    const string Outcome            = "Raw transcript copied.";

    const int MaxDetailLength = 60;

    public static RewriteFailureMessage ForUnresolvedProvider(RewriteProfile profile, LlmProvider? provider)
    {
        string cause;
        if (string.IsNullOrWhiteSpace(profile.ProviderId))
            cause = $"Profile \"{profile.Name}\" has no provider.";
        else if (provider is null)
            cause = $"Profile \"{profile.Name}\" points at a provider that is missing.";
        else
            cause = $"Provider \"{NameOf(provider)}\" is disabled.";

        return new RewriteFailureMessage(NotConfiguredTitle, $"{cause} {Outcome}");
    }

    public static RewriteFailureMessage ForException(RewriteProfile profile, LlmProvider? provider, Exception exception) =>
        new(UnavailableTitle, $"{Cause(profile.Model, provider, exception)} {Outcome}");

    public static string ForProviderListing(LlmProvider provider, Exception exception) =>
        Cause(model: null, provider, exception);

    static string Cause(string? model, LlmProvider? provider, Exception exception)
    {
        string subject = provider is null ? "The provider" : NameOf(provider);
        string? where  = HostOf(provider);

        if (exception is InvalidOperationException && exception.Message == ClaudeEngine.MissingApiKeyMessage)
            return provider is null ? "The provider has no API key." : $"Provider \"{subject}\" has no API key.";

        if (Find<HttpRequestException>(exception)?.StatusCode is HttpStatusCode code)
        {
            switch ((int)code)
            {
                case 401:
                case 403:
                    return $"{subject} rejected the API key.";
                case 404:
                    return model is null
                        ? $"{subject} answered HTTP 404."
                        : $"{subject} does not know model {model}.";
                case 429:
                    return $"{subject} is rate limiting requests.";
                case >= 500:
                    return $"{subject} answered a server error (HTTP {(int)code}).";
            }
        }

        switch (ConnectionFailureOf(exception))
        {
            case ConnectionFailure.NotAnswering:
                return where is null ? $"{subject} is not answering." : $"{subject} is not answering at {where}.";
            case ConnectionFailure.Unreachable:
                return where is null ? $"{subject} cannot be reached." : $"{subject} cannot be reached at {where}.";
        }

        if (Find<OperationCanceledException>(exception) is not null)
            return $"{subject} did not answer in time.";

        return $"{subject} failed: {Detail(exception)}";
    }

    public static string ReasonOf(Exception exception)
    {
        if (exception is InvalidOperationException && exception.Message == ClaudeEngine.MissingApiKeyMessage)
            return "missing_api_key";

        if (Find<HttpRequestException>(exception)?.StatusCode is HttpStatusCode code)
        {
            return (int)code switch
            {
                401 or 403 => "auth_rejected",
                404        => "unknown_model",
                429        => "rate_limited",
                >= 500     => "server_error",
                _          => "http_status",
            };
        }

        switch (ConnectionFailureOf(exception))
        {
            case ConnectionFailure.NotAnswering: return "not_answering";
            case ConnectionFailure.Unreachable:  return "unreachable";
        }

        if (exception is InvalidOperationException && exception.Message == ClaudeEngine.RefusalMessage)
            return "refused";

        if (Find<JsonException>(exception) is not null || Find<KeyNotFoundException>(exception) is not null)
            return "invalid_response";

        if (Find<OperationCanceledException>(exception) is not null)
            return "cancelled";

        return "error";
    }

    public static int StatusOf(Exception exception) =>
        Find<HttpRequestException>(exception)?.StatusCode is HttpStatusCode code ? (int)code : 0;

    enum ConnectionFailure { None, NotAnswering, Unreachable }

    static ConnectionFailure ConnectionFailureOf(Exception exception)
    {
        if (Find<SocketException>(exception) is SocketException socket)
        {
            switch (socket.SocketErrorCode)
            {
                case SocketError.ConnectionRefused:
                    return ConnectionFailure.NotAnswering;
                case SocketError.HostNotFound:
                case SocketError.NoData:
                case SocketError.TryAgain:
                case SocketError.HostUnreachable:
                case SocketError.HostDown:
                case SocketError.NetworkUnreachable:
                case SocketError.NetworkDown:
                case SocketError.TimedOut:
                    return ConnectionFailure.Unreachable;
            }
        }

        return Find<HttpRequestException>(exception)?.HttpRequestError switch
        {
            HttpRequestError.NameResolutionError => ConnectionFailure.Unreachable,
            HttpRequestError.ConnectionError     => ConnectionFailure.Unreachable,
            _                                    => ConnectionFailure.None,
        };
    }

    static T? Find<T>(Exception exception) where T : Exception
    {
        for (Exception? e = exception; e is not null; e = e.InnerException)
        {
            if (e is T match) return match;
        }
        return null;
    }

    static string? HostOf(LlmProvider? provider)
    {
        string endpoint = provider?.Endpoint?.Trim() ?? "";
        if (endpoint.Length == 0) return null;

        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out Uri? uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            if (!Uri.TryCreate("http://" + endpoint, UriKind.Absolute, out uri))
                return endpoint;
        }
        return uri.Authority;
    }

    static string NameOf(LlmProvider provider) =>
        string.IsNullOrWhiteSpace(provider.Name) ? provider.Id : provider.Name.Trim();

    static string Detail(Exception exception)
    {
        string message = string.Join(' ', exception.Message.Split(
            (char[])['\r', '\n', '\t', ' '], StringSplitOptions.RemoveEmptyEntries));
        if (message.Length == 0) return ExceptionTypeName.Of(exception) + ".";
        if (message.Length > MaxDetailLength)
            return message[..(MaxDetailLength - 1)].TrimEnd() + "…";
        return message.EndsWith('.') ? message : message + ".";
    }
}
