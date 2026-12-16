namespace Deckle.Settings;

public static class TelemetryConsentWiring
{
    public static void Wire()
    {
        Catalog.TelemetryConsent.ApplicationLog       = ApplicationLogConsentDialog.ShowAsync;
        Catalog.TelemetryConsent.Corpus               = CorpusConsentDialog.ShowAsync;
        Catalog.TelemetryConsent.AudioCorpus          = AudioCorpusConsentDialog.ShowAsync;
    }
}
