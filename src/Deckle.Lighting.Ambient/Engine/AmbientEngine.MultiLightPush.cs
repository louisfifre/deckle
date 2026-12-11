using System.Diagnostics;
using Deckle.Lighting;
using Deckle.Vision;

namespace Deckle.Lighting.Ambient;

public sealed partial class AmbientEngine
{
    private async Task MultiLightTickAsync(
        SampledFrame sample,
        CancellationToken ct,
        bool pushDetailEnabled,
        bool heartbeatDetailEnabled)
    {
        if (_multiLights is null || _multiLights.Count == 0 || _multiLastPushed is null)
            return;

        var zoneAssignments = _host.Ambient.LightZones;
        var lightBrightness = _host.Ambient.LightBrightness;

        int bandRows = AmbientZoneSampler.ResolveBandCells(_borderMode, _borderDepth, _borderCells, sample.Rows);
        int bandCols = AmbientZoneSampler.ResolveBandCells(_borderMode, _borderDepth, _borderCells, sample.Cols);

        var topLinear    = AmbientZoneSampler.SampleZone(sample, LightZone.Top,    bandRows);
        var bottomLinear = AmbientZoneSampler.SampleZone(sample, LightZone.Bottom, bandRows);
        var leftLinear   = AmbientZoneSampler.SampleZone(sample, LightZone.Left,   bandCols);
        var rightLinear  = AmbientZoneSampler.SampleZone(sample, LightZone.Right,  bandCols);

        var toPush = new Dictionary<string, LightColor>(_multiLights.Count);
        int droppedThisTick = 0;
        int unmappedThisTick = 0;

        foreach (var light in _multiLights)
        {
            LightZone zone = LightZoneAssignment.Resolve(light.Id, zoneAssignments, _suggestedZones);

            if (zone == LightZone.None)
            {
                _smoother.Reset(light.Id);
                _blackLatch.Reset(light.Id);
                _multiLastPushed.Remove(light.Id);
                unmappedThisTick++;
                continue;
            }

            (float R, float G, float B) zoneLinear = zone switch
            {
                LightZone.Top    => topLinear,
                LightZone.Bottom => bottomLinear,
                LightZone.Left   => leftLinear,
                LightZone.Right  => rightLinear,
                _                => (0f, 0f, 0f),
            };

            double bri = 1.0;
            if (lightBrightness is not null && lightBrightness.TryGetValue(light.Id, out var b))
                bri = Math.Clamp(b, 0.0, 1.0);
            bool lightExplicitlyOff = bri <= 0.0;
            SrgbColor scaled = SrgbColor.FromLinear(zoneLinear).Scale((float)bri);

            bool zoneIsBlack = AmbientColorPipeline.IsBlackSource(zoneLinear);
            SrgbColor target = lightExplicitlyOff
                ? SrgbColor.Black
                : TuneColor(scaled, zoneIsBlack);

            target = SmoothColor(light.Id, target);

            if (_minBrightnessEnabled && !lightExplicitlyOff)
                target = AmbientColorPipeline.ApplyMinBrightness(target, _minBrightness);

            LightColor targetColor = _blackLatch.Quantize(light.Id, target);

            PublishMultiEmitted(light.Id, targetColor);

            LightColor? prev = _multiLastPushed.TryGetValue(light.Id, out var last) ? last : null;
            var decision = AmbientPushGate.Decide(
                targetColor,
                prev,
                _requiresContinuousColorUpdates);

            if (decision == AmbientPushDecision.Drop)
            {
                droppedThisTick++;
                continue;
            }

            toPush[light.Id] = decision == AmbientPushDecision.HoldPrevious
                ? prev!.Value
                : targetColor;
        }

        if (heartbeatDetailEnabled) _hbUnmappedLights += unmappedThisTick;

        EmittedColorsChanged?.Invoke();

        if (toPush.Count == 0)
        {
            _droppedCount++;
            if (heartbeatDetailEnabled) _hbDropped++;
            return;
        }

        try
        {
            var multi = (IMultiLightOutput)_output!;
            bool measurePush = pushDetailEnabled || heartbeatDetailEnabled;
            long pushStart = measurePush ? Stopwatch.GetTimestamp() : 0;
            await multi.SetLightColorsAsync(toPush, ct).ConfigureAwait(false);
            OnPushSucceeded();
            double pushMs = measurePush
                ? (Stopwatch.GetTimestamp() - pushStart) * 1000.0 / Stopwatch.Frequency
                : 0;
            if (heartbeatDetailEnabled)
                (_hbPushDurationsMs ??= new List<double>(128)).Add(pushMs);

            foreach (var (id, pushedColor) in toPush)
                _multiLastPushed[id] = pushedColor;
            _pushedCount++;
            if (heartbeatDetailEnabled) _hbPushed++;
            if (pushDetailEnabled)
            {
                DeckleAmbientSource.Log.PushMulti(
                    toPush.Count, _multiLights.Count, FormatPushedColors(toPush), pushMs);
            }
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            OnPushFailed(ex);
        }
    }
}
