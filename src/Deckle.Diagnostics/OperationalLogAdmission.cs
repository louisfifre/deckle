using System.Diagnostics.Tracing;

namespace Deckle.Diagnostics;

public enum OperationalLogActivity
{
    Ambient,
    Transcription,
    Autocorrect,
    Input,
    Windowing,
    Llm,
}

public enum OperationalLogVerbosity
{
    Off,
    Summary,
    Details,
}

public static class OperationalLogAdmission
{
    private static Func<OperationalLogActivity, OperationalLogVerbosity>? _reader;
    private static readonly bool[] _active =
        new bool[Enum.GetValues<OperationalLogActivity>().Length];

    public static void Configure(Func<OperationalLogActivity, OperationalLogVerbosity> reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        Volatile.Write(ref _reader, reader);
    }

    public static void Configure(Func<OperationalLogActivity, bool> reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        Configure(activity => reader(activity)
            ? OperationalLogVerbosity.Details
            : OperationalLogVerbosity.Off);
    }

    public static OperationalLogVerbosity Verbosity(OperationalLogActivity activity)
    {
        var reader = Volatile.Read(ref _reader);
        if (reader is null) return OperationalLogVerbosity.Off;
        try { return reader(activity); }
        catch { return OperationalLogVerbosity.Off; }
    }

    public static bool IsEnabled(OperationalLogActivity activity)
        => Verbosity(activity) >= OperationalLogVerbosity.Details;

    public static bool IsDetailEnabled(
        OperationalLogActivity activity,
        EventSource provider,
        EventLevel level,
        EventKeywords keywords)
    {
        ArgumentNullException.ThrowIfNull(provider);
        return IsEnabled(activity) && provider.IsEnabled(level, keywords);
    }

    public static bool IsSummaryEnabled(
        OperationalLogActivity activity,
        EventSource provider,
        EventLevel level,
        EventKeywords keywords)
    {
        ArgumentNullException.ThrowIfNull(provider);
        return Verbosity(activity) >= OperationalLogVerbosity.Summary
            && provider.IsEnabled(level, keywords);
    }

    public static bool AllowsScopedDetail(OperationalLogActivity activity)
        => !IsActive(activity) || IsEnabled(activity);

    public static bool IsScopedDetailEnabled(
        OperationalLogActivity activity,
        EventSource provider,
        EventLevel level,
        EventKeywords keywords)
    {
        ArgumentNullException.ThrowIfNull(provider);
        return AllowsScopedDetail(activity) && provider.IsEnabled(level, keywords);
    }

    public static bool IsScopedSummaryEnabled(
        OperationalLogActivity activity,
        EventSource provider,
        EventLevel level,
        EventKeywords keywords)
    {
        ArgumentNullException.ThrowIfNull(provider);
        return (!IsActive(activity) || Verbosity(activity) >= OperationalLogVerbosity.Summary)
            && provider.IsEnabled(level, keywords);
    }

    public static bool IsActive(OperationalLogActivity activity)
        => Volatile.Read(ref _active[(int)activity]);

    public static void SetActive(OperationalLogActivity activity, bool active)
        => Volatile.Write(ref _active[(int)activity], active);
}
