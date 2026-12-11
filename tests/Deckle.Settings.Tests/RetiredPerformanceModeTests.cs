using System.Text.Json;
using Xunit;

namespace Deckle.Settings.Tests;

[Trait("Category", "unit")]
public sealed class RetiredPerformanceModeTests
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    [Fact]
    public void AFileThatStillCarriesThePerformanceModeLoadsAndKeepsTheRest()
    {
        var loaded = JsonSerializer.Deserialize<AppSettings>(
            """{"performance":{"performanceMode":true},"developer":{"developerMode":true}}""", Options)!;

        Assert.True(loaded.Developer.DeveloperMode);
    }
}
