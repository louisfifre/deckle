using Deckle.Shell.TaskbarCover;
using Xunit;

namespace Deckle.Shell.TaskbarCover.Tests;

[Trait("Category", "unit")]
public sealed class MaximizedAppScanTests
{
    private static readonly IntPtr A = new(0x100);
    private static readonly IntPtr B = new(0x200);
    private static readonly IntPtr C = new(0x300);

    private static ZOrderCandidate Skipped(IntPtr w, string skip) => new(w, skip, false, false, false);
    private static ZOrderCandidate Maximized(IntPtr w) => new(w, "", true, true, false);
    private static ZOrderCandidate MaximizedCovering(IntPtr w) => new(w, "", true, true, true);
    private static ZOrderCandidate Restored(IntPtr w) => new(w, "", false, true, false);
    private static ZOrderCandidate RestoredCovering(IntPtr w) => new(w, "", false, true, true);
    private static ZOrderCandidate ToolCovering(IntPtr w) => new(w, "", false, false, true);

    private static IntPtr PreviousRule(IEnumerable<ZOrderCandidate> windows)
    {
        foreach (var w in windows)
        {
            if (w.Skip.Length > 0) continue;
            if (w.Zoomed) return w.Covers ? IntPtr.Zero : w.Hwnd;
            if (w.Activates && w.Covers) return IntPtr.Zero;
        }
        return IntPtr.Zero;
    }

    private static readonly ZOrderCandidate[][] Stacks =
    [
        [],
        new[] { Maximized(A) },
        new[] { Restored(A), Maximized(B) },
        new[] { Skipped(A, MaximizedAppScan.Topmost), Maximized(B) },
        new[] { MaximizedCovering(A), Maximized(B) },
        new[] { RestoredCovering(A), Maximized(B) },
        new[] { ToolCovering(A), Maximized(B) },
        new[] { Skipped(A, MaximizedAppScan.Cloaked), Skipped(B, MaximizedAppScan.OtherMonitor), Restored(C) },
    ];

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    public void TheScanReturnsTheWindowThePreviousRuleReturned(int index)
    {
        var stack = Stacks[index];
        foreach (IntPtr focus in new[] { IntPtr.Zero, A, B, C })
            Assert.Equal(PreviousRule(stack), MaximizedAppScan.Scan(stack, focus).App);
    }

    [Fact]
    public void AMaximizedForegroundIsFoundWithNoReject()
        => Assert.Equal(new MaximizedScan(A, ""), MaximizedAppScan.Scan([Maximized(A)], A));

    [Theory]
    [InlineData(MaximizedAppScan.NotVisible)]
    [InlineData(MaximizedAppScan.Topmost)]
    [InlineData(MaximizedAppScan.Cloaked)]
    [InlineData(MaximizedAppScan.OtherMonitor)]
    public void ASkippedForegroundCarriesItsSkipToken(string skip)
        => Assert.Equal(new MaximizedScan(B, skip), MaximizedAppScan.Scan([Skipped(A, skip), Maximized(B)], A));

    [Fact]
    public void AMaximizedForegroundThatCoversTheMonitorIsFullscreen()
        => Assert.Equal(MaximizedAppScan.Fullscreen, MaximizedAppScan.Scan([MaximizedCovering(A)], A).Reject);

    [Fact]
    public void ARestoredForegroundThatCoversTheMonitorCoversIt()
        => Assert.Equal(MaximizedAppScan.CoversMonitor, MaximizedAppScan.Scan([RestoredCovering(A)], A).Reject);

    [Fact]
    public void ARestoredForegroundIsNotMaximized()
        => Assert.Equal(MaximizedAppScan.NotMaximized, MaximizedAppScan.Scan([Restored(A)], A).Reject);

    [Fact]
    public void AForegroundUnderAMaximizedWindowIsBelowIt()
        => Assert.Equal(new MaximizedScan(B, MaximizedAppScan.BelowMaximized), MaximizedAppScan.Scan([Maximized(B), Maximized(A)], A));

    [Fact]
    public void AForegroundUnderAFullscreenWindowIsBelowIt()
        => Assert.Equal(MaximizedAppScan.BelowFullscreen, MaximizedAppScan.Scan([MaximizedCovering(B), Maximized(A)], A).Reject);

    [Fact]
    public void AForegroundTheScanNeverMeetsIsNotFound()
        => Assert.Equal(MaximizedAppScan.NotFound, MaximizedAppScan.Scan([Restored(B)], A).Reject);
}
