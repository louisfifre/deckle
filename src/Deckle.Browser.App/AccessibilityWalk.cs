using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Deckle.Browser.Views;
using static Deckle.Hosting.SelfCheck.SelfCheckCapture;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Foundation;
using Windows.Storage.Streams;
using WinRT.Interop;
using Color = Windows.UI.Color;

namespace Deckle.Browser.App;

// The accessibility gates of the quality rubric's D9, read from the window as a
// person's tools would read it, on local pages only. In one off-screen launch:
//
//   D9.8   the shell's controls through their UI Automation peers (in process,
//          FrameworkElementAutomationPeer): each has a name, a role (a control
//          type other than Custom or Pane) and the state pattern its role needs
//          (Toggle, SelectionItem, ExpandCollapse); and the selected tab line's
//          name holds the shown page's title. Seen with the panel open, then in
//          its rail. The failing controls go to uia-controls.json.
//   D9.6   every element the peers expose as invokable, toggleable, selectable
//          or editable has a layout size of at least 24 by 24 effective pixels
//          (both states of the panel). The list goes to targets.json.
//   D9.5   text at 4.5 to 1 and controls at 3 to 1, in dark then in light, read
//          from RenderTargetBitmap's pixels of the window's content (never the
//          screen): a text's foreground brush against the commonest other colour
//          in its bounds; a control's fill and edge against the ring around it;
//          an icon against its background. The render holds no backdrop, so what
//          is transparent is flattened onto the theme's SolidBackgroundFillColorBase
//          (the colour Mica falls back to), said in each detail. A disabled
//          control is exempt and counted. The lists go to contrast.json.
//   D9.10  a UI Automation client OUTSIDE this process (scripts/bench/
//          browser-uia-client.ps1, started as a child) looks under the window for
//          the heading, the link and the button of a local test page; its JSON is
//          kept as uia-client.json.
//   D9.1   Accessibility Insights is not installed, and nothing is installed:
//          the Windows SDK's AccCheckConsole.exe, when it is on the machine, is
//          run on this window by handle (the routines that only read; the two
//          that send keys or points are not among them) and its errors counted.
//
// Names and titles of pages never reach a check's detail nor a json file: the
// tab lines and the pinned tiles are written by their length.
internal static class AccessibilityWalk
{
    private const string PageFile = "accessibility-page.html";
    // The title the page below carries (the scan of the walks' names reads it there).
    private const string PageTitle = "Accessibility probe page";
    private const string HeadingName = "Probe heading text";
    private const string LinkName = "Probe link text";
    private const string ButtonName = "Probe button text";

    private const string PageHtml =
        "<!doctype html><html lang=\"en\"><head><meta charset=\"utf-8\"><title>Accessibility probe page</title></head>"
        + "<body style=\"font-family:Segoe UI,sans-serif\"><h1>" + HeadingName + "</h1>"
        + "<p><a href=\"" + PageFile + "#target\">" + LinkName + "</a></p>"
        + "<p><button type=\"button\">" + ButtonName + "</button></p></body></html>";

    private const string BackdropResource = "SolidBackgroundFillColorBase";

    // The routines of AccCheckConsole that only read the tree. ScreenReader and
    // TreeViewer are left out: they are for a person at a screen.
    private static readonly string[] AccRoutines =
        ["CheckTreeDepth", "CheckRole", "CheckState", "CheckName", "CheckParentChild", "CheckOrphanChildren", "CheckAccessKeys", "CheckBoundingRect"];

    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public static async Task RunAsync(BrowserWalkContext context, BrowserWindow browser)
    {
        var total = Stopwatch.StartNew();
        string folder = context.OutputFolder;
        var failures = new List<string>();
        var root = (FrameworkElement)browser.Content;

        async Task Part(string name, Func<Task> body)
        {
            var part = Stopwatch.StartNew();
            try { await body(); }
            catch (Exception ex)
            {
                failures.Add($"{name}: {ex.GetType().Name}");
                context.Step($"browser/accessibility {name} failed ({ex.GetType().Name}: {ex.Message})");
            }
            context.Step($"browser/accessibility {name} done in {part.Elapsed.TotalSeconds:0.0} s");
        }

        // The page, shown in a tab of its own.
        string pages = Path.Combine(folder, "pages");
        Directory.CreateDirectory(pages);
        string file = Path.Combine(pages, PageFile);
        await File.WriteAllTextAsync(file, PageHtml);
        browser.SetPaneOpen(true);
        await browser.OpenTabAsync(new Uri(file));
        await Task.Delay(1500);

        // D9.10 first, while the page is the one shown.
        await Part("d9.10", () => PageReachedAsync(browser, folder));

        // D9.8 and D9.6: the same controls, read with the panel open and in its rail.
        await Part("d9.8-d9.6", () => ControlsAsync(browser, root, folder));

        // D9.5, in dark then in light.
        ElementTheme saved = root.RequestedTheme;
        try
        {
            await Part("d9.5", () => ContrastAsync(root, folder));
        }
        finally
        {
            root.RequestedTheme = saved;
            await Task.Delay(400);
        }

        await Part("d9.1", () => AccCheckAsync(browser, root, folder));

        context.Step($"browser/accessibility took {total.Elapsed.TotalSeconds:0.0} s");
        // The window as the walk leaves it, which a run of this view alone needs to have walked something.
        context.Report.Surfaces.Add(await InstrumentWork.CaptureWindowFrameAsync(
            context.Run, browser, "browser", "accessibility", "The window after the accessibility reads", failures.Count == 0, 0));
        if (failures.Count > 0) throw new InvalidOperationException("accessibility: " + string.Join("; ", failures));
    }

    // ── The shell's controls ─────────────────────────────────────────────

    private sealed class Ctl
    {
        public required FrameworkElement Element { get; init; }
        public required string State { get; init; }
        public required bool InList { get; init; }
        public required Rect Bounds { get; init; }
        public required AutomationPeer Peer { get; init; }
        public string Type => Element.GetType().Name;
        public string Id => Element.Name;
    }

    private sealed class Seen
    {
        public required FrameworkElement Element { get; init; }
        public required bool InList { get; init; }
        public required Rect Bounds { get; init; }
    }

    // The visible elements of the tree, in the root's own coordinates. A
    // collapsed or transparent element takes its subtree out, and so does what
    // lies wholly outside the root. Popups are not in the visual tree: a flyout
    // is not read.
    private static List<Seen> VisibleElements(FrameworkElement root)
    {
        var seen = new List<Seen>();
        var window = new Rect(0, 0, root.ActualWidth, root.ActualHeight);

        void Visit(DependencyObject node, bool inList)
        {
            if (node is UIElement { Visibility: Visibility.Collapsed } or UIElement { Opacity: <= 0 }) return;
            if (node is FrameworkElement fe)
            {
                inList |= fe.Name is "TabList" or "PinnedGrid";
                if (fe.ActualWidth > 0 && fe.ActualHeight > 0)
                {
                    try
                    {
                        Rect b = fe.TransformToVisual(root).TransformBounds(new Rect(0, 0, fe.ActualWidth, fe.ActualHeight));
                        double w = Math.Min(b.Right, window.Right) - Math.Max(b.Left, window.Left);
                        double h = Math.Min(b.Bottom, window.Bottom) - Math.Max(b.Top, window.Top);
                        if (w >= 1 && h >= 1) seen.Add(new Seen { Element = fe, InList = inList, Bounds = b });
                    }
                    catch (Exception) { /* not in the tree: not seen */ }
                }
            }
            int n = VisualTreeHelper.GetChildrenCount(node);
            for (int i = 0; i < n; i++) Visit(VisualTreeHelper.GetChild(node, i), inList);
        }

        Visit(root, false);
        return seen;
    }

    private static readonly PatternInterface[] ControlPatterns =
        [PatternInterface.Invoke, PatternInterface.Toggle, PatternInterface.SelectionItem, PatternInterface.Value,
         PatternInterface.RangeValue, PatternInterface.ExpandCollapse, PatternInterface.Selection];

    // The controls of the shell: a control the peers expose as a control element
    // with a pattern a person acts on or reads a state from. The lines of a list
    // are read as a client reads them, through the list's own peer: the peer of
    // a line is the list's item peer, not the container's.
    private static List<Ctl> Controls(FrameworkElement root, string state)
    {
        var list = new List<Ctl>();
        foreach (Seen s in VisibleElements(root))
        {
            if (s.Element is not Control control || control is SelectorItem) continue;
            AutomationPeer? peer = FrameworkElementAutomationPeer.FromElement(control) ?? FrameworkElementAutomationPeer.CreatePeerForElement(control);
            if (peer is null || !peer.IsControlElement()) continue;
            if (!ControlPatterns.Any(p => peer.GetPattern(p) is not null)) continue;
            list.Add(new Ctl { Element = control, State = state, InList = s.InList, Bounds = s.Bounds, Peer = peer });

            if (control is ListViewBase lines && peer.GetChildren() is { } children)
            {
                foreach (ItemAutomationPeer line in children.OfType<ItemAutomationPeer>())
                {
                    if (lines.ContainerFromItem(line.Item) is not FrameworkElement { ActualWidth: > 0, ActualHeight: > 0 } container) continue;
                    list.Add(new Ctl { Element = container, State = state, InList = true, Bounds = s.Bounds, Peer = line });
                }
            }
        }
        return list;
    }
    // The state pattern the control's role needs, or null when its role has none.
    private static PatternInterface? NeededState(FrameworkElement el) => el switch
    {
        RadioButton => PatternInterface.SelectionItem,
        ToggleButton or ToggleSwitch => PatternInterface.Toggle,
        SelectorItem or ItemContainer => PatternInterface.SelectionItem,
        ComboBox or Expander => PatternInterface.ExpandCollapse,
        Button { Flyout: not null } => PatternInterface.ExpandCollapse,
        _ => null,
    };

    // The name WinUI gives a content control whose content is not text and
    // declares none: Object.ToString() of the content, which unless overridden
    // is its type's namespace-qualified name, the spelling Type.ToString() gives.
    private static string DefaultName(object content) => content.GetType().ToString();

    private static string NameOf(Ctl c)
    {
        string name = c.Peer.GetName() ?? "";
        // A line that names itself by its data class's name has no name a person can use.
        if (c.Element is ContentControl { Content: { } content } && name == DefaultName(content)) return "";
        return name.Trim();
    }

    private static async Task ControlsAsync(BrowserWindow browser, FrameworkElement root, string folder)
    {
        var controls = new List<Ctl>();
        foreach (bool open in new[] { true, false })
        {
            browser.SetPaneOpen(open);
            await Task.Delay(700);
            root.UpdateLayout();
            controls.AddRange(Controls(root, open ? "panel-open" : "panel-rail"));
        }
        browser.SetPaneOpen(true);
        await Task.Delay(500);

        // ── D9.8 ──
        var failing = new List<object>();
        int unnamed = 0, noRole = 0, noState = 0;
        foreach (Ctl c in controls)
        {
            string name = NameOf(c);
            AutomationControlType role = c.Peer.GetAutomationControlType();
            PatternInterface? need = NeededState(c.Element);
            bool hasName = name.Length > 0;
            bool hasRole = role is not (AutomationControlType.Custom or AutomationControlType.Pane);
            bool hasState = need is null || c.Peer.GetPattern(need.Value) is not null;
            if (!hasName) unnamed++;
            if (!hasRole) noRole++;
            if (!hasState) noState++;
            if (hasName && hasRole && hasState) continue;
            failing.Add(new
            {
                state = c.State,
                type = c.Type,
                id = c.Id,
                name = c.InList ? $"<{name.Length} chars>" : name,
                role = role.ToString(),
                missing = new[] { hasName ? null : "name", hasRole ? null : "role", hasState ? null : $"state:{need}" }.Where(m => m is not null),
            });
        }
        string counts = $"controls={controls.Count} states=2 unnamed={unnamed} role-custom-or-pane={noRole} state-missing={noState}";
        WalkChecks.Write(folder, "d9.8-every-control-named", controls.Count > 0 && unnamed == 0, $"value={unnamed} {counts}");
        WalkChecks.Write(folder, "d9.8-every-control-has-role", controls.Count > 0 && noRole == 0, $"value={noRole} {counts}");
        WalkChecks.Write(folder, "d9.8-every-control-has-state", controls.Count > 0 && noState == 0, $"value={noState} {counts}");

        // The tab shown: its line is the selected item of the tab list.
        Ctl? shown = controls.FirstOrDefault(c => c.State == "panel-open" && c.InList && c.Element is ListViewItem { IsSelected: true });
        string shownName = shown is null ? "" : NameOf(shown);
        bool matches = shownName.Contains(PageTitle, StringComparison.Ordinal);
        WalkChecks.Write(folder, "d9.8-shown-tab-title-given", matches,
            shown is null ? "matches=False selected-tab-line=none" : $"matches={matches} selected-tab-line=found name-chars={shownName.Length} name-is-class-name={shown.Element is ContentControl { Content: { } d } && shown.Peer.GetName() == DefaultName(d)}");

        await File.WriteAllTextAsync(Path.Combine(folder, "uia-controls.json"),
            JsonSerializer.Serialize(new
            {
                examined = controls.Count,
                failingCount = failing.Count,
                failing,
                controls = controls.Select(c => new { state = c.State, type = c.Type, id = c.Id, role = c.Peer.GetAutomationControlType().ToString(), named = NameOf(c).Length > 0, nameChars = (c.Peer.GetName() ?? "").Length, nameIsDataClass = c.Element is ContentControl { Content: { } d } && c.Peer.GetName() == DefaultName(d), inList = c.InList }),
            }, Indented));

        // ── D9.6 ──
        var targets = new List<(Ctl C, double W, double H)>();
        foreach (Ctl c in controls)
        {
            bool target = c.Peer.GetPattern(PatternInterface.Invoke) is not null
                || c.Peer.GetPattern(PatternInterface.Toggle) is not null
                || c.Peer.GetPattern(PatternInterface.SelectionItem) is not null
                || c.Peer.GetPattern(PatternInterface.Value) is IValueProvider { IsReadOnly: false };
            if (target) targets.Add((c, c.Element.ActualWidth, c.Element.ActualHeight));
        }
        int small = targets.Count(t => t.W < 24 || t.H < 24);
        double smallest = targets.Count == 0 ? 0 : targets.Min(t => Math.Min(t.W, t.H));
        WalkChecks.Write(folder, "d9.6-targets-at-least-24px", targets.Count > 0 && small == 0,
            string.Create(CultureInfo.InvariantCulture,
                $"value={smallest:0.##} targets={targets.Count} under-24={small} smallest-epx={smallest:0.##} disabled={targets.Count(t => t.C.Element is Control { IsEnabled: false })} states=2"));
        await File.WriteAllTextAsync(Path.Combine(folder, "targets.json"),
            JsonSerializer.Serialize(new
            {
                count = targets.Count,
                under24 = small,
                smallestEpx = smallest,
                targets = targets.OrderBy(t => Math.Min(t.W, t.H)).Select(t => new
                {
                    state = t.C.State,
                    type = t.C.Type,
                    id = t.C.Id,
                    widthEpx = Math.Round(t.W, 1),
                    heightEpx = Math.Round(t.H, 1),
                    enabled = t.C.Element is Control { IsEnabled: true },
                    under24 = t.W < 24 || t.H < 24,
                }),
            }, Indented));
    }

    // ── Contrast ─────────────────────────────────────────────────────────

    private sealed record Sample(string Kind, string Type, string Id, string Foreground, string Background, double Ratio, bool Passes, bool Exempt);

    private static async Task ContrastAsync(FrameworkElement root, string folder)
    {
        var all = new Dictionary<string, object>();
        foreach (ElementTheme theme in new[] { ElementTheme.Dark, ElementTheme.Light })
        {
            string name = theme == ElementTheme.Dark ? "dark" : "light";
            root.RequestedTheme = theme;
            await Task.Delay(900);
            root.UpdateLayout();

            (byte[] bgra, int width, int height, double transparentShare, string backdrop) = await RenderAsync(root, theme);
            double scale = root.XamlRoot?.RasterizationScale ?? 1.0;
            var texts = new List<Sample>();
            var controls = new List<Sample>();
            int unresolved = 0, boundaryless = 0;

            foreach (Seen s in VisibleElements(root))
            {
                FrameworkElement el = s.Element;
                bool exempt = !EnabledEffectively(el);
                (int x0, int y0, int x1, int y1) = PixelRect(s.Bounds, scale, width, height);
                if (x1 - x0 < 2 || y1 - y0 < 2) continue;

                Brush? foreground = el switch
                {
                    TextBlock t when !string.IsNullOrWhiteSpace(t.Text) && !InsideIcon(t) => t.Foreground,
                    TextBox { Text.Length: > 0 } b => b.Foreground,
                    IconElement icon => icon.Foreground,
                    _ => null,
                };
                if (foreground is not null)
                {
                    bool isText = el is TextBlock or TextBox;
                    if (foreground is not SolidColorBrush solid) { unresolved++; continue; }
                    Sample? sample = TextSample(isText ? "text" : "icon", el, solid, bgra, width, x0, y0, x1, y1, exempt);
                    if (sample is null) { unresolved++; continue; }
                    (isText ? texts : controls).Add(sample);
                }

                // A control's boundary: the fill and the edge against the ring around it.
                if (el is Control ctl && IsActedOn(ctl))
                {
                    Sample? boundary = BoundarySample(ctl, bgra, width, height, scale, x0, y0, x1, y1, exempt);
                    if (boundary is null) boundaryless++;
                    else controls.Add(boundary);
                }
            }

            foreach ((string kind, List<Sample> list, double limit) in new[] { ("text", texts, 4.5), ("control", controls, 3.0) })
            {
                var counted = list.Where(x => !x.Exempt).ToList();
                int under = counted.Count(x => x.Ratio < limit);
                double lowest = counted.Count == 0 ? 0 : counted.Min(x => x.Ratio);
                string extra = kind == "text"
                    ? $"unresolved-brush-or-colour={unresolved}"
                    : $"borderless-controls={boundaryless}";
                WalkChecks.Write(folder, $"d9.5-{kind}-contrast-{name}", counted.Count > 0 && under == 0,
                    string.Create(CultureInfo.InvariantCulture,
                        $"value={lowest:0.00} checked={counted.Count} under={under} lowest={lowest:0.00} limit={limit:0.0} exempt-disabled={list.Count(x => x.Exempt)} {extra} "
                        + $"transparent-share={transparentShare:0.000} flattened-onto={backdrop}"));
            }
            all[name] = new { backdrop, transparentShare, text = texts, control = controls };
        }
        await File.WriteAllTextAsync(Path.Combine(folder, "contrast.json"), JsonSerializer.Serialize(all, Indented));
    }

    // A text or an icon: its brush (over the background where it is not opaque)
    // against the commonest colour of its bounds that is not the brush's own.
    private static Sample? TextSample(string kind, FrameworkElement el, SolidColorBrush brush, byte[] px, int width, int x0, int y0, int x1, int y1, bool exempt)
    {
        Color c = brush.Color;
        double alpha = c.A / 255.0 * brush.Opacity;
        uint own = Pack(c.R, c.G, c.B);
        var tally = new Dictionary<uint, int>();
        Tally(tally, px, width, x0, y0, x1, y1);
        // The commonest colour that is not the brush's colour as drawn (the text
        // when it is opaque, a blend of it when not).
        uint? background = null;
        foreach (KeyValuePair<uint, int> kv in tally.OrderByDescending(k => k.Value))
        {
            if (alpha >= 0.999 && kv.Key == own) continue;
            background = kv.Key;
            break;
        }
        if (background is null) return null;
        uint bg = background.Value;
        uint fg = alpha >= 0.999 ? own : Blend(own, bg, alpha);
        double ratio = Ratio(fg, bg);
        return new Sample(kind, el.GetType().Name, el.Name, Hex(fg), Hex(bg), Math.Round(ratio, 2), ratio >= (kind == "text" ? 4.5 : 3.0), exempt);
    }

    // A glyph is drawn by a TextBlock inside its icon: that one is measured as the icon, once.
    private static bool InsideIcon(DependencyObject d)
    {
        for (DependencyObject? n = VisualTreeHelper.GetParent(d); n is not null; n = VisualTreeHelper.GetParent(n))
            if (n is IconElement) return true;
        return false;
    }

    private static bool IsActedOn(Control c)
    {
        if (c is SelectorItem or ItemContainer) return true;
        AutomationPeer? peer = FrameworkElementAutomationPeer.FromElement(c) ?? FrameworkElementAutomationPeer.CreatePeerForElement(c);
        return peer is not null && peer.IsControlElement()
            && (peer.GetPattern(PatternInterface.Invoke) is not null || peer.GetPattern(PatternInterface.Toggle) is not null
                || peer.GetPattern(PatternInterface.SelectionItem) is not null || peer.GetPattern(PatternInterface.Value) is not null);
    }

    // Null when the control draws no boundary: its fill and its edge are the
    // colour around it (it is then known by its icon or its text, measured on their own).
    private static Sample? BoundarySample(Control c, byte[] px, int width, int height, double scale, int x0, int y0, int x1, int y1, bool exempt)
    {
        int edge = Math.Max(1, (int)Math.Round(scale));
        int inset = edge + 1;
        if (x1 - x0 <= 2 * inset + 1 || y1 - y0 <= 2 * inset + 1) return null;

        var fill = new Dictionary<uint, int>();
        Tally(fill, px, width, x0 + inset, y0 + inset, x1 - inset, y1 - inset);

        var edges = new Dictionary<uint, int>();
        Tally(edges, px, width, x0, y0, x1, y0 + edge);
        Tally(edges, px, width, x0, y1 - edge, x1, y1);
        Tally(edges, px, width, x0, y0 + edge, x0 + edge, y1 - edge);
        Tally(edges, px, width, x1 - edge, y0 + edge, x1, y1 - edge);

        // The ring just outside: three pixels wide.
        var ring = new Dictionary<uint, int>();
        const int Ring = 3;
        Tally(ring, px, width, Math.Max(0, x0 - Ring), Math.Max(0, y0 - Ring), Math.Min(width, x1 + Ring), y0);
        Tally(ring, px, width, Math.Max(0, x0 - Ring), y1, Math.Min(width, x1 + Ring), Math.Min(height, y1 + Ring));
        Tally(ring, px, width, Math.Max(0, x0 - Ring), y0, x0, y1);
        Tally(ring, px, width, x1, y0, Math.Min(width, x1 + Ring), y1);

        if (fill.Count == 0 || edges.Count == 0 || ring.Count == 0) return null;
        uint fillColour = Mode(fill), edgeColour = Mode(edges), around = Mode(ring);
        bool fillShows = Distance(fillColour, around) > 6;
        bool edgeShows = Distance(edgeColour, around) > 6;
        if (!fillShows && !edgeShows) return null;

        double ratio = Math.Max(Ratio(fillColour, around), Ratio(edgeColour, around));
        string drawn = Ratio(fillColour, around) >= Ratio(edgeColour, around) ? Hex(fillColour) : Hex(edgeColour);
        return new Sample("boundary", c.GetType().Name, c.Name, drawn, Hex(around), Math.Round(ratio, 2), ratio >= 3.0, exempt);
    }

    private static bool EnabledEffectively(DependencyObject d)
    {
        for (DependencyObject? n = d; n is not null; n = VisualTreeHelper.GetParent(n))
            if (n is Control { IsEnabled: false }) return false;
        return true;
    }

    private static (int X0, int Y0, int X1, int Y1) PixelRect(Rect b, double scale, int width, int height) =>
        (Math.Clamp((int)Math.Floor(b.Left * scale), 0, width), Math.Clamp((int)Math.Floor(b.Top * scale), 0, height),
         Math.Clamp((int)Math.Ceiling(b.Right * scale), 0, width), Math.Clamp((int)Math.Ceiling(b.Bottom * scale), 0, height));

    // The window's content as the framework draws it, opaque: what is not drawn
    // (the backdrop) is the theme's SolidBackgroundFillColorBase.
    private static async Task<(byte[] Bgra, int Width, int Height, double TransparentShare, string Backdrop)> RenderAsync(FrameworkElement root, ElementTheme theme)
    {
        var bitmap = new RenderTargetBitmap();
        await bitmap.RenderAsync(root);
        int width = bitmap.PixelWidth, height = bitmap.PixelHeight;
        if (width == 0 || height == 0) throw new InvalidOperationException("The content rendered to an empty image.");
        IBuffer buffer = await bitmap.GetPixelsAsync();
        byte[] bgra = new byte[buffer.Length];
        DataReader.FromBuffer(buffer).ReadBytes(bgra);

        Color? resource = ThemeColour(BackdropResource, theme);
        Color surface = resource ?? (theme == ElementTheme.Dark ? Color.FromArgb(255, 0x20, 0x20, 0x20) : Color.FromArgb(255, 0xF3, 0xF3, 0xF3));
        string backdrop = resource is null ? $"{BackdropResource}(not found: constant used)" : BackdropResource;

        long notOpaque = 0;
        for (int i = 0; i + 3 < bgra.Length; i += 4)
        {
            int a = bgra[i + 3];
            if (a < 255) notOpaque++;
            int inverse = 255 - a;
            bgra[i] = (byte)Math.Min(255, bgra[i] + surface.B * inverse / 255);
            bgra[i + 1] = (byte)Math.Min(255, bgra[i + 1] + surface.G * inverse / 255);
            bgra[i + 2] = (byte)Math.Min(255, bgra[i + 2] + surface.R * inverse / 255);
            bgra[i + 3] = 255;
        }
        return (bgra, width, height, (double)notOpaque / Math.Max(1, bgra.Length / 4), backdrop);
    }

    private static Color? ThemeColour(string key, ElementTheme theme)
    {
        string[] names = theme == ElementTheme.Dark ? ["Dark", "Default"] : ["Light", "Default"];

        Color? Search(ResourceDictionary dictionary)
        {
            foreach (string themeName in names)
            {
                if (dictionary.ThemeDictionaries.TryGetValue(themeName, out object? themed)
                    && themed is ResourceDictionary themedDictionary
                    && themedDictionary.TryGetValue(key, out object? value) && value is Color colour)
                    return colour;
            }
            foreach (ResourceDictionary merged in dictionary.MergedDictionaries)
                if (Search(merged) is { } found) return found;
            return null;
        }

        return Application.Current?.Resources is { } resources ? Search(resources) : null;
    }

    // ── The pixel arithmetic ─────────────────────────────────────────────

    private static uint Pack(int r, int g, int b) => (uint)((r << 16) | (g << 8) | b);

    private static void Tally(Dictionary<uint, int> tally, byte[] px, int width, int x0, int y0, int x1, int y1)
    {
        for (int y = y0; y < y1; y++)
            for (int x = x0; x < x1; x++)
            {
                int i = (y * width + x) * 4;
                if (i + 2 >= px.Length) continue;
                uint colour = Pack(px[i + 2], px[i + 1], px[i]);
                tally[colour] = tally.GetValueOrDefault(colour) + 1;
            }
    }

    private static uint Mode(Dictionary<uint, int> tally) => tally.MaxBy(k => k.Value).Key;

    private static uint Blend(uint over, uint under, double alpha)
    {
        int Mix(int shift) => (int)Math.Round(((over >> shift) & 255) * alpha + ((under >> shift) & 255) * (1 - alpha));
        return Pack(Mix(16), Mix(8), Mix(0));
    }

    private static int Distance(uint a, uint b) =>
        Math.Abs((int)((a >> 16) & 255) - (int)((b >> 16) & 255)) + Math.Abs((int)((a >> 8) & 255) - (int)((b >> 8) & 255)) + Math.Abs((int)(a & 255) - (int)(b & 255));

    private static string Hex(uint c) => $"#{c:X6}";

    // WCAG 2.2: relative luminance, then (lighter + 0.05) / (darker + 0.05).
    private static double Luminance(uint c)
    {
        static double Channel(int v)
        {
            double s = v / 255.0;
            return s <= 0.04045 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }
        return 0.2126 * Channel((int)((c >> 16) & 255)) + 0.7152 * Channel((int)((c >> 8) & 255)) + 0.0722 * Channel((int)(c & 255));
    }

    private static double Ratio(uint a, uint b)
    {
        double la = Luminance(a), lb = Luminance(b);
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }

    // ── Outside this process ─────────────────────────────────────────────

    private static string? FindFileUp(string relative)
    {
        for (string? dir = AppContext.BaseDirectory; dir is not null; dir = Path.GetDirectoryName(dir.TrimEnd(Path.DirectorySeparatorChar)))
        {
            string candidate = Path.Combine(dir, relative);
            if (File.Exists(candidate)) return candidate;
        }
        return null;
    }

    // Runs a child to its end, or kills it (it is ours) after the time; its output is returned.
    private static async Task<(int ExitCode, string Output, bool TimedOut)> RunChildAsync(ProcessStartInfo info, TimeSpan limit)
    {
        info.UseShellExecute = false;
        info.CreateNoWindow = true;
        info.RedirectStandardOutput = true;
        info.RedirectStandardError = true;
        using Process child = Process.Start(info) ?? throw new InvalidOperationException("The child did not start.");
        Task<string> output = child.StandardOutput.ReadToEndAsync();
        Task<string> error = child.StandardError.ReadToEndAsync();
        using var cts = new CancellationTokenSource(limit);
        try
        {
            await child.WaitForExitAsync(cts.Token);
        }
        catch (OperationCanceledException)
        {
            try { child.Kill(true); } catch (InvalidOperationException) { }
            return (-1, "", true);
        }
        return (child.ExitCode, await output + await error, false);
    }

    private static async Task PageReachedAsync(BrowserWindow browser, string folder)
    {
        string? script = FindFileUp(Path.Combine("scripts", "bench", "browser-uia-client.ps1"));
        if (script is null) throw new FileNotFoundException("scripts\\bench\\browser-uia-client.ps1 is not above the executable.");
        nint hwnd = WindowNative.GetWindowHandle(browser);
        string powershell = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "System32", "WindowsPowerShell", "v1.0", "powershell.exe");

        var info = new ProcessStartInfo(powershell);
        foreach (string a in new[] { "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-File", script,
            "-ProcessId", Environment.ProcessId.ToString(CultureInfo.InvariantCulture),
            "-WindowHandle", hwnd.ToString(CultureInfo.InvariantCulture),
            "-TimeoutSeconds", "10", "-OutlineFile", Path.Combine(folder, "uia-outline.txt") })
            info.ArgumentList.Add(a);

        var clock = Stopwatch.StartNew();
        (int exit, string output, bool timedOut) = await RunChildAsync(info, TimeSpan.FromSeconds(25));
        string json = output.Trim();
        await File.WriteAllTextAsync(Path.Combine(folder, "uia-client.json"), json.Length > 0 ? json : "{}");

        int reads = 0, roots = 0;
        var names = new Dictionary<string, List<string>> { ["heading"] = [], ["link"] = [], ["button"] = [] };
        string error = timedOut ? "timed-out" : exit != 0 ? $"exit-{exit}" : "";
        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            JsonElement top = doc.RootElement;
            reads = top.TryGetProperty("reads", out JsonElement r) ? r.GetInt32() : 0;
            roots = top.TryGetProperty("pageRoots", out JsonElement p) ? p.GetInt32() : 0;
            if (top.TryGetProperty("error", out JsonElement e) && e.GetString() is { Length: > 0 }) error = "client-error";
            if (top.TryGetProperty("found", out JsonElement found) && found.ValueKind == JsonValueKind.Array)
                foreach (JsonElement item in found.EnumerateArray())
                    if (names.TryGetValue(item.GetProperty("kind").GetString() ?? "", out List<string>? bucket))
                        bucket.Add(item.GetProperty("name").GetString() ?? "");
        }
        catch (JsonException)
        {
            error = error.Length > 0 ? error : "no-json";
        }

        foreach ((string kind, string expected) in new[] { ("heading", HeadingName), ("link", LinkName), ("button", ButtonName) })
        {
            bool named = names[kind].Any(n => n.Contains(expected, StringComparison.Ordinal));
            WalkChecks.Write(folder, $"d9.10-page-{kind}-found", named,
                $"named={named} {kind}s-found={names[kind].Count} page-roots={roots} reads={reads} seconds={clock.Elapsed.TotalSeconds:0.0}{(error.Length > 0 ? " client=" + error : "")}");
        }
    }

    // The Windows SDK's AccCheckConsole, on the window by handle, twice: as the
    // window is, then with the name of one icon-only button taken off. The
    // routines it runs only read the tree. It runs without a window on screen
    // and without the focus (a child with no console window). What it finds is
    // the errors count; that it can find anything in this window is shown by the
    // second run, whose count must be higher than the first: a tool that does
    // not report a fault the peers see (D9.8) would pass every window.
    private static async Task AccCheckAsync(BrowserWindow browser, FrameworkElement root, string folder)
    {
        string? tool = null;
        string kits = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Windows Kits", "10", "bin");
        if (Directory.Exists(kits))
            tool = Directory.GetDirectories(kits).OrderByDescending(d => d, StringComparer.OrdinalIgnoreCase)
                .Select(d => Path.Combine(d, "x64", "AccChecker", "AccCheckConsole.exe")).FirstOrDefault(File.Exists);
        if (tool is null)
        {
            WalkChecks.Write(folder, "d9.1-acccheck-errors", false, "not seen: AccCheckConsole.exe is not in the Windows SDK of this machine");
            return;
        }

        async Task<(int Errors, int Warnings, int Exit, bool Ran, string Text, double Seconds)> Run()
        {
            var info = new ProcessStartInfo(tool);
            info.ArgumentList.Add("-hwnd");
            info.ArgumentList.Add("0x" + WindowNative.GetWindowHandle(browser).ToString("x"));
            foreach (string routine in AccRoutines) { info.ArgumentList.Add("-enable"); info.ArgumentList.Add(routine); }
            info.ArgumentList.Add("-log");
            info.ArgumentList.Add("info");
            var clock = Stopwatch.StartNew();
            (int exit, string output, bool timedOut) = await RunChildAsync(info, TimeSpan.FromSeconds(25));
            // Its own summary: "Error count : N". Exit codes: 0 clean, 2 errors, 3 errors and warnings, 4 warnings only.
            Match errors = Regex.Match(output, @"Error count\s*:\s*(\d+)");
            Match warnings = Regex.Match(output, @"Warning count\s*:\s*(\d+)");
            bool ran = !timedOut && errors.Success && exit is 0 or 2 or 3 or 4;
            return (errors.Success ? int.Parse(errors.Groups[1].Value, CultureInfo.InvariantCulture) : 0,
                warnings.Success ? int.Parse(warnings.Groups[1].Value, CultureInfo.InvariantCulture) : 0, exit, ran, output, clock.Elapsed.TotalSeconds);
        }

        var asIs = await Run();

        // The planted fault, in this instance only: one icon-only button of the panel's row loses its name.
        FrameworkElement? button = VisibleElements(root).Select(s => s.Element).FirstOrDefault(e => e is Button && e.Name == "ReloadButton");
        (int Errors, int Warnings, int Exit, bool Ran, string Text, double Seconds) faulted = default;
        if (button is not null)
        {
            string saved = Microsoft.UI.Xaml.Automation.AutomationProperties.GetName(button);
            try
            {
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, "");
                await Task.Delay(400);
                faulted = await Run();
            }
            finally
            {
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, saved);
            }
        }
        await File.WriteAllTextAsync(Path.Combine(folder, "acccheck.txt"),
            "=== the window as it is ===" + Environment.NewLine + asIs.Text
            + Environment.NewLine + "=== one button without its name ===" + Environment.NewLine + faulted.Text);

        bool sees = asIs.Ran && faulted.Ran && faulted.Errors > asIs.Errors;
        WalkChecks.Write(folder, "d9.1-acccheck-errors", asIs.Ran && asIs.Errors == 0 && sees,
            $"value={asIs.Errors} errors={asIs.Errors} warnings={asIs.Warnings} exit={asIs.Exit} ran={asIs.Ran} sees-a-planted-fault={sees} "
            + $"errors-with-one-button-unnamed={faulted.Errors} seconds={asIs.Seconds + faulted.Seconds:0.0} routines={AccRoutines.Length}");
    }
}