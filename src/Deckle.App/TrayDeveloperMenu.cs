using Deckle.Shell.TrayMenu;

namespace Deckle.App;

internal static class TrayDeveloperMenu
{
    internal const string CaptureInterfaceId = "capture-interface";
    internal const string LogsId = "logs";
    internal const string RestartId = "restart";

    internal static IReadOnlyList<TrayMenuEntry> Compose(
        Func<string, string> label,
        Action captureInterface,
        Action openLogs,
        Action restart)
    {
        var entries = new List<TrayMenuEntry>();
        entries.Add(new TrayMenuCommand(
            CaptureInterfaceId, () => label("TrayMenu_CaptureInterface"), captureInterface));
        entries.Add(new TrayMenuSeparator());
        entries.Add(new TrayMenuCommand(LogsId, () => label("TrayMenu_Logs"), openLogs));
        entries.Add(new TrayMenuCommand(RestartId, () => label("TrayMenu_Restart"), restart));
        return entries;
    }
}
