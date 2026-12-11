using Microsoft.Win32;

namespace Deckle.Shell.Taskbar;

internal sealed class NotifyIconSettingsKey(string rootPath, bool nudgeExplorer)
{
    private const string NudgeValueName = "DeckleNudge";

    public string RootPath { get; } = rootPath;

    public IReadOnlyDictionary<string, uint?>? ReadPromotions()
    {
        using RegistryKey? root = Registry.CurrentUser.OpenSubKey(RootPath);
        if (root is null) return null;

        var promotions = new Dictionary<string, uint?>(StringComparer.OrdinalIgnoreCase);
        foreach (string name in root.GetSubKeyNames())
        {
            using RegistryKey? icon = root.OpenSubKey(name);
            if (icon is null) continue;
            promotions[name] = icon.GetValue(TrayIconPromotion.ValueName) is int value ? unchecked((uint)value) : null;
        }
        return promotions;
    }

    public string PathOf(string subkey) => RootPath + @"\" + subkey;

    public string? SubkeyOf(string keyPath)
    {
        string prefix = RootPath + @"\";
        if (!keyPath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return null;
        string subkey = keyPath[prefix.Length..];
        return subkey.Length == 0 || subkey.Contains('\\') ? null : subkey;
    }

    public bool Write(string subkey, uint? value)
    {
        using RegistryKey? icon = Registry.CurrentUser.OpenSubKey(PathOf(subkey), writable: true);
        if (icon is null) return false;

        if (value is uint dword) icon.SetValue(TrayIconPromotion.ValueName, unchecked((int)dword), RegistryValueKind.DWord);
        else icon.DeleteValue(TrayIconPromotion.ValueName, throwOnMissingValue: false);

        if (nudgeExplorer) Nudge(icon);
        return true;
    }

    private static void Nudge(RegistryKey icon)
    {
        icon.SetValue(NudgeValueName, string.Empty, RegistryValueKind.String);
        icon.DeleteValue(NudgeValueName, throwOnMissingValue: false);
    }
}
