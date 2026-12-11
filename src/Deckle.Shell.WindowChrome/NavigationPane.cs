using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Shell.WindowChrome;

public sealed partial class NavigationPane
{
    public const double DefaultDockedFromWidth = 641;

    private static readonly Dictionary<string, bool> Choices = [];

    private readonly NavigationView _nav;
    private readonly string _windowKey;
    private readonly double _dockedFromWidth;
    private readonly NavigationPaneState _state;
    private bool _applying;

    private NavigationPane(NavigationView nav, string windowKey, bool openAtFirst, double dockedFromWidth)
    {
        _nav = nav;
        _windowKey = windowKey;
        _dockedFromWidth = dockedFromWidth;
        bool openByChoice = Choices.TryGetValue(windowKey, out bool kept) ? kept : openAtFirst;
        _state = new NavigationPaneState(openByChoice, docked: true);

        nav.SizeChanged += OnSizeChanged;
        nav.PaneClosed += OnPaneClosed;
        Apply();
    }

    public static NavigationPane Attach(
        NavigationView nav, string windowKey, bool openAtFirst = true, double dockedFromWidth = DefaultDockedFromWidth) =>
        new(nav, windowKey, openAtFirst, dockedFromWidth);

    public event Action? Changed;

    public bool IsOpen => _state.PaneOpen;

    public bool IsOverPage => !_state.Docked;

    public void Toggle()
    {
        _state.Toggle();
        Remember();
        Apply();
    }

    public void SetOpen(bool open)
    {
        if (open == _state.PaneOpen) return;
        _state.SetOpen(open);
        Remember();
        Apply();
    }

    public void CloseIfOverPage()
    {
        if (_state.Docked || !_state.OpenOverPage) return;
        _state.SetOpen(false);
        Apply();
    }

    private void Remember()
    {
        if (_state.Docked) Choices[_windowKey] = _state.OpenByChoice;
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs args)
    {
        if (_state.SetDocked(args.NewSize.Width >= _dockedFromWidth)) Apply();
    }

    private void OnPaneClosed(NavigationView sender, object args)
    {
        if (_applying) return;
        _state.ClosedOverPage();
        Changed?.Invoke();
    }

    private void Apply()
    {
        _applying = true;
        try
        {
            NavigationViewPaneDisplayMode mode = _state.Docked
                ? NavigationViewPaneDisplayMode.Left
                : NavigationViewPaneDisplayMode.LeftMinimal;
            if (_nav.PaneDisplayMode != mode) _nav.PaneDisplayMode = mode;
            if (_nav.IsPaneOpen != _state.PaneOpen) _nav.IsPaneOpen = _state.PaneOpen;
        }
        finally
        {
            _applying = false;
        }
        Changed?.Invoke();
    }
}
