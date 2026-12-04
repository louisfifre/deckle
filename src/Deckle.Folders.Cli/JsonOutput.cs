using System.Text.Encodings.Web;
using System.Text.Json;

namespace Deckle.Folders.Cli;

// The one shape of standard output: a single line of JSON, camelCase, with
// accented letters and the like left readable.
internal static class JsonOutput
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static string Of(object value) => JsonSerializer.Serialize(value, Options);

    public static string OfFailure(CommandFailure failure) => Of(new { error = failure.Error, reason = failure.Reason });
}
