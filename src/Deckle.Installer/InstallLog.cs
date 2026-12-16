using System.Globalization;
using System.Text;

namespace Deckle.Installer;

internal static class InstallLog
{
    private const long MaxBytes = 512 * 1024;

    private static readonly object s_sync = new();

    public static string FilePath { get; } = Path.Combine(Path.GetTempPath(), "Deckle-Installer.log");

    public static bool Cancelled { get; private set; }

    public static void MarkCancelled() => Cancelled = true;

    public static void Info(string message) => Write("Information", message);

    public static void Warning(string message) => Write("Warning", message);

    public static void Error(string message) => Write("Error", message);

    public static void Verbose(string message) => Write("Verbose", message);

    public static string Cause(Exception ex) =>
        $"ex_type={ex.GetType().Name} | ex_message={Flatten(ex.Message)}";

    public static string Flatten(string text) =>
        text.Replace('\r', ' ').Replace('\n', ' ');

    private static void Write(string level, string message)
    {
        string line = string.Create(CultureInfo.InvariantCulture,
            $"{DateTime.UtcNow:yyyy-MM-ddTHH:mm:ss.fffZ} | {level} | pid={Environment.ProcessId} | {message}{Environment.NewLine}");
        lock (s_sync)
        {
            try
            {
                var info = new FileInfo(FilePath);
                FileMode mode = info.Exists && info.Length > MaxBytes ? FileMode.Create : FileMode.Append;
                using var stream = new FileStream(FilePath, mode, FileAccess.Write, FileShare.ReadWrite);
                byte[] bytes = Encoding.UTF8.GetBytes(line);
                stream.Write(bytes, 0, bytes.Length);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
