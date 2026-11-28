using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using Deckle.Browser.Views;
using Deckle.Hosting.SelfCheck;
using Deckle.Vision;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace Deckle.Browser.App;

// The work the walks do on the interface thread that a user's browser would not
// do: a capture, a memory measure, a heavy read. A walk wraps it in
// `using (InstrumentWork.Begin())`; the probe sets a stall that overlaps such an
// interval apart as the instrument's own. The presses, the waits and the
// product's reaction are the browser's work and are never wrapped. Scopes nest;
// the interval runs from the outermost Begin to its Dispose.
internal static class InstrumentWork
{
    private static readonly object Gate = new();
    private static readonly List<(long Start, long End)> Done = [];
    private static int depth;
    private static long openedAt;

    public static IDisposable Begin()
    {
        lock (Gate)
        {
            if (depth++ == 0) openedAt = Stopwatch.GetTimestamp();
        }
        return new Scope();
    }

    // Whether [start, end] (Stopwatch ticks) overlaps an interval of instrument work.
    public static bool Overlaps(long start, long end)
    {
        lock (Gate)
        {
            if (depth > 0 && openedAt <= end) return true;
            foreach ((long s, long e) in Done)
                if (s <= end && e >= start) return true;
            return false;
        }
    }

    // The intervals that ended before this tick are of no use to a later stall.
    public static void Forget(long before)
    {
        lock (Gate) Done.RemoveAll(i => i.End < before);
    }

    // The walks' captures and reads, the same calls inside a scope.
    public static async Task<SelfCheckSurface> CaptureWindowFrameAsync(
        InterfaceCaptureRun run, Window window, string name, string? page, string? label,
        bool loaded, long ms, int closed = 0, int left = 0)
    {
        using (Begin())
            return await SelfCheckCapture.CaptureWindowFrameAsync(run, window, name, page, label, loaded, ms, closed, left);
    }

    public static async Task<ElementImage.Result> CaptureWindowContentAsync(Window window, string path)
    {
        using (Begin())
            return await ElementImage.CaptureWindowContentAsync(window, path);
    }

    public static async Task CapturePagePreviewAsync(BrowserWindow browser, Stream stream)
    {
        using (Begin())
            await browser.CapturePagePreviewAsync(stream);
    }

    public static async Task<(byte[] Pixels, int Width, int Height)> ReadBgraAsync(string path)
    {
        using (Begin())
            return await SelfCheckCapture.ReadBgraAsync(path);
    }

    public static async Task<(int Processes, long Bytes)> MeasureWebViewMemoryAsync(BrowserWindow browser)
    {
        using (Begin())
            return await browser.MeasureWebViewMemoryAsync();
    }

    private static void End()
    {
        lock (Gate)
        {
            if (depth == 0) return;
            if (--depth == 0) Done.Add((openedAt, Stopwatch.GetTimestamp()));
        }
    }

    private sealed class Scope : IDisposable
    {
        private int disposed;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref disposed, 1) == 0) End();
        }
    }
}

// The interface thread's stalls, seen from outside it (rubric D2): a background
// thread posts an item to the window's queue every 10 ms at high priority and
// stamps the post; the item, run on the interface thread, records how late it
// ran. A stall is one busy period of the thread: an item over 50 ms late starts
// it at its post time, the items posted before its end belong to it, its length
// is the largest (run time - post time of its first item). Each stall goes to
// stalls.jsonl as {"startUtc", "ms", "instrument"}; at stop one summary line
// carries the probe's active time, its posts and the counts. A stall that
// overlaps an InstrumentWork interval is the instrument's, not the browser's.
// Counts and durations only: no address, no title.
internal sealed class UiStallProbe : IDisposable
{
    public const string FileName = "stalls.jsonl";
    private const double StallMs = 50;
    private const int PeriodMs = 10;

    private readonly DispatcherQueue queue;
    private readonly string path;
    private readonly long originTicks = Stopwatch.GetTimestamp();
    private readonly DateTime originUtc = DateTime.UtcNow;
    private readonly Thread poster;

    private long posts;
    private volatile bool stopped;
    private bool disposed;

    // Only the interface thread touches these.
    private double maxLatencyMs;
    private long browserStalls, instrumentStalls;
    private bool inStall;
    private long stallFirstPost, stallEndRun;
    private double stallMs;
    private readonly StringBuilder lines = new();

    private UiStallProbe(Window window, string outputFolder)
    {
        queue = window.DispatcherQueue;
        Directory.CreateDirectory(outputFolder);
        path = Path.Combine(outputFolder, FileName);
        poster = new Thread(PostLoop) { IsBackground = true, Name = "ui-stall-probe", Priority = ThreadPriority.AboveNormal };
    }

    // Started on the interface thread, right after the window is shown.
    public static UiStallProbe Start(Window window, string outputFolder)
    {
        var probe = new UiStallProbe(window, outputFolder);
        probe.poster.Start();
        return probe;
    }

    private static double Ms(long ticks) => ticks * 1000.0 / Stopwatch.Frequency;

    private void PostLoop()
    {
        // A high-resolution timer waits the 10 ms to the millisecond: a plain Sleep
        // would wake only every 15.6 ms and the probe would see too few posts.
        IntPtr timer = CreateWaitableTimerExW(IntPtr.Zero, null, 0x2 /* HIGH_RESOLUTION */, 0x1F0003);
        long next = Stopwatch.GetTimestamp();
        long period = Stopwatch.Frequency * PeriodMs / 1000;
        while (!stopped)
        {
            next += period;
            long wait = next - Stopwatch.GetTimestamp();
            if (wait > 0)
            {
                if (timer != IntPtr.Zero)
                {
                    long due = -(long)(Ms(wait) * 10_000); // 100 ns units, relative
                    if (SetWaitableTimer(timer, ref due, 0, IntPtr.Zero, IntPtr.Zero, false))
                        WaitForSingleObject(timer, 100);
                    else Thread.Sleep(PeriodMs);
                }
                else Thread.Sleep(PeriodMs);
            }
            else if (-wait > period * 50) next = Stopwatch.GetTimestamp(); // thread starved: do not burst
            if (stopped) break;
            long post = Stopwatch.GetTimestamp();
            if (queue.TryEnqueue(DispatcherQueuePriority.High, () => OnRun(post)))
                Interlocked.Increment(ref posts);
        }
        if (timer != IntPtr.Zero) CloseHandle(timer);
    }

    // Runs on the interface thread, in the order of the posts.
    private void OnRun(long post)
    {
        if (stopped) return;
        long run = Stopwatch.GetTimestamp();
        double latency = Ms(run - post);
        if (latency > maxLatencyMs) maxLatencyMs = latency;

        if (inStall && post >= stallEndRun) CloseStall();
        if (inStall)
        {
            double length = Ms(run - stallFirstPost);
            if (length > stallMs) stallMs = length;
        }
        else if (latency > StallMs)
        {
            inStall = true;
            stallFirstPost = post;
            stallEndRun = run;
            stallMs = latency;
        }
    }

    private void CloseStall()
    {
        if (!inStall) return;
        inStall = false;
        long end = stallFirstPost + (long)(stallMs * Stopwatch.Frequency / 1000);
        bool instrument = InstrumentWork.Overlaps(stallFirstPost, end);
        if (instrument) instrumentStalls++; else browserStalls++;
        DateTime start = originUtc + TimeSpan.FromMilliseconds(Ms(stallFirstPost - originTicks));
        lines.Append("{\"startUtc\": \"").Append(start.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture))
            .Append("\", \"ms\": ").Append(stallMs.ToString("0.0", CultureInfo.InvariantCulture))
            .Append(", \"instrument\": ").Append(instrument ? "true" : "false").Append("}\n");
        InstrumentWork.Forget(stallFirstPost - Stopwatch.Frequency * 5);
    }

    // Stopped on the interface thread: the pending stall is closed and the file written.
    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        long activeTicks = Stopwatch.GetTimestamp() - originTicks;
        stopped = true;
        poster.Join(1000);
        CloseStall();
        lines.Append("{\"summary\": true, \"activeMs\": ").Append(Ms(activeTicks).ToString("0", CultureInfo.InvariantCulture))
            .Append(", \"posts\": ").Append(Interlocked.Read(ref posts).ToString(CultureInfo.InvariantCulture))
            .Append(", \"maxLatencyMs\": ").Append(maxLatencyMs.ToString("0.0", CultureInfo.InvariantCulture))
            .Append(", \"browserStalls\": ").Append(browserStalls.ToString(CultureInfo.InvariantCulture))
            .Append(", \"instrumentStalls\": ").Append(instrumentStalls.ToString(CultureInfo.InvariantCulture))
            .Append("}\n");
        File.AppendAllText(path, lines.ToString());
    }

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateWaitableTimerExW(IntPtr attributes, string? name, uint flags, uint access);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWaitableTimer(IntPtr timer, ref long dueTime, int period, IntPtr completion, IntPtr argument, [MarshalAs(UnmanagedType.Bool)] bool resume);

    [DllImport("kernel32.dll")]
    private static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr handle);
}
