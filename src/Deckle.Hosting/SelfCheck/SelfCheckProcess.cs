using System.Runtime.InteropServices;
using System.Text.Json;

namespace Deckle.Hosting.SelfCheck;

public static class SelfCheckProcess
{
    public const int Passed = 0;
    public const int Failed = 1;
    public const int Refused = 2;

    public static void WriteRefusal(string? outputFolder, string reason)
    {
        if (string.IsNullOrWhiteSpace(outputFolder)) return;
        try
        {
            Directory.CreateDirectory(outputFolder);
            File.WriteAllText(Path.Combine(outputFolder, SelfCheckReport.FileName),
                JsonSerializer.Serialize(
                    new { outcome = "refused", reason },
                    new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception)
        {
        }
    }

    public static void TerminateWithoutExitHandlers(int code)
        => TerminateProcess(GetCurrentProcess(), (uint)code);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool TerminateProcess(nint process, uint exitCode);

    [DllImport("kernel32.dll")]
    private static extern nint GetCurrentProcess();
}
