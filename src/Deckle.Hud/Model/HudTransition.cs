namespace Deckle.Hud;

internal enum HudTransition
{
    None,
    FadeIn,
    CrossFade,
    FadeOut,
}

internal static class HudTransitionPolicy
{
    public static HudTransition Choose(HudState from, HudState to, bool animationsEnabled)
    {
        if (!animationsEnabled) return HudTransition.None;
        bool wasShown = from != HudState.Hidden;
        bool isShown = to != HudState.Hidden;
        if (!wasShown) return isShown ? HudTransition.FadeIn : HudTransition.None;
        if (!isShown) return HudTransition.FadeOut;
        return from == HudState.Message || to == HudState.Message
            ? HudTransition.CrossFade
            : HudTransition.None;
    }
}
