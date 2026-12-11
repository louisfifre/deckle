using Xunit;

namespace Deckle.Folders.Tests;

[Trait("Category", "maintenance")]
public sealed class RawReadingMaintenanceTests(ITestOutputHelper output)
{
    public const string FolderVariable = "DECKLE_FOLDERS_RAW_PROBE";

    [Fact(Explicit = true)]
    public void CountReadsPerExtension()
    {
        string? root = Environment.GetEnvironmentVariable(FolderVariable);
        if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root)) return;

        var counts = new SortedDictionary<string, (int Read, int Failed)>(StringComparer.Ordinal);
        var walk = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true };
        foreach (string path in Directory.EnumerateFiles(root, "*", walk))
        {
            if (!PhotoFormats.IsPhoto(path)) continue;
            string ext = Path.GetExtension(path).ToLowerInvariant();
            CaptureReading reading = CaptureDataReader.Read(path);
            (int read, int failed) = counts.GetValueOrDefault(ext);
            counts[ext] = reading.Succeeded && reading.Data.Taken is not null ? (read + 1, failed) : (read, failed + 1);
        }

        foreach ((string ext, (int read, int failed)) in counts)
            output.WriteLine($"{ext,-6} read {read,6}   failed {failed,6}");
    }
}
