using System.Diagnostics;
using System.Text.RegularExpressions;
using Deckle.Diagnostics;

namespace Deckle.Anytype;

internal static class ApiFailureReasons
{
    public const string HttpStatus = "http_status";

    public const string Transport = "transport";

    public const string Timeout = "timeout";

    public const string UntrustedEndpoint = "untrusted_endpoint";

    public const string BackendNotServing = "backend_not_serving";
}

internal sealed partial class ApiFailureIncidents
{
    private int _transportFailures;
    private long _transportSince;

    private string _refusalReason = "";
    private int _refusalStatus;
    private int _refusals;
    private long _refusalSince;

    internal void TransportFailed(string method, string path, Exception ex)
    {
        EndRefusals();
        string reason = ex is TaskCanceledException
            ? ApiFailureReasons.Timeout
            : ApiFailureReasons.Transport;
        if (_transportFailures++ == 0)
        {
            _transportSince = Stopwatch.GetTimestamp();
            DeckleAnytypeSource.Log.ApiRequestFailed(
                method, 0, reason, ExceptionTypeName.Of(ex), ex.Message);
        }
        DeckleAnytypeSource.Log.ApiRequestFailedDetail(
            method, path, 0, $"{ExceptionTypeName.Of(ex)}: {ex.Message}");
    }

    internal void Answered()
    {
        if (_transportFailures == 0) return;
        DeckleAnytypeSource.Log.ApiTransportRecovered(
            _transportFailures,
            Stopwatch.GetElapsedTime(_transportSince).TotalSeconds);
        _transportFailures = 0;
    }

    internal void Succeeded() => EndRefusals();

    internal void Refused(string method, string path, int status, string reason, string? code)
    {
        if (_refusals > 0 && reason == _refusalReason && status == _refusalStatus)
        {
            _refusals++;
        }
        else
        {
            EndRefusals();
            _refusalReason = reason;
            _refusalStatus = status;
            _refusals = 1;
            _refusalSince = Stopwatch.GetTimestamp();
            DeckleAnytypeSource.Log.ApiRequestFailed(method, status, reason, "", "");
        }
        DeckleAnytypeSource.Log.ApiRequestFailedDetail(method, path, status, BoundedCode(code));
    }

    internal InvalidOperationException EndpointRefused(
        string method, string path, BackendEndpointVerdict verdict)
    {
        bool nothingListens = verdict == BackendEndpointVerdict.NotListening;
        Refused(
            method, path, 0,
            nothingListens ? ApiFailureReasons.BackendNotServing : ApiFailureReasons.UntrustedEndpoint,
            nothingListens ? "not_listening" : "owner_untrusted");
        return new InvalidOperationException(nothingListens
            ? "The Anytype backend is not serving yet (nothing listens on its port); the request was not sent."
            : "The Anytype endpoint is not owned by a trusted Deckle provider; the request was not sent.");
    }

    internal void Superseded(string method, string path, int status, string? code)
        => DeckleAnytypeSource.Log.ApiRequestSuperseded(method, path, status, BoundedCode(code));

    private void EndRefusals()
    {
        if (_refusals > 1)
        {
            DeckleAnytypeSource.Log.ApiRefusalsEnded(
                _refusalReason, _refusalStatus, _refusals,
                Stopwatch.GetElapsedTime(_refusalSince).TotalSeconds);
        }
        _refusals = 0;
        _refusalReason = "";
        _refusalStatus = 0;
    }

    [GeneratedRegex("^[a-z][a-z0-9_]{0,47}$")]
    private static partial Regex CodeShape();

    internal static string BoundedCode(string? code)
        => code is null ? "none" : CodeShape().IsMatch(code) ? code : "unrecognized";
}
