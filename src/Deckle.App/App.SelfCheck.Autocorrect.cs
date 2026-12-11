using Deckle.Autocorrect;

namespace Deckle.App;

public partial class App
{
    private static void SeedAutocorrectOn() =>
        AutocorrectSettingsService.Instance.SetEnabled(true);
}
