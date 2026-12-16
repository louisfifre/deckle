using Xunit;

namespace Deckle.Shell.Tests;

public sealed class WindowIconTests
{
    [Theory]
    [InlineData(false, "deckle--state--rest.ico")]
    [InlineData(true,  "deckle--state--recording.ico")]
    public void TheWindowIconFollowsTheMicrophone(bool recording, string expected)
        => Assert.Equal(expected, IconAssets.WindowIconFile(recording));
}
