using System;
using Deckle.Diagnostics;

namespace Deckle.App;

internal static class SurvivedExceptionReporter
{
    private static readonly SurvivedExceptionLedger Ledger = new();

    public static bool Report(string origin, Exception exception)
    {
        SurvivedException seen = Ledger.Note(origin, exception);

        if (!seen.OpensIncident)
        {
            DeckleAppSource.Log.SurvivedExceptionRepeated(
                seen.Origin, seen.Type, seen.Site, seen.Occurrences);
            return false;
        }

        DeckleAppSource.Log.SurvivedException(
            seen.Origin, seen.Type, seen.Site, PathRedaction.Redact(seen.Message));
        DeckleAppSource.Log.CrashStackTrace(PathRedaction.Redact(exception.ToString()));
        return true;
    }
}
