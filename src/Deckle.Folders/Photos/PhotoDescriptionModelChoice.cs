using System.Text.Json;
using Deckle.Diagnostics;

namespace Deckle.Folders;

public sealed record PhotoDescriptionModelChoice(string ProviderId, string Model)
{
    public bool IsComplete => !string.IsNullOrWhiteSpace(ProviderId) && !string.IsNullOrWhiteSpace(Model);
}

public sealed class PhotoDescriptionModelChoiceStore
{
    public const string FileName = "photo-description-model.json";

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    private readonly string _path;

    public PhotoDescriptionModelChoiceStore(string moduleDirectory) =>
        _path = Path.Combine(moduleDirectory, FileName);

    public string FilePath => _path;

    public PhotoDescriptionModelChoice? Read()
    {
        if (!File.Exists(_path)) return null;
        try
        {
            var choice = JsonSerializer.Deserialize<PhotoDescriptionModelChoice>(File.ReadAllText(_path), Json);
            return choice is { IsComplete: true } ? choice : null;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            DeckleFoldersSource.Log.PhotoDescriptionModelChoiceUnreadable(ExceptionTypeName.Of(ex));
            return null;
        }
    }

    public void Write(PhotoDescriptionModelChoice? choice)
    {
        try
        {
            if (choice is null || !choice.IsComplete)
            {
                File.Delete(_path);
                return;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            string tmp = _path + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(choice, Json));
            File.Move(tmp, _path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            DeckleFoldersSource.Log.PhotoDescriptionModelChoiceSaveFailed(ExceptionTypeName.Of(ex));
        }
    }
}
