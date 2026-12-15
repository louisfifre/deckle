using Microsoft.UI.Composition;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Hud;

// Mica that stays Mica on a window that is never active.
//
// MicaBackdrop follows the window's activation: an inactive window falls back
// to a flat colour. The HUD, its overlay cards and the transcript panel are
// no-activate windows, so they are never active and MicaBackdrop would show
// that flat colour all the time. This backdrop drives a MicaController with
// its own configuration, whose IsInputActive stays true; the theme and high
// contrast are still copied from the window's default configuration, so the
// material follows light, dark and contrast like every other Deckle window.
public sealed class ActiveMicaBackdrop : SystemBackdrop
{
    private MicaController? _controller;
    private readonly SystemBackdropConfiguration _configuration = new() { IsInputActive = true };
    // Held so WinUI's later configuration callback receives the target: once
    // nothing holds its wrapper, it passes null and the theme copy throws.
    private ICompositionSupportsSystemBackdrop? _target;
    private XamlRoot? _xamlRoot;

    public SystemBackdropTheme Theme => _configuration.Theme;

    protected override void OnTargetConnected(ICompositionSupportsSystemBackdrop target, XamlRoot xamlRoot)
    {
        base.OnTargetConnected(target, xamlRoot);
        _target = target;
        _xamlRoot = xamlRoot;
        CopyTheme(target, xamlRoot);
        _controller = new MicaController();
        _controller.SetSystemBackdropConfiguration(_configuration);
        _controller.AddSystemBackdropTarget(target);
    }

    protected override void OnTargetDisconnected(ICompositionSupportsSystemBackdrop target)
    {
        base.OnTargetDisconnected(target);
        _controller?.RemoveSystemBackdropTarget(target);
        _controller?.Dispose();
        _controller = null;
        _target = null;
        _xamlRoot = null;
    }

    // Raised when the window's theme, contrast or activation changes: take the
    // theme and contrast, never the activation.
    protected override void OnDefaultSystemBackdropConfigurationChanged(ICompositionSupportsSystemBackdrop target, XamlRoot xamlRoot)
        => CopyTheme(target ?? _target, xamlRoot ?? _xamlRoot);

    public void Refresh()
    {
        if (_xamlRoot is not null) CopyTheme(_target, _xamlRoot);
    }

    private void CopyTheme(ICompositionSupportsSystemBackdrop? target, XamlRoot? xamlRoot)
    {
        try
        {
            SystemBackdropConfiguration window = GetDefaultSystemBackdropConfiguration(target!, xamlRoot!);
            _configuration.Theme = window.Theme;
            _configuration.IsHighContrast = window.IsHighContrast;
        }
        catch (Exception ex)
        {
            SystemBackdropTheme fallback = (xamlRoot?.Content as FrameworkElement)?.ActualTheme switch
            {
                ElementTheme.Light => SystemBackdropTheme.Light,
                ElementTheme.Dark => SystemBackdropTheme.Dark,
                _ => _configuration.Theme,
            };
            _configuration.Theme = fallback;
            DeckleHudSource.Log.BackdropThemeCopyFailed(ex.GetType().Name, ex.HResult, fallback.ToString());
        }
    }
}
