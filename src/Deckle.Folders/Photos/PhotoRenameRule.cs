using System.Globalization;
using System.Text.RegularExpressions;

namespace Deckle.Folders;

public static partial class PhotoRenameRule
{
    public const string DateFormat = "yyyy-MM-dd_HHmmss";

    public static string NameFor(string fileName, DateTime taken) =>
        taken.ToString(DateFormat, CultureInfo.InvariantCulture) + "_" + WithoutDatePrefix(fileName);

    public static bool HasDatePrefix(string fileName) => DatePrefix().IsMatch(fileName);

    public static string WithoutDatePrefix(string fileName)
    {
        Match m = DatePrefix().Match(fileName);
        return m.Success ? fileName[m.Length..] : fileName;
    }

    public static string WithCounter(string fileName, int counter) =>
        Path.GetFileNameWithoutExtension(fileName) + "-" + counter.ToString(CultureInfo.InvariantCulture) + Path.GetExtension(fileName);

    [GeneratedRegex(@"^\d{4}-\d{2}-\d{2}_\d{6}_")]
    private static partial Regex DatePrefix();
}
