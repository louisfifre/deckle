using Deckle.App;
using Deckle.Diagnostics;
using Deckle.Lighting.Ambient;

namespace Deckle.App;

public partial class App
{
    private readonly SemaphoreSlim _ambientLock = new(1, 1);

    private AmbientStartSettings? _ambientStartedWith;

    private void OnAmbientSettingsChanged()
        => _ = ApplyAmbientSettingsAsync();

    private async Task ApplyAmbientSettingsAsync()
    {
        if (_ambientEngine is null) return;

        await _ambientLock.WaitAsync().ConfigureAwait(false);
        try
        {
            var settings = AmbientSettingsService.Instance.Current;
            var startSettings = AmbientStartSettings.From(settings);

            if (settings.Enabled && _ambientEngine.IsRunning
                && _ambientStartedWith is { } startedWith)
            {
                string changed = startedWith.ChangedSettings(startSettings);
                if (changed.Length == 0) return;

                DeckleAmbientSource.Log.PipelineRestartDetail(changed);
                _ambientEngine.Stop();
                await StartAmbientEngineAsync(startSettings).ConfigureAwait(false);
            }
            else if (settings.Enabled && !_ambientEngine.IsRunning)
            {
                await StartAmbientEngineAsync(startSettings).ConfigureAwait(false);
            }
            else if (!settings.Enabled && _ambientEngine.IsRunning)
            {
                _ambientEngine.Stop();
                _ambientStartedWith = null;
            }
        }
        finally
        {
            _ambientLock.Release();
        }
    }

    private async Task StartAmbientEngineAsync(AmbientStartSettings startSettings)
    {
        _ambientStartedWith = startSettings;
        try
        {
            await _ambientEngine!.StartAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            DeckleAppSource.Log.AmbientStartFailed(ExceptionTypeName.Of(ex), ex.Message);
            _ambientStartedWith = null;
        }
    }
}
