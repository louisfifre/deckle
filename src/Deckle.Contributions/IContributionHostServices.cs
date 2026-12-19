using Microsoft.UI.Xaml;

namespace Deckle.Contributions;

public interface IContributionHostServices : IContributionContext
{
    Window CreateOrLog(string name, Func<Window> create);

    void Place(Window window, string name);

    void ApplyTheme(Window window);

    void WhenClosed(Window window, Action closed);

    void WindowOpened(string name);
}
