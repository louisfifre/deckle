using System.IO.Pipes;
using System.Text;

namespace Deckle.Browser.App;

internal static class OpenRequests
{
    private const int MaxLineLength = 8192;
    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(3);

    private static readonly string PipeName = $"Deckle.Browser.Open.{System.Diagnostics.Process.GetCurrentProcess().SessionId}";

    public static bool TrySend(string line) => TrySend(PipeName, line);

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
