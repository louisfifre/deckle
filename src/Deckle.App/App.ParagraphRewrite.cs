using Deckle.Autocorrect;
using Deckle.Core;
using Deckle.Llm;
using Deckle.Input;
using Deckle.Modules;
using Deckle.Llm.Rewrite;
using Deckle.Llm.Rewrite.Views;
using Deckle.Shell;
using System.Collections.Concurrent;

namespace Deckle.App;

public partial class App
{
    private ParagraphDraft? _paragraphDraft;
    private ParagraphRewriteCoordinator? _paragraphRewriteCoordinator;
    private RewriteOfferWindow? _paragraphRewriteWindow;
    private KeyDecoder? _paragraphKeyDecoder;
    private SurfaceProber? _paragraphSurfaceProber;
    private FocusedSurface _paragraphSurface = FocusedSurface.Unknown;
    private TextInjector? _paragraphInjector;
    private ICaretTextReader? _paragraphCaretTextReader;
    private readonly ConcurrentQueue<ParagraphCaretRecovery> _paragraphCaretRecoveries = new();
    private IntPtr _paragraphTargetHwnd;
    private int _paragraphRecoveryRevision;
    private volatile bool _paragraphOfferVisible;
    private bool _paragraphRewriteStarted;

    private bool _paragraphAutocorrectPresent;

    private Microsoft.UI.Dispatching.DispatcherQueue? _paragraphUi;
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _paragraphProbeRetry;
    private string? _paragraphProbedProvider;
    private bool _paragraphHostFailureReported;

    private static readonly TimeSpan ParagraphProbeRetryInterval = TimeSpan.FromSeconds(30);

    private void InitializeParagraphRewrite()
    {
        if (_keyboardMouseHost is null || _paragraphRewriteCoordinator is not null) return;

        _paragraphAutocorrectPresent = ModulePresence.IsPresent(ModuleIds.Autocorrect);

        _paragraphDraft = new ParagraphDraft();
        _paragraphKeyDecoder = new KeyDecoder();
        _paragraphSurfaceProber = new SurfaceProber();
        _paragraphInjector = new TextInjector();
        _paragraphCaretTextReader = new UIAutomationCaretTextReader();
        _paragraphRewriteCoordinator = new ParagraphRewriteCoordinator(new RewriteService());
        _paragraphRewriteWindow = new RewriteOfferWindow();

        _paragraphRewriteCoordinator.OfferReady += OnParagraphOfferReady;
        _paragraphRewriteCoordinator.OfferInvalidated += HideParagraphOffer;
        _paragraphRewriteWindow.ApplyRequested += ApplyParagraphOffer;
        _paragraphRewriteWindow.KeptOriginal += KeepParagraphOriginal;

        _paragraphUi = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
        _paragraphProbeRetry = _paragraphUi.CreateTimer();
        _paragraphProbeRetry.Interval = ParagraphProbeRetryInterval;
        _paragraphProbeRetry.Tick += OnParagraphProbeRetry;

        LlmSettingsService.Instance.Changed += OnParagraphSettingsChanged;
        if (_paragraphAutocorrectPresent)
            AutocorrectSettingsService.Instance.Changed += OnParagraphSettingsChanged;
        ParagraphRewriteAvailabilityMonitor.Instance.Changed += OnParagraphAvailabilityChanged;

        ReconcileParagraphRewrite();
    }

    private void OnParagraphSettingsChanged() =>
        _paragraphUi?.TryEnqueueOrLog(ReconcileParagraphRewrite, "REWRITE", "paragraph rewrite settings");

    private void OnParagraphAvailabilityChanged() =>
        _paragraphUi?.TryEnqueueOrLog(ReconcileParagraphRewrite, "REWRITE", "paragraph rewrite availability");

    private void OnParagraphProbeRetry(Microsoft.UI.Dispatching.DispatcherQueueTimer sender, object args) =>
        ProbeParagraphAvailability();

    private void ReconcileParagraphRewrite()
    {
        if (_paragraphRewriteCoordinator is null) return;

        bool enabled = ParagraphCorrectionAllowed(surface: null, ollamaAvailable: true);
        ParagraphRewriteAvailabilityMonitor monitor = ParagraphRewriteAvailabilityMonitor.Instance;

        string provider = ParagraphProviderKey();
        if (enabled && provider != _paragraphProbedProvider)
            ProbeParagraphAvailability();

        switch (ParagraphRewriteHostPlan.Next(_paragraphRewriteStarted, enabled, monitor.Current))
        {
            case ParagraphRewriteHostAction.Start: StartParagraphHost(); break;
            case ParagraphRewriteHostAction.Stop:  StopParagraphHost();  break;
        }

        bool retrying = enabled && monitor.Current != ParagraphRewriteAvailability.Available;
        if (retrying && !_paragraphProbeRetry!.IsRunning) _paragraphProbeRetry.Start();
        else if (!retrying && _paragraphProbeRetry!.IsRunning) _paragraphProbeRetry.Stop();
    }

    private bool ParagraphCorrectionAllowed(FocusedSurface? surface, bool ollamaAvailable) =>
        _paragraphAutocorrectPresent
        && ParagraphCorrectionGate.IsActive(
            AutocorrectSettingsService.Instance.Current, surface, ollamaAvailable);

    private static bool ParagraphOllamaAvailable() =>
        ParagraphRewriteAvailabilityMonitor.Instance.Current == ParagraphRewriteAvailability.Available;

    private static string ParagraphProviderKey()
    {
        LlmProvider? provider = OllamaParagraphRewriteProbe.FindProvider(
            LlmSettingsService.Instance.Current.Providers);
        return provider is null ? "" : provider.Endpoint;
    }

    private void ProbeParagraphAvailability()
    {
        _paragraphProbedProvider = ParagraphProviderKey();
        _ = Task.Run(() => ParagraphRewriteAvailabilityMonitor.Instance.RefreshAsync());
    }

    private void StartParagraphHost()
    {
        if (_keyboardMouseHost is null || _paragraphRewriteStarted) return;

        _keyboardMouseHost.KeyReceived += OnParagraphKey;
        _keyboardMouseHost.PointerInteraction += OnParagraphPointerInteraction;
        _keyboardMouseHost.FocusChanged += OnParagraphFocusChanged;
        _keyboardMouseHost.DrainRequested += OnParagraphDrainRequested;
        if (!_keyboardMouseHost.Start())
        {
            DetachParagraphHandlers();
            if (!_paragraphHostFailureReported)
            {
                DeckleAppSource.Log.InputConsumerUnavailable("paragraph-rewrite", "host_start_failed");
                _paragraphHostFailureReported = true;
            }
            return;
        }

        _paragraphHostFailureReported = false;
        _paragraphRewriteStarted = true;
        _paragraphSurface = _paragraphSurfaceProber?.Probe() ?? FocusedSurface.Unknown;
    }

    private void StopParagraphHost()
    {
        if (!_paragraphRewriteStarted) return;

        DetachParagraphHandlers();
        _keyboardMouseHost?.Stop();
        _paragraphRewriteStarted = false;

        Interlocked.Increment(ref _paragraphRecoveryRevision);
        _paragraphDraft?.Invalidate();
        _paragraphRewriteCoordinator?.Invalidate();
        HideParagraphOffer();
        _paragraphSurface = FocusedSurface.Unknown;
    }

    private void DetachParagraphHandlers()
    {
        if (_keyboardMouseHost is null) return;
        _keyboardMouseHost.KeyReceived -= OnParagraphKey;
        _keyboardMouseHost.PointerInteraction -= OnParagraphPointerInteraction;
        _keyboardMouseHost.FocusChanged -= OnParagraphFocusChanged;
        _keyboardMouseHost.DrainRequested -= OnParagraphDrainRequested;
    }

    private void OnParagraphKey(KeyboardKeyEvent e)
    {
        if (e.IsInjected || _paragraphKeyDecoder is null || _paragraphDraft is null
            || _paragraphRewriteCoordinator is null)
            return;

        Keystroke? stroke = _paragraphKeyDecoder.Decode(e);
        if (stroke is null) return;

        if (_paragraphOfferVisible
            && _paragraphRewriteWindow is not null
            && NativeMethods.GetForegroundWindow() == _paragraphRewriteWindow.Hwnd)
            return;

        int revision = Interlocked.Increment(ref _paragraphRecoveryRevision);

        if (!ParagraphCorrectionAllowed(_paragraphSurface, ParagraphOllamaAvailable()))
        {
            _paragraphDraft.Invalidate();
            _paragraphRewriteCoordinator.Invalidate();
            return;
        }

        Keystroke key = stroke.Value;
        switch (key.Kind)
        {
            case KeystrokeKind.Text:
                _paragraphRewriteCoordinator.Invalidate();
                _paragraphDraft.Append(key.Text);
                break;

            case KeystrokeKind.Backspace:
                _paragraphRewriteCoordinator.Invalidate();
                _paragraphDraft.Backspace();
                break;

            case KeystrokeKind.Enter when _paragraphKeyDecoder.ShiftDown:
                HideParagraphOffer();
                if (_paragraphDraft.TryClose(out string paragraph))
                {
                    _paragraphTargetHwnd = NativeMethods.GetForegroundWindow();
                    _paragraphRewriteCoordinator.Request(paragraph);
                }
                else
                {
                    RequestRecoveredParagraph(revision);
                }
                break;

            case KeystrokeKind.Enter:
                _paragraphRewriteCoordinator.Invalidate();
                _paragraphDraft.Reset();
                break;

            case KeystrokeKind.Other:
                _paragraphRewriteCoordinator.Invalidate();
                _paragraphDraft.Invalidate();
                break;

            default:
                _paragraphRewriteCoordinator.Invalidate();
                _paragraphDraft.Invalidate();
                break;
        }
    }

    private void OnParagraphPointerInteraction()
    {
        if (_paragraphOfferVisible && _paragraphRewriteWindow?.ContainsPointer() == true)
            return;

        Interlocked.Increment(ref _paragraphRecoveryRevision);
        _paragraphDraft?.Invalidate();
        _paragraphRewriteCoordinator?.Invalidate();
    }

    private void OnParagraphFocusChanged()
    {
        if (_paragraphRewriteWindow is not null
            && NativeMethods.GetForegroundWindow() == _paragraphRewriteWindow.Hwnd)
            return;

        Interlocked.Increment(ref _paragraphRecoveryRevision);
        _paragraphDraft?.Invalidate();
        _paragraphRewriteCoordinator?.Invalidate();
        if (_paragraphSurfaceProber is not null)
            _paragraphSurface = _paragraphSurfaceProber.Probe();
    }

    private void OnParagraphOfferReady(ParagraphRewriteOffer offer)
    {
        RewriteOfferWindow? window = _paragraphRewriteWindow;
        if (window is null) return;

        window.DispatcherQueue.TryEnqueueOrLog(() =>
        {
            if (_paragraphRewriteCoordinator?.IsCurrent(offer.Revision) != true
                || !ParagraphCorrectionAllowed(_paragraphSurface, ParagraphOllamaAvailable())
                || _paragraphTargetHwnd == IntPtr.Zero
                || NativeMethods.GetForegroundWindow() != _paragraphTargetHwnd)
                return;

            ScreenRect anchor;
            if (!UIAutomation.TryGetFocusedElementBounds(out anchor))
            {
                if (!NativeMethods.GetWindowRect(_paragraphTargetHwnd, out NativeMethods.RECT rect))
                    return;
                anchor = new ScreenRect(
                    rect.left, rect.top, rect.right - rect.left, rect.bottom - rect.top);
            }

            _paragraphOfferVisible = true;
            window.ShowOffer(offer, _paragraphTargetHwnd, anchor);
        }, "REWRITE", "rewrite offer show");
    }

    private void ApplyParagraphOffer(ParagraphRewriteOffer offer)
    {
        _paragraphOfferVisible = false;
        IntPtr target = _paragraphTargetHwnd;
        _paragraphTargetHwnd = IntPtr.Zero;
        if (_paragraphRewriteCoordinator?.IsCurrent(offer.Revision) != true)
            return;

        if (target == IntPtr.Zero || _paragraphInjector is null) return;

        if (!NativeMethods.SetForegroundWindow(target)
            || NativeMethods.GetForegroundWindow() != target)
            return;

        if (!_paragraphInjector.ReplaceClosedParagraph(offer.Original, offer.Rewritten))
            return;

        _paragraphDraft?.Reset();
        _paragraphRewriteCoordinator?.Invalidate();
    }

    private void KeepParagraphOriginal()
    {
        _paragraphOfferVisible = false;
        _paragraphTargetHwnd = IntPtr.Zero;
        _paragraphRewriteCoordinator?.Invalidate();
    }

    private void HideParagraphOffer()
    {
        RewriteOfferWindow? window = _paragraphRewriteWindow;
        if (!_paragraphOfferVisible || window is null) return;
        _paragraphOfferVisible = false;
        window.DispatcherQueue.TryEnqueueOrLog(window.Hide, "REWRITE", "rewrite offer hide");
    }

    private void OnParagraphCorrectionApplied(CorrectionDecision decision)
    {
        Interlocked.Increment(ref _paragraphRecoveryRevision);
        _paragraphDraft?.ApplyCorrection(decision.Original, decision.Replacement);
        _paragraphRewriteCoordinator?.Invalidate();
    }

    private void RequestRecoveredParagraph(int revision)
    {
        ICaretTextReader? reader = _paragraphCaretTextReader;
        IKeyboardInputHost? host = _keyboardMouseHost;
        if (reader is null || host is null) return;

        _ = Task.Run(() =>
        {
            bool succeeded = reader.TryReadStable(out FocusedCaretText text, out _);
            _paragraphCaretRecoveries.Enqueue(new ParagraphCaretRecovery(revision, succeeded, text));
            host.RequestDrain();
        });
    }

    private void OnParagraphDrainRequested()
    {
        while (_paragraphCaretRecoveries.TryDequeue(out ParagraphCaretRecovery recovery))
        {
            if (!recovery.Succeeded
                || recovery.Revision != Volatile.Read(ref _paragraphRecoveryRevision)
                || _paragraphRewriteCoordinator is null
                || !ParagraphCorrectionAllowed(_paragraphSurface, ParagraphOllamaAvailable()))
                continue;

            CaretParagraphContextResult context = CaretParagraphContext.ExtractClosed(
                recovery.Text.TextBeforeCaret,
                recovery.Text.ReachedDocumentStart);
            if (!context.Available || recovery.Text.ForegroundWindow == 0)
                continue;

            _paragraphTargetHwnd = new IntPtr(recovery.Text.ForegroundWindow);
            _paragraphRewriteCoordinator.Request(context.Text);
        }
    }

    private void ShutdownParagraphRewrite()
    {
        LlmSettingsService.Instance.Changed -= OnParagraphSettingsChanged;
        if (_paragraphAutocorrectPresent)
            AutocorrectSettingsService.Instance.Changed -= OnParagraphSettingsChanged;
        ParagraphRewriteAvailabilityMonitor.Instance.Changed -= OnParagraphAvailabilityChanged;
        _paragraphProbeRetry?.Stop();
        _paragraphProbeRetry = null;

        StopParagraphHost();

        _paragraphRewriteCoordinator?.Dispose();
        _paragraphRewriteWindow?.Hide();
        _paragraphRewriteCoordinator = null;
        _paragraphRewriteWindow = null;
        _paragraphCaretTextReader = null;
        Interlocked.Increment(ref _paragraphRecoveryRevision);
    }

    private readonly record struct ParagraphCaretRecovery(
        int Revision,
        bool Succeeded,
        FocusedCaretText Text);
}
