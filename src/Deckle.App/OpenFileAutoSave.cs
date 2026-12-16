namespace Deckle.App;

internal sealed class OpenFileAutoSave(FileTranscriptionItem file, string savedText)
{
    private string _savedText = savedText;

    public enum Outcome { Unchanged, Written, Failed }

    public readonly record struct Result(Outcome Outcome, Exception? Error = null);

    public Result Save(string fieldText)
    {
        if (file.OutputPath is not { } path) return new(Outcome.Unchanged);
        if (fieldText == _savedText) return new(Outcome.Unchanged);
        try
        {
            File.WriteAllText(path, fieldText);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new(Outcome.Failed, ex);
        }
        _savedText = fieldText;
        file.Text = fieldText;
        return new(Outcome.Written);
    }
}
