using System.IO;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Deckle.Catalog;
using Deckle.Core;
using Deckle.Localization;

namespace Deckle.Settings;

internal static class AudioCorpusConsentDialog
{
    public static Task<bool> ShowAsync(XamlRoot root)
    {

        return ConsentService.RequestAsync(root, new ConsentRequest(
            Title:  Loc.Get("AudioCorpusConsent_Title"),
            Intro:  Loc.Get("AudioCorpusConsent_Body_Intro"),
            What:   Loc.Get("AudioCorpusConsent_Body_What"),
            Where:  Path.Combine(CorpusPaths.GetDirectoryPath(), "<profile>", "audio"),
            Remind: Loc.Get("AudioCorpusConsent_Body_Remind")));
    }
}
