using System.IO.Pipes;
using System.Text;

namespace Deckle.Browser.App;

// ─── What a second copy asks the running one ────────────────────────────────
//
// One copy of Deckle Browser runs at a time. A copy started while another runs
// (a Start menu entry: the browser's, or an installed app's) hands its request
// to the running copy and exits: one line over a named pipe, the app's address
// or an empty line for the browser's window. The pipe takes only connections
// from the same Windows user, and the running copy reads one short line, which
// it opens only when it is a web address (WebApps.IsAppAddress).
internal static class OpenRequests
{
    // An address is a line; anything longer is not one.
    private const int MaxLineLength = 8192;
    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(3);

    // Per Windows session: a second copy speaks to the copy of its own desktop.
    private static readonly string PipeName = $"Deckle.Browser.Open.{System.Diagnostics.Process.GetCurrentProcess().SessionId}";

    /// <summary>Hands a request to the running copy. False when none answers.</summary>
    public static bool TrySend(string line) => TrySend(PipeName, line);

    // The pipe's name is the tests' seam: a test never speaks to a running copy.
    internal static bool TrySend(string pipeName, string line)
    {
        try
        {
            using var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.Out, PipeOptions.CurrentUserOnly);
            pipe.Connect(ConnectTimeout);
            byte[] bytes = Encoding.UTF8.GetBytes(line + "\n");
            pipe.Write(bytes);
            pipe.Flush();
            return true;
        }
        catch (Exception ex) when (ex is TimeoutException or IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Takes the requests of later copies until the process ends; each
    /// line goes to <paramref name="received"/>, on the pipe's thread.</summary>
    public static void Listen(Action<string> received) => Listen(PipeName, received, CancellationToken.None);

    internal static void Listen(string pipeName, Action<string> received, CancellationToken stop) =>
        _ = Task.Run(() => ListenAsync(pipeName, received, stop));

    private static async Task ListenAsync(string pipeName, Action<string> received, CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            try
            {
                await using var pipe = new NamedPipeServerStream(
                    pipeName, PipeDirection.In, 1, PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await pipe.WaitForConnectionAsync(stop);
                if (await ReadLineAsync(pipe) is { } line) received(line);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // A copy that went away mid-line, or a pipe Windows refused:
                // wait a moment so a lasting refusal does not spin.
                await Task.Delay(TimeSpan.FromSeconds(1));
            }
        }
    }

    private static async Task<string?> ReadLineAsync(Stream pipe)
    {
        var bytes = new List<byte>();
        var buffer = new byte[512];
        while (bytes.Count <= MaxLineLength)
        {
            int read = await pipe.ReadAsync(buffer);
            if (read == 0) break;
            bytes.AddRange(buffer.AsSpan(0, read));
            if (bytes.Contains((byte)'\n')) break;
        }
        if (bytes.Count > MaxLineLength) return null;
        string text = Encoding.UTF8.GetString([.. bytes]);
        int end = text.IndexOf('\n');
        return end >= 0 ? text[..end] : text;
    }
}
