namespace Deckle.Folders;

public enum RecycleStatus
{
    Recycled,
    Missing,
    Refused,
    Failed,
    DeletedForGood,
    NotDone,
}

public readonly record struct RecycleOutcome(RecycleStatus Status, int HResult = 0, string? RecycledPath = null)
{
    public bool LeftItsFolder => Status is RecycleStatus.Recycled or RecycleStatus.Missing or RecycleStatus.DeletedForGood;
}

public interface IRecycleBin
{
    void Recycle(IReadOnlyList<string> paths, Action<int, RecycleOutcome> onEach, CancellationToken cancel);
}

public static class RecycleBinExtensions
{
    public static RecycleOutcome RecycleItem(this IRecycleBin bin, string path)
    {
        RecycleOutcome outcome = new(RecycleStatus.NotDone);
        bin.Recycle([path], (_, o) => outcome = o, CancellationToken.None);
        return outcome;
    }
}
