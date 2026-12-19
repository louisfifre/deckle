using System;
using System.Collections.Generic;
using System.IO;
using Deckle.Diagnostics;

namespace Deckle.Diagnostics.Telemetry;

public static class TelemetryListenerBootstrap
{
    private static DispatchEventListener? _dispatch;
    private static readonly List<ILogSink> _sinks = new();
    private static bool _configured;

    private static Func<TelemetrySettings>? _settingsReader;

    public static void Configure(
        DispatchEventListener dispatch,
        string telemetryDirectory,
        bool validationSubdirectory = true)
    {
        if (dispatch is null) throw new ArgumentNullException(nameof(dispatch));
        if (_configured) return;
        _configured = true;
        _dispatch = dispatch;

        string rootDirectory = validationSubdirectory
            ? Path.Combine(telemetryDirectory, "validation")
            : telemetryDirectory;

        Directory.CreateDirectory(rootDirectory);

        string corpusRoot = Path.Combine(rootDirectory, "corpus");

        Register(new RoutedJsonlSink(
            pathResolver: e =>
            {
                string bucket = e.Payload.TryGetValue("bucket", out var b) ? b?.ToString() ?? "" : "";
                string tier   = e.Payload.TryGetValue("tier",   out var t) ? t?.ToString() ?? "" : "";
                if (string.IsNullOrEmpty(bucket) || string.IsNullOrEmpty(tier)) return "";
                return Path.Combine(corpusRoot, bucket, tier, "corpus.jsonl");
            },
            kindLabel: "corpus_asr",
            predicate: e => e.Kind == ObservationKind.Dataset
                         && e.EventName == "CorpusAsrRecorded"
                         && ReadGate(s => s.CorpusEnabled)));

        Register(new RoutedJsonlSink(
            pathResolver: e =>
            {
                string bucket = e.Payload.TryGetValue("bucket", out var b) ? b?.ToString() ?? "" : "";
                if (string.IsNullOrEmpty(bucket)) return "";
                return Path.Combine(corpusRoot, bucket, "corpus.jsonl");
            },
            kindLabel: "corpus_rewrite",
            predicate: e => e.Kind == ObservationKind.Dataset
                         && e.EventName == "CorpusRewriteRecorded"
                         && ReadGate(s => s.CorpusEnabled)));
    }

    private static void Register(ILogSink sink)
    {
        _sinks.Add(sink);
        _dispatch!.AddSink(sink);
    }

    public static void ConfigureGates(Func<TelemetrySettings> settingsReader)
    {
        if (settingsReader is null) throw new ArgumentNullException(nameof(settingsReader));
        _settingsReader = settingsReader;
    }

    private static bool ReadGate(Func<TelemetrySettings, bool> gate)
    {
        var reader = _settingsReader;
        if (reader is null) return false;

        return gate(reader());
    }

    public static void ShutDown()
    {
        var dispatch = _dispatch;
        if (dispatch is not null)
            foreach (var sink in _sinks) dispatch.RemoveSink(sink);

        foreach (var sink in _sinks)
        {
            if (sink is not IDisposable disposable) continue;
            try { disposable.Dispose(); }
            catch (Exception ex)
            {
                DeckleDiagnosticsSource.Log.FlushFailed(
                    sink.GetType().Name, ExceptionTypeName.Of(ex), ex.Message);
            }
        }
        _sinks.Clear();
        _dispatch = null;
        _configured = false;
        _settingsReader = null;
    }
}
