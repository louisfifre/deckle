using System;
using System.Threading.Tasks;
using Deckle.Autocorrect;
using Deckle.Diagnostics;

namespace Deckle.App;

public partial class App
{
    private readonly object _autocorrectLifecycleLock = new();
    private AutocorrectRuntime? _autocorrectRuntime;
    private bool _autocorrectInitializing;
    private bool _autocorrectSubscribed;
    private bool _autocorrectShuttingDown;

    private sealed class AutocorrectRuntime : IDisposable
    {
        private bool _disposed;

        public AutocorrectRuntime(
            AutocorrectEngine engine,
            PersonalDictionary dictionary,
            string lexiconKey)
        {
            Engine = engine;
            Dictionary = dictionary;
            LexiconKey = lexiconKey;
        }

        public AutocorrectEngine Engine { get; }
        public PersonalDictionary Dictionary { get; }

        public string LexiconKey { get; }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            try { Engine.Dispose(); }
            finally { Dictionary.Dispose(); }
        }
    }

    private void InitializeAutocorrect()
    {
        lock (_autocorrectLifecycleLock)
        {
            if (_autocorrectSubscribed || _autocorrectShuttingDown) return;
            AutocorrectSettingsService.Instance.Changed += ReconcileAutocorrect;
            _autocorrectSubscribed = true;
        }

        ReconcileAutocorrect();
    }

    private void ReconcileAutocorrect()
    {
        bool beginInitialization = false;

        lock (_autocorrectLifecycleLock)
        {
            if (_autocorrectShuttingDown) return;

            if (!AutocorrectSettingsService.Instance.Current.Enabled)
            {
                AutocorrectRuntime? runtime = _autocorrectRuntime;
                _autocorrectRuntime = null;
                runtime?.Dispose();
                return;
            }

            AutocorrectRuntime? stale = _autocorrectRuntime;
            if (stale is not null
                && stale.LexiconKey != DomainActivation.EffectiveLexiconKey(
                    AutocorrectSettingsService.Instance.Current, SystemLanguages.Current))
            {
                _autocorrectRuntime = null;
                stale.Dispose();
            }

            if (_autocorrectRuntime is null && !_autocorrectInitializing)
            {
                _autocorrectInitializing = true;
                beginInitialization = true;
            }
        }

        if (beginInitialization)
            _ = BuildAndActivateAutocorrectAsync();
    }

    private async Task BuildAndActivateAutocorrectAsync()
    {
        AutocorrectRuntime? runtime = null;
        try
        {
            runtime = await BuildAutocorrectRuntimeAsync().ConfigureAwait(false);
            bool retained = false;

            lock (_autocorrectLifecycleLock)
            {
                _autocorrectInitializing = false;

                if (!_autocorrectShuttingDown
                    && AutocorrectSettingsService.Instance.Current.Enabled
                    && runtime is not null
                    && runtime.Engine.Start())
                {
                    DeckleAutocorrectSource.Log.EngineReady();
                    runtime.Engine.CorrectionApplied += OnParagraphCorrectionApplied;
                    _autocorrectRuntime = runtime;
                    retained = true;
                }
                else
                {
                    runtime?.Dispose();
                }
            }

            if (retained)
            {
                ReconcileAutocorrect();
            }
        }
        catch (Exception ex)
        {
            DeckleAppSource.Log.AutocorrectFailed("activate", ExceptionTypeName.Of(ex), ex.Message);
            try { runtime?.Dispose(); }
            catch (Exception cleanupEx)
            {
                DeckleAppSource.Log.CleanupFailed(
                    "autocorrect_runtime", ExceptionTypeName.Of(cleanupEx), cleanupEx.Message);
            }
            finally
            {
                lock (_autocorrectLifecycleLock)
                    _autocorrectInitializing = false;
            }
        }
    }

    private void ShutdownAutocorrect()
    {
        lock (_autocorrectLifecycleLock)
        {
            if (_autocorrectShuttingDown) return;
            _autocorrectShuttingDown = true;

            if (_autocorrectSubscribed)
            {
                AutocorrectSettingsService.Instance.Changed -= ReconcileAutocorrect;
                _autocorrectSubscribed = false;
            }

            AutocorrectRuntime? runtime = _autocorrectRuntime;
            _autocorrectRuntime = null;
            runtime?.Dispose();
        }
    }
}
