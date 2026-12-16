using Deckle.App.SelfCheck;
using Deckle.Audio;
using Deckle.Hosting.SelfCheck;
using Xunit;

namespace Deckle.App.Tests;

public class SelfCheckTests
{
    [Fact]
    [Trait("Category", "regression")]
    public void Microphone_ALibraryThatDidNotLoadIsNotTakenForARefusingDevice()
    {
        SelfCheckMicrophone outcome = SelfCheckMicrophoneOutcome.From(
            ok: false, stage: "load", MicErrorKind.Unavailable, "paNotInitialized", "-10000");

        Assert.Equal(SelfCheckMicrophone.LoadFailed, outcome.Outcome);
    }

    [Theory]
    [InlineData("initialize", MicErrorKind.Unavailable, SelfCheckMicrophone.InitializeFailed)]
    [InlineData("resolve", MicErrorKind.NotDetected, SelfCheckMicrophone.DeviceMissing)]
    [InlineData("open", MicErrorKind.InUse, SelfCheckMicrophone.DeviceBusy)]
    [InlineData("open", MicErrorKind.Unavailable, SelfCheckMicrophone.DeviceRefused)]
    [Trait("Category", "unit")]
    public void Microphone_IsClassifiedByStageThenByKind(string stage, MicErrorKind kind, string expected)
    {
        SelfCheckMicrophone outcome = SelfCheckMicrophoneOutcome.From(false, stage, kind, "E", "0");

        Assert.Equal(expected, outcome.Outcome);
    }

    [Fact]
    [Trait("Category", "unit")]
    public void Microphone_AnOpenProbeIsOk()
    {
        Assert.Equal(SelfCheckMicrophone.Ok,
            SelfCheckMicrophoneOutcome.From(true, null, MicErrorKind.Unavailable, "", "").Outcome);
    }

    [Fact]
    [Trait("Category", "unit")]
    public void Catalog_WalksTheHostWindowsInOrderAndNotProjects()
    {
        SelfCheckWindows catalog = SelfCheckWindowCatalog.Published;

        Assert.Equal(["settings", "log", "transcribe-rewrite", "paste-to-folder"], catalog.Windows.Take(4));
        Assert.DoesNotContain("projects", catalog.Windows);
        Assert.DoesNotContain("projects", catalog.WithViews);
        Assert.DoesNotContain("log", catalog.WithViews);
    }
}
