using System;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace Deckle.Core;

public static class Downloader
{
    private const int BufferSize = 81920;

    private const int ProgressReportThrottleMs = 200;

    internal static readonly TimeSpan StallTimeout = TimeSpan.FromMinutes(2);

    private static readonly HttpClient _http = CreateHttpClient();

    public sealed record DownloadProgress(long BytesDownloaded, long? TotalBytes)
    {
        public double? Percent => TotalBytes is > 0
            ? (double)BytesDownloaded / TotalBytes.Value
            : null;
    }

    public sealed record DownloadResult(
        bool Success,
        string? ActualSha256,
        string? ErrorMessage)
    {
        public static DownloadResult Ok(string actualSha256) => new(true, actualSha256, null);
        public static DownloadResult Fail(string message)    => new(false, null, message);
    }

    public static Task<DownloadResult> DownloadAsync(
        string url,
        string destPath,
        string? expectedSha256,
        IProgress<DownloadProgress>? progress,
        CancellationToken ct)
        => DownloadAsync(_http, StallTimeout, url, destPath, expectedSha256, progress, ct);

    internal static async Task<DownloadResult> DownloadAsync(
        HttpClient http,
        TimeSpan stallTimeout,
        string url,
        string destPath,
        string? expectedSha256,
        IProgress<DownloadProgress>? progress,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(url))
            return DownloadResult.Fail("download URL is empty");

        string partialPath = destPath + ".partial";
        using var stall = CancellationTokenSource.CreateLinkedTokenSource(ct);
        long downloaded = 0;

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(destPath)!);

            stall.CancelAfter(stallTimeout);
            using var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, stall.Token)
                .ConfigureAwait(false);
            response.EnsureSuccessStatusCode();

            long? total = response.Content.Headers.ContentLength;

            using var network = await response.Content.ReadAsStreamAsync(stall.Token).ConfigureAwait(false);
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            using (var file = new FileStream(partialPath,
                FileMode.Create, FileAccess.Write, FileShare.None,
                BufferSize, useAsync: true))
            {
                byte[] buffer = new byte[BufferSize];
                long lastReportTicks = Environment.TickCount64;
                int read;
                while ((read = await network.ReadAsync(buffer.AsMemory(0, BufferSize), stall.Token).ConfigureAwait(false)) > 0)
                {
                    stall.CancelAfter(stallTimeout);
                    await file.WriteAsync(buffer.AsMemory(0, read), stall.Token).ConfigureAwait(false);
                    hash.AppendData(buffer, 0, read);
                    downloaded += read;

                    long now = Environment.TickCount64;
                    if (now - lastReportTicks >= ProgressReportThrottleMs)
                    {
                        progress?.Report(new DownloadProgress(downloaded, total));
                        lastReportTicks = now;
                    }
                }
            }

            progress?.Report(new DownloadProgress(downloaded, total));

            string actualSha = Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();

            if (!string.IsNullOrWhiteSpace(expectedSha256) &&
                !string.Equals(actualSha, expectedSha256, StringComparison.OrdinalIgnoreCase))
            {
                TryDelete(partialPath);
                return DownloadResult.Fail(
                    $"checksum mismatch: expected {expectedSha256}, got {actualSha}");
            }

            File.Move(partialPath, destPath, overwrite: true);

            return DownloadResult.Ok(actualSha);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            TryDelete(partialPath);
            return DownloadResult.Fail(
                $"The download stalled: no data for {stallTimeout.TotalSeconds:0} s after {downloaded} bytes. Check the connection and try again.");
        }
        catch (OperationCanceledException)
        {
            TryDelete(partialPath);
            throw;
        }
        catch (HttpRequestException ex)
        {
            TryDelete(partialPath);
            return DownloadResult.Fail(ex.StatusCode is { } code
                ? $"The server refused the download (HTTP {(int)code})."
                : $"The connection failed: {ex.InnerException?.Message ?? ex.Message}. Check the connection and try again.");
        }
        catch (IOException ex) when (ex.InnerException is not null)
        {
            TryDelete(partialPath);
            return DownloadResult.Fail($"The connection was interrupted: {ex.InnerException.Message}. Check the connection and try again.");
        }
        catch (Exception ex)
        {
            TryDelete(partialPath);
            return DownloadResult.Fail($"{ex.GetType().Name}: {ex.Message}");
        }
    }

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient(new HttpClientHandler
        {
            AllowAutoRedirect = true,
        });
        client.Timeout = Timeout.InfiniteTimeSpan;
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Deckle/1.0");
        return client;
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); }
        catch { }
    }
}
