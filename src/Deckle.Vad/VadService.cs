using System;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Deckle.Core;
using Deckle.Diagnostics;

namespace Deckle.Vad;

public sealed class VadService : IDisposable
{
    private readonly Func<string> _resolveModelsDirectory;
    private readonly Func<string, Task<ProvisioningResult>> _provisionModel;

    private SileroVad? _vad;
    private string? _verifiedModelPath;
    private bool _downloadKicked;
    private Task? _downloadTask;
    private bool _loadFailed;

    private readonly object _incidentLock = new();
    private string? _incidentReason;

    public VadService(Func<string> resolveModelsDirectory)
        : this(resolveModelsDirectory, ProvisionFromTheNetworkAsync)
    {
    }

    internal VadService(
        Func<string> resolveModelsDirectory,
        Func<string, Task<ProvisioningResult>> provisionModel)
    {
        _resolveModelsDirectory = resolveModelsDirectory;
        _provisionModel = provisionModel;
    }

    internal Task DownloadEnded => _downloadTask ?? Task.CompletedTask;

    private static Task<ProvisioningResult> ProvisionFromTheNetworkAsync(string modelDirectory)
        => SileroVadModel.ProvisionAsync(modelDirectory, progress: null, CancellationToken.None);

    public SileroVad? EnsureReady()
    {
        if (_vad is not null) return _vad;
        if (_loadFailed) return null;

        string modelPath = ResolveModelPath();
        bool modelPresent = File.Exists(modelPath);

        if (modelPresent)
        {
            var sw = Stopwatch.StartNew();
            if (FileMatchesExpectedSha(modelPath, out Exception? readError))
            {
                try
                {
                    _vad = new SileroVad(modelPath);
                    _verifiedModelPath = modelPath;
                    sw.Stop();
                    DeckleVadSource.Log.SpeechTrimVadLoaded();
                    DeckleVadSource.Log.SpeechTrimVadLoadedDetail(modelPath);
                    DeckleVadSource.Log.SpeechTrimVadLoadComplete(sw.ElapsedMilliseconds);
                    CloseIncident();
                    return _vad;
                }
                catch (Exception ex)
                {
                    _loadFailed = true;
                    OpenIncident("load_failed", modelPath, ExceptionTypeName.Of(ex), ex.Message, inTray: true);
                    TryDeleteModel(modelPath);
                    return null;
                }
            }

            if (readError is null)
                OpenIncident("checksum_mismatch", modelPath, "", "", inTray: false);
            else
                OpenIncident("checksum_read_failed", modelPath, ExceptionTypeName.Of(readError), readError.Message, inTray: false);
            TryDeleteModel(modelPath);
        }

        if (!_downloadKicked)
        {
            if (!modelPresent)
                OpenIncident("model_missing", modelPath, "", "", inTray: false);
            _downloadKicked = true;
            _downloadTask = DownloadModelAsync(modelPath);
        }
        return null;
    }

    public SileroVad? CreateInstance()
    {
        if (EnsureReady() is null || _verifiedModelPath is not { } modelPath) return null;
        try
        {
            return new SileroVad(modelPath);
        }
        catch (Exception ex)
        {
            OpenIncident("load_failed", modelPath, ExceptionTypeName.Of(ex), ex.Message, inTray: true);
            return null;
        }
    }

    public void ReportTrimFailure(int utteranceIndex, Exception ex)
    {
        DeckleVadSource.Log.SpeechTrimFailed(utteranceIndex, ExceptionTypeName.Of(ex), ex.Message);
        OpenIncident("trim_failed", ResolveModelPath(), ExceptionTypeName.Of(ex), ex.Message, inTray: true);
    }

    public void ReportTrimSucceeded() => CloseIncident();

    private string ResolveModelPath()
        => Path.Combine(_resolveModelsDirectory(), SileroVadModel.FileName);

    private async Task DownloadModelAsync(string modelPath)
    {
        DeckleVadSource.Log.SpeechTrimVadDownloadStart();
        DeckleVadSource.Log.SpeechTrimVadDownloadStartDetail(SileroVadModel.Url);

        (string ExType, string Message)? failure = await TryDownloadOnceAsync(modelPath)
            .ConfigureAwait(false);
        if (failure is null)
        {
            DeckleVadSource.Log.SpeechTrimVadDownloadComplete();
            DeckleVadSource.Log.SpeechTrimVadDownloadCompleteDetail(modelPath);
            CloseIncident();
            return;
        }

        OpenIncident("download_failed", modelPath, failure.Value.ExType, failure.Value.Message, inTray: true);
    }

    private async Task<(string ExType, string Message)?> TryDownloadOnceAsync(string modelPath)
    {
        try
        {
            ProvisioningResult result = await _provisionModel(Path.GetDirectoryName(modelPath)!)
                .ConfigureAwait(false);
            return result.Success ? null : ("", result.ErrorMessage ?? "");
        }
        catch (Exception ex)
        {
            return (ExceptionTypeName.Of(ex), ex.Message);
        }
    }

    private void OpenIncident(
        string reason, string modelPath, string exType, string exMessage, bool inTray)
    {
        lock (_incidentLock)
        {
            if (_incidentReason == reason) return;
            _incidentReason = reason;
        }
        DeckleVadSource.Log.SpeechTrimUnavailable(reason, exType, exMessage);
        DeckleVadSource.Log.SpeechTrimUnavailableDetail(reason, modelPath);
        if (inTray) UserIncidentRegistry.Instance.Open(UserIncidents.VadModel, reason);
    }

    private void CloseIncident()
    {
        string? previous;
        lock (_incidentLock)
        {
            previous = _incidentReason;
            _incidentReason = null;
        }
        if (previous is null) return;
        DeckleVadSource.Log.SpeechTrimRecovered(previous);
        UserIncidentRegistry.Instance.Close(UserIncidents.VadModel);
    }

    private static void TryDeleteModel(string modelPath)
    {
        try { File.Delete(modelPath); }
        catch (Exception ex)
        {
            DeckleVadSource.Log.SpeechTrimVadFileDeleteFailed(modelPath, ExceptionTypeName.Of(ex), ex.Message);
        }
    }

    private static bool FileMatchesExpectedSha(string modelPath, out Exception? readError)
    {
        readError = null;
        try
        {
            using FileStream stream = File.OpenRead(modelPath);
            byte[] hash = SHA256.HashData(stream);
            return string.Equals(
                Convert.ToHexString(hash), SileroVadModel.Sha256, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex)
        {
            readError = ex;
            return false;
        }
    }

    public void Dispose()
    {
        _vad?.Dispose();
        _vad = null;
    }
}
