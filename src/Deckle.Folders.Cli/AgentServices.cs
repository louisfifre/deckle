namespace Deckle.Folders.Cli;

// The describer a describe call holds for its run: the photo describer, the
// readiness of the model behind it (null when a request may leave), and
// whatever it must release at the end.
internal sealed class DescribeKit(IPhotoDescriber describer, Func<PhotoDescriptionFailure?> readiness, IDisposable? owner = null) : IDisposable
{
    public IPhotoDescriber Describer { get; } = describer;

    public PhotoDescriptionFailure? Readiness() => readiness();

    public void Dispose() => owner?.Dispose();
}

// The seams of the command line to what the tests cannot run: the local model
// that describes, the Windows Recycle Bin, and the date a photo was taken.
// Production is the app's own: the same model choice and provider list, the
// shell's bin, the capture data in the file.
internal sealed record AgentServices(
    Func<DescribeKit> Describe,
    IRecycleBin RecycleBin,
    Func<PhotoFile, DateTime?> TakenOf)
{
    public static AgentServices Production(string moduleDirectory) => new(
        () =>
        {
            var model = Deckle.Folders.App.LlmPhotoDescriptionModel.Create(moduleDirectory);
            var describer = new PhotoDescriber(model);
            return new DescribeKit(describer, model.Readiness, describer);
        },
        new ShellRecycleBin(),
        photo => CaptureDataReader.Read(photo.Path).Data.Taken);
}
