namespace Deckle.Folders;

public enum PropertyKind
{
    // One text value, such as Description.
    Text,

    // Any number of labels, such as Tags or a property of the person's own.
    Labels,

    // One label at most, Keep or Delete, and no other: the mark of a file.
    Mark,
}

// A property any file or folder can carry (glossary: Property). The id is
// stable, the name is what the person reads and may be renamed without
// losing values.
public sealed record ItemProperty(string Id, string Name, PropertyKind Kind, bool BuiltIn)
{
    public const string DescriptionId = "description";
    public const string TagsId = "tags";
    public const string MarkId = "mark";

    // Names a person reads are resources in the interface; these are the
    // built-in names the store compares a new name against.
    public static readonly ItemProperty Description = new(DescriptionId, "Description", PropertyKind.Text, true);
    public static readonly ItemProperty Tags = new(TagsId, "Tags", PropertyKind.Labels, true);
    public static readonly ItemProperty Mark = new(MarkId, "Mark", PropertyKind.Mark, true);
}

// The labels of the Mark property, as the mark store gives them.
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

// Why a property was not created.
public enum PropertyRefusal
{
    None,
    EmptyName,
    BuiltInName,
    NameTaken,
}

// What a property holds for one item. Text is the description's text (null
// elsewhere); Labels holds the labels of a Labels property and the one mark
// of Mark; Model names the model that wrote a description, empty when the
// person typed it. HasValue is false for a property listed empty, so the
// interface can hide it except while editing.
public sealed record ItemPropertyValue(
    ItemProperty Property,
    string? Text,
    IReadOnlyList<string> Labels,
    string Model,
    bool HasValue);

// A group of properties as the details show them. The first group, "properties",
// holds Description, Tags, the person's own properties and, for a file, Mark.
public sealed record PropertyGroup(string Id, IReadOnlyList<ItemPropertyValue> Properties)
{
    public const string PropertiesId = "properties";
}
