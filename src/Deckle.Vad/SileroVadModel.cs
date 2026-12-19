using Deckle.Core;

namespace Deckle.Vad;

public static class SileroVadModel
{
    public const string FileName  = "silero_vad.onnx";
    public const string Url       = "https://raw.githubusercontent.com/snakers4/silero-vad/v6.2/src/silero_vad/data/silero_vad.onnx";
    public const string Sha256    = "1a153a22f4509e292a94e67d6f9b85e8deb25b4988682b7e174c65279d8788e3";
    public const long   SizeBytes = 2_327_524;

    public static bool IsInstalled(string modelDirectory) =>
        File.Exists(Path.Combine(modelDirectory, FileName));

    public static async Task<ProvisioningResult> ProvisionAsync(
        string modelDirectory,
        IProgress<Downloader.DownloadProgress>? progress,
        CancellationToken ct)
    {
        string destination = Path.Combine(modelDirectory, FileName);
        Downloader.DownloadResult download = await Downloader.DownloadAsync(
            Url, destination, Sha256, progress, ct).ConfigureAwait(false);
        return download.Success
            ? ProvisioningResult.Ok(new FileInfo(destination).Length, download.ActualSha256)
            : ProvisioningResult.Fail(download.ErrorMessage ?? "download failed");
    }
}
