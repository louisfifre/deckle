using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;
using Deckle.Browser.Views;
using static Deckle.Hosting.SelfCheck.SelfCheckCapture;

namespace Deckle.Browser.App;

// The browser at rest, for D3.1, D3.6, D3.7 (and the readings the harness takes of it for D3.3 and D3.10).
// It lasts about 20 minutes (up to 27 with the asked cycle and a fourth window), so it is a target of its own (browser/rest) and not part of the full
// run; the harness (scripts/bench/browser-line.ps1, step rest) runs it.
//
// Set-up: five tabs and two pinned sites, every page a local file with no script and no timer, nothing
// playing; the pinned sites opened, then hidden (the product suspends a hidden page, and the set-up
// leaves that to it); the first tab shown. The UI-stall probe is not started for this target (it posts to
// the interface thread every 10 ms, which would be processor time in the tree being measured).
//
// D3.6 and D3.7, three cycles of one pinned site (site A; site B stays hidden throughout): the site
// shown and awake for 5 s, its engine process read (private working set); then hidden, and what the
// product does by itself is read, the walk asking for nothing: within 10 s the engine says whether the
// page is suspended; one second later its processor time is read, 60 s pass, and its processor time and
// private working set are read again. The site's own engine process(es) are the renderer(s) whose list
// of frames holds the site's top-level page (BrowserWindow.SiteProcessesForReviewAsync). d3.6.jsonl has
// one line per cycle. d3.7-suspended-takes-no-processor holds when, in each cycle, the site was
// suspended and its processor time gained over the 60 s is zero (the process times Windows keeps, in
// 100 ns units, which it updates by ticks of about 15.6 ms; the cycle count beside, for the report); it
// does not hold when the product left the site awake (d3.6-product-suspends-hidden-pinned-site says so
// apart). When the product suspended nothing by itself, one more cycle (d3.7-asked.jsonl) asks the engine
// as the D1.4 set-up does, so that what a suspended site takes is read all the same
// (d3.7-asked-suspension-takes-no-processor, beside the gate and not scored).
//
// The windows: the interface thread does nothing for 5 minutes; rest-started.jsonl gets a line as a
// window starts and rest.jsonl one (with its UTC start and end) as it ends, for the harness that reads the
// process tree from outside. After each window the walk waits up to 8 s for rest-verdict-<n>.txt in
// the output folder: "more" starts another window (the harness threw the last one away), "stop" ends the target.
// With no verdict the walk stops after three windows; it never takes more than four (the self-check's
// own time limit is 30 minutes).
//
// Counts, sizes and times only: no address, no title.
internal static class RestWalk
{
    public const string Slug = "rest";

    private const int WindowSeconds = 300;
    private const int MinWindows = 3;
    private const int MaxWindows = 4;
    private const int Cycles = 3;
    private const int HiddenSeconds = 60;
    private const int AwakeSettleMs = 5000;
    private const int VerdictWaitMs = 8000;

    public static async Task RunAsync(BrowserWalkContext context, BrowserWindow browser)
    {
        string folder = context.OutputFolder;
        string pages = Path.Combine(folder, "pages");
        Directory.CreateDirectory(pages);

        // ── Set-up: five tabs, two pinned sites opened then hidden ─────────────
        Guid first = browser.Session.Tabs[0].Id;
        for (int n = 2; n <= 5; n++)
            await browser.OpenTabAsync(await WritePageAsync(pages, $"rest-tab{n}.html", $"Rest tab {n}"));
        Guid siteA = await OpenPinnedAsync(browser, await WritePageAsync(pages, "rest-site-a.html", "Rest site A"));
        await OpenPinnedAsync(browser, await WritePageAsync(pages, "rest-site-b.html", "Rest site B"));
        await browser.SelectAsync(first);
        // What the product does by itself: no page is suspended here by the walk.
        await WaitUntil(() => browser.SuspendedCount >= 6, 10000);
        await Task.Delay(1000);
        int tabs = browser.Session.Tabs.Count, pinned = browser.Session.Pinned.Count, suspended = browser.SuspendedCount;
        bool shown = browser.Session.SelectedId == first;
        WalkChecks.Write(folder, "d3.1-setup-5-tabs-2-pinned-hidden", tabs == 5 && pinned == 2 && shown,
            $"tabs={tabs}; pinned={pinned}; the first tab is shown: {shown}; hidden pages suspended by the product within 10 s: {suspended} of 6 (the four hidden tabs and the two pinned sites)");
        context.Step("browser/rest set up");

        // ── D3.6 and D3.7: three cycles of pinned site A ───────────────────────
        var cycles = new List<Cycle>();
        for (int c = 1; c <= Cycles; c++)
        {
            Cycle cycle = await CycleAsync(browser, siteA, first, c);
            cycles.Add(cycle);
            await File.AppendAllTextAsync(Path.Combine(folder, "d3.6.jsonl"), cycle.ToJson() + Environment.NewLine);
            context.Step($"browser/rest cycle {c}");
        }
        bool read = cycles.All(c => c.Processes > 0 && c.AwakeWs > 0 && c.HiddenWs > 0 && c.Lost == 0);
        double worstPct = cycles.Count == 0 ? 0 : cycles.Max(c => c.Percent);
        WalkChecks.Write(folder, "d3.6-three-readings", read && cycles.Count == Cycles,
            string.Create(CultureInfo.InvariantCulture,
                $"value={worstPct:0.0}; readings={cycles.Count} (three cycles of one pinned site); processes of the site={string.Join("/", cycles.Select(c => c.Processes))}; other frames in them={string.Join("/", cycles.Select(c => c.OtherFrames))}; percent each={string.Join("/", cycles.Select(c => c.Percent.ToString("0.0", CultureInfo.InvariantCulture)))}"));
        int byProduct = cycles.Count(c => c.Suspended);
        WalkChecks.Write(folder, "d3.6-product-suspends-hidden-pinned-site", cycles.Count == Cycles && byProduct == Cycles,
            $"the hidden pinned site was suspended by the product alone, within 10 s of being hidden, in {byProduct} of {cycles.Count} cycles (the walk asked for nothing)");
        double worstGain = cycles.Count == 0 ? double.NaN : cycles.Max(c => c.GainMs);
        bool noCpu = cycles.Count == Cycles && cycles.All(c => c.Suspended && c.StillSuspended && c.Processes > 0 && c.Lost == 0 && c.GainTicks == 0);
        WalkChecks.Write(folder, "d3.7-suspended-takes-no-processor", noCpu,
            string.Create(CultureInfo.InvariantCulture,
                $"value={worstGain:0.000}; unit=ms of processor time over {HiddenSeconds} s, the worst of {cycles.Count} cycles; suspended by the product in {byProduct} and still after the minute in {cycles.Count(c => c.StillSuspended)}; gain each (ms)={string.Join("/", cycles.Select(c => c.GainMs.ToString("0.000", CultureInfo.InvariantCulture)))}; cycles gained each={string.Join("/", cycles.Select(c => c.GainCycles))}; processes lost={cycles.Sum(c => c.Lost)}"));

        // When the product did not suspend the site by itself, one more cycle asks the engine as the walks do
        // (SuspendHiddenAsync, the D1.4 set-up), so that what a suspended site takes is still read.
        if (byProduct < Cycles)
        {
            Cycle asked = await CycleAsync(browser, siteA, first, Cycles + 1, ask: true);
            await File.AppendAllTextAsync(Path.Combine(folder, "d3.7-asked.jsonl"), asked.ToJson() + Environment.NewLine);
            WalkChecks.Write(folder, "d3.7-asked-suspension-takes-no-processor", asked.Suspended && asked.StillSuspended && asked.Processes > 0 && asked.Lost == 0 && asked.GainTicks == 0,
                string.Create(CultureInfo.InvariantCulture,
                    $"value={asked.GainMs:0.000}; unit=ms of processor time over {HiddenSeconds} s; the walk asked the engine to suspend the site (the product had not); suspended={asked.Suspended}; still after the minute={asked.StillSuspended}; processes={asked.Processes}; cycles gained={asked.GainCycles}; processes lost={asked.Lost}"));
            context.Step("browser/rest asked cycle");
        }

        // Site B stayed hidden throughout: it is part of the rest below, as the four other tabs are.

        // ── The windows: nothing on the interface thread ───────────────────────
        int taken = 0;
        for (int i = 1; i <= MaxWindows; i++)
        {
            DateTime startUtc = DateTime.UtcNow;
            var clock = Stopwatch.StartNew();
            await File.AppendAllTextAsync(Path.Combine(folder, "rest-started.jsonl"),
                JsonSerializer.Serialize(new { window = i, startUtc = Utc(startUtc) }) + Environment.NewLine);
            await Task.Delay(TimeSpan.FromSeconds(WindowSeconds));
            while (clock.Elapsed.TotalSeconds < WindowSeconds) await Task.Delay(10);
            DateTime endUtc = DateTime.UtcNow;
            double seconds = clock.Elapsed.TotalSeconds;
            await File.AppendAllTextAsync(Path.Combine(folder, "rest.jsonl"),
                JsonSerializer.Serialize(new { window = i, startUtc = Utc(startUtc), endUtc = Utc(endUtc), seconds = Math.Round(seconds, 3) }) + Environment.NewLine);
            taken++;
            context.Step($"browser/rest window {i}");

            string? verdict = await VerdictAsync(folder, i);
            if (verdict == "stop" || (verdict is null && taken >= MinWindows)) break;
        }
        WalkChecks.Write(folder, "d3.1-windows-held", taken >= MinWindows,
            $"windows={taken}; seconds each={WindowSeconds}; the interface thread ran nothing during them; the stall probe was not started");

        context.Report.Surfaces.Add(await InstrumentWork.CaptureWindowFrameAsync(
            context.Run, browser, "browser", "rest", "The window after the rest", true, 0));
    }

    private static async Task<string?> VerdictAsync(string folder, int window)
    {
        string path = Path.Combine(folder, $"rest-verdict-{window}.txt");
        var clock = Stopwatch.StartNew();
        while (clock.ElapsedMilliseconds < VerdictWaitMs)
        {
            try
            {
                if (File.Exists(path))
                {
                    string text = (await File.ReadAllTextAsync(path)).Trim();
                    if (text is "more" or "stop") return text;
                }
            }
            catch (IOException) { }
            await Task.Delay(100);
        }
        return null;
    }

    private static async Task<Cycle> CycleAsync(BrowserWindow browser, Guid site, Guid other, int index, bool ask = false)
    {
        await browser.SelectAsync(site);
        await browser.WaitAnswersForReviewAsync(site);
        await Task.Delay(AwakeSettleMs);
        bool awake = browser.IsAwakeForReview(site);
        (int[] ids, int others) = await browser.SiteProcessesForReviewAsync(site);
        ProcessRead awakeRead = ProcessReads.Read(ids);
        DateTime startUtc = DateTime.UtcNow;

        await browser.SelectAsync(other);
        // The engine is the one that says the page is suspended; by the product alone, unless the walk asks.
        bool suspended;
        if (ask)
        {
            // The engine refuses while the page is still the visible one: asked again, as the D1.4 set-up does.
            var asking = Stopwatch.StartNew();
            while (browser.IsAwakeForReview(site) && asking.ElapsedMilliseconds < 10000)
            {
                try { await browser.SuspendHiddenAsync(); }
                catch (COMException) { }
                await Task.Delay(200);
            }
            suspended = !browser.IsAwakeForReview(site);
        }
        else suspended = await WaitUntil(() => !browser.IsAwakeForReview(site), 10000);
        await Task.Delay(1000);
        ProcessRead before = ProcessReads.Read(ids);
        await Task.Delay(TimeSpan.FromSeconds(HiddenSeconds));
        ProcessRead after = ProcessReads.Read(ids);
        bool still = !browser.IsAwakeForReview(site);
        DateTime endUtc = DateTime.UtcNow;

        // Only the processes read at both ends count in the gain; a lost one is counted apart.
        long gainTicks = 0, gainCycles = 0;
        int lost = 0;
        foreach (int id in ids)
        {
            if (before.Times.TryGetValue(id, out long t0) && after.Times.TryGetValue(id, out long t1)) gainTicks += t1 - t0;
            else lost++;
            if (before.Cycles.TryGetValue(id, out ulong c0) && after.Cycles.TryGetValue(id, out ulong c1)) gainCycles += (long)(c1 - c0);
        }
        return new Cycle(index, startUtc, endUtc, awake, ids.Length, others, suspended, still,
            awakeRead.PrivateWorkingSet, after.PrivateWorkingSet, awakeRead.Commit, after.Commit, gainTicks, gainCycles, lost);
    }

    private static async Task<Guid> OpenPinnedAsync(BrowserWindow browser, Uri page)
    {
        Guid id = await browser.OpenTabAsync(page);
        browser.PinTab(id);
        await browser.WaitAnswersForReviewAsync(id);
        return id;
    }

    private static async Task<Uri> WritePageAsync(string folder, string name, string title)
    {
        string path = Path.Combine(folder, name);
        await File.WriteAllTextAsync(path,
            $"<!doctype html><html><head><meta charset=\"utf-8\"><title>{title}</title><link rel=\"icon\" href=\"data:,\"></head>"
            + $"<body style=\"margin:0;background:#34495e;color:#fff;font-family:Segoe UI,sans-serif\"><h1 style=\"padding:48px\">{title}</h1></body></html>");
        return new Uri(path);
    }

    private static async Task<bool> WaitUntil(Func<bool> condition, int timeoutMs)
    {
        var clock = Stopwatch.StartNew();
        while (!condition())
        {
            if (clock.ElapsedMilliseconds > timeoutMs) return false;
            await Task.Delay(50);
        }
        return true;
    }

    private static string Utc(DateTime t) => t.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);

    private sealed record Cycle(
        int Index, DateTime StartUtc, DateTime EndUtc, bool AwakeAtStart, int Processes, int OtherFrames, bool Suspended, bool StillSuspended,
        long AwakeWs, long HiddenWs, long AwakeCommit, long HiddenCommit, long GainTicks, long GainCycles, int Lost)
    {
        public double Percent => AwakeWs > 0 ? 100.0 * HiddenWs / AwakeWs : 0;

        // Windows keeps process times in 100 ns units.
        public double GainMs => GainTicks / 10000.0;

        public string ToJson() => JsonSerializer.Serialize(new
        {
            cycle = Index,
            startUtc = Utc(StartUtc),
            endUtc = Utc(EndUtc),
            awakeAtStart = AwakeAtStart,
            processes = Processes,
            otherFrames = OtherFrames,
            suspended = Suspended,
            stillSuspended = StillSuspended,
            awakePrivateWorkingSetBytes = AwakeWs,
            hiddenPrivateWorkingSetBytes = HiddenWs,
            percent = Math.Round(Percent, 2),
            awakeCommitBytes = AwakeCommit,
            hiddenCommitBytes = HiddenCommit,
            cpuGainMs = Math.Round(GainMs, 3),
            cpuGainCycles = GainCycles,
            lost = Lost,
        });
    }
}

// What one reading of a set of processes holds: the sums of what could be read, and by process the times
// (100 ns units, kernel plus user) and the cycle counts, so that a gain is made of the processes read at both ends.
internal sealed record ProcessRead(long PrivateWorkingSet, long Commit, Dictionary<int, long> Times, Dictionary<int, ulong> Cycles);

// Process readings through the handle's least right (PROCESS_QUERY_LIMITED_INFORMATION), which the engine's
// sandboxed processes allow their broker's user. A process that cannot be opened is left out of the read.
internal static class ProcessReads
{
    private const uint QueryLimited = 0x1000;

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryCountersEx2
    {
        public uint Cb;
        public uint PageFaultCount;
        public nuint PeakWorkingSetSize;
        public nuint WorkingSetSize;
        public nuint QuotaPeakPagedPoolUsage;
        public nuint QuotaPagedPoolUsage;
        public nuint QuotaPeakNonPagedPoolUsage;
        public nuint QuotaNonPagedPoolUsage;
        public nuint PagefileUsage;
        public nuint PeakPagefileUsage;
        public nuint PrivateUsage;
        public nuint PrivateWorkingSetSize;
        public ulong SharedCommitUsage;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, int id);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr handle);

    [DllImport("kernel32.dll", EntryPoint = "K32GetProcessMemoryInfo", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetProcessMemoryInfo(IntPtr process, ref MemoryCountersEx2 counters, uint size);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetProcessTimes(IntPtr process, out long creation, out long exit, out long kernel, out long user);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool QueryProcessCycleTime(IntPtr process, out ulong cycles);

    public static ProcessRead Read(IEnumerable<int> ids)
    {
        long workingSet = 0, commit = 0;
        var times = new Dictionary<int, long>();
        var cycles = new Dictionary<int, ulong>();
        foreach (int id in ids)
        {
            IntPtr handle = OpenProcess(QueryLimited, false, id);
            if (handle == IntPtr.Zero) continue;
            try
            {
                var counters = new MemoryCountersEx2 { Cb = (uint)Marshal.SizeOf<MemoryCountersEx2>() };
                if (!GetProcessMemoryInfo(handle, ref counters, counters.Cb)) continue;
                if (!GetProcessTimes(handle, out _, out _, out long kernel, out long user)) continue;
                workingSet += (long)counters.PrivateWorkingSetSize;
                commit += (long)counters.PrivateUsage;
                times[id] = kernel + user;
                if (QueryProcessCycleTime(handle, out ulong used)) cycles[id] = used;
            }
            finally { CloseHandle(handle); }
        }
        return new ProcessRead(workingSet, commit, times, cycles);
    }
}
