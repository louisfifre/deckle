using System.Numerics;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Effects;
using Microsoft.Graphics.Canvas.Geometry;
using Microsoft.Graphics.Canvas.UI.Composition;
using Microsoft.Graphics.DirectX;
using Microsoft.UI;
using Microsoft.UI.Composition;
using Windows.UI;

namespace Deckle.Composition;

public static partial class HudComposition
{
    private static int _liveStrokeCount;

    // On GPU loss (TDR, driver reset) Win2D shared-device surfaces go invalid and brushes sample black; the event only reports it.
    internal static event Action<string>? CanvasDeviceLost;
    private static bool _deviceLostHooked;
    private static readonly object _deviceLostLock = new();

    private static void EnsureDeviceLostHook(CanvasDevice device)
    {
        if (_deviceLostHooked) return;
        lock (_deviceLostLock)
        {
            if (_deviceLostHooked) return;
            device.DeviceLost += OnCanvasDeviceLost;
            _deviceLostHooked = true;
        }
    }

    private static void OnCanvasDeviceLost(CanvasDevice sender, object args)
    {
        CanvasDeviceLost?.Invoke($"CanvasDevice.DeviceLost fired (live strokes = {_liveStrokeCount})");
    }

    public readonly record struct RecordingLevelStep(float Opacity, TimeSpan Glide);

    public sealed class ProcessingStroke : IDisposable
    {
        public ContainerVisual Visual { get; }

        public CompositionPropertySet EffectProps => _effectProps;
        public ConicArcStrokeConfig Config => _config;

        private readonly Compositor _compositor;
        private readonly CompositionPropertySet _effectProps;
        private readonly SpriteVisual _strokeVisual;
        private readonly ConicArcStrokeConfig _config;

        private readonly CompositionSurfaceBrush _conicBrush;
        private readonly CompositionSurfaceBrush _arcMaskBrush;
        private readonly CompositionSurfaceBrush _strokeMaskBrush;
        private readonly CompositionEffectBrush  _effectBrush;
        private readonly CompositionDrawingSurface _conicSurface;
        private readonly CompositionDrawingSurface _arcMaskSurface;
        private readonly CompositionDrawingSurface _strokeMaskSurface;
        private readonly CompositionPropertySet? _hueRotationProps;
        private readonly CompositionPropertySet? _arcRotationProps;
        private volatile bool _animationsEnabled;

        private bool _disposed;

        internal ProcessingStroke(
            ContainerVisual visual,
            Compositor compositor,
            CompositionPropertySet effectProps,
            SpriteVisual strokeVisual,
            ConicArcStrokeConfig config,
            CompositionSurfaceBrush conicBrush,
            CompositionSurfaceBrush arcMaskBrush,
            CompositionSurfaceBrush strokeMaskBrush,
            CompositionEffectBrush  effectBrush,
            CompositionDrawingSurface conicSurface,
            CompositionDrawingSurface arcMaskSurface,
            CompositionDrawingSurface strokeMaskSurface,
            CompositionPropertySet? hueRotationProps,
            CompositionPropertySet? arcRotationProps,
            bool animationsEnabled)
        {
            Visual       = visual;
            _compositor  = compositor;
            _effectProps = effectProps;
            _strokeVisual = strokeVisual;
            _config      = config;
            _conicBrush         = conicBrush;
            _arcMaskBrush       = arcMaskBrush;
            _strokeMaskBrush    = strokeMaskBrush;
            _effectBrush        = effectBrush;
            _conicSurface       = conicSurface;
            _arcMaskSurface     = arcMaskSurface;
            _strokeMaskSurface  = strokeMaskSurface;
            _hueRotationProps   = hueRotationProps;
            _arcRotationProps   = arcRotationProps;
            _animationsEnabled  = animationsEnabled;

            System.Threading.Interlocked.Increment(ref _liveStrokeCount);
        }

        public void ApplyVariant(ProcessingVariant variant, bool isDark)
        {
            var grey = GreyMaterialColor(
                isDark ? _config.GreyLightnessDark : _config.GreyLightnessLight);
            var (mix, hueShiftTurns) = _config.MaterialOf(variant);
            var (opacity, blendSeconds) = variant switch
            {
                ProcessingVariant.Recording    => (0f, _config.RecordingBlendSeconds),
                ProcessingVariant.Transcribing => (_config.TranscribingOpacity, _config.TranscribingBlendSeconds),
                ProcessingVariant.Rewriting    => (_config.RewritingOpacity, _config.RewritingBlendSeconds),
                _ => throw new ArgumentOutOfRangeException(nameof(variant)),
            };

            var duration = TimeSpan.FromSeconds(Math.Max(0.001, blendSeconds));
            float hueAngleRadians = hueShiftTurns * MathF.Tau;

            if (!_animationsEnabled)
            {
                SetScalar(_effectProps, "Mix", mix);
                SetScalar(_effectProps, "HueAngle", hueAngleRadians);
                _effectProps.StopAnimation("Grey");
                _effectProps.InsertColor("Grey", grey);
                if (variant != ProcessingVariant.Recording)
                    SetScalar(_strokeVisual, "Opacity", opacity);
                return;
            }

            AnimateScalar(_effectProps, "Mix",      mix,             duration);
            AnimateScalar(_effectProps, "HueAngle", hueAngleRadians, duration);
            AnimateColor (_effectProps, "Grey",     grey,            duration);

            if (variant != ProcessingVariant.Recording)
                AnimateScalar(_strokeVisual, "Opacity", opacity, duration);
        }

        // CompositionPropertySet and StartAnimation are thread-safe, so no DispatcherQueue hop is needed from the audio thread.
        public void UpdateLevel(float level)
        {
            var step = LevelStep(level, _animationsEnabled);
            if (step.Glide == TimeSpan.Zero)
            {
                SetScalar(_strokeVisual, "Opacity", step.Opacity);
                return;
            }

            var anim = _compositor.CreateScalarKeyFrameAnimation();
            anim.InsertExpressionKeyFrame(0f, "this.CurrentValue");
            anim.InsertKeyFrame(1f, step.Opacity);
            anim.Duration = step.Glide;
            _strokeVisual.StartAnimation("Opacity", anim);
        }

        public static RecordingLevelStep LevelStep(float level, bool animationsEnabled)
            => new(Math.Clamp(level, 0f, 1f),
                   animationsEnabled ? TimeSpan.FromMilliseconds(50) : TimeSpan.Zero);

        public static bool ShowsMaterial(ProcessingVariant variant, bool animationsEnabled)
            => variant == ProcessingVariant.Recording || animationsEnabled;

        public void SetAnimationsEnabled(
            bool enabled,
            ProcessingVariant variant,
            bool isDark)
        {
            if (_animationsEnabled == enabled) return;
            _animationsEnabled = enabled;

            if (_hueRotationProps is not null)
            {
                StopRotationAtCanonicalPhase(_hueRotationProps, _config.HuePhaseTurns);
                if (enabled)
                {
                    StartRotationPropertySetAnimations(
                        _compositor, _hueRotationProps,
                        _config.HuePeriodSeconds, _config.HueDirection, _config.HuePhaseTurns,
                        _config.HueEaseP1X, _config.HueEaseP1Y,
                        _config.HueEaseP2X, _config.HueEaseP2Y);
                }
            }

            if (_arcRotationProps is not null)
            {
                StopRotationAtCanonicalPhase(_arcRotationProps, _config.ArcPhaseTurns);
                if (enabled)
                {
                    StartRotationPropertySetAnimations(
                        _compositor, _arcRotationProps,
                        _config.ArcPeriodSeconds, _config.ArcDirection, _config.ArcPhaseTurns,
                        _config.ArcEaseP1X, _config.ArcEaseP1Y,
                        _config.ArcEaseP2X, _config.ArcEaseP2Y);
                }
            }

            if (!enabled)
                ApplyVariant(variant, isDark);
        }

        private void AnimateScalar(
            CompositionObject target, string property, float value, TimeSpan duration)
        {
            var anim = _compositor.CreateScalarKeyFrameAnimation();
            anim.InsertExpressionKeyFrame(0f, "this.CurrentValue");
            anim.InsertKeyFrame(1f, value);
            anim.Duration = duration;
            target.StartAnimation(property, anim);
        }

        private void AnimateColor(
            CompositionPropertySet target, string property, Color value, TimeSpan duration)
        {
            var anim = _compositor.CreateColorKeyFrameAnimation();
            anim.InterpolationColorSpace = CompositionColorSpace.Rgb;
            anim.InsertExpressionKeyFrame(0f, "this.CurrentValue");
            anim.InsertKeyFrame(1f, value);
            anim.Duration = duration;
            target.StartAnimation(property, anim);
        }

        private static void SetScalar(
            CompositionObject target, string property, float value)
        {
            target.StopAnimation(property);
            switch (target)
            {
                case CompositionPropertySet propertySet:
                    propertySet.InsertScalar(property, value);
                    break;
                case SpriteVisual visual when property == "Opacity":
                    visual.Opacity = value;
                    break;
                default:
                    throw new ArgumentException("Unsupported scalar target.", nameof(target));
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            UnbindMaterialMix(_effectBrush);

            try { _conicBrush.StopAnimation("TransformMatrix");   } catch { }
            try { _arcMaskBrush.StopAnimation("TransformMatrix"); } catch { }
            try { _strokeVisual.StopAnimation("Opacity");         } catch { }

            try { _effectProps.StopAnimation("Mix");      } catch { }
            try { _effectProps.StopAnimation("HueAngle"); } catch { }
            try { _effectProps.StopAnimation("Grey");     } catch { }

            if (_hueRotationProps is not null)
            {
                try { _hueRotationProps.StopAnimation("Linear"); } catch { }
                try { _hueRotationProps.StopAnimation("Eased");  } catch { }
            }
            if (_arcRotationProps is not null)
            {
                try { _arcRotationProps.StopAnimation("Linear"); } catch { }
                try { _arcRotationProps.StopAnimation("Eased");  } catch { }
            }

            try { _effectBrush.Dispose();     } catch { }
            try { _conicBrush.Dispose();      } catch { }
            try { _arcMaskBrush.Dispose();    } catch { }
            try { _strokeMaskBrush.Dispose(); } catch { }

            try { _conicSurface.Dispose();      } catch { }
            try { _arcMaskSurface.Dispose();    } catch { }
            try { _strokeMaskSurface.Dispose(); } catch { }

            try { _hueRotationProps?.Dispose(); } catch { }
            try { _arcRotationProps?.Dispose(); } catch { }
            try { _effectProps.Dispose();       } catch { }

            try { _strokeVisual.Dispose(); } catch { }
            try { Visual.Dispose();        } catch { }

            System.Threading.Interlocked.Decrement(ref _liveStrokeCount);
        }
    }
}
