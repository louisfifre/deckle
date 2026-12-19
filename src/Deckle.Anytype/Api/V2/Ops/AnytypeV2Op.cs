using System.Text.Json.Nodes;

namespace Deckle.Anytype;

[Flags]
public enum AnytypeV2OpScope
{
    Object = 1,
    Type = 2,
}

public sealed record AnytypeV2Op(string Kind, AnytypeV2OpScope Scope, JsonObject Json);
