using Xunit;

namespace Deckle.Browser.Tests;

[Trait("Category", "unit")]
public sealed class PageCaptureTests
{
    [Fact]
    public void TheNameIsTheDomainThenTheLocalDateAndTime() =>
        Assert.Equal("example.com 2026-12-04 15.42", PageCapture.SuggestedName("example.com", new DateTime(2026, 12, 4, 15, 42, 9)));

    [Fact]
    public void ACharacterWindowsRefusesBecomesADash() =>
        Assert.Equal("a-b-c-d 2026-01-02 03.04", PageCapture.SuggestedName("a:b/c?d", new DateTime(2026, 1, 2, 3, 4, 0)));

    [Fact]
    public void ABlankPageHasNoDomainAndTheNameIsTheTimeAlone() =>
        Assert.Equal("2026-01-02 03.04", PageCapture.SuggestedName("", new DateTime(2026, 1, 2, 3, 4, 0)));

    [Fact]
    public void ADomainOfDotsAndSpacesOnlyIsNoDomain() =>
        Assert.Equal("2026-01-02 03.04", PageCapture.SuggestedName(" .. ", new DateTime(2026, 1, 2, 3, 4, 0)));

    [Theory]
    [InlineData(".png", CaptureFormat.Png, CaptureMethod.Screenshot)]
    [InlineData(".PNG", CaptureFormat.Png, CaptureMethod.Screenshot)]
    [InlineData(".webp", CaptureFormat.WebP, CaptureMethod.Screenshot)]
    [InlineData(".pdf", CaptureFormat.Pdf, CaptureMethod.PrintToPdf)]
    public void TheExtensionChoosesTheFormatAndTheMethod(string extension, CaptureFormat format, CaptureMethod method)
    {
        Assert.Equal(format, PageCapture.FormatOf(extension));
        Assert.Equal(method, PageCapture.MethodOfExtension(extension));
    }

    [Theory]
    [InlineData("")]
    [InlineData(".jpg")]
    [InlineData("png")]
    public void AnotherExtensionIsNoFormat(string extension)
    {
        Assert.Null(PageCapture.FormatOf(extension));
        Assert.Null(PageCapture.MethodOfExtension(extension));
    }

    [Fact]
    public void TheDialogListsPngFirstThenWebPThenPdf() =>
        Assert.Equal([".png", ".webp", ".pdf"], PageCapture.Formats.Select(f => f.Extension));

    [Fact]
    public void OnlyTheImagesHaveADevToolsFormatName()
    {
        Assert.Equal("png", PageCapture.ScreenshotFormatName(CaptureFormat.Png));
        Assert.Equal("webp", PageCapture.ScreenshotFormatName(CaptureFormat.WebP));
        Assert.Null(PageCapture.ScreenshotFormatName(CaptureFormat.Pdf));
    }
}
