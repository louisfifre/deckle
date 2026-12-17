using System.Diagnostics;
using System.Diagnostics.Tracing;
using System.Net;
using Deckle.Diagnostics;
using Deckle.Lighting;
using Deckle.Vision;

namespace Deckle.Lighting.Ambient;

public sealed partial class AmbientEngine
{
    private async Task PushLoopAsync(CancellationToken ct)
    {
        try
        {
            long intervalTicks = Math.Max(1, Stopwatch.Frequency / _pushRateHz);
            long nextDeadline = Stopwatch.GetTimestamp();

            while (!ct.IsCancellationRequested)
            {
                long tickStartedAt = Stopwatch.GetTimestamp();

                var ambient = _host.Ambient;
                _sampler!.SetExposureEv(ambient.ExposureEv);
                _saturationBoost       = ambient.SaturationBoost;
                _brightnessCurveX1     = ambient.BrightnessCurveX1;
                _brightnessCurveY1     = ambient.BrightnessCurveY1;
                _brightnessCurveX2     = ambient.BrightnessCurveX2;
                _brightnessCurveY2     = ambient.BrightnessCurveY2;
                _minBrightnessEnabled  = ambient.MinBrightnessEnabled;
                _minBrightness         = ambient.MinBrightness;
                _changeThreshold       = ambient.ChangeThreshold;
                _smoothingAlpha        = ambient.SmoothingAlpha;
                _borderMode            = ambient.BorderMode;
                _borderDepth           = ambient.BorderDepth;
                _borderCells           = ambient.BorderCells;

                var sample = _sampler!.LatestSample;
                if (sample is null)
                {
                    await Task.Delay(_pushIntervalMs, ct).ConfigureAwait(false);
                    nextDeadline = Stopwatch.GetTimestamp();
                    continue;
                }

                bool pushDetailEnabled = !_requiresContinuousColorUpdates
                    && OperationalLogAdmission.IsDetailEnabled(
                        OperationalLogActivity.Ambient,
                        DeckleAmbientSource.Log,
                        EventLevel.Verbose,
                        (EventKeywords)Keywords.Push);
                bool heartbeatDetailEnabled = OperationalLogAdmission.IsSummaryEnabled(
                    OperationalLogActivity.Ambient,
                    DeckleAmbientSource.Log,
                    EventLevel.Verbose,
                    (EventKeywords)Keywords.Heartbeat);

                if (heartbeatDetailEnabled)
                {
                    if (_heartbeatWindow.StartIfNeeded(Stopwatch.GetTimestamp()))
                        ResetHeartbeatCounters();
                }
                else
                {
                    _heartbeatWindow.Stop();
                    if (HasHeartbeatObservations())
                        ResetHeartbeatCounters();
                }

                long tickTimestamp = Stopwatch.GetTimestamp();
                _tickDtSeconds = _lastTickTimestamp != 0
                    ? (tickTimestamp - _lastTickTimestamp) / (double)Stopwatch.Frequency
                    : 1.0 / _pushRateHz;
                _lastTickTimestamp = tickTimestamp;

                await MultiLightTickAsync(
                    sample, ct, pushDetailEnabled, heartbeatDetailEnabled)
                    .ConfigureAwait(false);

                if (heartbeatDetailEnabled)
                {
                    _hbTicks++;
                    MaybeEmitHeartbeat();
                }

                int pushDelayMs = GetPushDelayMs();
                if (pushDelayMs != _pushIntervalMs)
                {
                    await Task.Delay(pushDelayMs, ct).ConfigureAwait(false);
                    nextDeadline = Stopwatch.GetTimestamp();
                    continue;
                }

                nextDeadline = AmbientPushCadence.AdvanceDeadline(
                    nextDeadline,
                    tickStartedAt,
                    Stopwatch.GetTimestamp(),
                    intervalTicks,
                    out long skippedSlots);
                if (heartbeatDetailEnabled)
                    _hbSkippedSlots += skippedSlots;

                long remainingTicks = nextDeadline - Stopwatch.GetTimestamp();
                if (remainingTicks > 0)
                {
                    await Task.Delay(
                        TimeSpan.FromSeconds((double)remainingTicks / Stopwatch.Frequency),
                        ct).ConfigureAwait(false);
                }
            }
        }
        catch (OperationCanceledException)
        {
            string reason = _stopReason switch
            {
                "user"                    => CancellationReasons.User,
                "capture_lost"            => CancellationReasons.Upstream,
                "push_rejected"           => CancellationReasons.Upstream,
                "frame_processing_failed" => CancellationReasons.Upstream,
                _                         => CancellationReasons.User,
            };
            long ageMs = _startTimestamp != 0
                ? (Stopwatch.GetTimestamp() - _startTimestamp) * 1000 / Stopwatch.Frequency
                : -1;
            DeckleCancellationSource.Log.OperationCancelled(
                CancelledOperations.AmbientPipeline, reason, (int)ageMs);
        }
        catch (Exception ex)
        {
            DeckleAmbientSource.Log.PushLoopCrashed(ExceptionTypeName.Of(ex), ex.Message);

            AbortStartOrStop("push_loop_crashed", static () => { });
        }
    }

    private SrgbColor TuneColor(SrgbColor color, bool isBlack)
        => AmbientColorPipeline.ApplyTuning(
            color,
            isBlack,
            _saturationBoost,
            _brightnessCurveX1,
            _brightnessCurveY1,
            _brightnessCurveX2,
            _brightnessCurveY2,
            _minBrightnessEnabled,
            _minBrightness);

    private SrgbColor SmoothColor(string key, SrgbColor tuned)
        => _smoother.Smooth(key, tuned, _smoothingAlpha, _tickDtSeconds, _changeThreshold);

    private void PublishMultiEmitted(string lightId, LightColor color)
    {
        lock (_emittedLock)
        {
            _emittedColors[lightId] = color;
        }
    }


}
