using System.Diagnostics;

namespace Deckle.Hosting;

public static class ProcessVersion
{
    public static string Display()
    {
        if (Environment.ProcessPath is not { } exe) return "";
        return Trim(FileVersionInfo.GetVersionInfo(exe).ProductVersion);
    }

    public static string Trim(string? productVersion)
    {
        if (string.IsNullOrWhiteSpace(productVersion)) return "";
        int plus = productVersion.IndexOf('+');
        return plus > 0 ? productVersion[..plus] : productVersion;
    }
}
