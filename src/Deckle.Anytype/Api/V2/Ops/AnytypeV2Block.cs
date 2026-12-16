using System.Text.Json.Nodes;

namespace Deckle.Anytype;

public static class AnytypeV2Block
{
    public static JsonObject Create(
        string type,
        string? text = null,
        bool? @checked = null,
        int relativeIndent = 0)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(type);
        ArgumentOutOfRangeException.ThrowIfNegative(relativeIndent);

        var block = new JsonObject { ["type"] = type };
        if (text is not null) block["text"] = text;
        if (@checked is { } isChecked) block["checked"] = isChecked;
        if (relativeIndent > 0) block["relative_indent"] = relativeIndent;
        return block;
    }
}
