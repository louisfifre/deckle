using System.Globalization;

namespace Deckle.Folders;

public readonly record struct SizeAnalysisMoment(bool IsToday, string Text)
{
    public static SizeAnalysisMoment Of(DateTime ranLocal, DateTime nowLocal, CultureInfo culture) =>
        ranLocal.Date == nowLocal.Date
            ? new SizeAnalysisMoment(true, ranLocal.ToString(culture.DateTimeFormat.ShortTimePattern, culture))
            : new SizeAnalysisMoment(false, EntryFormat.Date(ranLocal, culture));
}
