namespace Deckle.Shell;

// After a TRUE WM_QUERYENDSESSION verdict the process can be killed once the window procedure returns.
public enum SessionEndStep
{
    None,

    Asked,

    Ending,

    Cancelled,
}

public readonly record struct SessionEndSignal(SessionEndStep Step, string Reason, bool Critical)
{
    public const uint WM_QUERYENDSESSION = 0x0011;
    public const uint WM_ENDSESSION      = 0x0016;

    private const long EndSessionCloseApp = 0x00000001;
    private const long EndSessionCritical = 0x40000000;
    private const long EndSessionLogoff   = 0x80000000;

    public static SessionEndSignal Read(uint message, nuint wParam, nint lParam)
    {
        if (message != WM_QUERYENDSESSION && message != WM_ENDSESSION)
            return new SessionEndSignal(SessionEndStep.None, "", false);

        long flags = unchecked((uint)lParam);
        string reason = (flags & EndSessionCloseApp) != 0 ? "close_app"
            : (flags & EndSessionLogoff) != 0 ? "logoff"
            : "shutdown";
        bool critical = (flags & EndSessionCritical) != 0;

        SessionEndStep step = message == WM_QUERYENDSESSION
            ? SessionEndStep.Asked
            : wParam != 0 ? SessionEndStep.Ending : SessionEndStep.Cancelled;

        return new SessionEndSignal(step, reason, critical);
    }
}
