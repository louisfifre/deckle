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
    public readonly struct ConicArcStrokeConfig
    {
        public ConicArcStrokeConfig() {}

        public float StrokeThickness { get; init; } = 5f;
        public float InsetDip { get; init; } = -3f;

        public float  OklchLightness     { get; init; } = 0.65f;
        public float  OklchChroma        { get; init; } = 0.3f;
        public float  HueStart           { get; init; } = 0f;
        public float  HueRange           { get; init; } = 1f;
        public int    WedgeCount         { get; init; } = 360;

        public float  GreyLightnessDark  { get; init; } = 1f;
        public float  GreyLightnessLight { get; init; } = 0f;

        public double HuePeriodSeconds   { get; init; } = 14.0;
        public float  HueDirection       { get; init; } = 1f;
        public float  HuePhaseTurns      { get; init; } = 0f;
        public float  HueEaseP1X         { get; init; } = 0.125f;
        public float  HueEaseP1Y         { get; init; } = 0.375f;
        public float  HueEaseP2X         { get; init; } = 0.875f;
        public float  HueEaseP2Y         { get; init; } = 0.625f;
        public float  HueMinSpeedFraction { get; init; } = 0f;

        public float  ConicSpanTurns     { get; init; } = 0.5f;
        public float  ConicLeadFadeTurns { get; init; } = 1f;
        public float  ConicTailFadeTurns { get; init; } = 1f;
        public float  ConicFadeCurve     { get; init; } = 4f;
        public bool   ArcMirror          { get; init; } = true;

        public double ArcPeriodSeconds   { get; init; } = 8.0;
        public float  ArcDirection       { get; init; } = 1f;
        public float  ArcPhaseTurns      { get; init; } = 0f;
        public float  ArcEaseP1X         { get; init; } = 0.125f;
        public float  ArcEaseP1Y         { get; init; } = 0.375f;
        public float  ArcEaseP2X         { get; init; } = 0.875f;
        public float  ArcEaseP2Y         { get; init; } = 0.625f;
        public float  ArcMinSpeedFraction { get; init; } = 0f;

        public float  CloneCentreXFraction { get; init; } = 196f / 272f;
        public float  CloneCentreYFraction { get; init; } = 0f;

        public float  CloneOklchLightness   { get; init; } = 0.9f;
        public float  CloneOklchChroma      { get; init; } = 0.3f;

        public double CloneHuePeriodSeconds { get; init; } = 7.0;
        public float  CloneHueDirection     { get; init; } = -1f;
        public double CloneArcPeriodSeconds { get; init; } = 4.0;
        public float  CloneArcDirection     { get; init; } = -1f;

        public HudMaterial RewritingMaterial    { get; init; } = HudMaterial.Colour;
        public float  RewritingHueShiftTurns    { get; init; } = 0f;
        public float  RewritingOpacity          { get; init; } = 1f;
        public double RewritingBlendSeconds     { get; init; } = 2;

        public HudMaterial TranscribingMaterial   { get; init; } = HudMaterial.Grey;
        public float  TranscribingHueShiftTurns   { get; init; } = 0f;
        public float  TranscribingOpacity         { get; init; } = 1f;
        public double TranscribingBlendSeconds    { get; init; } = 2;

        public (float Mix, float HueShiftTurns) MaterialOf(ProcessingVariant variant)
        {
            var (material, hueShiftTurns) = variant switch
            {
                ProcessingVariant.Recording    => (RecordingMaterial, RecordingHueShiftTurns),
                ProcessingVariant.Transcribing => (TranscribingMaterial, TranscribingHueShiftTurns),
                ProcessingVariant.Rewriting    => (RewritingMaterial, RewritingHueShiftTurns),
                _ => throw new ArgumentOutOfRangeException(nameof(variant), variant, null),
            };
            return material == HudMaterial.Colour ? (1f, hueShiftTurns) : (0f, 0f);
        }

        public HudMaterial RecordingMaterial       { get; init; } = HudMaterial.Grey;
        public float  RecordingHueShiftTurns       { get; init; } = 0f;
        public float  RecordingConicSpanTurns      { get; init; } = 0.5f;
        public float  RecordingConicLeadFadeTurns  { get; init; } = 1f;
        public float  RecordingConicTailFadeTurns  { get; init; } = 1f;
        public float  RecordingConicFadeCurve      { get; init; } = 3.5f;
        public bool   RecordingArcMirror           { get; init; } = true;
        public float  RecordingArcPhaseTurns       { get; init; } = 0f;
        public double RecordingBlendSeconds        { get; init; } = 2;
    }

    public static Color GreyMaterialColor(float lightness)
        => ColorSpace.OklchToRgb(Math.Clamp(lightness, 0f, 1f), 0f, 0f);

}
