using System.IO;
using Deckle.Core;
using Deckle.Diagnostics;
using Deckle.Install;

namespace Deckle.Anytype;

public static class BackendInstallation
{
    public static string ProvidersDirectory { get; } = InstallPaths.DefaultProvidersDir;

    public static string InstallDirectory { get; } = Path.Combine(ProvidersDirectory, "Anytype");

    public static string LegacyInstallDirectory { get; } = InstallPaths.LegacyAnytypeProviderDir;

    private static BackendProviderStore Store { get; } =
        new(InstallDirectory, LegacyInstallDirectory);

    public sealed record BackendBundle(
        string Version,
        string Url,
        string Sha256,
        long SizeBytes,
        string DisplayName);

    internal const string LegacyBundleVersion = "0.3.6";

    // anytype must link the UCRT, not msvcrt.dll: tantivy-go's cross-allocator free dies with 0xC0000374
    public static BackendBundle CurrentBundle { get; } = new(
        Version:     "0.5.4",
        Url:         "https://github.com/anyproto/anytype-cli/releases/download/v0.5.4/anytype-cli-v0.5.4-windows-amd64.zip",
        Sha256:      "7c12a7f804b7477c0828f40fac7de152ad3cb2ed64100442230406dc8a6e4799",
        SizeBytes:   51_644_922L,
        DisplayName: "Anytype backend (anytype-cli)");

    public static bool IsInstalled() => Store.IsInstalled(CurrentBundle.Version);

    public static Task<bool> InstallFromZipAsync(string zipPath, CancellationToken ct) =>
        Store.InstallFromZipAsync(zipPath, CurrentBundle.Version, ct);

    public static async Task<bool> PrepareAsync(CancellationToken ct = default)
    {
        try
        {
            bool hadActive = Store.ResolveActiveSpec() is not null;
            bool hasLegacy = File.Exists(Store.LegacyExecutablePath);
            bool ready = await Store.MigrateLegacyAsync(LegacyBundleVersion, ct).ConfigureAwait(false);

            string action = hadActive ? "none"
                : !hasLegacy ? "absent"
                : ready ? "migrated_legacy"
                : "migration_incomplete";
            DeckleAnytypeSource.Log.BackendInstallationChecked(
                action, Store.ActiveVersion() ?? "", CurrentBundle.Version);
            if (action == "migration_incomplete")
                DeckleAnytypeSource.Log.BackendInstallationPrepareFailed("legacy_copy_incomplete", "", "");
            return ready;
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            DeckleAnytypeSource.Log.BackendInstallationPrepareFailed("exception", ExceptionTypeName.Of(ex), ex.Message);
            throw;
        }
    }

    public static async Task<ProvisioningResult> ProvisionAsync(
        IProgress<Downloader.DownloadProgress> progress,
        CancellationToken ct)
    {
        Directory.CreateDirectory(InstallDirectory);
        string zipPath = Path.Combine(InstallDirectory, $"bundle-{Guid.NewGuid():N}.zip");
        try
        {
            Downloader.DownloadResult download = await Downloader.DownloadAsync(
                CurrentBundle.Url, zipPath, CurrentBundle.Sha256, progress, ct);
            if (!download.Success)
                return ProvisioningResult.Fail(download.ErrorMessage ?? "download failed");

            bool installed = await InstallFromZipAsync(zipPath, ct);
            return installed
                ? ProvisioningResult.Ok(CurrentBundle.SizeBytes, download.ActualSha256)
                : ProvisioningResult.Fail("bundle did not contain anytype.exe");
        }
        finally
        {
            try { if (File.Exists(zipPath)) File.Delete(zipPath); }
            catch (Exception ex)
            {
                DeckleAnytypeSource.Log.BackendProviderFileOperationFailed(
                    "delete_bundle_zip", ExceptionTypeName.Of(ex), ex.Message);
            }
        }
    }

    public static BackendProcessSpec? ServeSpec() => Store.ResolveActiveSpec();

    internal static IBackendProviderCatalog ProviderCatalog => Store;
}
