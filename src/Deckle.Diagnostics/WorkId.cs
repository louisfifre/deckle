using System.Globalization;

namespace Deckle.Diagnostics;

public static class WorkId
{
    public const string FieldName = "work_id";

    private static long _counter;

    public static string Next()
        => "w" + Interlocked.Increment(ref _counter).ToString("x", CultureInfo.InvariantCulture);
}
