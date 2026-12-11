using Microsoft.UI.Composition;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Hud;

public sealed class ActiveMicaBackdrop : SystemBackdrop
{
    private MicaController? _controller;
    private readonly SystemBackdropConfiguration _configuration = new() { IsInputActive = true };

    protected override void OnTargetConnected(ICompositionSupportsSystemBackdrop target, XamlRoot xamlRoot)
    {
        base.OnTargetConnected(target, xamlRoot);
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
    }

    protected override void OnDefaultSystemBackdropConfigurationChanged(ICompositionSupportsSystemBackdrop target, XamlRoot xamlRoot)
        => CopyTheme(target, xamlRoot);

    private void CopyTheme(ICompositionSupportsSystemBackdrop target, XamlRoot xamlRoot)
    {
        SystemBackdropConfiguration window = GetDefaultSystemBackdropConfiguration(target, xamlRoot);
        _configuration.Theme = window.Theme;
        _configuration.IsHighContrast = window.IsHighContrast;
    }
}
