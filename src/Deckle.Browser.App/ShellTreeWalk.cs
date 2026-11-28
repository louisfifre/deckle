using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Deckle.Browser.Views;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace Deckle.Browser.App;

// The shell's visual tree, read as drawn, for four rules of the quality rubric:
//
//   D2.11  nothing in the shell moves without a gesture: the places of the tab lines and the
//          pinned tiles, before and after a title arrives, an icon arrives, the media card
//          appears and a page loads in a hidden tab (four checks, d2.11-still-when-...).
//   D4.2   the elements the shell declares, off the 4 epx grid, off the corner radii (8 for a
//          top-level surface, 4 for a control) or off the type ramp, in the open panel, full,
//          dark then light: d4.2-off-grid-or-ramp with value=<elements off>, the list in
//          tree-d4.2.json.
//   D4.5   in each panel state (open, rail, narrow) at its smallest and its largest window, the
//          panel full (40 tabs of 120-character titles, 12 pinned sites): nothing overlaps,
//          nothing is cut without an ellipsis and a tooltip, the pinned grid reflows.
//   D4.11  every tab line shows a handle on its edge.
//
// What counts as an element of the shell (D4.2, D4.5, D4.11). A control's template is WinUI's;
// what its template shows of the shell's own content (a button's icon, a list line's data
// template) is the shell's. The rule: an element is the shell's when it is not below a control's
// template root, or is below a content presenter in it (see ChildInTemplate), whatever its name
// or type. That takes in the unnamed text blocks and icons of the tab line, which the
// type ramp needs, and leaves out the NavigationView's, the buttons' and the list's own parts.
// The web view and what it draws are never read.
//
// Sizes. The window's size is physical pixels: ResizeForReview takes epx. The narrow state is the
// NavigationPane's: a window whose content is narrower than 641 epx. The open and the rail
// states exist only above that width, so their smallest window is the narrowest that is still
// docked, found by trial; the narrow state's smallest is the window's own minimum (400 x 400),
// its largest the widest that is still narrow, as tall as the work area. The largest window of
// open and rail is the work area of the display nearest the off-screen window.
//
// Nothing here presses a key, moves a pointer or touches the system: the window is resized as a
// person drags its edge, the theme is the root element's own RequestedTheme, and the audio the
// walk plays is a -61 dBFS tone on a view that is muted.
//
// Every check is written whatever its result; a phase that throws writes its checks as failed
// with the exception's type, and the walk throws at its end.
internal static class ShellTreeWalk
{
    private const string Host = "tree.test";
    private const string Origin = "https://tree.test";
    private const int TabCount = 40;
    private const int PinnedCount = 12;
    private const int TitleLength = 120;

    // The type ramp of Windows 11: font size and line height, in epx.
    private static readonly (double Size, double Line)[] Ramp =
        [(12, 16), (14, 20), (18, 24), (20, 28), (28, 36), (40, 52), (68, 92)];

    // The top-level surfaces the shell places on the window's ground: 8 epx corners.
    private static readonly HashSet<string> TopLevelSurfaces = ["PageCard", "MediaCard", "FindBar"];

    // The glyphs that say a line can be grabbed: Segoe MDL2's gripper bars.
    private static readonly string[] HandleGlyphs = ["", ""];

    private const double Tolerance = 0.01;

    // The width from which the navigation pane is docked (NavigationPane.DefaultDockedFromWidth).
    private const int DockedFromWidth = 641;

    private const int ToneAmplitude = 30; // of 32767: about -61 dBFS

    private sealed record Place(double X, double Y, double W, double H);

    private sealed record Off(string Theme, string Type, string Name, string Property, string Value);

    public static async Task RunAsync(BrowserWalkContext context, BrowserWindow browser)
    {
        string folder = context.OutputFolder;
        var walkClock = Stopwatch.StartNew();
        string pages = Path.Combine(folder, "tree-pages");
        Directory.CreateDirectory(pages);
        WritePages(pages);
        browser.MapVirtualHost(Host, pages);

        FrameworkElement root = browser.ContentRoot;
        bool suspends = browser.SuspendsHidden;
        browser.SuspendsHidden = false;
        var errors = new List<string>();
        var written = new HashSet<string>();

        void Record(string name, bool holds, string detail)
        {
            written.Add(name);
            WalkChecks.Write(folder, name, holds, detail);
        }

        async Task Phase(string what, string[] names, Func<Task> body)
        {
            try { await body(); }
            catch (Exception ex)
            {
                errors.Add($"{what}: {ex.GetType().Name}");
                foreach (string name in names.Where(n => !written.Contains(n)))
                    Record(name, false, $"not seen: {what} stopped with {ex.GetType().Name}");
            }
        }

        try
        {
            browser.SetPaneOpen(true);
            browser.ResizeForReview(1280, 860);
            await SettleAsync(500);

            await Phase("d2.11", ["d2.11-still-when-title-arrives", "d2.11-still-when-icon-arrives",
                "d2.11-still-when-media-card-appears", "d2.11-still-when-page-loads"],
                () => StillnessAsync(browser, root, Record));
            context.Step("browser/shell-tree d2.11");

            bool full = false;
            await Phase("panel-full", [], async () =>
            {
                await FillPanelAsync(browser);
                full = true;
            });
            context.Step("browser/shell-tree panel full");

            if (full)
            {
                await Phase("d4.2", ["d4.2-off-grid-or-ramp"], () => GridAndRampAsync(browser, root, folder, Record));
                context.Step("browser/shell-tree d4.2");

                string[] names =
                [
                    "d4.5-pinned-grid-reflows", "d4.11-every-tab-line-has-handle",
                    .. new[] { "open", "rail", "narrow" }.SelectMany(s => new[] { "smallest", "largest" }
                        .SelectMany(z => new[] { $"d4.5-no-overlap-{s}-{z}", $"d4.5-cut-with-ellipsis-and-tooltip-{s}-{z}" })),
                ];
                await Phase("d4.5", names, () => StatesAsync(browser, root, folder, Record));
                context.Step("browser/shell-tree d4.5");
            }
            else
            {
                foreach (string name in new[] { "d4.2-off-grid-or-ramp", "d4.5-pinned-grid-reflows", "d4.11-every-tab-line-has-handle" })
                    if (!written.Contains(name)) Record(name, false, "not seen: the panel could not be filled");
            }
        }
        finally
        {
            root.RequestedTheme = ElementTheme.Default;
            browser.SetPaneOpen(true);
            browser.ResizeForReview(1280, 860);
            browser.SuspendsHidden = suspends;
            await CloseTabsAsync(browser);
            await File.AppendAllTextAsync(Path.Combine(folder, "measures.txt"), string.Create(CultureInfo.InvariantCulture,
                $"shell-tree walk: {walkClock.Elapsed.TotalSeconds:0.0} s{Environment.NewLine}"));
        }

        if (errors.Count > 0) throw new InvalidOperationException("shell-tree: " + string.Join("; ", errors));
    }

    // ── D2.11 ────────────────────────────────────────────────────────────────

    private static async Task StillnessAsync(BrowserWindow browser, FrameworkElement root, Action<string, bool, string> record)
    {
        var seen = new List<Guid>();
        Guid[] pinned =
        [
            await browser.OpenTabAsync(new Uri(Origin + "/pin1.html")),
            await browser.OpenTabAsync(new Uri(Origin + "/pin2.html")),
        ];
        foreach (Guid id in pinned) browser.PinTab(id);
        Guid hidden = await browser.OpenTabAsync(new Uri(Origin + "/hid1.html"));
        Guid audio = await browser.OpenTabAsync(new Uri(Origin + "/audio.html"));
        browser.SetMutedForReview(audio, true);
        Guid late = await browser.OpenTabAsync(new Uri(Origin + "/late.html"));
        seen.AddRange([hidden, audio, late]);
        await SettleAsync(800);

        // 1. A title arrives late.
        await Event("d2.11-still-when-title-arrives", async () =>
        {
            await browser.ExecuteScriptAsync("setTimeout(function () { document.title = 'A title that arrived late'; }, 500); 0");
            bool arrived = await UntilAsync(() => browser.ShownTitleForReview == "A title that arrived late", 6000);
            return arrived;
        });

        // 2. An icon arrives late.
        await Event("d2.11-still-when-icon-arrives", async () =>
        {
            await browser.ExecuteScriptAsync(
                "setTimeout(function () { var l = document.createElement('link'); l.rel = 'icon'; "
                + "l.href = 'data:image/svg+xml,%3Csvg xmlns=%27http://www.w3.org/2000/svg%27 width=%2732%27 height=%2732%27%3E%3Ccircle cx=%2716%27 cy=%2716%27 r=%2714%27 fill=%27%23c0392b%27/%3E%3C/svg%3E'; "
                + "document.head.appendChild(l); }, 500); 0");
            return await UntilAsync(() => LineHasIcon(browser, late), 6000);
        });

        // 3. A page loads in a hidden tab: its own timer, set while it is shown, goes to a second page.
        await browser.SelectAsync(hidden);
        int loadsBefore = browser.CompletedNavigationsForReview;
        await browser.ExecuteScriptAsync("setTimeout(function () { location.href = 'hid2.html'; }, 900); 0");
        await browser.SelectAsync(late);
        await Event("d2.11-still-when-page-loads", async () =>
            await UntilAsync(() => browser.CompletedNavigationsForReview > loadsBefore
                && browser.PanelLabelsForReview(hidden).FirstOrDefault() == "Tree hidden two", 8000),
            preSettle: 0);

        // 4. The media card appears: the muted page starts its tone.
        await browser.SelectAsync(audio);
        await SettleAsync(500);
        bool cardShownBefore = browser.MediaCardShownForReview;
        await Event("d2.11-still-when-media-card-appears", async () =>
        {
            await browser.ExecuteScriptAsync("document.getElementById('a').play(); 0");
            bool shown = await UntilAsync(() => browser.MediaCardShownForReview, 4000);
            if (!shown)
            {
                await browser.CallDevToolsForReviewAsync("Runtime.evaluate",
                    "{\"expression\":\"document.getElementById('a').play()\",\"userGesture\":true,\"awaitPromise\":true}");
                shown = await UntilAsync(() => browser.MediaCardShownForReview, 8000);
            }
            if (shown) await UntilAsync(() => browser.MediaReadForReview, 4000);
            return shown;
        }, postSettle: 900, extra: () => $"cardShownBefore={cardShownBefore} cardHeightEpx={browser.MediaCardForReview.ActualHeight.ToString("0.0", CultureInfo.InvariantCulture)}");
        browser.ClickMediaCloseForReview();
        await SettleAsync(400);

        async Task Event(string check, Func<Task<bool>> happen, int preSettle = 200, int postSettle = 300, Func<string>? extra = null)
        {
            try
            {
                if (preSettle > 0) await SettleAsync(preSettle);
                (List<Place?> linesBefore, List<Place?> tilesBefore, Place? listBefore, Place? gridBefore) = Snapshot(browser, root);
                bool happened = await happen();
                await SettleAsync(postSettle);
                (List<Place?> linesAfter, List<Place?> tilesAfter, Place? listAfter, Place? gridAfter) = Snapshot(browser, root);

                (int movedLines, int comparedLines, double maxLine) = Compare(linesBefore, linesAfter);
                (int movedTiles, int comparedTiles, double maxTile) = Compare(tilesBefore, tilesAfter);
                double listDelta = Moved(listBefore, listAfter);
                double gridDelta = Moved(gridBefore, gridAfter);
                bool countsSame = linesBefore.Count == linesAfter.Count && tilesBefore.Count == tilesAfter.Count;
                bool still = movedLines == 0 && movedTiles == 0 && listDelta < 1 && gridDelta < 1;
                double listHeight = (listAfter?.H ?? 0) - (listBefore?.H ?? 0);
                string detail = string.Create(CultureInfo.InvariantCulture,
                    $"eventSeen={happened}; lines={comparedLines} movedLines={movedLines} maxLineDeltaEpx={maxLine:0.0}; tiles={comparedTiles} movedTiles={movedTiles} maxTileDeltaEpx={maxTile:0.0}; ");
                detail += string.Create(CultureInfo.InvariantCulture,
                    $"listTopLeftDeltaEpx={listDelta:0.0} gridTopLeftDeltaEpx={gridDelta:0.0} listHeightDeltaEpx={listHeight:0.0}; lineCountsSame={countsSame}");
                if (extra is not null) detail += "; " + extra();
                record(check, happened && countsSame && still, detail);
            }
            catch (Exception ex)
            {
                record(check, false, $"not seen: {ex.GetType().Name}");
            }
        }

    }

    private static (List<Place?> Lines, List<Place?> Tiles, Place? List, Place? Grid) Snapshot(BrowserWindow browser, FrameworkElement root)
    {
        ListView list = browser.TabListForReview;
        var lines = new List<Place?>();
        for (int i = 0; i < list.Items.Count; i++)
            lines.Add(list.ContainerFromIndex(i) is FrameworkElement line ? PlaceOf(line, root) : null);

        ItemsRepeater? repeater = FindAll<ItemsRepeater>(browser.PinnedGridForReview).FirstOrDefault();
        var tiles = new List<Place?>();
        int pinned = browser.PinnedOrderForReview.Count;
        for (int i = 0; i < pinned; i++)
            tiles.Add(repeater?.TryGetElement(i) is FrameworkElement tile ? PlaceOf(tile, root) : null);

        return (lines, tiles, PlaceOf(list, root), PlaceOf(browser.PinnedGridForReview, root));
    }

    private static (int Moved, int Compared, double Max) Compare(List<Place?> before, List<Place?> after)
    {
        int moved = 0, compared = 0;
        double max = 0;
        for (int i = 0; i < Math.Min(before.Count, after.Count); i++)
        {
            if (before[i] is not { } a || after[i] is not { } b) continue;
            compared++;
            double delta = Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));
            max = Math.Max(max, delta);
            if (delta >= 1) moved++;
        }
        return (moved, compared, max);
    }

    private static double Moved(Place? before, Place? after) =>
        before is null || after is null ? double.PositiveInfinity : Math.Max(Math.Abs(before.X - after.X), Math.Abs(before.Y - after.Y));

    private static bool LineHasIcon(BrowserWindow browser, Guid id)
    {
        ListView list = browser.TabListForReview;
        int index = browser.TabOrderForReview.ToList().IndexOf(id);
        return index >= 0
            && list.ContainerFromIndex(index) is DependencyObject line
            && FindAll<Image>(line).Any(i => i.Visibility == Visibility.Visible && i.Source is not null);
    }

    // ── The panel, full ──────────────────────────────────────────────────────

    // Forty tab lines whose titles run to 120 characters and twelve pinned sites, as a restored
    // session makes them (no page loaded for each). What the panel held before is closed.
    private static async Task FillPanelAsync(BrowserWindow browser)
    {
        IReadOnlyList<Guid> old = browser.TabOrderForReview;
        int pinnedNow = browser.PinnedOrderForReview.Count;
        var added = new List<Guid>();
        for (int i = 0; i < TabCount; i++)
            added.Add(browser.AddTabEntryForReview(new Uri($"{Origin}/entry.html?n={i}"), LongTitle(i)));
        for (int i = pinnedNow; i < PinnedCount; i++)
            browser.AddPinnedEntryTitledForReview(new Uri($"{Origin}/pin.html?n={i}"), $"Pinned site {i + 1}");
        // The selection goes to a restored line (its page is a local one), then what was there closes.
        await browser.SelectAsync(added[0]);
        foreach (Guid id in old) browser.CloseTab(id);
        await SettleAsync(500);
    }

    private static string LongTitle(int index)
    {
        const string filler = "The quick brown fox jumps over the lazy dog while this tab keeps a title far longer than the panel is wide, and says all of it in its tooltip. ";
        string head = $"Tab {index + 1:00} - ";
        return (head + filler).Substring(0, TitleLength);
    }

    private static async Task CloseTabsAsync(BrowserWindow browser)
    {
        try
        {
            Guid? shown = browser.Session.SelectedId;
            foreach (Guid id in browser.TabOrderForReview.Where(i => i != shown).ToList()) browser.CloseTab(id);
            if (shown is { } last) browser.CloseTab(last);
            await Task.Delay(200);
        }
        catch (Exception)
        {
            // The walk's own tidying: the checks are written already.
        }
    }

    // ── D4.2 ─────────────────────────────────────────────────────────────────

    private static async Task GridAndRampAsync(BrowserWindow browser, FrameworkElement root, string folder, Action<string, bool, string> record)
    {
        browser.SetPaneOpen(true);
        browser.ResizeForReview(1280, 860);
        await SettleAsync(400);

        var all = new List<Off>();
        var distinct = new HashSet<object>(ReferenceEqualityComparer.Instance);
        var perTheme = new Dictionary<string, int>();
        int examined = 0;
        foreach ((string theme, ElementTheme value) in new[] { ("dark", ElementTheme.Dark), ("light", ElementTheme.Light) })
        {
            root.RequestedTheme = value;
            await SettleAsync(450);
            var offThisTheme = new HashSet<object>(ReferenceEqualityComparer.Instance);
            foreach (FrameworkElement fe in Shell(root, root))
            {
                examined++;
                List<Off> found = Examine(fe, theme);
                if (found.Count == 0) continue;
                all.AddRange(found);
                offThisTheme.Add(fe);
                distinct.Add(fe);
            }
            perTheme[theme] = offThisTheme.Count;
        }
        root.RequestedTheme = ElementTheme.Default;
        await File.WriteAllTextAsync(Path.Combine(folder, "tree-d4.2-sample.txt"), Sample(browser));

        int groups = all.Select(o => (o.Type, o.Name, o.Property)).Distinct().Count();
        var json = new
        {
            rule = "D4.2",
            state = "open, panel full, 1280 x 860 epx",
            elementsOff = distinct.Count,
            elementsOffDark = perTheme["dark"],
            elementsOffLight = perTheme["light"],
            elementsExamined = examined,
            findings = all.Select(o => new { o.Theme, o.Type, o.Name, o.Property, o.Value }),
        };
        await File.WriteAllTextAsync(Path.Combine(folder, "tree-d4.2.json"),
            JsonSerializer.Serialize(json, new JsonSerializerOptions { WriteIndented = true }));

        record("d4.2-off-grid-or-ramp", distinct.Count == 0, string.Create(CultureInfo.InvariantCulture,
            $"value={distinct.Count}; dark={perTheme["dark"]} light={perTheme["light"]}; findings={all.Count} groups={groups}; examinedPerTheme={examined / 2}; tabLines={browser.TabOrderForReview.Count} pinned={browser.PinnedOrderForReview.Count}"));
    }

    // One tab line, one pinned tile and the media card as the walk reads them: depth, type, name,
    // size, and whether the walk counts the element as the shell's (S) or a template's (t).
    private static string Sample(BrowserWindow browser)
    {
        var text = new StringBuilder();
        void Dump(DependencyObject node, bool inTemplate, int depth)
        {
            if (node is FrameworkElement fe)
            {
                text.Append(new string(' ', depth * 2)).Append(IsShellNode(fe, inTemplate) ? "S " : "t ").Append(fe.GetType().Name);
                if (!string.IsNullOrEmpty(fe.Name)) text.Append(' ').Append(fe.Name);
                text.AppendLine(string.Create(CultureInfo.InvariantCulture, $" {fe.ActualWidth:0.##}x{fe.ActualHeight:0.##} {fe.Visibility}"));
            }
            int count = VisualTreeHelper.GetChildrenCount(node);
            for (int i = 0; i < count; i++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(node, i);
                Dump(child, ChildInTemplate(node, inTemplate, child), depth + 1);
            }
        }
        // The state at a node deep in the tree is found by walking from the root to it.
        bool StateAt(DependencyObject target)
        {
            var path = new List<DependencyObject>();
            for (DependencyObject? n = target; n is not null; n = VisualTreeHelper.GetParent(n)) path.Insert(0, n);
            bool state = false;
            for (int i = 0; i + 1 < path.Count; i++) state = ChildInTemplate(path[i], state, path[i + 1]);
            return state;
        }
        if (browser.TabListForReview.ContainerFromIndex(0) is FrameworkElement line)
        {
            text.AppendLine("tab line 0:");
            Dump(line, StateAt(line), 1);
        }
        if (FindAll<ItemsRepeater>(browser.PinnedGridForReview).FirstOrDefault()?.TryGetElement(0) is FrameworkElement tile)
        {
            text.AppendLine("pinned tile 0:");
            Dump(tile, StateAt(tile), 1);
        }
        return text.ToString();
    }

    private static List<Off> Examine(FrameworkElement fe, string theme)
    {
        var found = new List<Off>();
        string type = fe.GetType().Name;
        string name = fe.Name ?? "";
        void Add(string property, string value) => found.Add(new Off(theme, type, name, property, value));
        static string N(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);

        if (fe.ActualWidth <= 0 || fe.ActualHeight <= 0) return found;

        if (!OnGrid(fe.ActualWidth)) Add("ActualWidth", N(fe.ActualWidth));
        if (!OnGrid(fe.ActualHeight)) Add("ActualHeight", N(fe.ActualHeight));
        if (VisualTreeHelper.GetParent(fe) is FrameworkElement parent)
        {
            try
            {
                Point at = fe.TransformToVisual(parent).TransformPoint(new Point(0, 0));
                if (!OnGrid(at.X)) Add("OffsetX", N(at.X));
                if (!OnGrid(at.Y)) Add("OffsetY", N(at.Y));
            }
            catch (ArgumentException)
            {
                // Not in the same tree: no place to read.
            }
        }

        Thickness margin = fe.Margin;
        if (!OnGrid(margin)) Add("Margin", $"{N(margin.Left)},{N(margin.Top)},{N(margin.Right)},{N(margin.Bottom)}");
        Thickness? padding = fe switch
        {
            Control c => c.Padding,
            Border b => b.Padding,
            Grid g => g.Padding,
            StackPanel s => s.Padding,
            TextBlock t => t.Padding,
            ContentPresenter p => p.Padding,
            _ => null,
        };
        if (padding is { } pad && !OnGrid(pad)) Add("Padding", $"{N(pad.Left)},{N(pad.Top)},{N(pad.Right)},{N(pad.Bottom)}");

        CornerRadius? radius = fe switch
        {
            Control c => c.CornerRadius,
            Border b => b.CornerRadius,
            Grid g => g.CornerRadius,
            StackPanel s => s.CornerRadius,
            ContentPresenter p => p.CornerRadius,
            _ => null,
        };
        if (radius is { } r)
        {
            bool topLevel = TopLevelSurfaces.Contains(name);
            double expected = topLevel ? 8 : 4;
            bool uniform = r.TopLeft == r.TopRight && r.TopLeft == r.BottomRight && r.TopLeft == r.BottomLeft;
            bool zero = r.TopLeft == 0 && uniform;
            // A top-level surface must have its 8; any other element that rounds must round by 4
            // (a square one, such as a list or a grid, asks nothing).
            bool wrong = topLevel ? !(uniform && r.TopLeft == expected) : !(zero || (uniform && r.TopLeft == expected));
            if (wrong) Add("CornerRadius", $"{N(r.TopLeft)},{N(r.TopRight)},{N(r.BottomRight)},{N(r.BottomLeft)} (expected {N(expected)})");
        }

        if (fe is TextBlock text)
        {
            (double Size, double Line)? step = Ramp.Cast<(double, double)?>().FirstOrDefault(s => Math.Abs(s!.Value.Item1 - text.FontSize) < Tolerance);
            if (step is null) Add("FontSize", N(text.FontSize));
            else if (text.LineHeight > 0 && Math.Abs(text.LineHeight - step.Value.Line) >= Tolerance)
                Add("LineHeight", $"{N(text.LineHeight)} (for {N(text.FontSize)} the ramp has {N(step.Value.Line)})");
        }
        return found;
    }

    private static bool OnGrid(double value) => Math.Abs(value / 4 - Math.Round(value / 4)) * 4 <= Tolerance;

    private static bool OnGrid(Thickness t) => OnGrid(t.Left) && OnGrid(t.Top) && OnGrid(t.Right) && OnGrid(t.Bottom);

    // ── D4.5 and D4.11 ───────────────────────────────────────────────────────

    private static async Task StatesAsync(BrowserWindow browser, FrameworkElement root, string folder, Action<string, bool, string> record)
    {
        double scale = root.XamlRoot?.RasterizationScale ?? 1.0;
        int largestWidth = 2560, largestHeight = 1440;
        try
        {
            Windows.Graphics.RectInt32 work = DisplayArea.GetFromWindowId(browser.AppWindow.Id, DisplayAreaFallback.Nearest).WorkArea;
            if (work.Width > 0 && work.Height > 0)
            {
                largestWidth = (int)(work.Width / scale);
                largestHeight = (int)(work.Height / scale);
            }
        }
        catch (Exception)
        {
            // The sizes stay 2560 x 1440 when the work area cannot be read.
        }

        // The narrowest window that is still docked: the window's frame takes a few epx of the width
        // the pane measures, so the frame is read from a first resize and the width checked by trial.
        browser.SetPaneOpen(true);
        browser.ResizeForReview(DockedFromWidth, 400);
        await SettleAsync(250, 2);
        int docked = DockedFromWidth + Math.Max(0, (int)Math.Ceiling(DockedFromWidth - root.ActualWidth));
        for (int tries = 0; tries < 8; tries++)
        {
            browser.ResizeForReview(docked, 400);
            await SettleAsync(250, 2);
            if (!browser.PaneOverPageForReview) break;
            docked += 2;
        }
        // The widest that is still narrow: one epx less than the docked one, by trial.
        int narrowWidest = docked - 1;
        for (int tries = 0; tries < 4; tries++)
        {
            browser.ResizeForReview(narrowWidest, 400);
            await SettleAsync(250, 2);
            if (browser.PaneOverPageForReview) break;
            narrowWidest -= 2;
        }
        var sizes = new Dictionary<string, (int W, int H)>
        {
            ["open-smallest"] = (docked, 400),
            ["open-largest"] = (largestWidth, largestHeight),
            ["rail-smallest"] = (docked, 400),
            ["rail-largest"] = (largestWidth, largestHeight),
            ["narrow-smallest"] = (400, 400),
            ["narrow-largest"] = (narrowWidest, largestHeight),
        };

        var perRow = new Dictionary<string, (int PerRow, double GridWidth, int Tiles, int Outside, double GridHeight)>();
        var overlapsByState = new Dictionary<string, List<string>>();
        var gridAt = new Dictionary<string, string>();
        var cutsByState = new Dictionary<string, List<string>>();
        foreach ((string key, (int w, int h)) in sizes)
        {
            string state = key[..key.IndexOf('-')];
            browser.ResizeForReview(w, h);
            await SettleAsync(200, 2);
            browser.SetPaneOpen(state != "rail");
            await SettleAsync(400, 3);
            await UntilAsync(() => Tiles(browser).Tiles >= Math.Min(browser.PinnedOrderForReview.Count, state == "rail" ? 5 : PinnedCount), 1500);
            bool reached = state switch
            {
                "open" => browser.PaneOpenForReview && !browser.PaneOverPageForReview,
                "rail" => !browser.PaneOpenForReview && !browser.PaneOverPageForReview,
                _ => browser.PaneOpenForReview && browser.PaneOverPageForReview,
            };
            string where = string.Create(CultureInfo.InvariantCulture,
                $"state={state} reached={reached} window={w}x{h}epx open={browser.PaneOpenForReview} overPage={browser.PaneOverPageForReview}");

            FrameworkElement panel = browser.PanelRootForReview;
            (int overlaps, int parents, int siblings, List<string> overlapList) = Overlaps(panel, root);
            overlapsByState[key] = overlapList;
            record($"d4.5-no-overlap-{key}", reached && overlaps == 0,
                $"{where}; overlappingPairs={overlaps} siblingGroupsRead={parents} siblingsRead={siblings} panelWidthEpx={panel.ActualWidth.ToString("0.#", CultureInfo.InvariantCulture)}");

            (int blocks, int cut, int bad, int noEllipsis, int noTooltip, List<string> badList) = Cuts(panel, root);
            cutsByState[key] = badList;
            record($"d4.5-cut-with-ellipsis-and-tooltip-{key}", reached && bad == 0,
                $"{where}; textBlocks={blocks} cut={cut} cutWithoutGoodTreatment={bad} withoutEllipsis={noEllipsis} withoutTooltip={noTooltip}");

            perRow[key] = Tiles(browser);
            try
            {
                Directory.CreateDirectory(Path.Combine(folder, "captures"));
                await InstrumentWork.CaptureWindowContentAsync(browser, Path.Combine(folder, "captures", $"shell-tree-{key}.png"));
            }
            catch (Exception)
            {
                // The picture is evidence beside the checks, not one of them.
            }
            if (BoundsIn(browser.PinnedGridForReview, root) is { } at)
                gridAt[key] = string.Create(CultureInfo.InvariantCulture, $"{at.Left:0.#},{at.Top:0.#} {at.Width:0.#}x{at.Height:0.#}; window content {root.ActualWidth:0.#}x{root.ActualHeight:0.#}");

            if (key == "open-largest") TabHandles(browser, record, reached);
        }

        await File.WriteAllTextAsync(Path.Combine(folder, "tree-d4.5.json"), JsonSerializer.Serialize(
            new { sizesEpx = sizes.ToDictionary(s => s.Key, s => $"{s.Value.W}x{s.Value.H}"), pinnedGridAt = gridAt, overlaps = overlapsByState, cutsWithoutEllipsisOrTooltip = cutsByState },
            new JsonSerializerOptions { WriteIndented = true }));

        // The grid reflows: its tiles per row follow its width, and no tile leaves it.
        var states = perRow.ToList();
        bool outsideNone = states.All(s => s.Value.Outside == 0);
        bool tilesSeen = states.All(s => s.Value.Tiles > 0);
        // UniformGridLayout: columns = floor((width + spacing) / (min item width + spacing)), at least 1;
        // the open and narrow panel's tiles are at least 64 wide, the rail's 36. The first row must
        // hold that many tiles (a grid that realised fewer than it has room for shows tiles missing).
        bool followsWidth = states.All(s =>
        {
            double minWidth = s.Key.StartsWith("rail", StringComparison.Ordinal) ? 36 : 64;
            int expected = Math.Max(1, (int)Math.Floor((s.Value.GridWidth + 6) / (minWidth + 6)));
            return s.Value.PerRow == Math.Min(expected, browser.PinnedOrderForReview.Count);
        });
        bool changes = states.Select(s => s.Value.PerRow).Distinct().Count() > 1;
        string list = string.Join(" ", states.Select(s => string.Create(CultureInfo.InvariantCulture,
            $"{s.Key}=gridWidth{s.Value.GridWidth:0.#}:gridHeight{s.Value.GridHeight:0.#}:perRow{s.Value.PerRow}:tiles{s.Value.Tiles}:outside{s.Value.Outside}")));
        record("d4.5-pinned-grid-reflows", outsideNone && tilesSeen && followsWidth && changes,
            $"{list}; perRowChangesWithWidth={changes} perRowMatchesWidth={followsWidth} noTileOutside={outsideNone}");
    }

    // Pairs of visible sibling elements of the shell, anywhere under the panel, whose bounds meet by 1 epx or more.
    private static (int Pairs, int Parents, int Siblings, List<string> Which) Overlaps(FrameworkElement panel, FrameworkElement root)
    {
        int pairs = 0, parents = 0, siblings = 0;
        var which = new List<string>();
        static string Who(FrameworkElement e) => e.GetType().Name + (string.IsNullOrEmpty(e.Name) ? "" : "#" + e.Name);
        void Visit(DependencyObject parent, bool inTemplate)
        {
            if (parent is FrameworkElement { Visibility: not Visibility.Visible } or WebView2) return;
            var kids = new List<(FrameworkElement El, Rect Box)>();
            int count = VisualTreeHelper.GetChildrenCount(parent);
            for (int i = 0; i < count; i++)
            {
                DependencyObject node = VisualTreeHelper.GetChild(parent, i);
                if (node is FrameworkElement { Visibility: Visibility.Visible, ActualWidth: > 0, ActualHeight: > 0 } child
                    && IsShellNode(child, ChildInTemplate(parent, inTemplate, child)) && OnScreen(child, root) && BoundsIn(child, panel) is { } box)
                    kids.Add((child, box));
            }
            if (kids.Count > 1) parents++;
            siblings += kids.Count;
            for (int a = 0; a < kids.Count; a++)
            {
                for (int b = a + 1; b < kids.Count; b++)
                {
                    double x = Math.Min(kids[a].Box.Right, kids[b].Box.Right) - Math.Max(kids[a].Box.Left, kids[b].Box.Left);
                    double y = Math.Min(kids[a].Box.Bottom, kids[b].Box.Bottom) - Math.Max(kids[a].Box.Top, kids[b].Box.Top);
                    if (x >= 1 && y >= 1)
                    {
                        pairs++;
                        which.Add(string.Create(CultureInfo.InvariantCulture,
                            $"in {(parent is FrameworkElement pf ? Who(pf) : parent.GetType().Name)}: {Who(kids[a].El)} and {Who(kids[b].El)} meet by {x:0.#} x {y:0.#} (at {kids[a].Box.Left:0.#},{kids[a].Box.Top:0.#} and {kids[b].Box.Left:0.#},{kids[b].Box.Top:0.#}; opacity {kids[a].El.Opacity:0.#}, {kids[b].El.Opacity:0.#})"));
                    }
                }
            }
            for (int i = 0; i < count; i++)
            {
                DependencyObject node = VisualTreeHelper.GetChild(parent, i);
                Visit(node, ChildInTemplate(parent, inTemplate, node));
            }
        }
        Visit(panel, false);
        return (pairs, parents, siblings, which);
    }

    // Text blocks of the panel whose text is wider than the box that shows it (its own, or an
    // ancestor's that cuts it): each needs an ellipsis and, on it or on an ancestor, a tooltip holding the whole text.
    private static (int Blocks, int Cut, int Bad, int NoEllipsis, int NoTooltip, List<string> Which) Cuts(FrameworkElement panel, FrameworkElement root)
    {
        int blocks = 0, cut = 0, bad = 0, noEllipsis = 0, noTooltip = 0;
        var which = new List<string>();
        foreach (TextBlock text in Shell(panel, root).OfType<TextBlock>())
        {
            if (string.IsNullOrEmpty(text.Text)) continue;
            blocks++;
            var probe = new TextBlock
            {
                Text = text.Text,
                FontSize = text.FontSize,
                FontFamily = text.FontFamily,
                FontWeight = text.FontWeight,
                FontStyle = text.FontStyle,
                CharacterSpacing = text.CharacterSpacing,
            };
            probe.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            double natural = probe.DesiredSize.Width;
            bool wider = natural > text.ActualWidth + 0.5 || text.IsTextTrimmed;

            // An ancestor narrower than the text cuts it as well.
            Rect box = BoundsIn(text, root) ?? default;
            double limit = double.PositiveInfinity;
            for (DependencyObject? up = VisualTreeHelper.GetParent(text); up is not null; up = VisualTreeHelper.GetParent(up))
            {
                if (up is FrameworkElement { ActualWidth: > 0 } fe && BoundsIn(fe, root) is { } outer)
                    limit = Math.Min(limit, outer.Right);
            }
            bool cutByAncestor = box.Width > 0 && box.Left + Math.Min(natural, box.Width) > limit + 0.5;
            if (!wider && !cutByAncestor) continue;

            cut++;
            bool ellipsis = text.TextTrimming is TextTrimming.CharacterEllipsis or TextTrimming.WordEllipsis;
            bool tooltip = TooltipHolds(text, text.Text);
            if (!ellipsis) noEllipsis++;
            if (!tooltip) noTooltip++;
            if (!ellipsis || !tooltip || cutByAncestor && !wider)
            {
                bad++;
                which.Add(string.Create(CultureInfo.InvariantCulture,
                    $"TextBlock{(string.IsNullOrEmpty(text.Name) ? "" : "#" + text.Name)} {text.ActualWidth:0.#} wide for {natural:0.#}: ellipsis={ellipsis} tooltip={tooltip} cutByAncestor={cutByAncestor} trimming={text.TextTrimming}"));
            }
        }
        return (blocks, cut, bad, noEllipsis, noTooltip, which);
    }

    private static bool TooltipHolds(DependencyObject start, string text)
    {
        for (DependencyObject? n = start; n is not null; n = VisualTreeHelper.GetParent(n))
        {
            string? tip = ToolTipService.GetToolTip(n) switch
            {
                string s => s,
                ToolTip t => t.Content as string,
                null => null,
                object o => o.ToString(),
            };
            if (tip is not null && tip.Contains(text, StringComparison.Ordinal)) return true;
        }
        return false;
    }

    // The pinned grid's tiles as drawn: how many on its first row, its width, how many leave it sideways.
    private static (int PerRow, double GridWidth, int Tiles, int Outside, double GridHeight) Tiles(BrowserWindow browser)
    {
        ItemsView grid = browser.PinnedGridForReview;
        ItemsRepeater? repeater = FindAll<ItemsRepeater>(grid).FirstOrDefault();
        var boxes = new List<Rect>();
        for (int i = 0; i < browser.PinnedOrderForReview.Count; i++)
        {
            if (repeater?.TryGetElement(i) is FrameworkElement tile && BoundsIn(tile, grid) is { } box) boxes.Add(box);
        }
        if (boxes.Count == 0) return (0, grid.ActualWidth, 0, 0, grid.ActualHeight);
        double firstTop = boxes.Min(b => b.Top);
        int perRow = boxes.Count(b => Math.Abs(b.Top - firstTop) < 1);
        int outside = boxes.Count(b => b.Left < -0.5 || b.Right > grid.ActualWidth + 0.5 || b.Top < -0.5);
        return (perRow, grid.ActualWidth, boxes.Count, outside, grid.ActualHeight);
    }

    // D4.11: each tab line the list has drawn shows a gripper glyph at its right edge.
    private static void TabHandles(BrowserWindow browser, Action<string, bool, string> record, bool reached)
    {
        ListView list = browser.TabListForReview;
        int lines = 0, withHandle = 0;
        for (int i = 0; i < list.Items.Count; i++)
        {
            if (list.ContainerFromIndex(i) is not FrameworkElement line || line.ActualWidth <= 0) continue;
            lines++;
            bool handle = FindAll<FontIcon>(line).Any(icon =>
                HandleGlyphs.Contains(icon.Glyph)
                && icon.Visibility == Visibility.Visible && icon.Opacity > 0.1
                && icon.ActualWidth > 0 && icon.ActualHeight > 0
                && BoundsIn(icon, line) is { } box && line.ActualWidth - box.Right <= 16);
            if (handle) withHandle++;
        }
        record("d4.11-every-tab-line-has-handle", reached && lines > 0 && withHandle == lines,
            $"lines={lines} withHandle={withHandle} tabs={list.Items.Count}; handle=a visible gripper glyph (E784 or E76F) within 16 epx of the line's right edge");
    }

    // ── Reading the tree ─────────────────────────────────────────────────────

    // The shell's own elements, told from the parts of a control's template. (WinUI 3 does not
    // expose FrameworkElement.TemplatedParent, so the boundary is read from the tree itself.)
    // A control's one visual child is the root of its template, and what lies below it is
    // WinUI's until the content it presents: what a content presenter shows (a button's icon, a
    // list line's data template, the panel the NavigationView's pane holds) and what an item
    // container holds as its Child are the shell's again. The containers a list or a grid makes
    // for its items are the shell's (the shell styles them); the backplate and the indicator a
    // list line's presenter draws round its content, and what an icon draws inside itself, are not.
    private static bool ChildInTemplate(DependencyObject parent, bool parentInTemplate, DependencyObject child)
    {
        if (parent is IconElement) return true;
        if (parent is ContentPresenter)
        {
            if (!parentInTemplate) return false;
            return parent.GetType() != typeof(ContentPresenter) && child is Border or Microsoft.UI.Xaml.Shapes.Shape;
        }
        if (parent is Control)
            return true;
        if (parentInTemplate && child is FrameworkElement presented && IsChildOfItemContainer(presented)) return false;
        return parentInTemplate;
    }

    // Whether the element is the Child of the item container above it (what the grid's item
    // template made), found by the way up.
    private static bool IsChildOfItemContainer(FrameworkElement element)
    {
        for (DependencyObject? up = VisualTreeHelper.GetParent(element); up is not null; up = VisualTreeHelper.GetParent(up))
        {
            if (up is ItemContainer container) return ReferenceEquals(container.Child, element);
        }
        return false;
    }

    private static bool IsShellNode(FrameworkElement element, bool inTemplate) =>
        !inTemplate || element is Microsoft.UI.Xaml.Controls.Primitives.SelectorItem or ItemContainer;

    // Whether the element is on the window's content: a container a list parked off to one
    // side is visible to the framework but nowhere on screen.
    private static bool OnScreen(FrameworkElement element, FrameworkElement root)
    {
        if (BoundsIn(element, root) is not { } box) return false;
        return box.Right >= 0 && box.Bottom >= 0 && box.Left <= root.ActualWidth && box.Top <= root.ActualHeight;
    }

    // The visible elements of the shell under (and including) a node, in tree order. A collapsed
    // element, one off the window's content, hides its subtree; the web view and what it draws are not read.
    private static IEnumerable<FrameworkElement> Shell(DependencyObject node, FrameworkElement root, bool inTemplate = false)
    {
        if (node is FrameworkElement fe)
        {
            if (fe.Visibility != Visibility.Visible || fe is WebView2 || !OnScreen(fe, root)) yield break;
            if (IsShellNode(fe, inTemplate)) yield return fe;
        }
        int count = VisualTreeHelper.GetChildrenCount(node);
        for (int i = 0; i < count; i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(node, i);
            foreach (FrameworkElement found in Shell(child, root, ChildInTemplate(node, inTemplate, child)))
                yield return found;
        }
    }
    private static IEnumerable<T> FindAll<T>(DependencyObject? parent) where T : DependencyObject
    {
        if (parent is null) yield break;
        if (parent is T self) yield return self;
        int count = VisualTreeHelper.GetChildrenCount(parent);
        for (int i = 0; i < count; i++)
            foreach (T found in FindAll<T>(VisualTreeHelper.GetChild(parent, i)))
                yield return found;
    }

    private static Rect? BoundsIn(FrameworkElement element, UIElement to)
    {
        try { return element.TransformToVisual(to).TransformBounds(new Rect(0, 0, element.ActualWidth, element.ActualHeight)); }
        catch (ArgumentException) { return null; }
    }

    private static Place? PlaceOf(FrameworkElement element, UIElement to) =>
        BoundsIn(element, to) is { } r ? new Place(r.X, r.Y, r.Width, r.Height) : null;

    // The rendered frames after a change: at least minMs, then frames of the framework's own
    // rendering clock (or the timeout, when nothing more is drawn).
    private static async Task SettleAsync(int minMs = 300, int frames = 4)
    {
        await Task.Delay(minMs);
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int seen = 0;
        void OnRendered(object? sender, RenderedEventArgs args)
        {
            if (++seen >= frames) done.TrySetResult();
        }
        CompositionTarget.Rendered += OnRendered;
        try { await Task.WhenAny(done.Task, Task.Delay(1500)); }
        finally { CompositionTarget.Rendered -= OnRendered; }
    }

    private static async Task<bool> UntilAsync(Func<bool> condition, int timeoutMs)
    {
        var clock = Stopwatch.StartNew();
        while (!condition())
        {
            if (clock.ElapsedMilliseconds > timeoutMs) return false;
            await Task.Delay(20);
        }
        return true;
    }

    // ── Pages ────────────────────────────────────────────────────────────────

    private static void WritePages(string folder)
    {
        string Icon(string colour) =>
            "data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' width='32' height='32'%3E"
            + $"%3Ccircle cx='16' cy='16' r='14' fill='%23{colour}'/%3E%3C/svg%3E";

        void Page(string file, string title, string colour, string? icon, string extra = "")
        {
            string link = icon is null ? "" : $"<link rel=\"icon\" href=\"{icon}\">";
            File.WriteAllText(Path.Combine(folder, file),
                "<!doctype html><html><head><meta charset=\"utf-8\">"
                + $"<title>{title}</title>{link}</head>"
                + $"<body style=\"margin:0;background:#{colour};color:#fff;font-family:Segoe UI,sans-serif\">"
                + $"<h1 style=\"padding:48px\">{title}</h1>{extra}</body></html>");
        }

        Page("pin1.html", "Tree pin one", "2980b9", Icon("2980b9"));
        Page("pin2.html", "Tree pin two", "27ae60", Icon("27ae60"));
        Page("late.html", "Tree late", "8e44ad", null);
        Page("hid1.html", "Tree hidden one", "d35400", null);
        Page("hid2.html", "Tree hidden two", "16a085", Icon("16a085"));
        Page("entry.html", LongTitle(0), "2c3e50", null);
        Page("pin.html", "Tree pinned entry", "7f8c8d", Icon("7f8c8d"));
        Page("audio.html", "Tree audio", "4a235a", null,
            "<audio id=\"a\" src=\"tone.wav\" loop></audio>"
            + "<script>if (navigator.mediaSession) navigator.mediaSession.metadata = new MediaMetadata({ title: 'Tree tone', artist: 'Deckle' });</script>");
        File.WriteAllBytes(Path.Combine(folder, "tone.wav"), Tone());
    }

    // A tone in a WAV file: 16-bit mono, 6 seconds, at about -61 dBFS (as in ComfortWalk).
    private static byte[] Tone()
    {
        const int rate = 22050, seconds = 6;
        int samples = rate * seconds;
        using var memory = new MemoryStream();
        using (var w = new BinaryWriter(memory, Encoding.ASCII, leaveOpen: true))
        {
            w.Write("RIFF"u8);
            w.Write(36 + samples * 2);
            w.Write("WAVEfmt "u8);
            w.Write(16);
            w.Write((short)1);
            w.Write((short)1);
            w.Write(rate);
            w.Write(rate * 2);
            w.Write((short)2);
            w.Write((short)16);
            w.Write("data"u8);
            w.Write(samples * 2);
            for (int i = 0; i < samples; i++)
                w.Write((short)(Math.Sin(2 * Math.PI * 440 * i / rate) * ToneAmplitude));
        }
        return memory.ToArray();
    }
}
