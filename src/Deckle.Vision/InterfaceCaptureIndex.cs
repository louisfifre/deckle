using System.Text.Encodings.Web;
using System.Text.Json;

namespace Deckle.Vision;

public sealed class InterfaceCaptureIndex
{
    public const string Technique = "Windows.Graphics.Capture";

    private readonly List<InterfaceCaptureEntry> _captures = [];
    private readonly List<InterfaceCaptureFailure> _failures = [];

    public InterfaceCaptureIndex(DateTimeOffset capturedAt) => CapturedAt = capturedAt;

    public DateTimeOffset CapturedAt { get; }
    public IReadOnlyList<InterfaceCaptureEntry> Captures => _captures;
    public IReadOnlyList<InterfaceCaptureFailure> Failures => _failures;

    public void Add(InterfaceCaptureEntry entry) => _captures.Add(entry);
    public void Add(InterfaceCaptureFailure failure) => _failures.Add(failure);

    public string ToJson()
    {
        using var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer, new JsonWriterOptions
        {
            Indented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        }))
        {
            json.WriteStartObject();
            json.WriteString("capturedAt", CapturedAt);
            json.WriteString("technique", Technique);

            json.WriteStartArray("captures");
            foreach (InterfaceCaptureEntry entry in _captures)
            {
                json.WriteStartObject();
                json.WriteString("file", entry.File);
                json.WriteString("window", entry.Window);
                if (entry.Page is not null) json.WriteString("page", entry.Page);
                json.WriteString("title", entry.Title);
                json.WriteNumber("width", entry.Width);
                json.WriteNumber("height", entry.Height);
                json.WriteEndObject();
            }
            json.WriteEndArray();

            json.WriteStartArray("failures");
            foreach (InterfaceCaptureFailure failure in _failures)
            {
                json.WriteStartObject();
                json.WriteString("name", failure.Name);
                json.WriteString("step", failure.Step);
                json.WriteString("error", failure.Error);
                json.WriteEndObject();
            }
            json.WriteEndArray();

            json.WriteEndObject();
        }
        return System.Text.Encoding.UTF8.GetString(buffer.ToArray());
    }
}

public sealed record InterfaceCaptureEntry(
    string File, string Window, string? Page, string Title, int Width, int Height);

public sealed record InterfaceCaptureFailure(string Name, string Step, string Error);
