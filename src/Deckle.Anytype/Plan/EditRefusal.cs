using System.Net;
using System.Net.Http;

namespace Deckle.Anytype;

internal static class EditRefusal
{
    public static bool Is(Exception ex) =>
        ex is HttpRequestException { StatusCode: HttpStatusCode.Forbidden };

    public static string Line(string what) =>
        $"refusé (403) : {what} — à faire dans l'app par le propriétaire de l'espace";

    public static async Task<bool> TryAsync(Func<Task> edit, string what, List<string> log)
    {
        try
        {
            await edit().ConfigureAwait(false);
            return true;
        }
        catch (Exception ex) when (Is(ex))
        {
            log.Add(Line(what));
            return false;
        }
    }
}
