using System.Diagnostics.Tracing;

namespace Deckle.Diagnostics;

[EventSource(Name = "Deckle-Theme")]
public sealed class DeckleThemeSource : DeckleEventSource
{
    public static readonly DeckleThemeSource Log = new();

    private DeckleThemeSource() { }

    public const int EvtThemeChanged = 1;

    [Event(EvtThemeChanged,
           Level = EventLevel.Verbose,
           Keywords = (EventKeywords)Keywords.Theme,
           Message = "surface={0} | from={1} | to={2} | source={3}")]
    public void ThemeChanged(string surface, string from, string to, string source)
    {
        if (!IsEnabled(EventLevel.Verbose, (EventKeywords)Keywords.Theme)) return;
        WriteEvent(EvtThemeChanged, surface, from, to, source);
    }
}

public static class ThemeRequestSourceProbe
{
    internal const long RequestWindowMs = 2000;

    private static string? _pending;
    private static long _pushedAtMs;

    public static void Push(string source) => Push(source, Environment.TickCount64);

    internal static void Push(string source, long nowMs)
    {
        _pending = source;
        _pushedAtMs = nowMs;
    }

    public static string? Consume() => Consume(Environment.TickCount64);

    internal static string? Consume(long nowMs)
    {
        if (_pending is null) return null;
        if (nowMs - _pushedAtMs <= RequestWindowMs) return _pending;
        _pending = null;
        return null;
    }
}
