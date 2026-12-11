namespace Deckle.Folders;

public interface IPhotoDescriber
{
    Task<PhotoDescriptionResult> DescribeAsync(string photoPath, CancellationToken cancellationToken);
}

public interface IPhotoDescriptionModel
{
    Task<PhotoDescriptionResult> DescribeAsync(byte[] jpeg, string prompt, CancellationToken cancellationToken);
}
