namespace Deckle.Shell.Foreground;

public static class FullscreenNotificationState
{
    public const int QUNS_BUSY                    = 2;
    public const int QUNS_RUNNING_D3D_FULL_SCREEN = 3;
    public const int QUNS_PRESENTATION_MODE       = 4;

    public static bool ReadsAsFullscreen(int quns) =>
        quns is QUNS_RUNNING_D3D_FULL_SCREEN or QUNS_PRESENTATION_MODE;
}
