using System.Diagnostics;
using System.Globalization;
using System.Text;
using Deckle.Browser;
using Deckle.Browser.Views;
using Deckle.Hosting.SelfCheck;
using Windows.Media.Control;
using static Deckle.Hosting.SelfCheck.SelfCheckCapture;

namespace Deckle.Browser.App;

// The comfort part of the Browser self-check: the history's suggestions, find in
// page, the usual shortcuts and the media card, on local pages only (the virtual
// host browser.test mapped to the walk's pages folder, so nothing leaves the
// machine). Each gesture is a step with its duration, in measures.txt and in the
// history line of the run (WalkMeasures), as the gestures walk does.
//
// How each is pressed: a button through its UI Automation peer (the find bar's
// previous, next and close; the media card's play/pause, mute, close and title);
// a text box by its text (the address field, the find box), which makes the
// suggestions and the search as typing does. Not pressed through the control:
//   - Ctrl+F, and every other shortcut: the window is shown with WS_EX_NOACTIVATE
//     and never takes the keyboard, and a key sent to the system would reach what the
//     maintainer is typing into. The walk runs the command a shortcut runs
//     ("via handler") and says so; no key is pressed.
//   - a line of the address field's list, when the line offers no invoke: the
//     field's own handler is run with the suggestion (the walk says which).
//   - the audio's first start, which a page needs a gesture for: a script run
//     through the DevTools protocol with userGesture, the way a click would count.
internal static class ComfortWalk
{
    private const string Host = "browser.test";
    private const string Origin = "https://browser.test";

    private static readonly (string File, string Title)[] Pages =
    [
        ("page1.html", "Comfort page one"),
        ("page2.html", "Comfort page two"),
        ("page3.html", "Comfort page three"),
    ];

    private const string NeedlePage =
        "<!doctype html><html><head><meta charset=\"utf-8\"><title>Haystack</title></head>"
        + "<body style=\"margin:0;background:#1f3a5f;color:#fff;font-family:Segoe UI,sans-serif\">"
        + "<h1 style=\"padding:32px 48px 0\">A haystack</h1>"
        + "<p style=\"padding:0 48px\">There is a needle in the first line of this page.</p>"
        + "<p style=\"padding:0 48px\">The second line has another needle, and nothing else.</p>"
        + "<p style=\"padding:0 48px\">The last line ends with a needle.</p></body></html>";

    private const string ArticleTitle = "A long walk through the walk pages";

    private static string ArticlePage()
    {
        var text = new StringBuilder();
        for (int i = 1; i <= 6; i++)
            text.Append($"<p>Paragraph {i} of the walk article. A reader opens a page like this one to read it without what surrounds it, "
                + "and a page that is an article holds a long run of sentences in plain paragraphs, one after another, so that the engine "
                + "finds the text worth reading. This one goes on for a while, with commas, and with enough words that its length counts "
                + "for the measure of what the page is about, and not for what sits around it in the bars and the side columns.</p>");
        return "<!doctype html><html><head><meta charset=\"utf-8\"><title>" + ArticleTitle + "</title></head>"
            + "<body><nav id=\"top\"><a href=\"/page1.html\">Site navigation home</a> <a href=\"/page2.html\">Site navigation news</a> "
            + "<a href=\"/page3.html\">Site navigation about</a></nav>"
            + "<article><h1>" + ArticleTitle + "</h1>" + text + "</article>"
            + "<aside><ul><li><a href=\"/page1.html\">Side link one</a></li><li><a href=\"/page2.html\">Side link two</a></li>"
            + "<li><a href=\"/page3.html\">Side link three</a></li></ul></aside></body></html>";
    }

    private const string FormPage =
        "<!doctype html><html><head><meta charset=\"utf-8\"><title>A short form</title></head>"
        + "<body><form><label>Name <input name=\"n\"></label><button>Send</button></form></body></html>";

    private const string AudioPage =
        "<!doctype html><html><head><meta charset=\"utf-8\"><title>Audio page</title></head>"
        + "<body style=\"margin:0;background:#4a235a;color:#fff;font-family:Segoe UI,sans-serif\">"
        + "<h1 style=\"padding:48px\">A page that plays a tone</h1>"
        + "<audio id=\"a\" src=\"tone.wav\" loop></audio>"
        + "<script>if (navigator.mediaSession) navigator.mediaSession.metadata = new MediaMetadata({ title: 'Walk tone', artist: 'Deckle' });</script>"
        + "</body></html>";

    // A page with a playlist: a video that plays the tone, a media session with
    // next and previous handlers that count their calls. The page replaces
    // requestPictureInPicture by a counter that resolves: the walk must never open a
    // real picture-in-picture window, which would show on the screen outside the
    // off-screen window. The real window is left to Louis's trial.
    private const string PlaylistPage =
        "<!doctype html><html><head><meta charset=\"utf-8\"><title>Playlist page</title></head>"
        + "<body style=\"margin:0;background:#1e5631;color:#fff;font-family:Segoe UI,sans-serif\">"
        + "<h1 style=\"padding:48px\">A page with a playlist</h1>"
        + "<video id=\"v\" src=\"tone.wav\" loop></video>"
        + "<script>"
        + "HTMLVideoElement.prototype.requestPictureInPicture = function () { window.__pip = (window.__pip || 0) + 1; return Promise.resolve({}); };"
        + "if (navigator.mediaSession) {"
        + " navigator.mediaSession.metadata = new MediaMetadata({ title: 'Walk playlist', artist: 'Deckle' });"
        + " navigator.mediaSession.setActionHandler('nexttrack', () => { window.__next = (window.__next || 0) + 1; });"
        + " navigator.mediaSession.setActionHandler('previoustrack', () => { window.__previous = (window.__previous || 0) + 1; });"
        + "}</script>"
        + "</body></html>";

    // A page with a video that has a picture and a sound, from a canvas and a
    // WebAudio oscillator (a file with a video track cannot be written here): the
    // one page of the walk whose requestPictureInPicture is the engine's own, so
    // the real window opens, and closes again before the step ends. The sound is
    // about -54 dBFS, and the walk starts it muted.
    private const string VideoPage =
        "<!doctype html><html><head><meta charset=\"utf-8\"><title>Video page</title></head>"
        + "<body style=\"margin:0;background:#7b241c;color:#fff;font-family:Segoe UI,sans-serif\">"
        + "<h1 style=\"padding:48px\">A page with a video</h1>"
        + "<video id=\"v\" width=\"320\" height=\"180\"></video>"
        + "<script>"
        + "var c = document.createElement('canvas'); c.width = 320; c.height = 180; var x = c.getContext('2d'); var n = 0;"
        + "setInterval(function () { x.fillStyle = 'hsl(' + ((n++ * 9) % 360) + ',60%,40%)'; x.fillRect(0, 0, 320, 180); }, 100);"
        + "window.startVideo = async function () {"
        + " var ac = new AudioContext(); await ac.resume();"
        + " var o = ac.createOscillator(); var g = ac.createGain(); g.gain.value = 0.002;"
        + " var d = ac.createMediaStreamDestination(); o.connect(g); g.connect(d); o.start();"
        + " var v = document.getElementById('v');"
        + " v.srcObject = new MediaStream([c.captureStream(10).getVideoTracks()[0], d.stream.getAudioTracks()[0]]);"
        + " await v.play(); };"
        + "</script></body></html>";

    // The tone's amplitude, of 32767: about -61 dBFS, as in PinnedReturnWalk. Each
    // page that plays it is muted at its web view before it starts, so nothing
    // reaches the maintainer's speakers; the amplitude keeps a slip of the mute
    // inaudible, yet above Chromium's silence threshold, so the page still counts
    // as playing and the media card shows.
    private const int ToneAmplitude = 30;

    // A tone in a WAV file: 16-bit mono, 6 seconds, generated here.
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

    private sealed class Step(string name)
    {
        public string Name { get; } = name;
        public string Via { get; set; } = "control";
        public Stopwatch Clock { get; } = Stopwatch.StartNew();
        public void Mark() => Clock.Restart();
    }

    public static async Task RunAsync(BrowserWalkContext context, BrowserWindow browser, bool captureFind, bool captureMedia, bool loaded)
    {
        string measures = Path.Combine(context.OutputFolder, "measures.txt");
        string pages = Path.Combine(context.OutputFolder, "pages");
        Directory.CreateDirectory(pages);
        foreach ((string file, string title) in Pages)
        {
            await File.WriteAllTextAsync(Path.Combine(pages, file),
                $"<!doctype html><html><head><meta charset=\"utf-8\"><title>{title}</title></head>"
                + "<body style=\"margin:0;background:#154360;color:#fff;font-family:Segoe UI,sans-serif\">"
                + $"<h1 style=\"padding:48px\">{title}</h1></body></html>");
        }
        await File.WriteAllTextAsync(Path.Combine(pages, "needle.html"), NeedlePage);
        await File.WriteAllTextAsync(Path.Combine(pages, "article.html"), ArticlePage());
        await File.WriteAllTextAsync(Path.Combine(pages, "form.html"), FormPage);
        await File.WriteAllTextAsync(Path.Combine(pages, "audio.html"), AudioPage);
        await File.WriteAllTextAsync(Path.Combine(pages, "playlist.html"), PlaylistPage);
        await File.WriteAllTextAsync(Path.Combine(pages, "video.html"), VideoPage);
        await File.WriteAllBytesAsync(Path.Combine(pages, "tone.wav"), Tone());
        browser.MapVirtualHost(Host, pages);

        var failures = new List<string>();
        Task Note(string line) => File.AppendAllTextAsync(measures, line + Environment.NewLine);

        async Task WaitUntil(Func<bool> condition, string what, int timeoutMs = 8000)
        {
            var clock = Stopwatch.StartNew();
            while (!condition())
            {
                if (clock.ElapsedMilliseconds > timeoutMs) throw new TimeoutException($"{what}: not there after {timeoutMs} ms");
                await Task.Delay(10);
            }
        }

        async Task WaitScriptIs(string script, string expected, string what, int timeoutMs = 8000)
        {
            var clock = Stopwatch.StartNew();
            while (await browser.ExecuteScriptAsync(script) != expected)
            {
                if (clock.ElapsedMilliseconds > timeoutMs) throw new TimeoutException($"{what}: not there after {timeoutMs} ms");
                await Task.Delay(50);
            }
        }

        async Task WaitUntilScriptIsNot(string script, string before, string what, int timeoutMs = 8000)
        {
            var clock = Stopwatch.StartNew();
            while (await browser.ExecuteScriptAsync(script) == before)
            {
                if (clock.ElapsedMilliseconds > timeoutMs) throw new TimeoutException($"{what}: not there after {timeoutMs} ms");
                await Task.Delay(50);
            }
        }

        static void Check(bool holds, string what)
        {
            if (!holds) throw new InvalidOperationException(what);
        }

        async Task Gesture(string name, Func<Step, Task> body)
        {
            var step = new Step(name);
            string outcome;
            try
            {
                await body(step);
                step.Clock.Stop();
                outcome = "pass";
                context.Measures.GestureMs[name] = step.Clock.Elapsed.TotalMilliseconds;
            }
            catch (Exception ex)
            {
                step.Clock.Stop();
                outcome = $"FAIL ({ex.GetType().Name}: {ex.Message})";
                context.Measures.GestureFailures.Add(name);
                failures.Add($"gesture {name}: {ex.Message}");
            }
            await File.AppendAllTextAsync(measures, string.Create(CultureInfo.InvariantCulture,
                $"gesture {name} (via {step.Via}): {step.Clock.Elapsed.TotalMilliseconds:0} ms, {outcome}{Environment.NewLine}"));
            context.Step($"browser/gesture {name}");
        }

        browser.SetPaneOpen(true);
        await Task.Delay(400);

        // ── History: three local pages visited, then the suggestions ─────
        Guid home = browser.Session.SelectedId ?? Guid.Empty;
        var visited = new List<Guid>();
        foreach ((string file, _) in Pages)
        {
            visited.Add(await browser.OpenTabAsync(new Uri($"{Origin}/{file}")));
            await Task.Delay(200);
        }
        long before = browser.RequestsSeenForReview;
        IReadOnlyList<string> titles = browser.SuggestForReview("page");
        long requested = browser.RequestsSeenForReview - before;
        bool suggested = titles.Count >= 3 && titles.All(t => t.StartsWith("Comfort page", StringComparison.Ordinal));
        await Note($"history: {browser.HistoryCountForReview} pages kept; the suggestion source called with \"page\" returned {titles.Count} titles "
                   + $"({string.Join(" | ", titles)}): {(suggested ? "pass" : "FAIL")}; "
                   + $"web requests made for it: {requested}: {(requested == 0 ? "pass" : "FAIL")}");
        if (!suggested) failures.Add($"the suggestions for \"page\" were: {string.Join(" | ", titles)}");
        if (requested != 0) failures.Add($"{requested} web requests were made for the suggestions");

        await Gesture("address-type-shows-suggestions", async s =>
        {
            s.Via = "the typed text, which makes the list as typing does";
            s.Mark();
            Check(browser.TypeAddressForReview("page"), $"the field did not take the typed text ({browser.TypeAddressNote})");
            await WaitUntil(() => browser.SuggestionTitlesForReview.Count >= 3, "the list of suggestions");
        });

        await Gesture("address-suggestion-chosen", async s =>
        {
            int index = browser.SuggestionTitlesForReview.ToList().FindIndex(t => t == "Comfort page two");
            Check(index >= 0, "\"Comfort page two\" was not among the suggestions");
            s.Mark();
            string? how = await browser.ChooseSuggestionForReviewAsync(index);
            Check(how is not null, "no such suggestion");
            s.Via = how!;
            await WaitUntil(() => browser.ShownTitleForReview == "Comfort page two", "the chosen page's title");
        });

        // ── Shortcuts, as their commands run ─────────────────────────────
        await Gesture("shortcut-reopen-closed-tab", async s =>
        {
            s.Via = "handler (no key is pressed: the window never takes the keyboard)";
            Guid extra = await browser.OpenTabAsync(new Uri($"{Origin}/{Pages[2].File}"));
            await Task.Delay(300);
            browser.CloseTab(extra);
            int tabs = browser.Session.Tabs.Count;
            s.Mark();
            browser.RunShortcutForReview(ShortcutCommand.ReopenClosedTab);
            await WaitUntil(() => browser.Session.Tabs.Count == tabs + 1, "the closed tab opened again");
            await WaitUntil(() => browser.ShownTitleForReview == "Comfort page three", "its page again");
        });
        await Gesture("shortcut-previous-and-next-tab", async s =>
        {
            s.Via = "handler (no key is pressed: the window never takes the keyboard)";
            Guid at = browser.Session.SelectedId ?? Guid.Empty;
            s.Mark();
            browser.RunShortcutForReview(ShortcutCommand.PreviousTab);
            await WaitUntil(() => browser.Session.SelectedId != at, "another tab selected");
            browser.RunShortcutForReview(ShortcutCommand.NextTab);
            await WaitUntil(() => browser.Session.SelectedId == at, "the first tab selected again");
        });
        await Gesture("shortcut-focus-address", async s =>
        {
            s.Via = "handler (no key is pressed: the window never takes the keyboard)";
            s.Mark();
            browser.RunShortcutForReview(ShortcutCommand.FocusAddress);
            await WaitUntil(() => browser.AddressFocusedForReview, "the address field focused");
        });
        await Gesture("shortcut-toggle-panel", async s =>
        {
            s.Via = "handler (no key is pressed: the window never takes the keyboard)";
            Check(browser.PaneOpenForReview, "the panel is not open at the start");
            s.Mark();
            browser.RunShortcutForReview(ShortcutCommand.TogglePanel);
            await WaitUntil(() => !browser.PaneOpenForReview, "the panel folded");
            browser.RunShortcutForReview(ShortcutCommand.TogglePanel);
            await WaitUntil(() => browser.PaneOpenForReview, "the panel open again");
        });
        await Gesture("shortcut-show-by-number", async s =>
        {
            s.Via = "handler (no key is pressed: the window never takes the keyboard)";
            IReadOnlyList<Guid> order = browser.PanelOrderForReview;
            Check(order.Count >= 2, "fewer than two items in the panel");
            s.Mark();
            browser.RunShortcutForReview(ShortcutCommand.ShowItem2);
            await WaitUntil(() => browser.Session.SelectedId == order[1], "the second item shown");
            browser.RunShortcutForReview(ShortcutCommand.ShowItem1);
            await WaitUntil(() => browser.Session.SelectedId == order[0], "the first item shown");
            if (order.Count < 9)
            {
                browser.RunShortcutForReview(ShortcutCommand.ShowItem9);
                await Task.Delay(200);
                Check(browser.Session.SelectedId == order[0], "a number past the list changed the shown item");
            }
        });
        await Gesture("shortcut-show-downloads", async s =>
        {
            s.Via = "handler (no key is pressed: the window never takes the keyboard)";
            s.Mark();
            browser.ShowDownloadsForReview();
            await WaitUntil(() => browser.DownloadsFlyoutOpenForReview, "the downloads flyout open");
            browser.HideDownloads();
            await WaitUntil(() => !browser.DownloadsFlyoutOpenForReview, "the downloads flyout closed");
        });

        // Ctrl+H: two pages of the local server are visited, the shortcut opens the history flyout and
        // its lines are read: the most recent page is the first line, under the heading of today. Escape
        // (the handler's own close, as the walk presses no key) closes it. Titles of the walk's own pages only.
        await Gesture("shortcut-show-history", async s =>
        {
            s.Via = "handler (no key is pressed: the window never takes the keyboard)";
            Guid before = browser.Session.SelectedId ?? Guid.Empty;
            Guid first = await browser.OpenTabAsync(new Uri($"{Origin}/{Pages[0].File}"));
            await WaitUntil(() => browser.ShownTitleForReview == Pages[0].Title, "the first page's title");
            await Task.Delay(300);
            Guid second = await browser.OpenTabAsync(new Uri($"{Origin}/{Pages[1].File}"));
            await WaitUntil(() => browser.ShownTitleForReview == Pages[1].Title, "the second page's title");
            // The title can arrive before the navigation completes, which is when the visit is recorded.
            await WaitUntil(() => browser.NewestHistoryTitleForReview == Pages[1].Title, "the second page recorded as the newest visit");
            s.Mark();
            browser.ShowHistoryForReview();
            await WaitUntil(() => browser.HistoryFlyoutOpenForReview, "the history flyout open");
            IReadOnlyList<string> rows = browser.HistoryRowsForReview;
            Check(rows.Count >= 3, $"the history shows {rows.Count} rows, fewer than a heading and two pages");
            Check(!browser.HistoryEmptyShownForReview, "the history says it is empty");
            string firstPage = rows.FirstOrDefault(r => r.Contains('|')) ?? "";
            Check(firstPage.StartsWith(Pages[1].Title + " |", StringComparison.Ordinal),
                $"the first page line is not the most recent page (\"{Pages[1].Title}\"): {string.Join(" // ", rows)}");
            int earlier = rows.ToList().FindIndex(r => r.StartsWith(Pages[0].Title + " |", StringComparison.Ordinal));
            Check(earlier > rows.ToList().IndexOf(firstPage), "the earlier page is not below the most recent one");
            browser.PressEscapeInHistoryForReview();
            await WaitUntil(() => !browser.HistoryFlyoutOpenForReview, "the history flyout closed");
            browser.CloseTab(second);
            browser.CloseTab(first);
            await browser.SelectAsync(before);
        });

        // Ctrl+D and Ctrl+Shift+O: a page of the local server is kept, the confirmation says so (and says
        // "Already" the second time), the name is renamed from it, the bookmarks flyout shows the line, renames it
        // through the line's path, removes it and says the list is empty. The file is read back from disk, empty.
        // Handlers' own paths, no key is pressed; titles of the walk's own page only.
        await Gesture("shortcut-bookmarks", async s =>
        {
            s.Via = "handler (no key is pressed: the window never takes the keyboard)";
            Guid before = browser.Session.SelectedId ?? Guid.Empty;
            Guid page = await browser.OpenTabAsync(new Uri($"{Origin}/{Pages[2].File}"));
            await WaitUntil(() => browser.ShownTitleForReview == Pages[2].Title, "the page's title");
            s.Mark();
            browser.AddBookmarkForReview();
            await WaitUntil(() => browser.BookmarkConfirmationOpenForReview, "the confirmation open");
            Check(browser.BookmarkConfirmationTextForReview == "Bookmark added", $"the confirmation says \"{browser.BookmarkConfirmationTextForReview}\"");
            Check(browser.BookmarkConfirmationNameForReview == Pages[2].Title, "the confirmation does not show the page's title as the name");
            int closedBefore = browser.BookmarkConfirmationsClosedForReview;
            browser.RenameInConfirmationForReview("Kept page");
            await WaitUntil(() => !browser.BookmarkConfirmationOpenForReview, "the confirmation closed");
            await WaitUntil(() => browser.BookmarkConfirmationsClosedForReview > closedBefore, "the confirmation finished closing");

            browser.AddBookmarkForReview();
            await WaitUntil(() => browser.BookmarkConfirmationOpenForReview, "the confirmation open again");
            Check(browser.BookmarkConfirmationTextForReview == "Already in your bookmarks", $"the second confirmation says \"{browser.BookmarkConfirmationTextForReview}\"");
            Check(browser.BookmarksCountForReview == 1, $"{browser.BookmarksCountForReview} bookmarks after keeping the same page twice");
            browser.HideBookmarkConfirmation();
            await WaitUntil(() => !browser.BookmarkConfirmationOpenForReview, "the second confirmation closed");

            browser.ShowBookmarksForReview();
            await WaitUntil(() => browser.BookmarksFlyoutOpenForReview, "the bookmarks flyout open");
            IReadOnlyList<string> rows = browser.BookmarkRowsForReview;
            Check(rows.Count == 1 && rows[0].StartsWith("Kept page |", StringComparison.Ordinal), $"the bookmarks show: {string.Join(" // ", rows)}");
            Check(!browser.BookmarksEmptyShownForReview, "the bookmarks say they are empty");
            browser.RenameBookmarkLineForReview(0, "Renamed page");
            Check(browser.BookmarkRowsForReview is [{ } renamed] && renamed.StartsWith("Renamed page |", StringComparison.Ordinal),
                $"after the rename the bookmarks show: {string.Join(" // ", browser.BookmarkRowsForReview)}");
            browser.RemoveBookmarkLineForReview(0);
            Check(browser.BookmarksEmptyShownForReview, "the bookmarks do not say they are empty after the removal");
            Check(browser.BookmarksEmptyTextForReview == "No bookmarks yet. Press Ctrl+D to keep a page.", $"the empty text is \"{browser.BookmarksEmptyTextForReview}\"");
            browser.PressEscapeInBookmarksForReview();
            await WaitUntil(() => !browser.BookmarksFlyoutOpenForReview, "the bookmarks flyout closed");

            Bookmarks onDisk = BookmarkStore.Load(browser.BookmarksPathForReview, out string? reason);
            Check(reason is null && onDisk.Count == 0, $"the file holds {onDisk.Count} bookmarks after the removal (unreadable: {reason})");
            browser.CloseTab(page);
            await browser.SelectAsync(before);
        });

        // Ctrl+Shift+C: the shown page's whole address reaches the clipboard seam
        // (the walk's recorder, never the real clipboard); counts and booleans only.
        {
            var shownUri = new Uri($"{Origin}/{Pages[0].File}");
            await browser.OpenTabAsync(shownUri);
            await Until(() => browser.ShownTitleForReview == Pages[0].Title, 5000);
            WalkClipboard.Clear();
            browser.RunShortcutForReview(ShortcutCommand.CopyAddress);
            string? copiedText = WalkClipboard.Last;
            bool copied = copiedText is not null;
            bool matches = copied && copiedText == shownUri.AbsoluteUri;
            WalkChecks.Write(context.OutputFolder, "copy-address-shortcut", copied && matches,
                $"copied={copied}; matches={matches}; length={copiedText?.Length ?? 0}");
            if (!(copied && matches)) failures.Add("Ctrl+Shift+C did not copy the shown page's whole address");
        }

        // ── D5.4, as data: every way a tab is closed here can be undone ───
        // Each way closes a tab on a known page, then the shortcut that opens the closed
        // tab again runs; it holds when the tab is back, showing its page. A way that
        // cannot be pressed (no close button, no menu entry) is false, not skipped.
        async Task<(bool Closed, bool Back)> CloseThenReopen(Func<Guid, Task<bool>> close)
        {
            Guid extra = await browser.OpenTabAsync(new Uri($"{Origin}/{Pages[2].File}"));
            await Task.Delay(300);
            int open = browser.Session.Tabs.Count;
            bool closed = await close(extra) && await Until(() => browser.Session.Tabs.Count == open - 1, 5000);
            if (!closed) return (false, false);
            int after = browser.Session.Tabs.Count;
            browser.RunShortcutForReview(ShortcutCommand.ReopenClosedTab);
            bool back = await Until(() => browser.Session.Tabs.Count == after + 1 && browser.ShownTitleForReview == Pages[2].Title, 5000);
            return (true, back);
        }

        void Undone(string name, (bool Closed, bool Back) result) =>
            WalkChecks.Write(context.OutputFolder, name, result.Closed && result.Back, $"closed={result.Closed}; back={result.Back}");

        Undone("d5.4-close-button-undone", await CloseThenReopen(async id =>
        {
            // The line's container and its button are realized on a later layout pass: pressed again until there.
            bool pressed = false;
            await Until(() => pressed = browser.ClickCloseButtonOfTabForReview(id), 5000);
            return pressed;
        }));
        Undone("d5.4-menu-close-undone", await CloseThenReopen(async id =>
        {
            IReadOnlyList<BrowserWindow.ReviewMenuEntry> entries = await browser.OpenTabMenuForReviewAsync(id);
            return entries.Any(e => e.AutomationId == "TabMenu_Close" && e.Drawn) && browser.ChooseMenuEntryForReview("TabMenu_Close");
        }));
        Undone("d5.4-middle-click-undone", await CloseThenReopen(id => Task.FromResult(browser.MiddleClickTabForReview(id))));

        // The other controls that destroy something, found by reading the views (a "Remove"
        // beside each stored site permission in the site settings flyout, BrowserWindow.Security):
        // told here as a count; the manager decides what it means.
        WalkChecks.Write(context.OutputFolder, "d5.4-other-destroying-controls", true, "found=1");

        // ── D9.3, the part seen without real keys: Edge's standard shortcuts the table lacks ──
        // A measure, not a gate: each name is mapped to the gesture Edge gives it and the
        // command of the table that should run it (null: the table has no such command at
        // all). It is missing when the table does not map that gesture to that command.
        // (A tab by number is Ctrl+1..8 in Edge, Ctrl+1 stands for it; Ctrl+= and Ctrl+- zoom.)
        (string Name, KeyGesture Gesture, ShortcutCommand? Command)[] edge =
        [
            ("NewTab", new KeyGesture("T", Ctrl: true), ShortcutCommand.NewTab),
            ("CloseTab", new KeyGesture("W", Ctrl: true), ShortcutCommand.CloseTab),
            ("ReopenClosedTab", new KeyGesture("T", Ctrl: true, Shift: true), ShortcutCommand.ReopenClosedTab),
            ("FocusAddress", new KeyGesture("L", Ctrl: true), ShortcutCommand.FocusAddress),
            ("Find", new KeyGesture("F", Ctrl: true), ShortcutCommand.Find),
            ("Reload", new KeyGesture("F5"), ShortcutCommand.Reload),
            ("Back", new KeyGesture("Left", Alt: true), ShortcutCommand.Back),
            ("Forward", new KeyGesture("Right", Alt: true), ShortcutCommand.Forward),
            ("NextTab", new KeyGesture("Tab", Ctrl: true), ShortcutCommand.NextTab),
            ("PreviousTab", new KeyGesture("Tab", Ctrl: true, Shift: true), ShortcutCommand.PreviousTab),
            ("TabByNumber", new KeyGesture("Number1", Ctrl: true), ShortcutCommand.ShowItem1),
            ("ZoomIn", new KeyGesture("Add", Ctrl: true), null),
            ("ZoomOut", new KeyGesture("Subtract", Ctrl: true), null),
            ("ZoomReset", new KeyGesture("Number0", Ctrl: true), null),
            // Edge documents F6 as "switch focus to next pane"; from the page the next pane is the address field.
            ("F6", new KeyGesture("F6"), ShortcutCommand.NextPane),
        ];
        // The zoom keys are the engine's own (ZoomKeys, EngineZoomKeys), not the table's.
        var engineZoom = new Dictionary<string, int> { ["Add"] = 0x6B, ["Subtract"] = 0x6D, ["Number0"] = 0x30 };
        bool Present((string Name, KeyGesture Gesture, ShortcutCommand? Command) e) => e.Command is null
            ? engineZoom.TryGetValue(e.Gesture.Key, out int vk) && ZoomKeys.IsZoomChord(vk, e.Gesture.Ctrl, e.Gesture.Alt)
            : Shortcuts.Find(e.Gesture) == e.Command;
        string[] missing = [.. edge.Where(e => !Present(e)).Select(e => e.Name)];
        WalkChecks.Write(context.OutputFolder, "d9.3-edge-shortcuts-missing", missing.Length == 0,
            $"missing={missing.Length}; {string.Join(",", missing)}");

        foreach (Guid id in visited.Concat(browser.Session.Tabs.Select(t => t.Id).Where(i => i != home)).ToList())
            browser.CloseTab(id);
        await browser.SelectAsync(home);
        await Task.Delay(300);

        // ── D9.3: F6 and Shift+F6 move the focus between the panes ──
        // From the page: the address field, the tab list, the page again; Shift+F6 from the page goes to the
        // tab list. The command is run by the handler (no key is pressed); the detail tells where the focus was.
        {
            async Task<string> Step(ShortcutCommand? run, string expected)
            {
                if (run is { } c) browser.RunShortcutForReview(c);
                await Until(() => browser.FocusedPaneForReview == expected, 2000);
                return browser.FocusedPaneForReview;
            }
            browser.FocusPageForReview();
            string start = await Step(null, "page");
            string first = await Step(ShortcutCommand.NextPane, "address");
            string second = await Step(ShortcutCommand.NextPane, "tabs");
            string third = await Step(ShortcutCommand.NextPane, "page");
            string back = await Step(ShortcutCommand.PreviousPane, "tabs");
            WalkChecks.Write(context.OutputFolder, "f6-moves-between-panes",
                start == "page" && first == "address" && second == "tabs" && third == "page" && back == "tabs",
                $"from the page, F6 put the focus in: {first}, then {second}, then {third}; Shift+F6 from the page: {back} (start: {start})");
            browser.FocusPageForReview();

            // The same from the page by the key: F6 posted to the engine's input window, as a pressed key reaches it.
            // One step only (the address field): the tab list would mean the key ran twice.
            async Task<string> Pressed(bool shift)
            {
                browser.FocusPageForReview();
                await Until(() => browser.FocusedPaneForReview == "page", 2000);
                string before = browser.FocusedPaneForReview;
                bool sent = false;
                await Until(() => sent = EngineKeys.Press(0x75, shift), 2000);
                if (!sent) return "no input window focused";
                await Until(() => browser.FocusedPaneForReview != before, 1000);
                await Task.Delay(200);
                return browser.FocusedPaneForReview;
            }
            string keyed = await Pressed(false);
            string keyedBack = await Pressed(true);
            WalkChecks.Write(context.OutputFolder, "f6-key-from-the-page",
                keyed == "address" && keyedBack == "tabs",
                $"F6 pressed in the page put the focus in: {keyed}; Shift+F6 pressed in the page: {keyedBack}");
            browser.FocusPageForReview();
        }

        // ── The zoom keys ────────────────────────────────────────────────
        // Ctrl+Plus, Ctrl+Minus and Ctrl+0 with the page focused: the keys are posted to the engine's input
        // window with Ctrl held in the thread's key state (EngineKeys), the path a pressed key takes from there.
        // The step is compared with the one a Ctrl+wheel notch gives, the engine's own.
        await Gesture("zoom-keys", async s =>
        {
            s.Via = "the keys posted to the engine's input window (no key of the keyboard is pressed)";
            browser.FocusPageForReview();
            await WaitUntil(EngineKeys.FocusIsEngineInput, "the page's input window has the focus");
            const string Ratio = "String(window.devicePixelRatio)";
            string start = await browser.ExecuteScriptAsync(Ratio);
            Check(browser.ZoomKeyWindowsForReview > 0, "no engine input window carries the zoom keys");
            Check(browser.EngineShortcutsOnForReview == false, "the engine's shortcuts are on before any key");

            s.Mark();
            Check(EngineKeys.PressWithCtrl(ZoomKeys.VirtualKeys[0]), "the page's input window is not focused");
            await WaitUntilScriptIsNot(Ratio, start, "Ctrl+Plus changed the scale");
            string larger = await browser.ExecuteScriptAsync(Ratio);
            Check(browser.EngineShortcutsOnForReview == false, "the engine's shortcuts stayed on after Ctrl+Plus");

            Check(EngineKeys.PressWithCtrl(0x30), "the page's input window is not focused");
            await WaitScriptIs(Ratio, start, "Ctrl+0 back to the actual size");

            Check(EngineKeys.WheelWithCtrl(+1), "the page's input window is not focused");
            await WaitUntilScriptIsNot(Ratio, start, "a Ctrl+wheel notch changed the scale");
            string wheel = await browser.ExecuteScriptAsync(Ratio);
            Check(wheel == larger, $"Ctrl+Plus gave {larger}, a Ctrl+wheel notch {wheel}");
            Check(EngineKeys.PressWithCtrl(0x30), "the page's input window is not focused");
            await WaitScriptIs(Ratio, start, "Ctrl+0 after the wheel");

            Check(EngineKeys.PressWithCtrl(ZoomKeys.VirtualKeys[1]), "the page's input window is not focused");
            await WaitUntilScriptIsNot(Ratio, start, "Ctrl+Minus changed the scale");
            string smaller = await browser.ExecuteScriptAsync(Ratio);
            Check(double.Parse(smaller.Trim('"'), CultureInfo.InvariantCulture) < double.Parse(start.Trim('"'), CultureInfo.InvariantCulture),
                $"Ctrl+Minus gave {smaller} from {start}");
            Check(EngineKeys.PressWithCtrl(0x30), "the page's input window is not focused");
            await WaitScriptIs(Ratio, start, "Ctrl+0 after Ctrl+Minus");
            Check(browser.EngineShortcutsOnForReview == false, "the engine's shortcuts stayed on");
        });

        // ── Find in page ─────────────────────────────────────────────────
        browser.SetPaneOpen(false);
        await Task.Delay(500);
        browser.SetPaneOpen(true);
        await Task.Delay(800);
        Guid haystack = await browser.OpenTabAsync(new Uri($"{Origin}/needle.html"));
        await Task.Delay(500);
        await Gesture("find-open", async s =>
        {
            s.Via = "handler (Ctrl+F is a key; the window's own method runs what it runs)";
            s.Mark();
            browser.OpenFindForReview();
            await WaitUntil(() => browser.FindBarShownForReview, "the find bar shown");
        });
        await Gesture("find-type-needle", async s =>
        {
            s.Via = "the typed text, which searches as typing does";
            s.Mark();
            browser.TypeFindForReview("needle");
            await WaitUntil(() => browser.FindMatchesForReview == 3, "three matches");
        });
        await Note($"find: \"needle\" in a page that holds it 3 times: {browser.FindMatchesForReview} matches, the bar says \"{browser.FindCountTextForReview}\": "
                   + (browser.FindMatchesForReview == 3 ? "pass" : "FAIL"));
        await Task.Delay(500);
        if (captureFind)
        {
            context.Report.Surfaces.Add(await InstrumentWork.CaptureWindowFrameAsync(
                context.Run, browser, "browser", "find", "Find in page: three matches of one word", loaded, 0));
            context.Step("browser/find captured");
        }
        await Gesture("find-next", async s =>
        {
            int active = browser.FindActiveForReview;
            s.Mark();
            Check(browser.ClickFindNextForReview(), "the next button offered no invoke");
            await WaitUntil(() => browser.FindActiveForReview != active, "another match active");
        });
        await Gesture("find-previous", async s =>
        {
            int active = browser.FindActiveForReview;
            s.Mark();
            Check(browser.ClickFindPreviousForReview(), "the previous button offered no invoke");
            await WaitUntil(() => browser.FindActiveForReview != active, "another match active");
        });
        await Gesture("find-close", async s =>
        {
            s.Mark();
            Check(browser.ClickFindCloseForReview(), "the close button offered no invoke");
            await WaitUntil(() => !browser.FindBarShownForReview, "the bar hidden");
        });

        // Typing while no field of the page has the focus opens the search with
        // what was typed; typing in a field of the page stays the page's.
        await Gesture("find-by-typing", async s =>
        {
            s.Via = "a character posted to the engine's input window (no key of the keyboard is pressed)";
            browser.FocusPageForReview();
            await Task.Delay(300);
            s.Mark();
            // k is in the page once ("haystack"); the last search, "needle", three times.
            Check(EngineKeys.Type('k'), "the page's input window is not focused");
            await WaitUntil(() => browser.FindBarShownForReview, "the find bar opened by typing");
            Check(browser.FindTextForReview == "k", $"the find box holds \"{browser.FindTextForReview}\", not the typed k");
            await WaitUntil(() => browser.FindMatchesForReview == 1, "the one match of the typed k");
        });
        await Note($"find by typing: k typed with no field focused: bar shown {browser.FindBarShownForReview}, box \"{browser.FindTextForReview}\", {browser.FindMatchesForReview} matches (expected 1)");
        await Gesture("find-by-typing-close", async s =>
        {
            s.Mark();
            Check(browser.ClickFindCloseForReview(), "the close button offered no invoke");
            await WaitUntil(() => !browser.FindBarShownForReview, "the bar hidden");
        });
        await Gesture("type-in-page-field", async s =>
        {
            s.Via = "a character posted to the engine's input window while a field of the page has the focus";
            browser.FocusPageForReview();
            await Task.Delay(300);
            await browser.ExecuteScriptAsync("(function(){var i=document.createElement('input');i.id='typed';document.body.appendChild(i);i.focus();})()");
            await Task.Delay(300);
            s.Mark();
            Check(EngineKeys.Type('n'), "the page's input window is not focused");
            await WaitScriptIs("document.getElementById('typed').value", "\"n\"", "the page's field holds the typed n");
            await Task.Delay(600);
            Check(!browser.FindBarShownForReview, "the find bar opened while a field of the page had the focus");
        });
        await Gesture("no-spellcheck", async s =>
        {
            s.Via = "a read of the page's own spellcheck properties";
            await browser.ExecuteScriptAsync("(function(){var i=document.createElement('input');i.id='redo';document.body.appendChild(i);})()");
            Check(await browser.ExecuteScriptAsync("document.documentElement.spellcheck") == "false", "the page's root still checks spelling");
            Check(await browser.ExecuteScriptAsync("document.getElementById('redo').spellcheck") == "false", "a field of the page still checks spelling");
        });
        await Gesture("redo-in-page-field", async s =>
        {
            s.Via = "keys posted to the engine's input window while a field of the page has the focus";
            browser.FocusPageForReview();
            await Task.Delay(300);
            await browser.ExecuteScriptAsync("document.getElementById('redo').focus()");
            await Task.Delay(300);
            Check(EngineKeys.Type('a') && EngineKeys.Type('b'), "the page's input window is not focused");
            await WaitScriptIs("document.getElementById('redo').value", "\"ab\"", "the page's field holds the typed ab");
            s.Mark();
            Check(EngineKeys.PressWithCtrl(0x5A), "the page's input window is not focused");
            await WaitUntilScriptIsNot("document.getElementById('redo').value", "\"ab\"", "the field undone");
            string undone = await browser.ExecuteScriptAsync("document.getElementById('redo').value");
            Check(EngineKeys.PressWithCtrl(0x59), "the page's input window is not focused");
            await Task.Delay(500);
            string afterY = await browser.ExecuteScriptAsync("document.getElementById('redo').value");
            Check(afterY == undone, $"Ctrl+Y redid the field ({afterY} after {undone})");
            Check(EngineKeys.PressWithCtrlShift(0x5A), "the page's input window is not focused");
            await WaitUntilScriptIsNot("document.getElementById('redo').value", undone, "the field redone by Ctrl+Shift+Z");
        });
        await Gesture("redo-in-address-field", async s =>
        {
            s.Via = "keys posted to the window with the address field focused (no key of the keyboard is pressed)";
            Check(browser.TypeAddressForReview(""), $"the address field did not take the focus ({browser.TypeAddressNote})");
            await Task.Delay(200);
            Check(EngineKeys.Type('a') && EngineKeys.Type('b'), "no window has the focus");
            await WaitUntil(() => browser.AddressTextForReview == "ab", "the address field holds the typed ab");
            s.Mark();
            Check(EngineKeys.PressWithCtrl(0x5A), "no window has the focus");
            await WaitUntil(() => browser.AddressTextForReview != "ab", "the address field undone");
            string undone = browser.AddressTextForReview;
            Check(EngineKeys.PressWithCtrl(0x59), "no window has the focus");
            await Task.Delay(500);
            Check(browser.AddressTextForReview == undone, $"Ctrl+Y redid the address field ({browser.AddressTextForReview})");
            Check(EngineKeys.PressWithCtrlShift(0x5A), "no window has the focus");
            await WaitUntil(() => browser.AddressTextForReview != undone, "the address field redone by Ctrl+Shift+Z");
            browser.PressEscapeInAddressForReview();
        });
        await Note($"type in a page field: bar shown {browser.FindBarShownForReview} (expected False)");
        browser.CloseTab(haystack);
        await browser.SelectAsync(home);
        await Task.Delay(300);

        // ── The media card ───────────────────────────────────────────────
        browser.SetPaneOpen(false);
        await Task.Delay(500);
        browser.SetPaneOpen(true);
        await Task.Delay(800);
        await Note($"panel open before the media card: {browser.PaneOpenForReview} (narrow state {browser.PaneOverPageForReview})");
        Guid audio = await browser.OpenTabAsync(new Uri($"{Origin}/audio.html"));
        await Task.Delay(300);
        // Muted before the sound starts: no walk reaches the speakers.
        if (!browser.SetMutedForReview(audio, true)) failures.Add("the audio page has no web view to mute");
        await browser.ExecuteScriptAsync("document.getElementById('a').play(); 0");
        bool shown = await Until(() => browser.MediaCardShownForReview, 4000);
        string startedBy = "ExecuteScriptAsync";
        if (!shown)
        {
            // A page may not start sound on its own: the start is made a gesture's (DevTools protocol, userGesture).
            await browser.CallDevToolsForReviewAsync("Runtime.evaluate",
                "{\"expression\":\"document.getElementById('a').play()\",\"userGesture\":true,\"awaitPromise\":true}");
            startedBy = "a DevTools Runtime.evaluate with userGesture (ExecuteScriptAsync alone started no sound)";
            shown = await Until(() => browser.MediaCardShownForReview, 8000);
        }
        await Note($"media: the audio was started by {startedBy}; the card shows: {(shown ? "pass" : "FAIL")}");
        if (shown)
        {
            await Until(() => browser.MediaReadForReview && browser.MediaTitleForReview == "Walk tone", 5000);
            await Task.Delay(1500);
            await Note($"media: the card shows the title \"{browser.MediaTitleForReview}\" and the artist \"{browser.MediaArtistForReview}\": "
                       + (browser.MediaTitleForReview == "Walk tone" && browser.MediaArtistForReview == "Deckle" ? "pass" : "FAIL"));
            await Note($"media: the card is {browser.MediaCardHeightForReview} px high");
            if (browser.MediaTitleForReview != "Walk tone") failures.Add($"the media card's title read \"{browser.MediaTitleForReview}\"");

            // D5.7, as data: what the card says of what plays and of the tab it plays in. The
            // card is read as it stands (every TextBlock of it); it is not changed to pass.
            WalkChecks.Write(context.OutputFolder, "d5.7-card-shows-what-plays", browser.MediaTitleForReview == "Walk tone",
                $"titleRead={browser.MediaTitleForReview == "Walk tone"}");
            IReadOnlyList<string> cardTexts = browser.MediaCardTextsForReview;
            IReadOnlyList<string> tabLabels = browser.PanelLabelsForReview(audio);
            bool namesTitle = tabLabels.Count > 0 && tabLabels[0].Length > 0 && cardTexts.Any(t => t.Contains(tabLabels[0], StringComparison.OrdinalIgnoreCase));
            bool namesSite = tabLabels.Count > 1 && tabLabels[1].Length > 0 && cardTexts.Any(t => t.Contains(tabLabels[1], StringComparison.OrdinalIgnoreCase));
            WalkChecks.Write(context.OutputFolder, "d5.7-card-names-its-tab", namesTitle || namesSite,
                $"cardTexts={cardTexts.Count}; tabLabels={tabLabels.Count(l => l.Length > 0)}; namesTitle={namesTitle}; namesSite={namesSite}");
            if (captureMedia)
            {
                context.Report.Surfaces.Add(await InstrumentWork.CaptureWindowFrameAsync(
                    context.Run, browser, "browser", "media", "The media card while a tone plays", loaded, 0));
                await WindowRender.WriteAsync(context.Run, browser, "media");
                context.Step("browser/media captured");
            }
            await SessionProbe(Note);
        }
        else
        {
            failures.Add("the media card did not show for a page that plays a tone");
            foreach (string name in new[] { "d5.7-card-shows-what-plays", "d5.7-card-names-its-tab", "d5.7-play-pause-acts-on-tab", "d5.7-title-selects-tab", "d5.7-close-pauses-tab" })
                WalkChecks.Write(context.OutputFolder, name, false, "cardShown=False");
        }

        if (shown)
        {
            bool pausePressed = false, audioPausedByCard = false;
            await Gesture("media-play-pause-pauses", async s =>
            {
                Check(!browser.MediaPausedForReview, "the media was already paused");
                s.Mark();
                pausePressed = browser.ClickMediaPlayPauseForReview();
                Check(pausePressed, "the play/pause button offered no invoke");
                await WaitUntil(() => browser.MediaPausedForReview, "the card reading paused");
                string paused = await browser.ExecuteScriptAsync("document.getElementById('a').paused");
                audioPausedByCard = paused == "true";
                Check(paused == "true", $"the page's audio element reads paused={paused}");
                await Note("media: paused through the card; the page's audio element says paused=true");
            });
            WalkChecks.Write(context.OutputFolder, "d5.7-play-pause-acts-on-tab", pausePressed && audioPausedByCard,
                $"pressed={pausePressed}; audioPaused={audioPausedByCard}");
            // Paused from the card, the card stays; its reads must not keep the
            // stall watch awake: at rest, nothing ticks.
            var pausedRest = Stopwatch.StartNew();
            bool restsPaused = await Until(() => !browser.StallWatchRunningForReview, 12000);
            await Note($"media: paused from the card, the stall watch rests: {(restsPaused ? "pass" : "FAIL")} (waited {pausedRest.ElapsedMilliseconds} ms)");
            WalkChecks.Write(context.OutputFolder, "d3.9-stall-watch-rests-with-card-paused", restsPaused,
                $"running={browser.StallWatchRunningForReview}; waitedMs={pausedRest.ElapsedMilliseconds}");
            if (!restsPaused) failures.Add("paused from the media card, the stall watch never came to rest");
            await Gesture("media-play-pause-resumes", async s =>
            {
                s.Mark();
                Check(browser.ClickMediaPlayPauseForReview(), "the play/pause button offered no invoke");
                await WaitUntil(() => !browser.MediaPausedForReview, "the card reading playing");
            });
            // The page is muted from its start (above), so the button is pressed
            // to unmute it, then to mute it again: both ways are checked, and the
            // page ends muted.
            await Gesture("media-mute", async s =>
            {
                Check(browser.MediaMutedForReview, "the page was not muted before the gesture");
                s.Mark();
                Check(browser.ClickMediaMuteForReview(), "the mute button offered no invoke");
                await WaitUntil(() => !browser.MediaMutedForReview, "the page not muted");
                Check(browser.ClickMediaMuteForReview(), "the mute button offered no invoke the second time");
                await WaitUntil(() => browser.MediaMutedForReview, "the page muted");
            });
            bool titlePressed = false, titleSelected = false;
            await Gesture("media-title-selects-the-playing-item", async s =>
            {
                await browser.SelectAsync(home);
                await Task.Delay(300);
                Check(browser.Session.SelectedId == home, "the first item was not selected");
                s.Mark();
                titlePressed = browser.ClickMediaTitleForReview();
                Check(titlePressed, "the title offered no invoke");
                await WaitUntil(() => browser.Session.SelectedId == audio, "the playing item selected");
                titleSelected = true;
            });
            WalkChecks.Write(context.OutputFolder, "d5.7-title-selects-tab", titlePressed && titleSelected,
                $"pressed={titlePressed}; selected={titleSelected}");
            await Note($"media: on a page with no handler and no video, the next button enabled: {browser.MediaNextEnabledForReview}, "
                       + $"the picture-in-picture button enabled: {browser.MediaPipEnabledForReview}: "
                       + (!browser.MediaNextEnabledForReview && !browser.MediaPipEnabledForReview ? "pass" : "FAIL"));
            if (browser.MediaNextEnabledForReview || browser.MediaPipEnabledForReview)
                failures.Add("the next or picture-in-picture button was enabled on a page with no handler and no video");
            bool closePressed = false, cardHidden = false, closePaused = false;
            await Gesture("media-close", async s =>
            {
                s.Mark();
                closePressed = browser.ClickMediaCloseForReview();
                Check(closePressed, "the close button offered no invoke");
                await WaitUntil(() => !browser.MediaCardShownForReview, "the card hidden");
                cardHidden = true;
                await Task.Delay(500);
                string paused = await browser.ExecuteScriptAsync("document.getElementById('a').paused");
                closePaused = paused == "true";
                Check(paused == "true", $"the page's audio element reads paused={paused} after close");
            });
            WalkChecks.Write(context.OutputFolder, "d5.7-close-pauses-tab", closePressed && cardHidden && closePaused,
                $"pressed={closePressed}; cardHidden={cardHidden}; audioPaused={closePaused}");
        }
        browser.CloseTab(audio);
        await browser.SelectAsync(home);
        await Task.Delay(300);

        // ── The media card on a page with a playlist ─────────────────────
        Guid playlist = await browser.OpenTabAsync(new Uri($"{Origin}/playlist.html"));
        await Task.Delay(300);
        if (!browser.SetMutedForReview(playlist, true)) failures.Add("the playlist page has no web view to mute");
        await browser.ExecuteScriptAsync("document.getElementById('v').play(); 0");
        bool listShown = await Until(() => browser.MediaCardShownForReview, 4000);
        if (!listShown)
        {
            await browser.CallDevToolsForReviewAsync("Runtime.evaluate",
                "{\"expression\":\"document.getElementById('v').play()\",\"userGesture\":true,\"awaitPromise\":true}");
            listShown = await Until(() => browser.MediaCardShownForReview, 8000);
        }
        bool listTitled = listShown && await Until(() => browser.MediaTitleForReview == "Walk playlist", 6000);
        await Note($"media: the playlist page started; the card shows \"{browser.MediaTitleForReview}\": {(listTitled ? "pass" : "FAIL")}");
        if (!listTitled)
        {
            failures.Add("the media card did not show the playlist page");
        }
        else
        {
            await Until(() => browser.MediaNextEnabledForReview && browser.MediaPipEnabledForReview, 4000);
            await Gesture("media-next-calls-the-page", async s =>
            {
                Check(browser.MediaNextEnabledForReview, "the next button was disabled on a page with a nexttrack handler");
                s.Mark();
                Check(browser.ClickMediaNextForReview(), "the next button offered no invoke");
                await WaitScriptIs("window.__next || 0", "1", "the page's next handler called once");
                await Note("media: next pressed through the card's automation peer; the page's nexttrack handler ran once (window.__next = 1)");
            });
            await Gesture("media-previous-calls-the-page", async s =>
            {
                s.Mark();
                Check(browser.ClickMediaPreviousForReview(), "the previous button offered no invoke");
                await WaitScriptIs("window.__previous || 0", "1", "the page's previous handler called once");
                await Note("media: previous pressed through the card's automation peer; the page's previoustrack handler ran once (window.__previous = 1)");
            });
            await Gesture("media-picture-in-picture-asks-the-page", async s =>
            {
                Check(browser.MediaPipEnabledForReview, "the picture-in-picture button was disabled on a page with a video");
                s.Mark();
                Check(browser.ClickMediaPipForReview(), "the picture-in-picture button offered no invoke");
                await WaitScriptIs("window.__pip || 0", "1", "the page's requestPictureInPicture called once");
                await Note("media: picture in picture pressed through the card's automation peer; the page's requestPictureInPicture was called once (window.__pip = 1). "
                           + "The real picture-in-picture window was NOT opened (the page replaced the function); it is left to Louis's trial");
            });
            const double OldCardHeight = 138;
            await Gesture("media-card-is-compact", async s =>
            {
                s.Mark();
                double height = browser.MediaCardHeightForReview;
                await Note($"media: the card is {height} px high with a video playing (it was {OldCardHeight} px)");
                Check(height > 0 && height <= OldCardHeight * 2 / 3, $"the card is {height} px high, more than two thirds of {OldCardHeight}");
            });
            await Gesture("media-seek-bar-seeks", async s =>
            {
                Check(browser.MediaSeekShownForReview, "the bar was hidden for a video with a duration");
                s.Mark();
                Check(browser.SeekMediaForReview(0.5), "the bar could not be set");
                await Task.Delay(300);
                double at = double.Parse((await browser.ExecuteScriptAsync("document.getElementById('v').currentTime")).Trim('"'), CultureInfo.InvariantCulture);
                double length = double.Parse((await browser.ExecuteScriptAsync("document.getElementById('v').duration")).Trim('"'), CultureInfo.InvariantCulture);
                await Note($"media: the bar set to half; the video reads {at:0.00} s of {length:0.00} s");
                Check(length > 0 && at > length * 0.4 && at < length * 0.7, $"the video reads {at} s of {length} s after the bar was set to half");
            });
            await Gesture("media-rail-player-pauses", async s =>
            {
                browser.SetPaneOpen(false);
                await WaitUntil(() => browser.MediaRailShownForReview, "the player shown in the closed navigation");
                Check(!browser.MediaCardShownForReview, "the card showed beside the player of the closed navigation");
                await WaitUntil(() => browser.MediaRailTipForReview.Contains("Walk playlist", StringComparison.Ordinal), "the player's tooltip saying the title");
                s.Mark();
                Check(browser.ClickMediaRailForReview(), "the player offered no invoke");
                await WaitScriptIs("document.getElementById('v').paused", "true", "the video paused by the player");
                browser.SetPaneOpen(true);
                await WaitUntil(() => browser.MediaCardShownForReview && !browser.MediaRailShownForReview, "the card back with the navigation open");
            });
        }

        await browser.ExecuteScriptAsync("document.getElementById('v').loop = false; document.getElementById('v').style.background = '#c00'; document.body.style.minHeight = '3000px'; scrollTo(0, 40); 0");
        browser.PageMenuInRootForReview = true;
        async Task RightClickAsync(double x, double y)
        {
            string at = string.Create(CultureInfo.InvariantCulture, $"\"x\":{x:0.##},\"y\":{y:0.##}");
            await browser.CallDevToolsForReviewAsync("Input.dispatchMouseEvent", $"{{\"type\":\"mouseMoved\",{at}}}");
            await browser.CallDevToolsForReviewAsync("Input.dispatchMouseEvent", $"{{\"type\":\"mousePressed\",{at},\"button\":\"right\",\"buttons\":2,\"clickCount\":1}}");
            await browser.CallDevToolsForReviewAsync("Input.dispatchMouseEvent", $"{{\"type\":\"mouseReleased\",{at},\"button\":\"right\",\"buttons\":0,\"clickCount\":1}}");
        }
        async Task<(double Tx, double Ty, double Vx, double Vy)> PointsAsync()
        {
            using var points = System.Text.Json.JsonDocument.Parse(await browser.ExecuteScriptAsync(
                "(function(){var h=document.querySelector('h1').getBoundingClientRect(),v=document.getElementById('v').getBoundingClientRect();"
                + "return {tx:h.left+60,ty:h.top+h.height/2,vx:v.left+v.width/2,vy:v.top+v.height/2};})()"));
            System.Text.Json.JsonElement p = points.RootElement;
            return (p.GetProperty("tx").GetDouble(), p.GetProperty("ty").GetDouble(), p.GetProperty("vx").GetDouble(), p.GetProperty("vy").GetDouble());
        }
        async Task<IReadOnlyList<BrowserWindow.ReviewMenuEntry>> OpenPageMenuAsync(double x, double y)
        {
            await RightClickAsync(x, y);
            return await browser.PageMenuEntriesForReviewAsync();
        }
        async Task ClosePageMenuAsync() =>
            Check(await browser.ClosePageMenuForReviewAsync(), "the page menu stayed open after it was hidden");
        string[] Ids(IReadOnlyList<BrowserWindow.ReviewMenuEntry> entries) => [.. entries.Select(e => e.AutomationId)];
        bool Enabled(IReadOnlyList<BrowserWindow.ReviewMenuEntry> entries, string id) => entries.FirstOrDefault(e => e.AutomationId == id)?.IsEnabled == true;

        (double tx, double ty, double vx, double vy) = await PointsAsync();
        string[] pageIds = ["PageMenu_Back", "PageMenu_Reload", "PageMenu_SavePage", "PageMenu_Print"];
        await Gesture("page-menu-on-the-page", async s =>
        {
            s.Via = "DevTools Input.dispatchMouseEvent (right button)";
            s.Mark();
            IReadOnlyList<BrowserWindow.ReviewMenuEntry> entries = await OpenPageMenuAsync(tx, ty);
            try
            {
                Check(Ids(entries).SequenceEqual(pageIds), $"the menu on the page text offered [{string.Join(", ", Ids(entries))}]");
                Check(entries.All(e => e.Drawn), "an entry of the menu was not drawn");
                Check(Enabled(entries, "PageMenu_Reload") && Enabled(entries, "PageMenu_SavePage") && Enabled(entries, "PageMenu_Print"),
                    "Reload, Save page as or Print was disabled");
                Windows.Foundation.Point anchor = browser.PageMenuAnchorForReview;
                Check(Math.Abs(anchor.X - tx) <= 2 && Math.Abs(anchor.Y - ty) <= 2,
                    $"the menu was anchored at {anchor.X:0.#},{anchor.Y:0.#} for a click at {tx:0.#},{ty:0.#}");
                await Note($"page menu: on the page text [{string.Join(", ", entries.Select(e => e.Text + (e.IsEnabled ? "" : " (off)")))}]; anchor {anchor.X:0.#},{anchor.Y:0.#} for a click at {tx:0.#},{ty:0.#}");
            }
            finally { await ClosePageMenuAsync(); }
        });
        (tx, ty, vx, vy) = await PointsAsync();
        string[] videoIds = [.. pageIds, "PageMenu_LoopVideo", "PageMenu_ShowVideoControls", "PageMenu_SaveVideoFrame", "PageMenu_CopyVideoFrame", "PageMenu_PictureInPicture"];
        await Gesture("page-menu-on-a-video", async s =>
        {
            s.Via = "DevTools Input.dispatchMouseEvent (right button)";
            s.Mark();
            IReadOnlyList<BrowserWindow.ReviewMenuEntry> entries = await OpenPageMenuAsync(vx, vy);
            try
            {
                Check(Ids(entries).SequenceEqual(videoIds), $"the menu on the video offered [{string.Join(", ", Ids(entries))}] (the engine said: {browser.PageMenuTargetForReview})");
                Check(Enabled(entries, "PageMenu_SaveVideoFrame") && Enabled(entries, "PageMenu_CopyVideoFrame") && Enabled(entries, "PageMenu_SavePage"),
                    "Save video frame as, Copy video frame or Save page as was disabled");
                Check(entries.First(e => e.AutomationId == "PageMenu_LoopVideo").IsOn == false, "Loop showed on for a video that does not loop");
                Check(entries.First(e => e.AutomationId == "PageMenu_ShowVideoControls").IsOn == false, "Show controls showed on for a video with none");
                await Note($"page menu: on the video [{string.Join(", ", entries.Select(e => e.Text))}]; Loop {(entries[4].IsOn)}, Show controls {(entries[5].IsOn)}");
            }
            finally { await ClosePageMenuAsync(); }
        });
        await Gesture("page-menu-loop-switch-toggles-the-video", async s =>
        {
            s.Via = "DevTools Input.dispatchMouseEvent (right button), then the entry's UI Automation invoke";
            await OpenPageMenuAsync(vx, vy);
            s.Mark();
            Check(browser.ChooseMenuEntryForReview("PageMenu_LoopVideo"), "the Loop entry offered no invoke");
            await WaitScriptIs("document.getElementById('v').loop", "true", "the video's loop set");
            await Task.Delay(300);
            IReadOnlyList<BrowserWindow.ReviewMenuEntry> again = await OpenPageMenuAsync(vx, vy);
            try
            {
                Check(again.FirstOrDefault(e => e.AutomationId == "PageMenu_LoopVideo")?.IsOn == true, "Loop did not show on after it was switched on");
            }
            finally { await ClosePageMenuAsync(); }
        });
        await Gesture("page-menu-picture-in-picture-asks-the-page", async s =>
        {
            s.Via = "DevTools Input.dispatchMouseEvent (right button), then the entry's UI Automation invoke";
            string before = await browser.ExecuteScriptAsync("window.__pip || 0");
            await OpenPageMenuAsync(vx, vy);
            s.Mark();
            Check(browser.ChooseMenuEntryForReview("PageMenu_PictureInPicture"), "the Picture in picture entry offered no invoke");
            await WaitUntilScriptIsNot("window.__pip || 0", before, "the page's requestPictureInPicture called");
            await Note("page menu: picture in picture asked the page for its stand-in; no real window opened");
        });
        await Gesture("page-menu-video-frame-is-the-video", async s =>
        {
            s.Via = "the capture the two frame entries share (no dialog, no clipboard)";
            s.Mark();
            await OpenPageMenuAsync(vx, vy);
            await ClosePageMenuAsync();
            byte[]? png = await browser.CaptureVideoFrameForReviewAsync();
            Check(png is { Length: > 0 }, "no frame was captured for the marked video");
            using var stream = new Windows.Storage.Streams.InMemoryRandomAccessStream();
            using (var writer = new Windows.Storage.Streams.DataWriter(stream))
            {
                writer.WriteBytes(png!);
                await writer.StoreAsync();
                writer.DetachStream();
            }
            stream.Seek(0);
            Windows.Graphics.Imaging.BitmapDecoder decoder = await Windows.Graphics.Imaging.BitmapDecoder.CreateAsync(stream);
            using var rect = System.Text.Json.JsonDocument.Parse(await browser.ExecuteScriptAsync(
                "(function(){var r=document.getElementById('v').getBoundingClientRect();return {w:r.width,h:r.height,d:devicePixelRatio};})()"));
            double wantedW = rect.RootElement.GetProperty("w").GetDouble() * rect.RootElement.GetProperty("d").GetDouble();
            double wantedH = rect.RootElement.GetProperty("h").GetDouble() * rect.RootElement.GetProperty("d").GetDouble();
            Windows.Graphics.Imaging.PixelDataProvider pixels = await decoder.GetPixelDataAsync();
            byte[] data = pixels.DetachPixelData();
            int width = (int)decoder.PixelWidth, height = (int)decoder.PixelHeight;
            (byte b, byte g, byte r) At(int x, int y) { int i = (y * width + x) * 4; return (data[i], data[i + 1], data[i + 2]); }
            (byte b, byte g, byte r) top = At(width / 2, 1), bottom = At(width / 2, height - 2), middle = At(width / 2, height / 2);
            await Note($"page menu: the video frame is {width}x{height} (the video {wantedW:0}x{wantedH:0}); top pixel rgb({top.r},{top.g},{top.b}), middle rgb({middle.r},{middle.g},{middle.b}), bottom rgb({bottom.r},{bottom.g},{bottom.b}); the video is red on a page of rgb(30,86,49)");
            Check(Math.Abs(width - wantedW) <= 2 && Math.Abs(height - wantedH) <= 2, $"the frame is {width}x{height}, the video {wantedW:0}x{wantedH:0}");
            Check(top.r > 150 && top.g < 40 && bottom.r > 150 && bottom.g < 40 && middle.r > 150, "the frame's edges show the page, not the video");
        });
        browser.PageMenuInRootForReview = false;

        browser.CloseTab(playlist);
        await browser.SelectAsync(home);
        await Task.Delay(300);

        // ── A video that plays goes on in picture-in-picture when its tab is left ──
        Guid video = await browser.OpenTabAsync(new Uri($"{Origin}/video.html"));
        await Task.Delay(300);
        if (!browser.SetMutedForReview(video, true)) failures.Add("the video page has no web view to mute");
        await browser.CallDevToolsForReviewAsync("Runtime.evaluate",
            "{\"expression\":\"window.startVideo()\",\"userGesture\":true,\"awaitPromise\":true}");
        bool videoPlays = await Until(() => browser.IsPlayingForReview(video), 8000);
        await Note($"media: the video page plays: {(videoPlays ? "pass" : "FAIL")}");
        if (!videoPlays)
        {
            failures.Add("the video page never counted as playing");
        }
        else
        {
            const string inWindow = "document.pictureInPictureElement ? 'in' : 'out'";
            async Task WaitVideoPageIs(string expected, string what, int timeoutMs = 8000)
            {
                var clock = Stopwatch.StartNew();
                string seen;
                while ((seen = await browser.ExecuteScriptForReviewAsync(video, inWindow)) != $"\"{expected}\"")
                {
                    if (clock.ElapsedMilliseconds > timeoutMs) throw new TimeoutException($"{what}: the page says {seen} after {timeoutMs} ms");
                    await Task.Delay(50);
                }
            }

            await Gesture("media-leaving-a-playing-video-enters-picture-in-picture", async s =>
            {
                // The sound is the video's own, at about -54 dBFS: unmuted for this step only.
                Check(browser.SetMutedForReview(video, false), "the video page has no web view to unmute");
                s.Mark();
                await browser.SelectAsync(home);
                await WaitVideoPageIs("in", "the video in a picture-in-picture window");
                await Note("media: the video that plays with sound left its tab and went into picture-in-picture (document.pictureInPictureElement set)");
            });
            await Gesture("media-returning-to-a-video-leaves-picture-in-picture", async s =>
            {
                s.Mark();
                await browser.SelectAsync(video);
                await WaitVideoPageIs("out", "the video back in the page");
                await Note("media: the tab of the video shown again took it out of picture-in-picture (document.pictureInPictureElement cleared)");
            });
            await Gesture("media-leaving-a-muted-video-keeps-it-in-the-page", async s =>
            {
                Check(browser.SetMutedForReview(video, true), "the video page has no web view to mute");
                s.Mark();
                await browser.SelectAsync(home);
                await Task.Delay(1500);
                Check(await browser.ExecuteScriptForReviewAsync(video, inWindow) == "\"out\"", "a muted video went into picture-in-picture");
                await Note("media: a muted video left its tab and stayed in the page");
            });
        }
        browser.CloseTab(video);
        await browser.SelectAsync(home);
        await Task.Delay(300);
        const string ReadPage = "(function(){return {title:document.title,paragraphs:document.querySelectorAll('p').length,"
            + "navigation:document.body.innerText.indexOf('Site navigation')>=0,side:document.body.innerText.indexOf('Side link')>=0,"
            + "reading:document.documentElement.hasAttribute('data-deckle-reader'),font:getComputedStyle(document.body).fontFamily};})()";

        async Task<System.Text.Json.JsonElement> ReadShownPage()
        {
            using var parsed = System.Text.Json.JsonDocument.Parse(await browser.ExecuteScriptAsync(ReadPage));
            return parsed.RootElement.Clone();
        }

        Guid article = await browser.OpenTabAsync(new Uri($"{Origin}/article.html"));
        await Gesture("reader-button-shows-on-an-article", async s =>
        {
            s.Via = "the button's visibility after the page loaded";
            Check(await browser.ProbeReaderForReviewAsync(), "the article page was not found readerable");
            await WaitUntil(() => browser.ReaderButtonShownForReview, "the reader button shown");
        });
        await Gesture("shortcut-reader-view-opens-the-article", async s =>
        {
            s.Via = "handler (no key is pressed: the window never takes the keyboard)";
            System.Text.Json.JsonElement before = await ReadShownPage();
            Check(before.GetProperty("navigation").GetBoolean() && before.GetProperty("side").GetBoolean(), "the article page lacks its navigation bar or side links");
            s.Mark();
            browser.RunShortcutForReview(ShortcutCommand.ReaderView);
            await WaitUntil(() => browser.ReaderReadingForReview, "the reader view shown");
            System.Text.Json.JsonElement reader = await ReadShownPage();
            Check(reader.GetProperty("reading").GetBoolean(), "the document is not the reader's");
            Check(reader.GetProperty("title").GetString() == ArticleTitle, $"the reader's title was \"{reader.GetProperty("title").GetString()}\"");
            Check(reader.GetProperty("paragraphs").GetInt32() == 6, $"the reader holds {reader.GetProperty("paragraphs").GetInt32()} paragraphs, not 6");
            Check(!reader.GetProperty("navigation").GetBoolean() && !reader.GetProperty("side").GetBoolean(), "the navigation bar or the side links are still shown");
            Check(reader.GetProperty("font").GetString()!.Contains("Segoe UI", StringComparison.Ordinal), "the reader's font is not the system's");
            Check(browser.ReaderButtonShownForReview, "the reader button is not shown while the reader shows");
        });
        await Gesture("shortcut-reader-view-brings-the-page-back", async s =>
        {
            s.Via = "handler (no key is pressed: the window never takes the keyboard)";
            await browser.WaitForReaderIdleForReview();
            s.Mark();
            browser.RunShortcutForReview(ShortcutCommand.ReaderView);
            await WaitUntil(() => !browser.ReaderReadingForReview, "the reader left");
            await WaitScriptIs("document.documentElement.hasAttribute('data-deckle-reader')", "false", "the original page back");
            await WaitScriptIs("document.body.innerText.indexOf('Site navigation')>=0", "true", "the navigation bar back");
            await WaitUntil(() => browser.ReaderButtonShownForReview, "the reader button shown again");
        });
        await Gesture("reader-button-opens-and-back-leaves", async s =>
        {
            s.Via = "the button's own invoke, then the back command's handler";
            await browser.WaitForReaderIdleForReview();
            s.Mark();
            Check(browser.ClickReaderForReview(), "the reader button could not be pressed");
            await WaitUntil(() => browser.ReaderReadingForReview, "the reader view shown by the button");
            await browser.WaitForReaderIdleForReview();
            browser.RunShortcutForReview(ShortcutCommand.Back);
            await WaitUntil(() => !browser.ReaderReadingForReview, "the reader left by Back");
            await WaitScriptIs("document.body.innerText.indexOf('Site navigation')>=0", "true", "the original page back");
        });
        await Gesture("reader-find-by-typing", async s =>
        {
            s.Via = "a character posted to the engine's input window (no key of the keyboard is pressed)";
            await browser.WaitForReaderIdleForReview();
            browser.RunShortcutForReview(ShortcutCommand.ReaderView);
            await WaitUntil(() => browser.ReaderReadingForReview, "the reader view shown");
            await browser.WaitForReaderIdleForReview();
            browser.FocusPageForReview();
            await Task.Delay(300);
            s.Mark();
            Check(EngineKeys.Type('k'), "the page's input window is not focused");
            await WaitUntil(() => browser.FindBarShownForReview, "the find bar opened by typing in the reader");
            Check(browser.FindTextForReview == "k", $"the find box holds \"{browser.FindTextForReview}\", not the typed k");
            Check(browser.ClickFindCloseForReview(), "the close button offered no invoke");
            await WaitUntil(() => !browser.FindBarShownForReview, "the bar hidden");
            browser.RunShortcutForReview(ShortcutCommand.ReaderView);
            await WaitUntil(() => !browser.ReaderReadingForReview, "the reader left");
        });
        browser.CloseTab(article);

        Guid form = await browser.OpenTabAsync(new Uri($"{Origin}/form.html"));
        await Gesture("reader-button-hidden-on-a-form", async s =>
        {
            s.Via = "the button's visibility after the probe ran";
            Check(!await browser.ProbeReaderForReviewAsync(), "a short form was found readerable");
            Check(!browser.ReaderButtonShownForReview, "the reader button shows on a short form");
        });
        browser.CloseTab(form);
        await browser.SelectAsync(home);
        await Task.Delay(300);
        context.Step("browser/comfort done");

        if (failures.Count > 0) throw new InvalidOperationException(string.Join("; ", failures));

        static async Task<bool> Until(Func<bool> condition, int timeoutMs)
        {
            var clock = Stopwatch.StartNew();
            while (!condition())
            {
                if (clock.ElapsedMilliseconds > timeoutMs) return false;
                await Task.Delay(50);
            }
            return true;
        }
    }

    // The first thing the media card's source was tried against: whether Windows
    // lists a media session for the tone the page plays (the global transport
    // controls the volume flyout and the media keys use). Only whether one carries the
    // tone's title, and how many sessions there are, are noted: what the other
    // sessions play is the maintainer's and is not read.
    private static async Task SessionProbe(Func<string, Task> note)
    {
        try
        {
            GlobalSystemMediaTransportControlsSessionManager manager =
                await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            var sessions = manager.GetSessions();
            bool found = false;
            foreach (GlobalSystemMediaTransportControlsSession session in sessions)
            {
                var properties = await session.TryGetMediaPropertiesAsync();
                if (properties.Title != "Walk tone") continue;
                found = true;
                var timeline = session.GetTimelineProperties();
                var info = session.GetPlaybackInfo();
                var controls = info.Controls;
                await note($"media session of the tone: source app id \"{session.SourceAppUserModelId}\", artist \"{properties.Artist}\", "
                           + $"status {info.PlaybackStatus}, position {timeline.Position.TotalSeconds:0.0} s of {timeline.EndTime.TotalSeconds:0.0} s, "
                           + $"play/pause enabled {controls.IsPlayPauseToggleEnabled}, next enabled {controls.IsNextEnabled}, previous enabled {controls.IsPreviousEnabled}");
            }
            await note($"media sessions of Windows: {sessions.Count} session(s); one carries the tone's title: {(found ? "YES" : "no")}");
        }
        catch (Exception ex)
        {
            await note($"media sessions of Windows: could not be asked ({ex.GetType().Name})");
        }
    }
}
