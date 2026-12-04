namespace Deckle.Browser;

public static class SmoothScrollRule
{
    public static bool Flatten(bool sitesMayScrollSmoothly, bool systemAnimations) =>
        !sitesMayScrollSmoothly || !systemAnimations;
}
