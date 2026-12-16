using System.Security.Cryptography;
using System.Text;

namespace Deckle.Anytype;

internal static class GatewayPayload
{
    private static readonly string[] IgnoredExtensions = [".pdb"];

    private const string CompleteMarker = ".complete";
    private const int FingerprintLength = 16;

    public static string? Fingerprint(string payloadDirectory)
    {
        if (!File.Exists(Path.Combine(payloadDirectory, GatewayContract.ExecutableName)))
            return null;

        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (string relative in Files(payloadDirectory))
        {
            hash.AppendData(Encoding.UTF8.GetBytes(relative.ToLowerInvariant()));
            hash.AppendData([0]);
            hash.AppendData(File.ReadAllBytes(Path.Combine(payloadDirectory, relative)));
            hash.AppendData([0]);
        }

        return Convert.ToHexString(hash.GetHashAndReset())[..FingerprintLength].ToLowerInvariant();
    }

    public static string Stage(string payloadDirectory, string fingerprint, string versionsRoot)
    {
        string target = Path.Combine(versionsRoot, fingerprint);
        string executable = Path.Combine(target, GatewayContract.ExecutableName);
        if (File.Exists(Path.Combine(target, CompleteMarker)) && File.Exists(executable))
            return executable;

        Directory.CreateDirectory(versionsRoot);
        string staging = Path.Combine(versionsRoot, $".staging-{Guid.NewGuid():N}");
        try
        {
            foreach (string relative in Files(payloadDirectory))
            {
                string destination = Path.Combine(staging, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                File.Copy(Path.Combine(payloadDirectory, relative), destination);
            }
            File.WriteAllText(Path.Combine(staging, CompleteMarker), fingerprint);

            if (Directory.Exists(target))
                Directory.Delete(target, recursive: true);
            Directory.Move(staging, target);
        }
        finally
        {
            if (Directory.Exists(staging))
                TryDelete(staging);
        }

        return executable;
    }

    // Windows refuses to rename a folder whose executable runs, unlike a recursive delete that would half-delete a live version
    public static int Prune(string versionsRoot, string keepFingerprint)
    {
        if (!Directory.Exists(versionsRoot))
            return 0;

        int removed = 0;
        foreach (string folder in Directory.EnumerateDirectories(versionsRoot))
        {
            if (string.Equals(Path.GetFileName(folder), keepFingerprint, StringComparison.OrdinalIgnoreCase))
                continue;

            string doomed = Path.Combine(versionsRoot, $".removing-{Guid.NewGuid():N}");
            try
            {
                Directory.Move(folder, doomed);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                continue;
            }
            if (TryDelete(doomed))
                removed++;
        }
        return removed;
    }

    public static bool IsStagedGateway(string path, string versionsRoot)
    {
        string full = Path.GetFullPath(path);
        string root = Path.GetFullPath(versionsRoot).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        return full.StartsWith(root, StringComparison.OrdinalIgnoreCase)
            && string.Equals(Path.GetFileName(full), GatewayContract.ExecutableName, StringComparison.OrdinalIgnoreCase);
    }

    private static IEnumerable<string> Files(string root) =>
        Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
            .Where(path => !IgnoredExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase))
            .Select(path => Path.GetRelativePath(root, path))
            .Order(StringComparer.OrdinalIgnoreCase);

    private static bool TryDelete(string folder)
    {
        try
        {
            Directory.Delete(folder, recursive: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
