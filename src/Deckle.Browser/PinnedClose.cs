namespace Deckle.Browser;

/// <summary>What Ctrl+W does on a pinned site.</summary>
public enum PinnedCloseAction
{
    /// <summary>The site has been browsed away: it goes back to its pinned address.</summary>
    GoToPinnedAddress,

    /// <summary>The site is at its pinned address: it stops and stays as an icon.</summary>
    Close,
}

// The decision of Ctrl+W on a pinned site, apart from the window. Browsed away
// means the two addresses differ once the fragment (from '#') is dropped: a
// move within the page is not a move away.
public static class PinnedClose
{
    public static PinnedCloseAction Decide(string currentAddress, string pinnedAddress) =>
        string.Equals(WithoutFragment(currentAddress), WithoutFragment(pinnedAddress), StringComparison.Ordinal)
            ? PinnedCloseAction.Close
            : PinnedCloseAction.GoToPinnedAddress;

    private static string WithoutFragment(string address)
    {
        int at = address.IndexOf('#');
        return at < 0 ? address : address[..at];
    }
}
