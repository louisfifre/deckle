using System.Globalization;

namespace Deckle.Core;

public static class FolderNameOrder
{
    public static readonly IComparer<string> Comparer = Comparer<string>.Create((a, b) =>
        CultureInfo.CurrentCulture.CompareInfo.Compare(a, b, CompareOptions.IgnoreCase | CompareOptions.NumericOrdering));
}
