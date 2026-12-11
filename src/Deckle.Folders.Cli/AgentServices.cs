namespace Deckle.Folders.Cli;

internal sealed class DescribeKit(IPhotoDescriber describer, Func<PhotoDescriptionFailure?> readiness, IDisposable? owner = null) : IDisposable
{
    public IPhotoDescriber Describer { get; } = describer;

    public PhotoDescriptionFailure? Readiness() => readiness();

    public void Dispose() => owner?.Dispose();
}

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
