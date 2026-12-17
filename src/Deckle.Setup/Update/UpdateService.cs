using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

using Deckle.Diagnostics;
using Deckle.Install;

namespace Deckle.Setup;

public static class UpdateService
{
    public sealed record AvailableUpdate(
        string Tag, string Version, string ZipUrl, string Sha256Url, long ZipSize);

    public static AvailableUpdate? Available { get; private set; }

    public static bool IsInstalledLaunch()
    {
        if (UninstallEntry.Read() is not { } existing) return false;
        if (Environment.ProcessPath is not { } exe) return false;
        string installed = Path.Combine(existing.InstallDir, "Deckle.exe");
        return string.Equals(
            Path.GetFullPath(exe), Path.GetFullPath(installed),
            StringComparison.OrdinalIgnoreCase);
    }

    public static async Task<AvailableUpdate?> CheckAsync(CancellationToken ct = default)
    {
        if (!IsInstalledLaunch())
        {
            DeckleSetupSource.Log.UpdateCheckSkippedDetail("not_an_installed_launch");
            return null;
        }

        string installedVersion = UninstallEntry.Read()!.Version;
        try
        {
            var release = await ReleaseResolver.ResolveLatestAsync(ct).ConfigureAwait(false);
            string latestVersion = ReleaseResolver.BareVersion(release.Tag);

            bool newer = Version.TryParse(installedVersion, out var current)
                && Version.TryParse(latestVersion, out var latest)
                && latest > current;

            if (newer)
            {
                Available = new AvailableUpdate(
                    release.Tag, latestVersion, release.ZipUrl, release.Sha256Url, release.ZipSize);
                DeckleSetupSource.Log.UpdateAvailable();
            }
            else
            {
                Available = null;
                DeckleSetupSource.Log.UpdateUpToDate();
            }
            DeckleSetupSource.Log.UpdateCheckDetail(installedVersion, latestVersion, newer);

            return Available;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            int status = ex is System.Net.Http.HttpRequestException { StatusCode: { } code } ? (int)code : 0;
            DeckleSetupSource.Log.UpdateCheckFailed(ExceptionTypeName.Of(ex), ex.Message, status);
            return null;
        }
    }
}
