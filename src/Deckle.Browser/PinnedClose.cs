namespace Deckle.Browser;

public enum PinnedCloseAction
{
    GoToPinnedAddress,

    Close,
}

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
