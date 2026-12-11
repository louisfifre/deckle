using Deckle.Input.PrecisionScroll;

namespace Deckle.App;

public partial class App
{
    private PrecisionScrollRuntime? _precisionScrollRuntime;

    private bool _precisionScrollComposed;

    private void InitializePrecisionScroll()
    {
        _precisionScrollComposed = true;
        if (_keyboardMouseHost is null) return;

        _precisionScrollRuntime = new PrecisionScrollRuntime(
            _keyboardMouseHost,
            reason => DeckleAppSource.Log.InputConsumerUnavailable("precision-scroll", reason));
        PrecisionScrollSettingsService.Instance.Changed += ReconcilePrecisionScroll;
        ReconcilePrecisionScroll();
    }

    private void ReconcilePrecisionScroll()
    {
        PrecisionScrollSettings settings = PrecisionScrollSettingsService.Instance.Current;
        _precisionScrollRuntime?.Apply(settings.Enabled, settings.Tuning);
    }

    private void ShutdownPrecisionScroll()
    {
        if (!_precisionScrollComposed) return;

        PrecisionScrollSettingsService.Instance.Changed -= ReconcilePrecisionScroll;
        _precisionScrollRuntime?.Dispose();
        _precisionScrollRuntime = null;
        PrecisionScrollSettingsService.Instance.Flush();
    }
}
