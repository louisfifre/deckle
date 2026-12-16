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

    private static void BindEffectProperty(
        Compositor compositor,
        CompositionEffectBrush effectBrush,
        string effectPropertyPath,
        CompositionPropertySet source,
        string sourcePropertyName)
    {
        var expr = compositor.CreateExpressionAnimation($"src.{sourcePropertyName}");
        expr.SetReferenceParameter("src", source);
        effectBrush.StartAnimation(effectPropertyPath, expr);
    }

    private static CompositionPropertySet StartRotation(
        Compositor compositor,
        CompositionSurfaceBrush brush,
        Vector2 visualCentre,
        double periodSeconds,
        float direction,
        float phaseTurns,
        float easeP1X, float easeP1Y,
        float easeP2X, float easeP2Y,
        float minSpeedFraction,
        Vector2? placement = null,
        bool animationsEnabled = true)
    {
        var props = CreateRotationPropertySet(
            compositor, periodSeconds, direction, phaseTurns,
            easeP1X, easeP1Y, easeP2X, easeP2Y,
            animationsEnabled);
        BindPlacedRotation(
            compositor, brush, props,
            -visualCentre, placement ?? visualCentre, minSpeedFraction);
        return props;
    }

    private static CompositionPropertySet CreateRotationPropertySet(
        Compositor compositor,
        double periodSeconds,
        float direction,
        float phaseTurns,
        float easeP1X, float easeP1Y,
        float easeP2X, float easeP2Y,
        bool animationsEnabled = true)
    {
        float startAngle = MathF.Tau * phaseTurns;

        var props = compositor.CreatePropertySet();
        props.InsertScalar("Linear", startAngle);
        props.InsertScalar("Eased",  startAngle);

        if (animationsEnabled)
        {
            StartRotationPropertySetAnimations(
                compositor, props, periodSeconds, direction, phaseTurns,
                easeP1X, easeP1Y, easeP2X, easeP2Y);
        }

        return props;
    }

    private static void StartRotationPropertySetAnimations(
        Compositor compositor,
        CompositionPropertySet props,
        double periodSeconds,
        float direction,
        float phaseTurns,
        float easeP1X, float easeP1Y,
        float easeP2X, float easeP2Y)
    {
        float startAngle = MathF.Tau * phaseTurns;
        float fullAngle  = MathF.Tau * direction;
        float endAngle   = startAngle + fullAngle;

        props.InsertScalar("Linear", startAngle);
        props.InsertScalar("Eased",  startAngle);

        double clampedPeriod = Math.Max(0.05, periodSeconds);
        var duration = TimeSpan.FromSeconds(clampedPeriod);

        var linearAnim = compositor.CreateScalarKeyFrameAnimation();
        linearAnim.InsertKeyFrame(0f, startAngle);
        linearAnim.InsertKeyFrame(1f, endAngle);
        linearAnim.Duration          = duration;
        linearAnim.IterationBehavior = AnimationIterationBehavior.Forever;
        props.StartAnimation("Linear", linearAnim);

        var easing = compositor.CreateCubicBezierEasingFunction(
            new Vector2(easeP1X, easeP1Y),
            new Vector2(easeP2X, easeP2Y));
        var easedAnim = compositor.CreateScalarKeyFrameAnimation();
        easedAnim.InsertKeyFrame(0f, startAngle);
        easedAnim.InsertKeyFrame(1f, endAngle, easing);
        easedAnim.Duration          = duration;
        easedAnim.IterationBehavior = AnimationIterationBehavior.Forever;
        props.StartAnimation("Eased", easedAnim);

    }

    private static void StopRotationAtCanonicalPhase(
        CompositionPropertySet props, float phaseTurns)
    {
        props.StopAnimation("Linear");
        props.StopAnimation("Eased");
        float angle = MathF.Tau * phaseTurns;
        props.InsertScalar("Linear", angle);
        props.InsertScalar("Eased", angle);
    }

    private static void BindPlacedRotation(
        Compositor compositor,
        CompositionSurfaceBrush brush,
        CompositionPropertySet props,
        Vector2 neg, Vector2 pos,
        float minSpeedFraction)
    {
        float clampedFraction = Math.Clamp(minSpeedFraction, 0f, 1f);

        var matrixExpr = compositor.CreateExpressionAnimation(
            "Matrix3x2.CreateTranslation(neg) * " +
            "Matrix3x2.CreateRotation(props.Linear * minFrac + props.Eased * (1.0 - minFrac)) * " +
            "Matrix3x2.CreateTranslation(pos)");
        matrixExpr.SetReferenceParameter("props", props);
        matrixExpr.SetVector2Parameter("neg", neg);
        matrixExpr.SetVector2Parameter("pos", pos);
        matrixExpr.SetScalarParameter ("minFrac", clampedFraction);
        brush.StartAnimation("TransformMatrix", matrixExpr);
    }

}
