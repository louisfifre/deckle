using System.Globalization;
using Deckle.Diagnostics;
using Deckle.Llm;
using Deckle.Localization;

namespace Deckle.Llm.Rewrite;

public interface IRewriteService
{
    GenerationResult Rewrite(string text, RewriteProfile profile);

    GenerationResult RewriteBatch(string text, RewriteProfile profile) => Rewrite(text, profile);

    GenerationResult RewriteParagraph(string paragraph, CancellationToken cancellationToken);
}

public class RewriteService : IRewriteService
{
    private const string Module = "Deckle.Llm.Rewrite.Views";

    readonly IGenerationEngineResolver _engines;
    readonly Func<string, LlmProvider?> _findProvider;

    public RewriteService()
        : this(() => LlmSettingsService.Instance.Current.Providers) { }

    RewriteService(Func<IReadOnlyList<LlmProvider>> providers)
        : this(LlmProviderEngines.CreateDefault(providers), id => FindProvider(providers(), id)) { }

    public RewriteService(IGenerationEngineResolver engines, Func<string, LlmProvider?>? findProvider = null)
    {
        _engines = engines;
        _findProvider = findProvider ?? (_ => null);
    }

    static LlmProvider? FindProvider(IReadOnlyList<LlmProvider> providers, string id)
    {
        foreach (var p in providers)
        {
            if (p.Id == id) return p;
        }
        return null;
    }

    const string TranscriptCaller = "transcript";
    const string ParagraphCaller  = "paragraph";

    static string EngineName(IGenerationEngine engine) => engine switch
    {
        OllamaEngine           => "ollama",
        OpenAiCompatibleEngine => "openai_compatible",
        ClaudeEngine           => "claude",
        _                      => engine.GetType().Name,
    };

    string UnresolvedReason(string providerId)
    {
        if (string.IsNullOrWhiteSpace(providerId)) return "no_provider";
        LlmProvider? provider = _findProvider(providerId);
        if (provider is null) return "provider_missing";
        if (!provider.Enabled) return "provider_disabled";
        return "unresolved";
    }

    readonly object _incidentLock = new();
    int _interactiveFailures;

    int CountInteractiveFailure()
    {
        lock (_incidentLock) return ++_interactiveFailures;
    }

    int CloseInteractiveIncident()
    {
        lock (_incidentLock)
        {
            int failures = _interactiveFailures;
            _interactiveFailures = 0;
            return failures;
        }
    }

    public GenerationResult Rewrite(string text, RewriteProfile profile) =>
        Rewrite(text, profile, PromptCacheScope.None);

    public GenerationResult RewriteBatch(string text, RewriteProfile profile) =>
        Rewrite(text, profile, PromptCacheScope.SystemPrompt);

    GenerationResult Rewrite(string text, RewriteProfile profile, PromptCacheScope cache)
    {
        if (string.IsNullOrWhiteSpace(profile.Model))
        {
            DeckleLlmSource.Log.RewriteSkippedNoModel();
            DeckleLlmSource.Log.RewriteSkippedNoModelDetail(profile.Name);
            return default;
        }

        IGenerationEngine? engine = _engines.Resolve(profile.ProviderId);
        if (engine is null)
        {
            DeckleLlmSource.Log.RewriteSkippedNoProvider(TranscriptCaller, UnresolvedReason(profile.ProviderId));
            DeckleLlmSource.Log.RewriteSkippedNoProviderDetail(profile.Name, profile.ProviderId);
            var unresolved = RewriteFailureMessage.ForUnresolvedProvider(profile, _findProvider(profile.ProviderId));
            DeckleLlmSource.Log.UserFeedbackEmitted(
                severity: 1,
                title:    unresolved.Title,
                body:     unresolved.Body,
                role:     1);
            return default;
        }

        string workId = WorkId.Next();
        DeckleLlmSource.Log.TranscriptRewriteStarted(
            profile.ProviderId, EngineName(engine), profile.Model, workId);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        using var cts = new CancellationTokenSource(GenerationDeadline.HardCap);
        try
        {
            var request = new GenerationRequest(
                Model:         profile.Model,
                SystemPrompt:  profile.SystemPrompt,
                UserText:      text,
                Label:         profile.Name,
                Temperature:   profile.Temperature,
                NumCtx:        profile.NumCtxK * 1024,
                TopP:          profile.TopP,
                RepeatPenalty: profile.RepeatPenalty,
                Cache:         cache,
                Reasoning:     profile.Reasoning);
            GenerationResult result = engine.Generate(request, cts.Token);
            sw.Stop();
            DeckleLlmSource.Log.TranscriptRewriteCompleted(profile.ProviderId, sw.ElapsedMilliseconds, workId);
            if (result.StoppedForLength)
            {
                DeckleLlmSource.Log.RewriteStoppedForLength(
                    TranscriptCaller, profile.ProviderId, profile.Model,
                    result.Text?.Length ?? 0, workId);
                DeckleLlmSource.Log.UserFeedbackEmitted(
                    severity: 1,
                    title:    Loc.GetFrom(Module, "RewriteCut_Title"),
                    body:     Loc.GetFrom(Module, "RewriteCut_Body"),
                    role:     1);
            }
            return result;
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested)
        {
            sw.Stop();
            DeckleCancellationSource.Log.OperationCancelled(
                CancelledOperations.LlmRewrite, CancellationReasons.Timeout, (int)sw.ElapsedMilliseconds);
            DeckleLlmSource.Log.RewriteTimeout(
                TranscriptCaller, profile.ProviderId, profile.Model,
                sw.ElapsedMilliseconds, GenerationDeadline.HardCap.TotalSeconds, workId);
            DeckleLlmSource.Log.UserFeedbackEmitted(
                severity: 1,
                title:    Loc.GetFrom(Module, "RewriteTimeout_Title"),
                body:     string.Format(
                    CultureInfo.CurrentCulture,
                    Loc.GetFrom(Module, "RewriteTimeout_Body_Format"),
                    GenerationDeadline.HardCap.TotalMinutes.ToString("F0", CultureInfo.CurrentCulture)),
                role:     1);
            return new GenerationResult(null, sw.ElapsedMilliseconds, 0, 0, 0, 0, 0);
        }
        catch (Exception ex)
        {
            sw.Stop();
            DeckleLlmSource.Log.RewriteUnavailable(
                TranscriptCaller, profile.ProviderId, profile.Model,
                RewriteFailureMessage.ReasonOf(ex), RewriteFailureMessage.StatusOf(ex),
                ExceptionTypeName.Of(ex), ex.Message, workId);
            var failure = RewriteFailureMessage.ForException(profile, _findProvider(profile.ProviderId), ex);
            DeckleLlmSource.Log.UserFeedbackEmitted(
                severity: 1,
                title:    failure.Title,
                body:     failure.Body,
                role:     1);
            return new GenerationResult(null, sw.ElapsedMilliseconds, 0, 0, 0, 0, 0);
        }
    }

    public GenerationResult RewriteParagraph(
        string paragraph,
        CancellationToken cancellationToken)
        => RewriteInteractive(
            ParagraphCaller,
            ParagraphRewrite.ProviderId,
            ParagraphRewrite.Label,
            ParagraphRewrite.Model,
            () => ParagraphRewrite.BuildRequest(paragraph, ParagraphRewrite.Model),
            cancellationToken);

    GenerationResult RewriteInteractive(
        string caller,
        string providerId,
        string label,
        string model,
        Func<GenerationRequest> buildRequest,
        CancellationToken cancellationToken)
    {
        IGenerationEngine? engine = _engines.Resolve(providerId);
        if (engine is null)
        {
            if (CountInteractiveFailure() == 1)
                DeckleLlmSource.Log.RewriteSkippedNoProvider(caller, UnresolvedReason(providerId));
            DeckleLlmSource.Log.RewriteSkippedNoProviderDetail(label, providerId);
            return default;
        }

        DeckleLlmSource.Log.RewriteStarted(caller, providerId, EngineName(engine), model);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            GenerationResult result = engine.Generate(buildRequest(), cancellationToken);
            sw.Stop();
            DeckleLlmSource.Log.RewriteCompleted(caller, providerId, sw.ElapsedMilliseconds);
            int failures = CloseInteractiveIncident();
            if (failures > 0)
                DeckleLlmSource.Log.RewriteRecovered(caller, providerId, failures);
            return result;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            sw.Stop();
            DeckleLlmSource.Log.RewriteCancelled(caller, providerId, sw.ElapsedMilliseconds);
            return default;
        }
        catch (Exception ex)
        {
            sw.Stop();
            string reason = RewriteFailureMessage.ReasonOf(ex);
            int status = RewriteFailureMessage.StatusOf(ex);
            int failures = CountInteractiveFailure();
            if (failures == 1)
                DeckleLlmSource.Log.RewriteUnavailable(
                    caller, providerId, model, reason, status, ExceptionTypeName.Of(ex), ex.Message, work_id: string.Empty);
            else
                DeckleLlmSource.Log.RewriteAttemptFailed(
                    caller, providerId, model, reason, status, ExceptionTypeName.Of(ex), ex.Message, failures);
            return default;
        }
    }
}
