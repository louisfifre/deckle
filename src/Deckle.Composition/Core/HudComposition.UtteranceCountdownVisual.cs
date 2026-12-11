using System.Numerics;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Effects;
using Microsoft.Graphics.Canvas.UI.Composition;
using Microsoft.Graphics.DirectX;
using Microsoft.UI.Composition;

namespace Deckle.Composition;

public static partial class HudComposition
{
    private const float CountdownCanonicalSpanTurns = 0.25f;
    private const float CountdownMinimumSpread = 0.0005f;
    private const float CountdownCanonicalRotation = -3f * MathF.PI / 4f;

    public sealed class UtteranceCountdownVisual : IDisposable
    {
        private readonly TimeSpan _followDuration;
        private readonly TimeSpan _retreatDuration;
        private readonly Vector2 _retreatEaseControlPoint1;
        private readonly Vector2 _retreatEaseControlPoint2;
        private readonly UtteranceCountdownCourse _course;

        private readonly List<IDisposable> _resources = new();
        private readonly List<CompositionSurfaceBrush> _movingBrushes = new();
        private readonly Compositor _compositor;
        private readonly CompositionPropertySet _progress;
        private bool _disposed;

        public ContainerVisual Container { get; }

        internal UtteranceCountdownVisual(
            Compositor compositor,
            Vector2 size,
            CompositionPropertySet progress,
            UtteranceCountdownConfig countdown)
        {
            _compositor = compositor;
            _followDuration  = TimeSpan.FromSeconds(Math.Max(0.016, countdown.FollowSeconds));
            _retreatDuration = TimeSpan.FromSeconds(Math.Max(0.016, countdown.RetreatSeconds));
            _retreatEaseControlPoint1 = new Vector2(countdown.RetreatEaseP1X, countdown.RetreatEaseP1Y);
            _retreatEaseControlPoint2 = new Vector2(countdown.RetreatEaseP2X, countdown.RetreatEaseP2Y);
            _course = UtteranceCountdownCourse.Of(countdown);
            Container = Own(compositor.CreateContainerVisual());
            Container.Size = size;
            _progress = Own(progress);
            using var visibility = compositor.CreateExpressionAnimation("progress.Value > 0 ? 1 : 0");
            visibility.SetReferenceParameter("progress", _progress);
            Container.StartAnimation("Opacity", visibility);
        }

        internal T Own<T>(T resource) where T : IDisposable
        {
            _resources.Add(resource);
            return resource;
        }

        internal void BindProgressMask(
            CompositionSurfaceBrush brush,
            Vector2 centre,
            Vector2 hudSize,
            float startReach,
            float endReach)
        {
            var progressExpression = Own(_compositor.CreateExpressionAnimation(
                "Matrix3x2.CreateTranslation(-centre) * " +
                "Matrix3x2.CreateRotation(angle) * " +
                "Matrix3x2.CreateScale(Vector2(" +
                "Max(Lerp(startReach, endReach, progress.Value) * aspect, minimumSpread), one)) * " +
                "Matrix3x2.CreateTranslation(centre)"));
            progressExpression.SetReferenceParameter("progress", _progress);
            progressExpression.SetVector2Parameter("centre", centre);
            progressExpression.SetScalarParameter("angle", CountdownCanonicalRotation);
            progressExpression.SetScalarParameter("startReach", startReach);
            progressExpression.SetScalarParameter("endReach", endReach);
            progressExpression.SetScalarParameter("aspect", CountdownAspect(hudSize));
            progressExpression.SetScalarParameter("minimumSpread", CountdownMinimumSpread);
            progressExpression.SetScalarParameter("one", 1f);

            brush.StartAnimation("TransformMatrix", progressExpression);
            _movingBrushes.Add(brush);
        }

        public void SetProgress(float progress, bool interpolate = false)
        {
            if (_disposed) return;

            float value = _course.Solve(progress);
            if (!interpolate)
            {
                _progress.StopAnimation("Value");
                _progress.InsertScalar("Value", value);
                return;
            }

            bool rest = value == 0f;
            using CompositionEasingFunction easing = rest
                ? _compositor.CreateCubicBezierEasingFunction(
                    _retreatEaseControlPoint1, _retreatEaseControlPoint2)
                : _compositor.CreateLinearEasingFunction();
            using var move = _compositor.CreateScalarKeyFrameAnimation();
            move.InsertExpressionKeyFrame(0f, "this.CurrentValue");
            move.InsertKeyFrame(1f, value, easing);
            move.Duration = rest ? _retreatDuration : _followDuration;
            _progress.StartAnimation("Value", move);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            Container.StopAnimation("Opacity");
            _progress.StopAnimation("Value");

            foreach (var brush in _movingBrushes)
                brush.StopAnimation("TransformMatrix");

            Container.Children.RemoveAll();
            for (int i = _resources.Count - 1; i >= 0; i--)
                _resources[i].Dispose();
        }
    }

    private static float CountdownAspect(Vector2 hudSize)
        => (hudSize.X / 2f) / MathF.Max(1f, hudSize.Y / 2f);

    public static Matrix3x2 GetUtteranceCountdownTransform(
        Vector2 centre,
        Vector2 hudSize,
        float startReach,
        float endReach,
        float progress)
    {
        float p = Math.Clamp(progress, 0f, 1f);
        float reach = startReach + (endReach - startReach) * p;
        float spread = MathF.Max(reach * CountdownAspect(hudSize), CountdownMinimumSpread);

        return Matrix3x2.CreateTranslation(-centre)
             * Matrix3x2.CreateRotation(CountdownCanonicalRotation)
             * Matrix3x2.CreateScale(spread, 1f)
             * Matrix3x2.CreateTranslation(centre);
    }

    public static ConicArcStrokeConfig GetUtteranceCountdownMaskConfig(
        ConicArcStrokeConfig config)
    {
        var recording = BuildRecordingPaintConfig(config);
        float sourceSpan = recording.ConicSpanTurns;
        float scale = sourceSpan > 0f ? CountdownCanonicalSpanTurns / sourceSpan : 0f;
        return recording with
        {
            ArcMirror = true,
            ConicSpanTurns = CountdownCanonicalSpanTurns,
            ConicLeadFadeTurns = recording.ConicLeadFadeTurns * scale,
            ConicTailFadeTurns = recording.ConicTailFadeTurns * scale,
        };
    }

    public static UtteranceCountdownVisual CreateUtteranceCountdownVisual(
        Compositor compositor,
        Vector2 hostSize,
        Vector2 hudSize,
        ConicArcStrokeConfig config,
        bool isDark,
        UtteranceCountdownConfig countdown,
        float materialOpacity,
        bool animationsEnabled = true)
    {
        float startReach = countdown.StartReach;
        float endReach = countdown.EndReach;

        Vector2 centre = hostSize / 2f;
        var progress = compositor.CreatePropertySet();
        progress.InsertScalar("Value", 0f);

        var visual = new UtteranceCountdownVisual(compositor, hostSize, progress, countdown);

        try
        {
            if (startReach == endReach) return visual;
            var device = CanvasDevice.GetSharedDevice();
            EnsureDeviceLostHook(device);
            var graphics = visual.Own(
                CanvasComposition.CreateCompositionGraphicsDevice(compositor, device));

            var recording = BuildRecordingPaintConfig(config);

            int square = CoverageSquareSide(hostSize, centre);
            var conic = visual.Own(PaintConicSurface(device, graphics, square, recording));
            var conicBrush = visual.Own(compositor.CreateSurfaceBrush(conic));
            conicBrush.Stretch = CompositionStretch.None;
            conicBrush.TransformMatrix =
                Matrix3x2.CreateTranslation(-centre) *
                Matrix3x2.CreateRotation(MathF.Tau * recording.HuePhaseTurns) *
                Matrix3x2.CreateTranslation(centre);

            var (mix, hueShiftTurns) = recording.MaterialOf(ProcessingVariant.Recording);
            using var gradingFactory = compositor.CreateEffectFactory(
                BuildMaterialMix(
                    new CompositionEffectSourceParameter("Conic"),
                    mix, hueShiftTurns,
                    GreyMaterialColor(isDark ? recording.GreyLightnessDark : recording.GreyLightnessLight)));
            var grading = visual.Own(gradingFactory.CreateBrush());
            grading.SetSourceParameter("Conic", conicBrush);
            CompositionBrush materialSource = grading;

            float offsetX = (hostSize.X - hudSize.X) / 2f;
            float offsetY = (hostSize.Y - hudSize.Y) / 2f;
            float inset = config.InsetDip;
            float silhouetteWidth = hudSize.X - 2f * inset;
            float silhouetteHeight = hudSize.Y - 2f * inset;
            float thickness = Math.Clamp(
                config.StrokeThickness, 0.5f,
                MathF.Max(0.5f, MathF.Min(silhouetteWidth, silhouetteHeight)));

            var maskConfig = GetUtteranceCountdownMaskConfig(config);
            int maskSquare = (int)Math.Ceiling(
                CoverageSquareSide(hostSize, centre) * Math.Sqrt(2));
            var maskSurface = visual.Own(
                PaintArcMaskSurface(
                    device, graphics, maskSquare, maskConfig));

            var contourSurface = visual.Own(graphics.CreateDrawingSurface(
                new Windows.Foundation.Size(hostSize.X, hostSize.Y),
                DirectXPixelFormat.B8G8R8A8UIntNormalized,
                DirectXAlphaMode.Premultiplied));
            using (var drawing = CanvasComposition.CreateDrawingSession(contourSurface))
            {
                drawing.Clear(Microsoft.UI.Colors.Transparent);
                drawing.DrawRoundedRectangle(
                    new Windows.Foundation.Rect(
                        offsetX + inset + thickness / 2f,
                        offsetY + inset + thickness / 2f,
                        MathF.Max(0f, silhouetteWidth - thickness),
                        MathF.Max(0f, silhouetteHeight - thickness)),
                    CornerRadiusDip, CornerRadiusDip,
                    Microsoft.UI.Colors.White, thickness);
            }

            var contourBrush = visual.Own(compositor.CreateSurfaceBrush(contourSurface));
            contourBrush.Stretch = CompositionStretch.Fill;

            var maskBrush = visual.Own(compositor.CreateSurfaceBrush(maskSurface));
            maskBrush.Stretch = CompositionStretch.None;
            visual.BindProgressMask(maskBrush, centre, hudSize, startReach, endReach);

            if (materialOpacity > 0f)
            {
                var materialGraph = new AlphaMaskEffect
                {
                    Source = new CompositionEffectSourceParameter("Material"),
                    AlphaMask = new CompositionEffectSourceParameter("Arc"),
                };
                using var materialFactory = compositor.CreateEffectFactory(materialGraph);
                var materialBrush = visual.Own(materialFactory.CreateBrush());
                materialBrush.SetSourceParameter("Material", materialSource);
                materialBrush.SetSourceParameter("Arc", maskBrush);

                var materialSprite = visual.Own(compositor.CreateSpriteVisual());
                materialSprite.Size = hostSize;
                materialSprite.Brush = materialBrush;
                materialSprite.Opacity = Math.Clamp(materialOpacity, 0f, 1f);
                visual.Container.Children.InsertAtTop(materialSprite);
            }

            var contourGraph = new AlphaMaskEffect
            {
                Source = new AlphaMaskEffect
                {
                    Source = new CompositionEffectSourceParameter("Material"),
                    AlphaMask = new CompositionEffectSourceParameter("Arc"),
                },
                AlphaMask = new CompositionEffectSourceParameter("Contour"),
            };
            using var contourFactory = compositor.CreateEffectFactory(contourGraph);
            var contourEffectBrush = visual.Own(contourFactory.CreateBrush());
            contourEffectBrush.SetSourceParameter("Material", materialSource);
            contourEffectBrush.SetSourceParameter("Arc", maskBrush);
            contourEffectBrush.SetSourceParameter("Contour", contourBrush);

            var contourSprite = visual.Own(compositor.CreateSpriteVisual());
            contourSprite.Size = hostSize;
            contourSprite.Brush = contourEffectBrush;
            visual.Container.Children.InsertAtTop(contourSprite);

            return visual;
        }
        catch
        {
            visual.Dispose();
            throw;
        }
    }


}
