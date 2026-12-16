using System.Text.RegularExpressions;
using Xunit;

namespace Deckle.Hud.Tests;

[Trait("Category", "regression")]
public sealed class HudWindowShadowTests
{
    [Fact]
    public void TheHudWindowDisablesTheShellShadowLikeTheOverlay()
    {
        string source = File.ReadAllText(Path.Combine(RepoRoot(), "src", "Deckle.Hud", "Windows", "HudWindow.xaml.cs"));

        Assert.Matches(
            new Regex(@"ncPolicy\s*=\s*NativeMethods\.DWMNCRP_DISABLED;\s*NativeMethods\.DwmSetWindowAttribute\(\s*_hwnd,\s*NativeMethods\.DWMWA_NCRENDERING_POLICY,\s*ref ncPolicy"),
            source);
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Directory.Packages.props")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("repository root not found");
    }
}
