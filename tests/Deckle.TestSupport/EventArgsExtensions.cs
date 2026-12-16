using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.TestSupport;

public static class EventArgsExtensions
{
    public static bool HasKeyword(this EventWrittenEventArgs ev, Keywords k)
        => ((long)ev.Keywords & (long)k) == (long)k;
}
