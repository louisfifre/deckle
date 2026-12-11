using Deckle.Lighting.Ambient;

namespace Deckle.App;

internal sealed class AppAmbientEngineHost : IAmbientEngineHost
{
    public AmbientSettings Ambient => AmbientSettingsService.Instance.Current;
}
