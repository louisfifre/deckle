using System.Net.Http;
using System.Security.Cryptography;

namespace Deckle.Installer;

internal static class Downloader
{
    private const int BufferSize = 81920;
    private const int ProgressThrottleMs = 100;

    internal static readonly TimeSpan StallTimeout = TimeSpan.FromMinutes(2);

    private static readonly HttpClient s_http = CreateClient();

    public static async Task<string> DownloadAsync(
        string url, string destPath, Action<long, long?>? onProgress, CancellationToken ct)
    {
        string partial = destPath + ".partial";
        Directory.CreateDirectory(Path.GetDirectoryName(destPath)!);

        using var stall = CancellationTokenSource.CreateLinkedTokenSource(ct);
        stall.CancelAfter(StallTimeout);
        long downloaded = 0;
        long? total = null;

        try
        {
            using var response = await s_http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, stall.Token)
                .ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            total = response.Content.Headers.ContentLength;

            using var network = await response.Content.ReadAsStreamAsync(stall.Token).ConfigureAwait(false);
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);

            await using (var file = new FileStream(
                partial, FileMode.Create, FileAccess.Write, FileShare.None, BufferSize, useAsync: true))
            {
                byte[] buffer = new byte[BufferSize];
                long lastTick = Environment.TickCount64;
                int read;
                stall.CancelAfter(StallTimeout);
                while ((read = await network.ReadAsync(buffer.AsMemory(0, BufferSize), stall.Token).ConfigureAwait(false)) > 0)
                {
                    stall.CancelAfter(StallTimeout);
                    await file.WriteAsync(buffer.AsMemory(0, read), stall.Token).ConfigureAwait(false);
                    hash.AppendData(buffer, 0, read);
                    downloaded += read;

                    long now = Environment.TickCount64;
                    if (onProgress is not null && now - lastTick >= ProgressThrottleMs)
                    {
                        onProgress(downloaded, total);
                        lastTick = now;
                    }
                }
            }

            onProgress?.Invoke(downloaded, total);

            File.Move(partial, destPath, overwrite: true);
            return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new TimeoutException(
                $"The download stalled: no data for {StallTimeout.TotalSeconds:0} s after {downloaded} of {total?.ToString() ?? "unknown"} bytes.");
        }
    }

    private static HttpClient CreateClient()
    {
        var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = true })
        {
            Timeout = Timeout.InfiniteTimeSpan,
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Deckle-Installer");
        return client;
    }
}
