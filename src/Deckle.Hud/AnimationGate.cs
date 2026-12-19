namespace Deckle.Hud;

internal sealed class AnimationGate
{
    public AnimationGate(bool isEnabled) => IsEnabled = isEnabled;

    public bool IsEnabled { get; private set; }

    public event Action? Disabled;

    public bool SetEnabled(bool isEnabled)
    {
        if (IsEnabled == isEnabled) return false;

        IsEnabled = isEnabled;
        if (!isEnabled)
            Disabled?.Invoke();

        return true;
    }
}
