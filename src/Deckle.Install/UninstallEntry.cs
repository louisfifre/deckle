using Microsoft.Win32;

namespace Deckle.Install;

public static class UninstallEntry
{
    private const string KeyPath =
        @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Deckle";

    public sealed record ExistingInstall(string InstallDir, string Version);

    public static ExistingInstall? Read()
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(KeyPath);
        if (key?.GetValue("InstallLocation") is not string dir || string.IsNullOrWhiteSpace(dir)) return null;
        if (key.GetValue("DisplayVersion") is not string version || string.IsNullOrWhiteSpace(version)) return null;
        return new ExistingInstall(dir, version);
    }

    public static void Write(string installDir, string version, string uninstallerPath, long estimatedSizeBytes)
    {
        using RegistryKey key = Registry.CurrentUser.CreateSubKey(KeyPath, writable: true);
        key.SetValue("DisplayName", "Deckle");
        key.SetValue("DisplayVersion", version);
        key.SetValue("Publisher", "Louis Fifre");
        key.SetValue("InstallLocation", installDir);
        key.SetValue("DisplayIcon", Path.Combine(installDir, "Deckle.exe"));
        key.SetValue("UninstallString", $"\"{uninstallerPath}\" --uninstall");
        key.SetValue("QuietUninstallString", $"\"{uninstallerPath}\" --uninstall -y");
        key.SetValue("NoModify", 1, RegistryValueKind.DWord);
        key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        key.SetValue("EstimatedSize", (int)(estimatedSizeBytes / 1024), RegistryValueKind.DWord);
    }

    public static void Remove() =>
        Registry.CurrentUser.DeleteSubKeyTree(KeyPath, throwOnMissingSubKey: false);
}
