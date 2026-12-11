namespace Deckle.Projects;

internal sealed class StoredFile
{
    public int Version { get; set; } = 1;
    public List<StoredCategory> Categories { get; set; } = [];
    public List<StoredProject> Projects { get; set; } = [];
}

internal sealed class StoredCategory
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
}

internal sealed class StoredProject
{
    public string Id { get; set; } = "";
    public string Path { get; set; } = "";
    public string? Name { get; set; }
    public string? CategoryId { get; set; }
    public DateTimeOffset AddedAt { get; set; }
    public List<StoredPin> Pinned { get; set; } = [];
    public StoredActionRef? Main { get; set; }
}

internal sealed class StoredPin
{
    public string Id { get; set; } = "";
    public string? Variant { get; set; }
    public string Label { get; set; } = "";
    public string Script { get; set; } = "";
}

internal sealed class StoredActionRef
{
    public string Id { get; set; } = "";
    public string? Variant { get; set; }
}
