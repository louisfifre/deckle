namespace Deckle.Shell.WindowChrome;

public sealed class NavigationPaneState
{
    public NavigationPaneState(bool openByChoice, bool docked)
    {
        OpenByChoice = openByChoice;
        Docked = docked;
    }

    public bool Docked { get; private set; }

    public bool OpenByChoice { get; private set; }

    public bool OpenOverPage { get; private set; }

    public bool PaneOpen => Docked ? OpenByChoice : OpenOverPage;

    public bool SetDocked(bool docked)
    {
        if (docked == Docked) return false;
        Docked = docked;
        OpenOverPage = false;
        return true;
    }

    public void Toggle() => SetOpen(!PaneOpen);

    public void SetOpen(bool open)
    {
        if (Docked) OpenByChoice = open;
        else OpenOverPage = open;
    }

    public void ClosedOverPage()
    {
        if (!Docked) OpenOverPage = false;
    }
}
