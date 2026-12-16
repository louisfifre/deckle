using System.Text;
using System.Text.Json;

namespace Deckle.Shell.Taskbar;

internal static class NativeCommand
{
    public const string Stop = """{"t":"stop"}""";
    public const string Ping = """{"t":"ping"}""";
    public const string Dump = """{"t":"dump"}""";

    public static string Apply(string documentJson)
    {
        using JsonDocument document = JsonDocument.Parse(documentJson);
        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            writer.WriteString("t", "apply");
            writer.WritePropertyName("doc");
            document.RootElement.WriteTo(writer);
            writer.WriteEndObject();
        }
        return Encoding.UTF8.GetString(buffer.ToArray());
    }
}
