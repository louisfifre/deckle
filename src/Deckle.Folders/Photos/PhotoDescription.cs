namespace Deckle.Folders;

public sealed record PhotoDescription(string Text, string Model, DateTimeOffset WrittenAt)
{
    public bool WrittenByModel => Model.Length > 0;
}

public enum PhotoDescriptionFailure
{
    NoModelChosen,

    ServerUnreachable,

    ImagesNotSupported,

    EndpointNotLocal,

    PhotoUnreadable,

    Stopped,

    Other,
}

public sealed record PhotoDescriptionResult(PhotoDescription? Description, PhotoDescriptionFailure? Failure)
{
    public bool Succeeded => Description is not null;

    public static PhotoDescriptionResult Of(PhotoDescription description) => new(description, null);

    public static PhotoDescriptionResult Failed(PhotoDescriptionFailure failure) => new(null, failure);

    public static bool IsSetupFailure(PhotoDescriptionFailure failure) => failure is
        PhotoDescriptionFailure.NoModelChosen or
        PhotoDescriptionFailure.ServerUnreachable or
        PhotoDescriptionFailure.ImagesNotSupported or
        PhotoDescriptionFailure.EndpointNotLocal;
}
