using System.Numerics;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Effects;
using Microsoft.Graphics.Canvas.Geometry;
using Microsoft.Graphics.Canvas.UI.Composition;
using Microsoft.Graphics.DirectX;
using Microsoft.UI;
using Microsoft.UI.Composition;
using Windows.Graphics.Effects;
using Windows.UI;

namespace Deckle.Composition;

public static partial class HudComposition
{
    public static ProcessingStroke CreateProcessingStroke(
        Compositor compositor, Vector2 hostSize, bool isDark,
        ConicArcStrokeConfig config,
        bool animationsEnabled = true,
        ProcessingVariant? from = null)
    {
        bool afterRecording = from == ProcessingVariant.Recording;
        return CreateConicArcStroke(
            compositor, hostSize,
            config,
            isDark,
            initialOpacity:    afterRecording ? 0f : -1f,
            initialVariant:    afterRecording ? ProcessingVariant.Recording : ProcessingVariant.Transcribing,
            animationsEnabled: animationsEnabled);
    }

    public static ProcessingStroke CreateRecordingStroke(
        Compositor compositor, Vector2 hostSize, bool isDark,
        ConicArcStrokeConfig config,
        bool animationsEnabled = true)
    {
        var cfg = BuildRecordingPaintConfig(config);
        return CreateConicArcStroke(
            compositor, hostSize, cfg, isDark,
            freezeHueRotation: true,
            freezeArcRotation: true,
            initialOpacity:    0f,
            initialVariant:    ProcessingVariant.Recording,
            animationsEnabled: animationsEnabled);
    }

    public static ConicArcStrokeConfig BuildRecordingPaintConfig(ConicArcStrokeConfig defaults)
        => defaults with
        {
            ConicSpanTurns     = defaults.RecordingConicSpanTurns,
            ConicLeadFadeTurns = defaults.RecordingConicLeadFadeTurns,
            ConicTailFadeTurns = defaults.RecordingConicTailFadeTurns,
            ConicFadeCurve     = defaults.RecordingConicFadeCurve,
            ArcMirror          = defaults.RecordingArcMirror,
            ArcPhaseTurns      = defaults.RecordingArcPhaseTurns,
        };

    private static IGraphicsEffect BuildMaterialMix(
        IGraphicsEffectSource conicSource, float mix, float hueShiftTurns, Color grey)
        => new CrossFadeEffect
        {
            Name      = "Mix",
            CrossFade = mix,
            Source1   = new HueRotationEffect
            {
                Name   = "Hue",
                Angle  = hueShiftTurns * MathF.Tau,
                Source = conicSource,
            },
            Source2   = new ColorSourceEffect { Name = "Grey", Color = grey },
        };

    private static readonly string[] MaterialMixAnimableProperties =
        { "Mix.CrossFade", "Hue.Angle", "Grey.Color" };

    private static void BindMaterialMix(
        Compositor compositor, CompositionEffectBrush effectBrush, CompositionPropertySet effectProps)
    {
        BindEffectProperty(compositor, effectBrush, "Mix.CrossFade", effectProps, "Mix");
        BindEffectProperty(compositor, effectBrush, "Hue.Angle",     effectProps, "HueAngle");
        BindEffectProperty(compositor, effectBrush, "Grey.Color",    effectProps, "Grey");
    }

    private static void UnbindMaterialMix(CompositionEffectBrush effectBrush)
    {
        foreach (var property in MaterialMixAnimableProperties)
            try { effectBrush.StopAnimation(property); } catch { }
    }

    private static ProcessingStroke CreateConicArcStroke(
        Compositor compositor, Vector2 hostSize, ConicArcStrokeConfig cfg,
        bool              isDark,
        bool              freezeHueRotation = false,
        bool              freezeArcRotation = false,
        float             initialOpacity = -1f,
        ProcessingVariant initialVariant = ProcessingVariant.Transcribing,
        bool              animationsEnabled = true)
    {
        var container = compositor.CreateContainerVisual();
        container.Size = hostSize;

        var innerSize = new Vector2(hostSize.X - 2f * cfg.InsetDip, hostSize.Y - 2f * cfg.InsetDip);
        int pxW = Math.Max(1, (int)MathF.Round(innerSize.X));
        int pxH = Math.Max(1, (int)MathF.Round(innerSize.Y));
        int pxSquare = (int)Math.Ceiling(Math.Sqrt(
            (double)innerSize.X * innerSize.X +
            (double)innerSize.Y * innerSize.Y));

        var canvasDevice   = CanvasDevice.GetSharedDevice();
        EnsureDeviceLostHook(canvasDevice);
        var graphicsDevice = CanvasComposition.CreateCompositionGraphicsDevice(compositor, canvasDevice);

        var conicSurface = PaintConicSurface(canvasDevice, graphicsDevice, pxSquare, cfg);

        var arcMaskSurface = PaintArcMaskSurface(
            canvasDevice, graphicsDevice, pxSquare, cfg);

        var strokeMaskSurface = graphicsDevice.CreateDrawingSurface(
            new Windows.Foundation.Size(pxW, pxH),
            DirectXPixelFormat.B8G8R8A8UIntNormalized,
            DirectXAlphaMode.Premultiplied);

        float strokeThickness = Math.Clamp(cfg.StrokeThickness, 0.5f, Math.Max(0.5f, Math.Min(pxW, pxH)));
        using (var ds = CanvasComposition.CreateDrawingSession(strokeMaskSurface))
        {
            ds.Clear(Colors.Transparent);
            var rect = new Windows.Foundation.Rect(
                strokeThickness / 2f,
                strokeThickness / 2f,
                pxW - strokeThickness,
                pxH - strokeThickness);
            ds.DrawRoundedRectangle(rect, CornerRadiusDip, CornerRadiusDip, Colors.White, strokeThickness);
        }

        var conicBrush = compositor.CreateSurfaceBrush(conicSurface);
        conicBrush.Stretch = CompositionStretch.None;

        var arcMaskBrush = compositor.CreateSurfaceBrush(arcMaskSurface);
        arcMaskBrush.Stretch = CompositionStretch.None;

        var strokeMaskBrush = compositor.CreateSurfaceBrush(strokeMaskSurface);
        strokeMaskBrush.Stretch = CompositionStretch.Fill;

        var visualCentre = new Vector2(innerSize.X / 2f, innerSize.Y / 2f);

        CompositionPropertySet? hueRotationProps = null;
        if (freezeHueRotation)
        {
            conicBrush.TransformMatrix =
                Matrix3x2.CreateTranslation(-visualCentre) *
                Matrix3x2.CreateRotation(MathF.Tau * cfg.HuePhaseTurns) *
                Matrix3x2.CreateTranslation( visualCentre);
        }
        else
        {
            hueRotationProps = StartRotation(
                compositor, conicBrush, visualCentre,
                cfg.HuePeriodSeconds,
                cfg.HueDirection,
                cfg.HuePhaseTurns,
                cfg.HueEaseP1X, cfg.HueEaseP1Y,
                cfg.HueEaseP2X, cfg.HueEaseP2Y,
                cfg.HueMinSpeedFraction,
                animationsEnabled: animationsEnabled);
        }

        CompositionPropertySet? arcRotationProps = null;
        if (freezeArcRotation)
        {
            arcMaskBrush.TransformMatrix =
                Matrix3x2.CreateTranslation(-visualCentre) *
                Matrix3x2.CreateRotation(MathF.Tau * cfg.ArcPhaseTurns) *
                Matrix3x2.CreateTranslation( visualCentre);
        }
        else
        {
            arcRotationProps = StartRotation(
                compositor, arcMaskBrush, visualCentre,
                cfg.ArcPeriodSeconds,
                cfg.ArcDirection,
                cfg.ArcPhaseTurns,
                cfg.ArcEaseP1X, cfg.ArcEaseP1Y,
                cfg.ArcEaseP2X, cfg.ArcEaseP2Y,
                cfg.ArcMinSpeedFraction,
                animationsEnabled: animationsEnabled);
        }

        var (seedMix, seedHueShiftTurns) = cfg.MaterialOf(initialVariant);
        Color seedGrey = GreyMaterialColor(isDark ? cfg.GreyLightnessDark : cfg.GreyLightnessLight);

        var effectGraph = new AlphaMaskEffect
        {
            Source = new AlphaMaskEffect
            {
                Source    = BuildMaterialMix(
                    new CompositionEffectSourceParameter("Conic"),
                    seedMix, seedHueShiftTurns, seedGrey),
                AlphaMask = new CompositionEffectSourceParameter("Arc"),
            },
            AlphaMask = new CompositionEffectSourceParameter("Stroke"),
        };

        var effectFactory = compositor.CreateEffectFactory(
            effectGraph, MaterialMixAnimableProperties);
        var effectBrush = effectFactory.CreateBrush();
        effectBrush.SetSourceParameter("Conic",  conicBrush);
        effectBrush.SetSourceParameter("Arc",    arcMaskBrush);
        effectBrush.SetSourceParameter("Stroke", strokeMaskBrush);

        var effectProps = compositor.CreatePropertySet();
        effectProps.InsertScalar("Mix",      seedMix);
        effectProps.InsertScalar("HueAngle", seedHueShiftTurns * MathF.Tau);
        effectProps.InsertColor ("Grey",     seedGrey);
        BindMaterialMix(compositor, effectBrush, effectProps);

        var strokeVisual = compositor.CreateSpriteVisual();
        strokeVisual.Size    = innerSize;
        strokeVisual.Offset  = new Vector3(cfg.InsetDip, cfg.InsetDip, 0f);
        strokeVisual.Brush   = effectBrush;
        strokeVisual.Opacity = initialOpacity >= 0f ? initialOpacity : cfg.TranscribingOpacity;

        container.Children.InsertAtTop(strokeVisual);
        return new ProcessingStroke(
            container, compositor, effectProps, strokeVisual, cfg,
            conicBrush, arcMaskBrush, strokeMaskBrush, effectBrush,
            conicSurface, arcMaskSurface, strokeMaskSurface,
            hueRotationProps, arcRotationProps,
            animationsEnabled);
    }
}
