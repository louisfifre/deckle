using Deckle.Input;

namespace Deckle.App;

public partial class App
{
    private KeyboardInputHost? _keyboardMouseHost;

    private void InitializeInputHost() => _keyboardMouseHost = new KeyboardInputHost();
}
