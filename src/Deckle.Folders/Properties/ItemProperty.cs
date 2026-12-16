namespace Deckle.Folders;

public enum PropertyKind
{
    Text,

    Labels,

    Mark,
}

public sealed record ItemProperty(string Id, string Name, PropertyKind Kind, bool BuiltIn)
{
    public const string DescriptionId = "description";
    public const string TagsId = "tags";
    public const string MarkId = "mark";

    public static readonly ItemProperty Description = new(DescriptionId, "Description", PropertyKind.Text, true);
    public static readonly ItemProperty Tags = new(TagsId, "Tags", PropertyKind.Labels, true);
    public static readonly ItemProperty Mark = new(MarkId, "Mark", PropertyKind.Mark, true);
}

public static class MarkLabels
{
    public const string Keep = "Keep";
    public const string Delete = "Delete";

    public static string? Of(FileMark mark) => mark switch
    {
        FileMark.Keep => Keep,
        FileMark.Delete => Delete,
        _ => null,
    };
}

public enum PropertyRefusal
{
    None,
    EmptyName,
    BuiltInName,
    NameTaken,
}

public sealed record ItemPropertyValue(
    ItemProperty Property,
    string? Text,
    IReadOnlyList<string> Labels,
    string Model,
    bool HasValue);

public sealed record PropertyGroup(string Id, IReadOnlyList<ItemPropertyValue> Properties)
{
    public const string PropertiesId = "properties";
}
