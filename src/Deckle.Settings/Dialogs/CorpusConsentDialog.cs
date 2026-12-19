using System.IO;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Deckle.Catalog;
using Deckle.Core;
using Deckle.Localization;

namespace Deckle.Settings;

internal static class CorpusConsentDialog
{
    public static Task<bool> ShowAsync(XamlRoot root)
    {

        return ConsentService.RequestAsync(root, new ConsentRequest(
            Title:  Loc.Get("CorpusConsent_Title"),
            Intro:  Loc.Get("CorpusConsent_Body_Intro"),
            What:   Loc.Get("CorpusConsent_Body_What"),
            Where:  Path.Combine(AppPaths.TelemetryDirectory, "corpus"),
            Remind: Loc.Get("CorpusConsent_Body_Remind")));
    }
}
