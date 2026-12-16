using System.Diagnostics.Tracing;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using WinRT.Interop;
using Deckle.Core;
using Deckle.Diagnostics;
using Deckle.Shell;
using Deckle.Localization;

namespace Deckle.Hud;

public sealed partial class HudWindow : Window
{
    private bool _fileTranscriptionClockActive;

    public void ShowPreparing(long pressTimestamp = 0) => EnqueueUI(() =>
    {
        _fileTranscriptionClockActive = false;
        SetState(HudState.Charging, reason: "show_preparing", pressTimestamp: pressTimestamp);
    });
    public void ShowFilePreparing() => EnqueueUI(() =>
    {
        _fileTranscriptionClockActive = true;
        SetState(HudState.Charging, reason: "show_file_preparing");
    });
    public void ShowRecording()        => EnqueueUI(() => SetState(HudState.Recording,   reason: "show_recording"));
    public void SwitchToTranscribing(long pressTimestamp = 0) =>
        EnqueueUI(() => SetState(HudState.Transcribing, reason: "switch_transcribing", pressTimestamp: pressTimestamp));
    public void SwitchToRewriting()    => EnqueueUI(() => SetState(HudState.Rewriting,    reason: "switch_rewriting"));

    public void ShowError(string title, string body) =>
        EnqueueUI(() => SetState(HudState.Message,
            new MessagePayload(MessageKind.Critical, title, body, FeedbackDuration(2)),
            reason: "show_error"));

    public void ShowCopied() =>
        EnqueueUI(() => SetState(HudState.Message,
            new MessagePayload(MessageKind.Success,
                Loc.Get("Hud_Copied_Title"), Loc.Get("Hud_Copied_Hint"),
                SuccessDuration),
            reason: "show_copied"));

    public void ShowDictationRecovered() =>
        EnqueueUI(() => SetState(HudState.Message,
            new MessagePayload(MessageKind.Success,
                Loc.Get("Hud_DictationRecovered_Title"), string.Empty,
                SuccessDuration),
            reason: "show_dictation_recovered"));

    public void ShowFileSaved() =>
        EnqueueUI(() => SetState(HudState.Message,
            new MessagePayload(MessageKind.Success,
                Loc.Get("Hud_FileSaved_Title"), Loc.Get("Hud_FileSaved_Hint"),
                SuccessDuration),
            reason: "show_file_saved"));

    public void ShowUserFeedback(int severity, string title, string body)
    {
        MessageKind kind = severity switch
        {
            0 => MessageKind.Informational,
            1 => MessageKind.Warning,
            _ => MessageKind.Critical,
        };
        EnqueueUI(() => SetState(HudState.Message,
            new MessagePayload(kind, title, body, FeedbackDuration(severity)),
            reason: "user_feedback"));
    }

    internal static TimeSpan FeedbackDuration(int severity) => severity switch
    {
        0 => TimeSpan.FromSeconds(4),
        1 => TimeSpan.FromSeconds(8),
        _ => TimeSpan.FromSeconds(8),
    };

    public void Hide() => EnqueueUI(() =>
    {
        if (HudHidePolicy.ShouldHonorHide(_state, _messageKind))
            SetState(HudState.Hidden, reason: "hide");
    });

    internal static int SeverityOf(MessageKind kind) => kind switch
    {
        MessageKind.Warning  => 1,
        MessageKind.Critical => 2,
        _                    => 0,
    };

    private void SetState(HudState next, MessagePayload? msg = null, string reason = "unspecified", long pressTimestamp = 0)
    {
        if (next != HudState.Hidden
            && !Settings.SettingsService.Instance.Current.Overlay.Enabled
            && !(msg is not null && SeverityOf(msg.Kind) >= 1))
        {
            DeckleHudSource.Log.HudDisplaySuppressed(
                "hud", next.ToString(), msg is null ? -1 : SeverityOf(msg.Kind), "overlay_disabled");
            return;
        }

        HudState from = _state;
        ArmFirstFrame(next, from, pressTimestamp);
        bool wasShown = _state != HudState.Hidden;
        _state = next;
        bool isShown = _state != HudState.Hidden;

        _messageHideTimer?.Stop();

        if (DeckleHudSource.Log.IsHudDetailEnabled((EventKeywords)Keywords.Lifecycle))
        {
            int dpiNow = (int)NativeMethods.GetDpiForWindow(_hwnd);
            DeckleHudSource.Log.StateChanged(from.ToString(), next.ToString(), reason, _currentAlpha, dpiNow);
        }

        if (wasShown != isShown)
            MainHudVisibilityChanged?.Invoke(this, isShown);

        if (isShown && !wasShown)
            BeginProximitySession();
        else if (!isShown && wasShown)
            EndProximitySessionAndFlush();

        switch (next)
        {
            case HudState.Charging:
                if (_fileTranscriptionClockActive) Chrono.StartClock();
                else Chrono.ResetClock();
                break;
            case HudState.Recording:
                _fileTranscriptionClockActive = false;
                Chrono.StartClock();
                break;
            case HudState.Transcribing:
                if (!_fileTranscriptionClockActive) Chrono.StopClock();
                break;
            case HudState.Rewriting:
            case HudState.Message:
            case HudState.Hidden:
                Chrono.StopClock();
                _fileTranscriptionClockActive = false;
                break;
        }

        HudTransition transition = HudTransitionPolicy.Choose(
            from, next, AnimationPreference.Instance.AnimationsEnabled);

        switch (next)
        {
            case HudState.Hidden:
                CancelContentSwap();
                if (transition == HudTransition.FadeOut)
                    StartFadeOut(CompleteHide);
                else if (!IsFadingOut)
                {
                    CancelFadeIn();
                    CompleteHide();
                }
                return;

            case HudState.Message:
                if (msg is null)
                    throw new ArgumentNullException(nameof(msg), "Message state requires a payload");
                _messageKind = msg.Kind;
                IconAssets.ApplyToWindow(AppWindow, recording: false);
                ShowContent(transition, () =>
                {
                    Chrono.ApplyState(HudState.Hidden);
                    Chrono.Visibility  = Visibility.Collapsed;
                    Message.Visibility = Visibility.Visible;
                    Message.Show(msg);
                });
                ArmMessageHideTimer(msg.Duration);
                return;

            case HudState.Charging:
            case HudState.Recording:
            case HudState.Transcribing:
            case HudState.Rewriting:
                IconAssets.ApplyToWindow(AppWindow, recording: next == HudState.Recording);
                ShowContent(transition, () =>
                {
                    Chrono.ApplyState(next);
                    Message.Visibility = Visibility.Collapsed;
                    Chrono.Visibility  = Visibility.Visible;
                });
                return;
        }
    }

    private void ShowContent(HudTransition transition, Action applyContent)
    {
        SwapContent(applyContent, crossFade: transition == HudTransition.CrossFade);
        bool fadeIn = transition == HudTransition.FadeIn;
        if (fadeIn && !IsFadingOut) SetAlphaImmediate(0);
        ShowNoActivate();
        ApplyShowAlpha(targetAlpha: MAX_ALPHA, shouldFadeIn: fadeIn);
    }

    private void CompleteHide()
    {
        Chrono.ApplyState(HudState.Hidden);
        Chrono.Visibility  = Visibility.Visible;
        Message.Visibility = Visibility.Collapsed;
        DisableProximity();
        IconAssets.ApplyToWindow(AppWindow, recording: false);
        NativeMethods.ShowWindow(_hwnd, NativeMethods.SW_HIDE);
        SetAlphaImmediate(MAX_ALPHA);
        RootGrid.Opacity = 1;
    }

    private void ArmFirstFrame(HudState next, HudState from, long pressTimestamp)
    {
        _firstFrame.Cancel();
        if (pressTimestamp == 0 || next == from) return;
        _firstFrame.Arm(next.ToString(), pressTimestamp);
        if (_firstFrameHooked) return;
        Microsoft.UI.Xaml.Media.CompositionTarget.Rendering += OnFirstFrameRendering;
        _firstFrameHooked = true;
    }

    private void OnFirstFrameRendering(object? sender, object e)
    {
        _firstFrame.OnFrame(DeckleHudSource.Log, System.Diagnostics.Stopwatch.GetTimestamp());
        Microsoft.UI.Xaml.Media.CompositionTarget.Rendering -= OnFirstFrameRendering;
        _firstFrameHooked = false;
    }

    private readonly HudFirstFrameProbe _firstFrame = new();
    private bool _firstFrameHooked;

    private void ApplyShowAlpha(byte targetAlpha, bool shouldFadeIn)
    {
        if (shouldFadeIn)
        {
            StartFadeIn(targetAlpha, activateProximityOnComplete: true);
            return;
        }

        CancelFadeIn();
        SetAlphaImmediate(targetAlpha);
        if (Settings.SettingsService.Instance.Current.Overlay.FadeOnProximity)
            EnableProximity();
        else
            DisableProximity();
    }

    private void ArmMessageHideTimer(TimeSpan duration)
    {
        _messageHideTimer ??= DispatcherQueue.CreateTimer();
        _messageHideTimer.Stop();
        _messageHideTimer.Interval = duration;
        _messageHideTimer.IsRepeating = false;
        _messageHideTimer.Tick -= OnMessageHideTick;
        _messageHideTimer.Tick += OnMessageHideTick;
        _messageHideTimer.Start();
    }

    private void OnMessageHideTick(Microsoft.UI.Dispatching.DispatcherQueueTimer sender, object args)
    {
        sender.Stop();
        SetState(HudState.Hidden, reason: "message_timeout");
    }
}
