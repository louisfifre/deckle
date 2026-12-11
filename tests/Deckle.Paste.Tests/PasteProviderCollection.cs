using Xunit;

namespace Deckle.Paste.Tests;

[CollectionDefinition(Name)]
public sealed class PasteProviderCollection
{
    public const string Name = "paste provider singleton";
}
