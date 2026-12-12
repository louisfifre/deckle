using Xunit;

namespace Deckle.Browser.Tests;

[Trait("Category", "unit")]
public sealed class WebAppsTests
{
    [Fact]
    public void TheAddressAfterTheSwitchOpensAsAnApp()
    {
        Uri? address = WebApps.AddressFromArguments(["DeckleBrowser.exe", WebApps.Switch, "https://example.com:8443/#/dashboard"]);

        Assert.Equal(new Uri("https://example.com:8443/#/dashboard"), address);
    }

    [Theory]
    [InlineData("file:///C:/Code/project/src/run.bat")]
    [InlineData("javascript:alert(1)")]
    [InlineData("example.com")]
    public void OnlyAWebAddressOpensAsAnApp(string text) =>
        Assert.Null(WebApps.AddressFromArguments([WebApps.Switch, text]));

    [Fact]
    public void ALaunchWithoutTheSwitchIsNoApp()
    {
        Assert.Null(WebApps.AddressFromArguments(["DeckleBrowser.exe"]));
        Assert.Null(WebApps.AddressFromArguments(["DeckleBrowser.exe", WebApps.Switch]));
    }

    [Fact]
    public void EveryPageOfASiteIsTheSameApp()
    {
        var home = new Uri("https://example.com:8443/");
        var deep = new Uri("https://EXAMPLE.com:8443/#/workspace?file=1");

        Assert.Equal(WebApps.AppUserModelId(home), WebApps.AppUserModelId(deep));
        Assert.Equal(WebApps.Key(home), WebApps.Key(deep));
    }

    [Fact]
    public void TwoSitesAreTwoApps()
    {
        Assert.NotEqual(WebApps.AppUserModelId(new Uri("https://example.com/")), WebApps.AppUserModelId(new Uri("https://example.org/")));
        Assert.NotEqual(WebApps.Key(new Uri("https://example.com/")), WebApps.Key(new Uri("https://example.com:8443/")));
    }

    [Fact]
    public void TheIdentityIsOneWindowsAccepts()
    {
        string id = WebApps.AppUserModelId(new Uri("https://" + new string('a', 200) + ".example/"));

        Assert.True(id.Length <= 128);
        Assert.DoesNotContain(' ', id);
    }

    [Fact]
    public void TheKeyIsAFileName()
    {
        string key = WebApps.Key(new Uri("https://example.com:8443/"));

        Assert.Equal(-1, key.IndexOfAny(Path.GetInvalidFileNameChars()));
    }

    [Fact]
    public void TheShortcutRunsTheSwitchOnTheAddress()
    {
        var address = new Uri("https://example.com/a b");

        Assert.Equal(address, WebApps.AddressFromArguments(SplitLikeWindows(WebApps.ShortcutArguments(address))));
    }

    [Theory]
    [InlineData("Penpot", "Penpot")]
    [InlineData("Penpot: Projects", "Penpot  Projects")]
    [InlineData("  a/b?  ", "a b")]
    [InlineData("...", "")]
    public void TheEntryNameIsAFileName(string typed, string expected) =>
        Assert.Equal(expected, WebApps.ShortcutName(typed));

    [Fact]
    public void APngBecomesAnIconOfItsSize()
    {
        byte[] png = Png(32, 48);

        byte[] ico = WebApps.IcoFromPng(png)!;

        Assert.Equal([0, 0, 1, 0, 1, 0], ico[..6]);
        Assert.Equal(32, ico[6]);
        Assert.Equal(48, ico[7]);
        Assert.Equal(png, ico[22..]);
    }

    [Fact]
    public void ALargePngIsMarkedAsTheLargestIcon()
    {
        byte[] ico = WebApps.IcoFromPng(Png(512, 512))!;

        Assert.Equal(0, ico[6]);
        Assert.Equal(0, ico[7]);
    }

    [Fact]
    public void BytesThatAreNoPngMakeNoIcon() =>
        Assert.Null(WebApps.IcoFromPng([1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24]));

    [Fact]
    public void AnAppWindowKeepsTheShortcutsOfOnePage()
    {
        Assert.True(Shortcuts.WorksInApp(ShortcutCommand.Reload));
        Assert.True(Shortcuts.WorksInApp(ShortcutCommand.Find));
        Assert.True(Shortcuts.WorksInApp(ShortcutCommand.SavePage));
        Assert.False(Shortcuts.WorksInApp(ShortcutCommand.NewTab));
        Assert.False(Shortcuts.WorksInApp(ShortcutCommand.FocusAddress));
        Assert.False(Shortcuts.WorksInApp(ShortcutCommand.PrivateWindow));
    }

    // The header of a PNG: its signature and an IHDR chunk with the size.
    private static byte[] Png(int width, int height)
    {
        var png = new byte[33];
        new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, (byte)'I', (byte)'H', (byte)'D', (byte)'R' }.CopyTo(png, 0);
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(png.AsSpan(16), width);
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(png.AsSpan(20), height);
        return png;
    }

    // What Windows gives a process for a command line: quoted parts are one argument.
    private static string[] SplitLikeWindows(string arguments)
    {
        var parts = new List<string>();
        bool quoted = false;
        var current = new System.Text.StringBuilder();
        foreach (char c in arguments)
        {
            if (c == '"') { quoted = !quoted; continue; }
            if (c == ' ' && !quoted)
            {
                if (current.Length > 0) parts.Add(current.ToString());
                current.Clear();
                continue;
            }
            current.Append(c);
        }
        if (current.Length > 0) parts.Add(current.ToString());
        return [.. parts];
    }
}
