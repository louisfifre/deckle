namespace Deckle.Shell.Taskbar;

public enum TaskbarBackground
{
    Native,

    Transparent,
}

internal sealed class TaskbarBackgroundJsonConverter : System.Text.Json.Serialization.JsonConverter<TaskbarBackground>
{
    public override TaskbarBackground Read(
        ref System.Text.Json.Utf8JsonReader reader, Type typeToConvert, System.Text.Json.JsonSerializerOptions options)
        => reader.GetString()?.ToLowerInvariant() switch
        {
            "transparent" or "black" => TaskbarBackground.Transparent,
            _                        => TaskbarBackground.Native,
        };

    public override void Write(
        System.Text.Json.Utf8JsonWriter writer, TaskbarBackground value, System.Text.Json.JsonSerializerOptions options)
        => writer.WriteStringValue(value == TaskbarBackground.Transparent ? "transparent" : "native");
}
