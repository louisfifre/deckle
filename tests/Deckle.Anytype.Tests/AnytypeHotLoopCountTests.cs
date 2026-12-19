using Deckle.Diagnostics;
using Xunit;

namespace Deckle.Anytype.Tests;

[Collection(AnytypeHotLoopCollection.Name)]
[Trait("Category", "observability")]
public sealed class AnytypeHotLoopCountTests
{
    [Fact]
    public void AHealthProbeIsCountedWithoutAListener()
    {
        long before = HotLoops.AnytypeHealthProbe.Total;

        DeckleAnytypeSource.Log.BackendHealthProbed(true, 200, "ok", 3.5);

        Assert.True(HotLoops.AnytypeHealthProbe.Total >= before + 1);
    }
}