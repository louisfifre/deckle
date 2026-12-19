using Deckle.Diagnostics;
using Microsoft.UI.Composition;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Hud;

public sealed class ActiveMicaBackdrop : SystemBackdrop
{
    private MicaController? _controller;
    private readonly SystemBackdropConfiguration _configuration = new() { IsInputActive = true };
    // Held so WinUI's configuration callback gets the target: once nothing holds its wrapper it passes null and the theme copy throws.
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
            DeckleHudSource.Log.BackdropThemeCopyFailed(ExceptionTypeName.Of(ex), ex.HResult, fallback.ToString());
        }
    }
}
