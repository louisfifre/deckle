using Deckle.Core;

namespace Deckle.Folders;

public sealed record FolderPlace
{
    public AddedFolder Root { get; }
    public string Path { get; }

    public FolderPlace(AddedFolder root, string path)
    {
        if (!FolderPaths.IsInside(root.Path, path))
            throw new ArgumentException("The place must sit inside its added folder.", nameof(path));
        Root = root;
        Path = FolderPaths.Normalize(path);
    }

    public static FolderPlace AtRoot(AddedFolder root) => new(root, root.Path);

    public bool IsRoot => FolderPaths.Comparer.Equals(Path, Root.Path);

    public string Name => IsRoot ? Root.Name : System.IO.Path.GetFileName(Path);

    public FolderPlace? Parent =>
        IsRoot ? null : new FolderPlace(Root, System.IO.Path.GetDirectoryName(Path)!);

    public FolderPlace Enter(string childPath) => new(Root, childPath);

    public IReadOnlyList<PathSegment> Segments
    {
        get
        {
            var segments = new List<PathSegment> { new(Root.Name, Root.Path) };
            if (IsRoot) return segments;
            string relative = System.IO.Path.GetRelativePath(Root.Path, Path);
            string current = Root.Path;
            foreach (string part in relative.Split(System.IO.Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
            {
                current = System.IO.Path.Combine(current, part);
                segments.Add(new PathSegment(part, current));
            }
            return segments;
        }
    }

    public bool Equals(FolderPlace? other) =>
        other is not null
        && FolderPaths.Comparer.Equals(Root.Path, other.Root.Path)
        && FolderPaths.Comparer.Equals(Path, other.Path);

    public override int GetHashCode() =>
        HashCode.Combine(FolderPaths.Comparer.GetHashCode(Root.Path), FolderPaths.Comparer.GetHashCode(Path));
}

public sealed record PathSegment(string Name, string Path);
