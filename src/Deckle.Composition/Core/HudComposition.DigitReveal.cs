using System.Numerics;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Effects;
using Microsoft.Graphics.Canvas.UI.Composition;
using Microsoft.UI.Composition;

namespace Deckle.Composition;

public static partial class HudComposition
{
    public sealed class DigitRevealVisual : IDisposable
    {
        public SpriteVisual Visual { get; }

        private readonly CompositionSurfaceBrush _conicBrush;
        private readonly CompositionSurfaceBrush _arcBrush;
        private readonly CompositionEffectBrush  _effectBrush;
        private bool _disposed;

        internal DigitRevealVisual(
            SpriteVisual visual,
            CompositionSurfaceBrush conicBrush,
            CompositionSurfaceBrush arcBrush,
            CompositionEffectBrush  effectBrush)
        {
            Visual       = visual;
            _conicBrush  = conicBrush;
            _arcBrush    = arcBrush;
            _effectBrush = effectBrush;
        }

        public void SetHeat(float heat)
        {
            double rounded = Math.Round(Math.Clamp(heat, 0f, 1f), 3);
            if (Visual.Opacity != rounded)
                Visual.Opacity = (float)rounded;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            UnbindMaterialMix(_effectBrush);
            try { _conicBrush.StopAnimation("TransformMatrix"); } catch { }
            try { _arcBrush.StopAnimation("TransformMatrix");   } catch { }

            try { _effectBrush.Dispose(); } catch { }
            try { _conicBrush.Dispose();  } catch { }
            try { _arcBrush.Dispose();    } catch { }
            try { Visual.Dispose(); } catch { }
        }
    }

    public static DigitRevealVisual CreateDigitReveal(
        Compositor compositor,
        ProcessingStroke stroke,
        RevealConeMaterial material,
        CompositionBrush glyphAlphaMask,
        Vector2 spriteSize,
        Vector2 conicCentreInSpriteSpace)
    {
        var cfg = stroke.Config;
        var negHalf = -spriteSize / 2f;

        var conicBrush = compositor.CreateSurfaceBrush(material.ConicSurface);
        conicBrush.Stretch = CompositionStretch.None;
        BindPlacedRotation(compositor, conicBrush, material.HueProps,
            negHalf, conicCentreInSpriteSpace, cfg.HueMinSpeedFraction);

        var arcBrush = compositor.CreateSurfaceBrush(material.ArcSurface);
        arcBrush.Stretch = CompositionStretch.None;
        BindPlacedRotation(compositor, arcBrush, material.ArcProps,
            negHalf, conicCentreInSpriteSpace, cfg.ArcMinSpeedFraction);

        var arcMaskedGraph = new AlphaMaskEffect
        {
            Source    = BuildMaterialMix(
                new CompositionEffectSourceParameter("Conic"),
                0f, 0f, GreyMaterialColor(cfg.GreyLightnessDark)),
            AlphaMask = new CompositionEffectSourceParameter("Arc"),
        };
        var glyphMaskedGraph = new AlphaMaskEffect
        {
            Source    = arcMaskedGraph,
            AlphaMask = new CompositionEffectSourceParameter("Glyph"),
        };

        var effectFactory = compositor.CreateEffectFactory(
            glyphMaskedGraph, MaterialMixAnimableProperties);
        var effectBrush = effectFactory.CreateBrush();
        effectBrush.SetSourceParameter("Conic", conicBrush);
        effectBrush.SetSourceParameter("Arc",   arcBrush);
        effectBrush.SetSourceParameter("Glyph", glyphAlphaMask);

        BindMaterialMix(compositor, effectBrush, stroke.EffectProps);

        var sprite = compositor.CreateSpriteVisual();
        sprite.Size    = spriteSize;
        sprite.Brush   = effectBrush;
        sprite.Opacity = 0f;

        return new DigitRevealVisual(sprite, conicBrush, arcBrush, effectBrush);
    }

    public sealed class RevealConeMaterial : IDisposable
    {
        public CompositionDrawingSurface ConicSurface { get; }
        public CompositionDrawingSurface ArcSurface   { get; }
        public CompositionPropertySet    HueProps     { get; }
        public CompositionPropertySet    ArcProps     { get; }

        private bool _disposed;

        internal RevealConeMaterial(
            CompositionDrawingSurface conicSurface,
            CompositionDrawingSurface arcSurface,
            CompositionPropertySet hueProps,
            CompositionPropertySet arcProps)
        {
            ConicSurface = conicSurface;
            ArcSurface   = arcSurface;
            HueProps     = hueProps;
            ArcProps     = arcProps;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            try { HueProps.StopAnimation("Linear"); } catch { }
            try { HueProps.StopAnimation("Eased");  } catch { }
            try { ArcProps.StopAnimation("Linear"); } catch { }
            try { ArcProps.StopAnimation("Eased");  } catch { }

            try { HueProps.Dispose();     } catch { }
            try { ArcProps.Dispose();     } catch { }
            try { ConicSurface.Dispose(); } catch { }
            try { ArcSurface.Dispose();   } catch { }
        }
    }

    public static RevealConeMaterial BuildRevealConeMaterial(
        Compositor compositor,
        Vector2 hostSize,
        Vector2 apex,
        ConicArcStrokeConfig cfg,
        bool animationsEnabled = true)
    {
        int pxSquare = CoverageSquareSide(hostSize, apex);

        var canvasDevice = CanvasDevice.GetSharedDevice();
        EnsureDeviceLostHook(canvasDevice);
        var graphicsDevice = CanvasComposition.CreateCompositionGraphicsDevice(
            compositor, canvasDevice);

        var conicSurface = PaintConicSurface  (canvasDevice, graphicsDevice, pxSquare,
                                               CloneSurfaceConfig(cfg));
        var arcSurface   = PaintArcMaskSurface(canvasDevice, graphicsDevice, pxSquare, cfg);

        var hueProps = CreateRotationPropertySet(
            compositor, cfg.CloneHuePeriodSeconds, cfg.CloneHueDirection, cfg.HuePhaseTurns,
            cfg.HueEaseP1X, cfg.HueEaseP1Y, cfg.HueEaseP2X, cfg.HueEaseP2Y,
            animationsEnabled);
        var arcProps = CreateRotationPropertySet(
            compositor, cfg.CloneArcPeriodSeconds, cfg.CloneArcDirection, cfg.ArcPhaseTurns,
            cfg.ArcEaseP1X, cfg.ArcEaseP1Y, cfg.ArcEaseP2X, cfg.ArcEaseP2Y,
            animationsEnabled);

        return new RevealConeMaterial(conicSurface, arcSurface, hueProps, arcProps);
    }

    private static ConicArcStrokeConfig CloneSurfaceConfig(ConicArcStrokeConfig cfg)
        => cfg with { OklchLightness = cfg.CloneOklchLightness, OklchChroma = cfg.CloneOklchChroma };

    private static int CoverageSquareSide(Vector2 frame, Vector2 centre)
    {
        var corners = new[]
        {
            new Vector2(0f, 0f),       new Vector2(frame.X, 0f),
            new Vector2(0f, frame.Y),  new Vector2(frame.X, frame.Y),
        };
        float maxCornerDist = 0f;
        foreach (var corner in corners)
            maxCornerDist = MathF.Max(maxCornerDist, Vector2.Distance(centre, corner));
        return Math.Max(1, (int)Math.Ceiling(2.0 * maxCornerDist));
    }
}
