using System.Diagnostics.Tracing;
using Deckle.Diagnostics;

namespace Deckle.Llm;

public sealed partial class DeckleLlmSource
{
    [Event(EvtUserFeedbackEmitted,
           Level = EventLevel.Informational,
           Keywords = (EventKeywords)Keywords.Push,
           Message = "A message was shown on screen")]
    public void UserFeedbackEmitted(int severity, string title, string body, int role)
    {
        if (IsEnabled()) WriteEvent(EvtUserFeedbackEmitted, severity, title, body, role);
    }

    [Event(EvtPageNavigatedToFailed,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "The LLM settings page failed to open\nex_type={0} | ex_message={1}")]
    public void PageNavigatedToFailed(string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtPageNavigatedToFailed, ex_type, ex_message);
    }

    [Event(EvtEndpointRefreshFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "Refreshing the providers after a change failed, so the LLM page may show stale providers\nex_type={0} | ex_message={1}")]
    public void EndpointRefreshFailed(string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtEndpointRefreshFailed, ex_type, ex_message);
    }

    [Event(EvtManualRefreshFailed,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "Refreshing the providers on request failed, so the LLM page may show stale providers\nex_type={0} | ex_message={1}")]
    public void ManualRefreshFailed(string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtManualRefreshFailed, ex_type, ex_message);
    }

    [Event(EvtOllamaRefreshSkipped,
           Level = EventLevel.Warning,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "Ollama did not answer, so the LLM page shows it unavailable with no models\nex_type={0} | ex_message={1}")]
    public void OllamaRefreshSkipped(string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtOllamaRefreshSkipped, ex_type, ex_message);
    }

    [Event(EvtResetAllFailed,
           Level = EventLevel.Error,
           Keywords = (EventKeywords)Keywords.Lifecycle,
           Message = "Resetting the LLM settings failed\nex_type={0} | ex_message={1}")]
    public void ResetAllFailed(string ex_type, string ex_message)
    {
        if (IsEnabled()) WriteEvent(EvtResetAllFailed, ex_type, ex_message);
    }

}
