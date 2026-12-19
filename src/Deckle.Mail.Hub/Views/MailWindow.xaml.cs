using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using WinRT.Interop;
using Deckle.Core;
using Deckle.Diagnostics;
using Deckle.Shell;
using Deckle.Shell.WindowChrome;

namespace Deckle.Mail.Hub;

public sealed partial class MailWindow : Window, IMailShell
{
    private readonly IntPtr _hwnd;
    private IMailHubSource _source = new SampleMailHubSource(SampleScenario.NormalDay);

    public MailWindow()
    {
        InitializeComponent();
        _hwnd = WindowNative.GetWindowHandle(this);

        SetRecordingState(false);

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Tall;

        // The title bar control stamps caption padding in physical pixels (upstream px/DIP bug), inflating the reserve above 100%.
        CaptionInsetCorrection.Attach(AppTitleBar, AppWindow);

        SystemBackdrop = new MicaBackdrop();

        Title = MailText.Get("Window_Title");

        double dpiScale = Dpi.ScaleOf(NativeMethods.GetDpiForWindow(_hwnd));
        var workArea = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest).WorkArea;
        AppWindow.Resize(new Windows.Graphics.SizeInt32(
            Math.Min((int)(1280 * dpiScale), workArea.Width),
            Math.Min((int)(860 * dpiScale), workArea.Height)));

        var presenter = OverlappedPresenter.Create();
        presenter.IsMinimizable = true;
        presenter.IsMaximizable = true;
        presenter.IsResizable = true;
        presenter.PreferredMinimumWidth = (int)(400 * dpiScale);
        presenter.PreferredMinimumHeight = (int)(400 * dpiScale);
        AppWindow.SetPresenter(presenter);

        _pane = NavigationPane.Attach(Nav, windowKey: "mail");
        ComponentMotion.Still(ProblemsFlyout);
        ComponentMotion.Still(Nav);

        InstallBackInputs();
        Session = LoadSession(_source);
        RebuildRail();
        ShowFirstPage();
        RefreshProblems();

        if (Content is FrameworkElement root)
        {
            _lastTheme = root.ActualTheme;
            root.ActualThemeChanged += OnRootActualThemeChanged;
        }
        Closed += (_, _) => Session.Changed -= OnSessionChanged;
    }

    public TriageSession Session { get; private set; }

    public void UseSource(IMailHubSource source)
    {
        _source = source;
        Session.Changed -= OnSessionChanged;
        Session = LoadSession(source);
        _folded.Clear();
        RebuildRail();
        ShowFirstPage();
        RefreshProblems();
    }

    public void UseScenario(SampleScenario scenario) => UseSource(new SampleMailHubSource(scenario));

    private TriageSession LoadSession(IMailHubSource source)
    {
        var session = new TriageSession(source);
        session.Changed += OnSessionChanged;
        DeckleMailHubSource.Log.DataLoaded(
            source.GetType().Name, session.Mailboxes.Count, session.WaitingCount(MailFilter.All), session.InfoLines.Count);
        return session;
    }

    private void OnSessionChanged(SessionChange change)
    {
        if ((change & (SessionChange.Mailboxes | SessionChange.Activity | SessionChange.Rows)) != 0)
        {
            if (MailRail.Shape(MailRail.Build(Session, id => !_folded.Contains(id))) != _railShape) RebuildRail();
            else RefreshRailCounts();
        }

        if ((change & (SessionChange.Mailboxes | SessionChange.Problems | SessionChange.Rows)) != 0)
            RefreshProblems();
    }

    private ElementTheme _lastTheme;

    private void OnRootActualThemeChanged(FrameworkElement sender, object args)
    {
        var to = sender.ActualTheme;
        if (to == _lastTheme) return;
        string source = ThemeRequestSourceProbe.Consume() ?? "system";
        DeckleThemeSource.Log.ThemeChanged("mail", _lastTheme.ToString(), to.ToString(), source);
        _lastTheme = to;
    }

    public void SetRecordingState(bool isRecording)
    {
        if (DispatcherQueue.HasThreadAccess) ApplyRecordingState(isRecording);
        else DispatcherQueue.TryEnqueueObserved(
            operation: "engine-state-sync", caller: "mail-window",
            callback: () => ApplyRecordingState(isRecording),
            rejectSource: "MAIL", rejectWhat: "recording state sync");
    }

    private void ApplyRecordingState(bool isRecording)
    {
        string? icoPath = IconAssets.ResolvePath(isRecording);
        if (icoPath is not null) AppWindow.SetIcon(icoPath);
        string? pngPath = IconAssets.ResolveImagePath(isRecording);
        if (pngPath is not null)
            AppTitleBar.IconSource = new ImageIconSource { ImageSource = new BitmapImage(new Uri(pngPath)) };
    }

    public void ShowAndActivate()
    {
        if (AppWindow.Presenter is OverlappedPresenter op && op.State == OverlappedPresenterState.Minimized)
            op.Restore();

        AppWindow.Show();
        Activate();
        NativeMethods.SetForegroundWindow(_hwnd);
        WindowingProbe.EmitWindowPositioned(_hwnd, "mail", "Center");
    }

    private readonly NavigationPane _pane;

    private void OnTitleBarPaneToggleRequested(TitleBar sender, object args) => _pane.Toggle();
}
