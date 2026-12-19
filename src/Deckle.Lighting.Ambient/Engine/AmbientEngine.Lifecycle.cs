using System.Diagnostics;
using Deckle.Diagnostics;
using Deckle.Diagnostics.Logging;
using Deckle.Lighting;
using Deckle.Vision;

namespace Deckle.Lighting.Ambient;

public sealed partial class AmbientEngine
{
    public async Task StartAsync(CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (IsRunning) return;

        string runId = WorkId.Next();
        _runId = runId;

        SetState(AmbientEngineState.Starting);
        DeckleAmbientSource.Log.PipelineStarting(runId);
        long startRequestedAt = Stopwatch.GetTimestamp();

        await EndPreviewScanAsync(AmbientPreviewScanEndReasons.EngineStarting).ConfigureAwait(false);

        if (_stopCleanupTask is not null)
        {
            await AwaitPipelineStepAsync(_stopCleanupTask, "previous_cleanup").ConfigureAwait(false);
            _stopCleanupTask = null;
        }

        await DisposeOwnedDepsAsync().ConfigureAwait(false);

        _pushLoopTask = null;
        _cts?.Dispose();
        _cts = null;

        var ambient = _host.Ambient;

        string validationReason = "exception";
        try
        {
            if (string.IsNullOrEmpty(ambient.HueBridgeIp)
             || string.IsNullOrEmpty(ambient.HueBridgeId)
             || string.IsNullOrEmpty(ambient.HueUsername)
             || string.IsNullOrEmpty(ambient.HueLastGroupId))
            {
                validationReason = "not_paired";
                throw new InvalidOperationException(
                    "Hue bridge not paired or no group selected — open Settings > Ambient Light and complete the Hue pair + group selection first.");
            }

            if (!HueBridgeClient.IsPrivateBridgeIp(ambient.HueBridgeIp))
            {
                validationReason = "bridge_ip_not_private";
                throw new InvalidOperationException(
                    $"Hue bridge IP '{ambient.HueBridgeIp}' is not on a private LAN range (RFC1918 or 169.254/16) — the bridge is a local device and any other address is rejected to avoid SSRF.");
            }
        }
        catch (Exception ex)
        {
            DeckleAmbientSource.Log.PipelineStartFailed(runId, validationReason, ExceptionTypeName.Of(ex), ex.Message);
            LastStartFailure = AmbientStartFailure.Other;
            SetState(AmbientEngineState.Error);
            SetState(AmbientEngineState.Off);
            throw;
        }

        lock (_lifecycleLock)
        {
            _startAbortReason = null;
            _abortRequested = false;
        }
        Interlocked.Exchange(ref _stopRequested, 0);

        try
        {
            _bridgeClient = await HuePairingService.Instance
                .GetAvailableBridgeAsync(ct)
                .ConfigureAwait(false);

            var (output, area) = await HueLightOutputFactory
                .CreateAsync(_bridgeClient, ambient.HueLastGroupId, ct)
                .ConfigureAwait(false);
            _output = output;

            _capture = new ScreenCaptureService(ChooseCaptureRateHz(runId));

            _capture.FrameArrived += OnFrameArrived;
            _capture.FrameWaitTimedOut += OnFrameWaitTimedOut;
            _capture.FrameProcessingFailed += OnFrameProcessingFailed;

            _capture.Stopped += OnCaptureStopped;

            _capture.FormatChanged += OnCaptureFormatChanged;

            StartFrameClock(startRequestedAt);
            _capture.Start(ambient.SelectedMonitorDeviceName);
            EnsureSampler(_capture);
            ThrowIfStartAbortRequested();

            await HueLightOutputFactory.ConnectAsync(_output, ct).ConfigureAwait(false);
            _requiresContinuousColorUpdates = _output.RequiresContinuousColorUpdates;
            ThrowIfStartAbortRequested();

            var multi = _output as IMultiLightOutput
                ?? throw new InvalidOperationException(
                    $"{_output.GetType().Name} cannot address single lights.");
            _multiLights = await multi.ListLightsAsync(ct).ConfigureAwait(false);
            ThrowIfStartAbortRequested();
            _multiLastPushed = new Dictionary<string, LightColor>(_multiLights.Count);
            _suggestedZones = LightPlacementResolver.SuggestZones(
                area, _multiLights.Select(l => l.Id).ToArray());

            _pushRateHz = AmbientPushCadence.ResolveRateHz(_output.PreferredColorUpdateRateHz);
            _pushIntervalMs = 1000 / _pushRateHz;

            {
                bool lightConfigDetailEnabled = OperationalLogAdmission.IsDetailEnabled(
                    OperationalLogActivity.Ambient,
                    DeckleAmbientSource.Log,
                    System.Diagnostics.Tracing.EventLevel.Verbose,
                    (System.Diagnostics.Tracing.EventKeywords)Deckle.Diagnostics.Keywords.Lifecycle);
                if (lightConfigDetailEnabled)
                {
                    var zoneAssignments = _host.Ambient.LightZones;
                    var lightBrightness = _host.Ambient.LightBrightness;
                    foreach (var light in _multiLights)
                    {
                        LightZone zone = LightZoneAssignment.Resolve(light.Id, zoneAssignments, _suggestedZones);
                        double bri = 1.0;
                        if (lightBrightness is not null && lightBrightness.TryGetValue(light.Id, out var b))
                            bri = Math.Clamp(b, 0.0, 1.0);
                        bool controlled = zone != LightZone.None && bri > 0.0;
                        DeckleAmbientSource.Log.PipelinePerLightConfig(
                            light.Id, light.Name, zone.ToString(), bri, controlled);
                    }
                }
            }

            _cts = new CancellationTokenSource();
            _startTimestamp = Stopwatch.GetTimestamp();
            _pushedCount = 0;
            _droppedCount = 0;
            ResetPushFailureEpisode();
            _heartbeatWindow.Stop();
            ResetHeartbeatCounters();
            _smoother.Clear();
            _blackLatch.Clear();
            _lastTickTimestamp = 0;
            _stopReason = "user";
            lock (_emittedLock) _emittedColors.Clear();

            AmbientCaptureGate.SetActive(true);

            _pushLoopTask = Task.Run(() => PushLoopAsync(_cts.Token), _cts.Token);

            CommitRunningOrThrow();
            SetState(AmbientEngineState.Running);
            DeckleAmbientSource.Log.PipelineStartDetail(
                runId,
                _capture!.IsRunning ? "running" : "stopped",
                _sampler!.GridCols,
                _sampler.GridRows);
            DeckleAmbientSource.Log.PipelineStarted(
                runId,
                _output!.GetType().Name,
                "multi",
                _multiLights.Count,
                _pushRateHz,
                _sampler.IsHdr ? "on" : "off",
                ElapsedMs(startRequestedAt, Stopwatch.GetTimestamp()),
                FirstFrameMs());
        }
        catch (Exception ex)
        {
            if (ex is OperationCanceledException && ct.IsCancellationRequested)
            {
                long elapsedMs = (Stopwatch.GetTimestamp() - startRequestedAt) * 1000 / Stopwatch.Frequency;
                DeckleAmbientSource.Log.PipelineStartCancelled(runId, elapsedMs);
            }
            else
            {
                DeckleAmbientSource.Log.PipelineStartFailed(
                    runId, _startAbortReason ?? AmbientStartFailures.LogReason(ex), ExceptionTypeName.Of(ex), ex.Message);
            }
            LastStartFailure = AmbientStartFailures.From(ex);

            CancelRunBestEffort();
            AmbientCaptureGate.SetActive(false);
            IsRunning = false;

            if (_pushLoopTask is not null)
            {
                await AwaitPipelineStepAsync(_pushLoopTask, "push_loop").ConfigureAwait(false);
                _pushLoopTask = null;
            }

            await DisposeOwnedDepsAsync().ConfigureAwait(false);
            AbandonOpenIncidents(runId);
            _cts?.Dispose();
            _cts = null;
            SetState(AmbientEngineState.Error);
            SetState(AmbientEngineState.Off);
            throw;
        }
    }

    private async Task<Exception?> DisposeOwnedDepsAsync()
    {
        Exception? firstFailure = null;
        if (_capture is not null)
        {
            DetachCaptureHandlers(_capture);
            try { _capture.Dispose(); }
            catch (Exception ex) { firstFailure ??= ReportReleaseFailure("capture", ex); }
            _capture = null;
        }
        if (_sampler is not null)
        {
            try { await _sampler.DisposeAsync().ConfigureAwait(false); }
            catch (Exception ex) { firstFailure ??= ReportReleaseFailure("sampler", ex); }
            _sampler = null;
        }
        if (_output is IAsyncDisposable adisp)
        {
            try { await adisp.DisposeAsync().ConfigureAwait(false); }
            catch (Exception ex) { firstFailure ??= ReportReleaseFailure("output", ex); }
        }
        else if (_output is IDisposable disp)
        {
            try { disp.Dispose(); }
            catch (Exception ex) { firstFailure ??= ReportReleaseFailure("output", ex); }
        }
        _output = null;
        _bridgeClient = null;
        _multiLights = null;
        _multiLastPushed = null;
        _suggestedZones = null;
        _requiresContinuousColorUpdates = false;

        return firstFailure;
    }

    private void DetachCaptureHandlers(ScreenCaptureService capture)
    {
        capture.FrameArrived -= OnFrameArrived;
        capture.FrameWaitTimedOut -= OnFrameWaitTimedOut;
        capture.FrameProcessingFailed -= OnFrameProcessingFailed;
        capture.Stopped -= OnCaptureStopped;
        capture.FormatChanged -= OnCaptureFormatChanged;
    }

    private static Exception ReportReleaseFailure(string component, Exception ex)
    {
        DeckleAmbientSource.Log.ResourceReleaseFailed(component, ExceptionTypeName.Of(ex), ex.Message);
        return ex;
    }

    private static async Task AwaitPipelineStepAsync(Task task, string step)
    {
        try
        {
            await task.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            DeckleAmbientSource.Log.PipelineStepFailedDetail(step, ExceptionTypeName.Of(ex), ex.Message);
        }
    }

    private void CancelRunBestEffort()
    {
        try
        {
            _cts?.Cancel();
        }
        catch (Exception ex)
        {
            DeckleAmbientSource.Log.PipelineStepFailedDetail("cancel", ExceptionTypeName.Of(ex), ex.Message);
        }
    }

    public void Stop()
    {
        if (!IsRunning) return;
        if (Interlocked.Exchange(ref _stopRequested, 1) == 1) return;

        string runId = _runId;
        string stopReason = _stopReason;

        SetState(AmbientEngineState.Stopping);
        DeckleAmbientSource.Log.PipelineStopping(runId, stopReason);

        CancelRunBestEffort();
        IsRunning = false;

        if (_capture is not null)
        {
            DetachCaptureHandlers(_capture);
        }

        // Release the DXGI duplication before another ScreenCaptureService calls DuplicateOutput1 on the same monitor.
        var pushTask = _pushLoopTask;
        _stopCleanupTask = Task.Run(async () =>
        {
            Exception? failure = null;
            try
            {
                if (pushTask is not null)
                    await AwaitPipelineStepAsync(pushTask, "push_loop").ConfigureAwait(false);
                failure = await DisposeOwnedDepsAsync().ConfigureAwait(false);
                AbandonOpenIncidents(runId);
            }
            catch (Exception ex)
            {
                failure ??= ex;
            }
            finally
            {
                double durationS = (Stopwatch.GetTimestamp() - _startTimestamp) / (double)Stopwatch.Frequency;
                AmbientCaptureGate.SetActive(false);
                DeckleAmbientSource.Log.PipelineStopped(
                    runId,
                    stopReason,
                    failure is null ? "completed" : "failed",
                    durationS,
                    _pushedCount,
                    _droppedCount,
                    ExceptionTypeName.Of(failure, "none"),
                    failure?.Message ?? "none");
                SetState(AmbientEngineState.Off);
            }
        });
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        _disposed = true;

        Stop();

        if (_stopCleanupTask is not null)
        {
            await AwaitPipelineStepAsync(_stopCleanupTask, "previous_cleanup").ConfigureAwait(false);
            _stopCleanupTask = null;
        }

        _pushLoopTask = null;
        await DisposeOwnedDepsAsync().ConfigureAwait(false);

        _cts?.Dispose();
        _cts = null;
        _multiLastPushed = null;
        _multiLights = null;
        if (ReferenceEquals(Current, this))
        {
            Current = null;
        }
    }
}
