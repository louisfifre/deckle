namespace Deckle.Autocorrect;

internal static class QwertyAdjacency
{
    private static readonly Dictionary<char, string> Neighbourhood = new()
    {
        ['q'] = "was",
        ['w'] = "qeasd",
        ['e'] = "wrsdf",
        ['r'] = "etdfg",
        ['t'] = "ryfgh",
        ['y'] = "tughj",
        ['u'] = "yihjk",
        ['i'] = "uojkl",
        ['o'] = "ipkl",
        ['p'] = "ol",
        ['a'] = "qwsz",
        ['s'] = "qweadzx",
        ['d'] = "wersfxc",
        ['f'] = "ertdgcv",
        ['g'] = "rtyfhvb",
        ['h'] = "tyugjbn",
        ['j'] = "yuihknm",
        ['k'] = "uiojlm",
        ['l'] = "iopk",
        ['z'] = "asx",
        ['x'] = "sdzc",
        ['c'] = "dfxv",
        ['v'] = "fgcb",
        ['b'] = "ghvn",
        ['n'] = "hjbm",
        ['m'] = "jkn",
    };

    public static string Neighbours(char lower) =>
        Neighbourhood.TryGetValue(lower, out string? n) ? n : string.Empty;
}
