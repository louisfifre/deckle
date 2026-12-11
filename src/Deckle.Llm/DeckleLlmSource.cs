using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Llm;

[EventSource(Name = "Deckle-Llm")]
public sealed partial class DeckleLlmSource : DeckleEventSource
{
    public static readonly DeckleLlmSource Log = new();

    private DeckleLlmSource() { }

    // Event ids are public in the ETW manifest: never reuse one.
    public const int EvtRewriteSkippedNoModel       = 1;
    public const int EvtGenerationStartedDetail     = 3;
    public const int EvtUserFeedbackEmitted         = 13;
    public const int EvtEndpointNonLoopbackHost     = 22;
    public const int EvtSettingsLoaded              = 24;
    public const int EvtSettingsLoadComplete        = 25;
    public const int EvtSettingsLoadWarning         = 26;
    public const int EvtSettingsLoadError           = 27;
    public const int EvtRewriteSkippedNoModelDetail = 28;
    public const int EvtEndpointNonLoopbackHostDetail  = 42;
    public const int EvtRewriteSkippedNoProviderDetail = 45;
    public const int EvtBatchRewriteSentDetail       = 49;
    public const int EvtBatchRewriteReturnedDetail   = 51;
    public const int EvtRewriteStarted               = 54;
    public const int EvtRewriteCompleted             = 55;
    public const int EvtRewriteCancelled             = 56;
    public const int EvtGenerationResponseDetail      = 57;
    public const int EvtRewriteTimeout               = 58;
    public const int EvtRewriteUnavailable           = 59;
    public const int EvtRewriteAttemptFailed         = 60;
    public const int EvtRewriteRecovered             = 61;
    public const int EvtRewriteSkippedNoProvider     = 62;
    public const int EvtBatchRewriteFellBack         = 67;
    public const int EvtPageNavigatedToFailed        = 68;
    public const int EvtEndpointRefreshFailed        = 69;
    public const int EvtManualRefreshFailed          = 70;
    public const int EvtOllamaRefreshSkipped         = 71;
    public const int EvtResetAllFailed               = 72;
    public const int EvtListModelsInvalidJson        = 73;
    public const int EvtListModelsInvalidJsonDetail  = 74;
    public const int EvtShowModelInvalidJson         = 75;
    public const int EvtShowModelInvalidJsonDetail   = 76;
    public const int EvtProviderListModelsFailed     = 77;
    public const int EvtParagraphOfferSettled        = 78;
    public const int EvtParagraphRewriteFailed       = 79;
    public const int EvtProviderKeyReadFailedDetail  = 80;
    public const int EvtTranscriptRewriteStarted     = 81;
    public const int EvtTranscriptRewriteCompleted   = 82;
    public const int EvtBatchRewriteProfileChanged       = 85;
    public const int EvtBatchRewriteProfileChangedDetail = 86;
    public const int EvtBatchRewriteReadingIgnored       = 87;
    public const int EvtParagraphRewriteAvailabilityChanged = 90;
    public const int EvtRewriteStoppedForLength      = 91;

}
