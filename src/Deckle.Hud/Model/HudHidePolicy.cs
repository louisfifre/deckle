namespace Deckle.Hud;

internal static class HudHidePolicy
{
    public static bool ShouldHonorHide(HudState current, MessageKind? currentMessageKind) =>
        !(current == HudState.Message
          && currentMessageKind is MessageKind.Warning or MessageKind.Critical);
}
