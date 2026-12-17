using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using Deckle.Diagnostics;

namespace Deckle.Anytype;

public sealed class PipeDeletionApproval(string pipeName, TimeSpan connectTimeout) : IDeletionApproval
{
    public PipeDeletionApproval(string pipeName) : this(pipeName, TimeSpan.FromSeconds(2)) { }

    public async Task<DeletionApprovalOutcome> RequestAsync(DeletionCandidate candidate, CancellationToken ct)
    {
        using var pipe = new NamedPipeClientStream(
            ".", pipeName, PipeDirection.InOut,
            PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        string step = "connect";
        try
        {
            using (var connect = CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                connect.CancelAfter(connectTimeout);
                try
                {
                    await pipe.ConnectAsync(connect.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (!ct.IsCancellationRequested)
                {
                    DeckleAnytypeSource.Log.DeletionApprovalRelayFailed("gateway", step, "Timeout", "");
                    return DeletionApprovalOutcome.Unavailable;
                }
            }

            step = "request";
            await DeletionApprovalWire.WriteLineAsync(pipe, JsonSerializer.Serialize(candidate), ct).ConfigureAwait(false);

            step = "answer";
            string? line = await DeletionApprovalWire.ReadLineAsync(pipe, ct).ConfigureAwait(false);
            return line is not null && Enum.TryParse(line, out DeletionApprovalOutcome outcome)
                ? outcome
                : DeletionApprovalOutcome.Unavailable;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            DeckleAnytypeSource.Log.DeletionApprovalRelayFailed("gateway", step, ExceptionTypeName.Of(ex), ex.Message);
            return DeletionApprovalOutcome.Unavailable;
        }
    }
}

public sealed class DeletionApprovalPipeServer : IAsyncDisposable
{
    private const int MaxConnections = 4;

    private readonly string _pipeName;
    private readonly IDeletionApproval _approval;
    private readonly CancellationTokenSource _cts = new();
    private Task? _run;

    public DeletionApprovalPipeServer(string pipeName, IDeletionApproval approval)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pipeName);
        ArgumentNullException.ThrowIfNull(approval);
        _pipeName = pipeName;
        _approval = approval;
    }

    public void Start()
    {
        if (_run is not null) return;
        DeckleAnytypeSource.Log.DeletionApprovalRelayListening();
        _run = Task.WhenAll(Enumerable.Range(0, MaxConnections).Select(_ => Task.Run(() => ServeAsync(_cts.Token))));
    }

    internal static TimeSpan RetryDelay(int consecutiveFailures) =>
        TimeSpan.FromSeconds(Math.Min(30, 1 << Math.Clamp(consecutiveFailures - 1, 0, 5)));

    private async Task ServeAsync(CancellationToken ct)
    {
        int failures = 0;
        while (!ct.IsCancellationRequested)
        {
            string step = "listen";
            try
            {
                await using var pipe = new NamedPipeServerStream(
                    _pipeName, PipeDirection.InOut, MaxConnections,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await pipe.WaitForConnectionAsync(ct).ConfigureAwait(false);
                failures = 0;

                step = "request";
                string? line = await DeletionApprovalWire.ReadLineAsync(pipe, ct).ConfigureAwait(false);
                DeletionCandidate? candidate = line is null ? null : JsonSerializer.Deserialize<DeletionCandidate>(line);
                if (candidate is null)
                    continue;

                step = "ask";
                DeletionApprovalOutcome outcome = await _approval.RequestAsync(candidate, ct).ConfigureAwait(false);

                step = "answer";
                await DeletionApprovalWire.WriteLineAsync(pipe, outcome.ToString(), ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                if (step != "listen")
                {
                    failures = 0;
                    DeckleAnytypeSource.Log.DeletionApprovalRelayFailed("app", step, ExceptionTypeName.Of(ex), ex.Message);
                    continue;
                }

                failures++;
                if (failures == 1)
                    DeckleAnytypeSource.Log.DeletionApprovalRelayFailed("app", step, ExceptionTypeName.Of(ex), ex.Message);
                try { await Task.Delay(RetryDelay(failures), ct).ConfigureAwait(false); }
                catch (OperationCanceledException) { return; }
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        _cts.Cancel();
        if (_run is not null)
        {
            try { await _run.ConfigureAwait(false); }
            catch (OperationCanceledException) { }
            DeckleAnytypeSource.Log.DeletionApprovalRelayStopped();
        }
        _cts.Dispose();
    }
}

internal static class DeletionApprovalWire
{
    private const int MaxLineBytes = 64 * 1024;

    public static async Task WriteLineAsync(Stream stream, string line, CancellationToken ct)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(line + "\n");
        await stream.WriteAsync(bytes, ct).ConfigureAwait(false);
        await stream.FlushAsync(ct).ConfigureAwait(false);
    }

    public static async Task<string?> ReadLineAsync(Stream stream, CancellationToken ct)
    {
        var buffer = new MemoryStream();
        byte[] one = new byte[1];
        while (true)
        {
            int read = await stream.ReadAsync(one, ct).ConfigureAwait(false);
            if (read == 0)
                return null;
            if (one[0] == (byte)'\n')
                return Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
            if (buffer.Length >= MaxLineBytes)
                throw new IOException("The approval message exceeds its size bound.");
            buffer.WriteByte(one[0]);
        }
    }
}
