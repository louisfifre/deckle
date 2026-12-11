using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Deckle.Composition;
using Deckle.Settings;

namespace Deckle.Hud;

public sealed partial class HudChrono : UserControl
{
    private bool _renderingHooked;

    private HudState _state = HudState.Hidden;
    private bool _animationsEnabled = AnimationPreference.Instance.AnimationsEnabled;
    private bool _animationPreferenceSubscribed;

    public HudChrono()
    {
        InitializeComponent();

        EnsureRevealInfrastructure();

        CountdownSurfaceHost.SizeChanged += (_, _) => RebuildCountdownVisual();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;

        ChronoRoot.ActualThemeChanged += (_, _) =>
        {
            ReapplyRestToneForState();
            RebuildCountdownVisual();

            lock (_strokeSync)
            {
                if (_processingStroke != null && _currentVariant is { } v)
                {
                    _processingStroke.ApplyVariant(
                        v, ChronoRoot.ActualTheme == ElementTheme.Dark);
                }
            }
        };
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_animationPreferenceSubscribed) return;
        _animationPreferenceSubscribed = true;
        _animationsEnabled = AnimationPreference.Instance.AnimationsEnabled;
        AnimationPreference.Instance.Changed += OnAnimationPreferenceChanged;
        SetCountdownRecording(_state == HudState.Recording);
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (!_animationPreferenceSubscribed) return;
        _animationPreferenceSubscribed = false;
        AnimationPreference.Instance.Changed -= OnAnimationPreferenceChanged;
        SetCountdownRecording(false);
    }

    private void OnAnimationPreferenceChanged(bool enabled)
    {
        if (DispatcherQueue.HasThreadAccess)
        {
            ApplyAnimationPreference(enabled);
            return;
        }

        DispatcherQueue.TryEnqueue(() => ApplyAnimationPreference(enabled));
    }

    private void ApplyAnimationPreference(bool enabled)
    {
        if (_animationsEnabled == enabled) return;
        _animationsEnabled = enabled;
        RebuildCountdownVisual();

        if (_state is HudState.Transcribing or HudState.Rewriting)
        {
            ApplyState(_state);
            return;
        }

        lock (_strokeSync)
        {
            if (_processingStroke is not null && _currentVariant is { } variant)
            {
                _processingStroke.SetAnimationsEnabled(
                    enabled,
                    variant,
                    ChronoRoot.ActualTheme == ElementTheme.Dark);
            }
        }
    }

    public void ApplyState(HudState next)
    {
        _state = next;
        SetCountdownRecording(next == HudState.Recording);
        switch (next)
        {
            case HudState.Charging:
                ApplyCharging();
                break;
            case HudState.Recording:
                ApplyRecording();
                break;
            case HudState.Transcribing:
                ApplyTranscribing();
                break;
            case HudState.Rewriting:
                ApplyRewriting();
                break;
            case HudState.Hidden:
            case HudState.Message:
                ApplyHidden();
                break;
        }
    }

    private void ApplyCharging()
    {
        UnhookRendering();
        StopReveal();

        ApplyRestTone(ToneCharging);

        DetachProcessingVisual();
    }

    private void ApplyRecording()
    {
        StopReveal();

        AttachProcessingVisual(ProcessingVariant.Recording);

        ApplyRestTone(ToneRecording);
    }

    private void ApplyTranscribing() => ApplyProcessing(ProcessingVariant.Transcribing);

    private void ApplyRewriting() => ApplyProcessing(ProcessingVariant.Rewriting);

    private void ApplyProcessing(ProcessingVariant variant)
    {
        ApplyRestTone(ToneStopped);

        if (!HudComposition.ProcessingStroke.ShowsMaterial(variant, _animationsEnabled))
        {
            UnhookRendering();
            StopReveal();
            ClearDigitHeat();
            DetachProcessingVisual();
            return;
        }

        AttachProcessingVisual(variant);
        HookRendering();
        StartReveal();
    }

    private void ApplyHidden()
    {
        UnhookRendering();
        StopReveal();

        DetachProcessingVisual();
    }

    private const string ToneCharging  = "TextFillColorDisabledBrush";
    private const string ToneRecording = "TextFillColorSecondaryBrush";
    private const string ToneStopped   = "TextFillColorTertiaryBrush";

    // Setting Foreground in code drops its XAML {ThemeResource} binding, so a theme switch must be re-pushed.
    private void ApplyRestTone(string brushKey)
    {
        if (Application.Current.Resources[brushKey] is not Brush tone) return;
        Min1.Foreground = tone; Min2.Foreground = tone;
        Sec1.Foreground = tone; Sec2.Foreground = tone;
        Cs1.Foreground  = tone; Cs2.Foreground  = tone;
        DotA.Foreground = tone; DotB.Foreground = tone;
    }

    private void ReapplyRestToneForState()
    {
        switch (_state)
        {
            case HudState.Charging:     ApplyRestTone(ToneCharging);  break;
            case HudState.Recording:    ApplyRestTone(ToneRecording); break;
            case HudState.Transcribing:
            case HudState.Rewriting:    ApplyRestTone(ToneStopped);   break;
        }
    }

    private void HookRendering()
    {
        if (_renderingHooked) return;
        CompositionTarget.Rendering += OnRendering;
        _renderingHooked = true;
    }

    private void UnhookRendering()
    {
        if (!_renderingHooked) return;
        CompositionTarget.Rendering -= OnRendering;
        _renderingHooked = false;
    }

    private void OnRendering(object? sender, object e)
    {
        UpdateClock();
        RenderUtteranceCountdown();
        UpdateReveals();
    }
}
