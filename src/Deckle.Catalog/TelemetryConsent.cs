using System;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;

namespace Deckle.Catalog;

public static class TelemetryConsent
{
    public static Func<XamlRoot, Task<bool>>? ApplicationLog { get; set; }
    public static Func<XamlRoot, Task<bool>>? Corpus { get; set; }
    public static Func<XamlRoot, Task<bool>>? AudioCorpus { get; set; }

    public static Task<bool> RequestApplicationLog(XamlRoot root) =>
        ApplicationLog?.Invoke(root) ?? Task.FromResult(false);

    public static Task<bool> RequestCorpus(XamlRoot root) =>
        Corpus?.Invoke(root) ?? Task.FromResult(false);

    public static Task<bool> RequestAudioCorpus(XamlRoot root) =>
        AudioCorpus?.Invoke(root) ?? Task.FromResult(false);
}
