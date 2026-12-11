using Deckle.Anytype;

namespace Deckle.Home;

internal static class HomeTerms
{
    private const string DisplayLanguage = "fr";

    public static readonly SpaceTerms Current =
        SpaceTerms.Load(typeof(HomeTerms).Assembly, "Deckle.Home.Terms.terms", DisplayLanguage);
}
