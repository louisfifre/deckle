using System;
using System.Collections.Generic;
using System.Diagnostics.Tracing;
using Deckle.Diagnostics;
using Deckle.Diagnostics.Logging;
using Deckle.Diagnostics.Telemetry;
using Deckle.Hosting;

namespace Deckle.App;

internal static class AppDiagnosticsBootstrap
{
    private static LogWindowSink? _logWindowSink;
    private static bool _hudAttached;

    private static readonly HashSet<string> _crashCompanions = new()
    {
        nameof(DeckleAppSource.CrashAppDomainDetail),
        nameof(DeckleAppSource.CrashStackTrace),
    };

    public static void InitializeLocalSinks(string diagnosticsDirectory)
        => DiagnosticsHost.InitializeLocalSinks(diagnosticsDirectory, _crashCompanions);

    public static void InitializeOperationalSinks(string diagnosticsDirectory)
    {
        if (_logWindowSink is not null) return;

        var dispatch = DiagnosticsHost.Dispatch;
        dispatch.AddSink(
            new ApplicationLogSink(
                diagnosticsDirectory,
                maxArchives: static () => TraceRetentionPolicy.MaxArchives(
                    Settings.SettingsService.Instance.Current.Developer.DeveloperMode)),
            replayBoot: true);

        _logWindowSink = new LogWindowSink();
        dispatch.AddSink(_logWindowSink, replayBoot: true);
    }

    public static void InitializeTelemetry(string telemetryDirectory)
    {
        TelemetryListenerBootstrap.Configure(
            DiagnosticsHost.Dispatch,
            telemetryDirectory,
            validationSubdirectory: false);
    }

    public static void CompleteBoot() => DiagnosticsHost.CompleteBoot();

    public static void AttachHudFeedbackSink(IHudFeedbackSink sink)
    {
        if (_hudAttached) return;
        _hudAttached = true;
        DiagnosticsHost.Dispatch.AddSink(new HudFeedbackSink(sink));
    }

    public static void AttachLogWindowSink(ILogWindowSink sink)
    {
        _logWindowSink?.AttachSink(sink);
    }

    public static void DetachLogWindowSink(ILogWindowSink sink)
    {
        _logWindowSink?.DetachSink(sink);
    }

    public static void ClearLogWindowHistory()
    {
        _logWindowSink?.ClearBuffer();
    }

    public static bool Flush(TimeSpan timeout) => DiagnosticsHost.Flush(timeout);
}