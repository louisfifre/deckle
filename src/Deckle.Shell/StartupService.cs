namespace Deckle.Shell;

public static class StartupService
{
    public static bool DefaultEnabled => AutostartService.DefaultEnabled;

    public static bool StartsAtLogon() =>
        AutostartService.IsEnabled() || ElevatedStartupService.IsEnabled();

    public static bool StartStartup() => AutostartService.Enable();

    public static bool StopStartup()
    {
        bool ok = true;
        if (AutostartService.IsEnabled()) ok &= AutostartService.Disable();
        if (ElevatedStartupService.IsEnabled()) ok &= ElevatedStartupService.RemoveTask();
        return ok;
    }
}
