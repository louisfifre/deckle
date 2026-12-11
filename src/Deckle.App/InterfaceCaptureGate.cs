using Deckle.Settings;

namespace Deckle.App;

internal sealed class InterfaceCaptureGate
{
    private readonly Func<bool> _developerModeOn;
    private readonly Func<Task<InterfaceCaptureOutcome>> _run;
    private readonly Action _openSettings;
    private readonly Action<string> _openFolder;
    private bool _running;

    public InterfaceCaptureGate(
        Func<bool> developerModeOn,
        Func<Task<InterfaceCaptureOutcome>> run,
        Action openSettings,
        Action<string> openFolder)
    {
        _developerModeOn = developerModeOn;
        _run = run;
        _openSettings = openSettings;
        _openFolder = openFolder;
    }

    public async Task<InterfaceCaptureOutcome?> FromSettingsAsync()
    {
        if (!_developerModeOn() || _running) return null;
        return await RunAsync();
    }

    public async Task FromTrayAsync()
    {
        if (!_developerModeOn() || _running) return;
        _openSettings();
        InterfaceCaptureOutcome outcome = await RunAsync();
        if (outcome.Captured > 0) _openFolder(outcome.Folder);
    }

    private async Task<InterfaceCaptureOutcome> RunAsync()
    {
        _running = true;
        try
        {
            return await _run();
        }
        finally
        {
            _running = false;
        }
    }
}
