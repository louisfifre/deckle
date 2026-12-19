using Deckle.Core;

namespace Deckle.Transcription.Parakeet;

public sealed record ParakeetModelFile(string Path, long SizeBytes, string Sha256)
{
    public string Url => $"{ParakeetModelCatalog.RepositoryUrl}/resolve/{ParakeetModelCatalog.Revision}/{Path}";

    public string LocalPath(string modelFolder) =>
        System.IO.Path.Combine(modelFolder, Path.Replace('/', System.IO.Path.DirectorySeparatorChar));
}

public static class ParakeetModelCatalog
{
    public const string Repository = "Olicorne/parakeet-tdt-0.6b-v3-ultra-onnx";

    public const string Revision = "db1fd7a2d89672e8e52383505f0149076faab6f7";

    public const string RepositoryUrl = "https://huggingface.co/" + Repository;

    public const string BrowseUrl = RepositoryUrl + "/tree/" + Revision;

    public static IReadOnlyList<ParakeetModelFile> Files { get; } =
    [
        new("vocab.txt", 93_939, "d58544679ea4bc6ac563d1f545eb7d474bd6cfa467f0a6e2c1dc1c7d37e3c35d"),
        new("fp32/encoder-model.onnx", 503_828, "af8d232c654c696eb07a3cf9fa164a9649209b759409e6ec9913f8155d255a23"),
        new("fp32/encoder-model.onnx.data.000", 1_483_313_152, "2762ecdbc59be479843dca0140e49300fd6e98ec994e19d0a7003308f0b3282d"),
        new("fp32/encoder-model.onnx.data.001", 952_109_056, "d26ce092d3291e893f79794cb06306f6d18390dee332330d68fc4b096b4762f3"),
        new("fp32/decoder_joint-model.onnx", 9_296, "7fa05c5183dfc89dbb0f34d4b2e7935f877762f2438bbcc79729f4e2d00eb041"),
        new("fp32/decoder_joint-model.onnx.data", 72_514_072, "5d6873a9bf49b704270a3e3dcc6c71090e1edd3248c6499b5d3cadd9f23dbcec"),
    ];

    public static ParakeetModelFile Fp16Encoder { get; } =
        new("fp16/encoder-model.fp16.onnx", 1_218_170_745, "f8353ed512daff07a3ca60e0845af2893c435325911fa8b4d21f9d63aa80250b");

    public static IReadOnlyList<ParakeetModelFile> FilesFor(ParakeetEncoderPrecision precision) =>
        precision == ParakeetEncoderPrecision.Fp16
            ? [.. Files.Where(file => !file.Path.StartsWith("fp32/encoder-model", StringComparison.Ordinal)), Fp16Encoder]
            : Files;

    public static long TotalBytesFor(ParakeetEncoderPrecision precision) => FilesFor(precision).Sum(file => file.SizeBytes);

    public static long TotalBytes { get; } = Files.Sum(file => file.SizeBytes);

    public static bool IsInstalled(string modelFolder, ParakeetEncoderPrecision precision) =>
        new ParakeetModelFiles(modelFolder).IsCompleteFor(precision)
        && FilesFor(precision).All(file => HasPinnedSize(file.LocalPath(modelFolder), file));

    public static bool IsPresent(string configuredDirectory, string modelsDirectory, ParakeetEncoderPrecision precision)
    {
        ParakeetModelFiles files = ParakeetModelFiles.Resolve(configuredDirectory, modelsDirectory);
        return string.IsNullOrWhiteSpace(configuredDirectory)
            ? IsInstalled(files.Directory, precision)
            : files.IsCompleteFor(precision);
    }

    public static Task<ProvisioningResult> ProvisionAsync(
        string modelFolder,
        ParakeetEncoderPrecision precision,
        IProgress<Downloader.DownloadProgress>? progress,
        CancellationToken ct) =>
        ProvisionAsync(modelFolder, FilesFor(precision), progress, Downloader.DownloadAsync, ct);

    internal static async Task<ProvisioningResult> ProvisionAsync(
        string modelFolder,
        IReadOnlyList<ParakeetModelFile> files,
        IProgress<Downloader.DownloadProgress>? progress,
        Func<string, string, string?, IProgress<Downloader.DownloadProgress>?, CancellationToken, Task<Downloader.DownloadResult>> download,
        CancellationToken ct)
    {
        long total = files.Sum(file => file.SizeBytes);
        long completed = 0;

        foreach (ParakeetModelFile file in files)
        {
            string destination = file.LocalPath(modelFolder);

            if (HasPinnedSize(destination, file))
            {
                completed += file.SizeBytes;
                progress?.Report(new Downloader.DownloadProgress(completed, total));
                continue;
            }

            long before = completed;
            var fileProgress = progress is null
                ? null
                : new InlineProgress(p => progress.Report(new Downloader.DownloadProgress(before + p.BytesDownloaded, total)));

            Downloader.DownloadResult result = await download(file.Url, destination, file.Sha256, fileProgress, ct)
                .ConfigureAwait(false);
            if (!result.Success)
                return ProvisioningResult.Fail($"{file.Path}: {result.ErrorMessage ?? "download failed"}");

            completed += file.SizeBytes;
        }

        return ProvisioningResult.Ok(completed);
    }
    private static bool HasPinnedSize(string path, ParakeetModelFile file)
    {
        try { return File.Exists(path) && new FileInfo(path).Length == file.SizeBytes; }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    private sealed class InlineProgress(Action<Downloader.DownloadProgress> report) : IProgress<Downloader.DownloadProgress>
    {
        public void Report(Downloader.DownloadProgress value) => report(value);
    }
}
