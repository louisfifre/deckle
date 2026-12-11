using System.Globalization;
using Deckle.Localization;

namespace Deckle.Orchestration;

internal static class OrchestrationText
{
    internal static string Format(string key, string argument) =>
        string.Format(CultureInfo.CurrentCulture, Loc.GetFrom("Deckle.Orchestration", key), argument);
}