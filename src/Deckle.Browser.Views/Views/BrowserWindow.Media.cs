using Deckle.Catalog;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Microsoft.Web.WebView2.Core;

namespace Deckle.Browser.Views;

// ─── Browser window: the media card ──────────────────────────────────────────
//
// Shown in the panel, above the foot, while any item's page plays sound
// (CoreWebView2.IsDocumentPlayingAudio). It shows the title, the author or
// artist, the position and duration with a progress bar, and previous,
// play/pause, next, mute, picture-in-picture and close; a click on the title
// selects the item that plays.
//
// Where the card reads from: the page itself, by a script run once a second
// (ExecuteScriptAsync) while the card shows, over navigator.mediaSession.metadata
// and the first playing video or audio element. The Windows media sessions
// (GlobalSystemMediaTransportControlsSessionManager) were tried first and are not
// used: see the note at SessionProbe in the self-check's walk for what was seen.
// Next and previous are what a site declares as its media session: a script
// registered on every web view before its first page (MediaSessionScript) wraps
// navigator.mediaSession.setActionHandler and keeps the page's 'nexttrack' and
// 'previoustrack' handlers (they cannot be read back), and the card calls them.
// Without a kept handler, next presses YouTube's own next button (else it is
// disabled) and previous restarts the media. Play/pause, picture-in-picture are
// scripts too; mute is the engine's (CoreWebView2.IsMuted).
//
// Leaving the tab of a video that plays with sound (the selection changes, in
// ApplySelection) puts the video in a picture-in-picture window, by the page's own
// requestPictureInPicture; coming back takes it out, only when the browser put it
// there (PanelItem.PictureInPictureEntered). The rule is AutoPictureInPicture.
//
// The title and the artist are what the page says: never logged.
public sealed partial class BrowserWindow
{
    // The element that plays: the first not paused, else the first.
    private const string PickMedia =
        "var els=[].slice.call(document.querySelectorAll('video,audio'));"
        + "var e=els.find(function(x){return !x.paused&&!x.ended})||els[0];";

    // Registered once per web view, before its first navigation. The handlers the
    // page sets are kept in a map under Symbol.for('deckle.media') on
    // navigator.mediaSession; a null handler removes the entry. It calls the
    // original and never throws into the page.
    private const string MediaSessionScript =
        "(function(){try{var P=window.MediaSession&&MediaSession.prototype;if(!P||!P.setActionHandler)return;"
        + "var orig=P.setActionHandler;var K=Symbol.for('deckle.media');"
        + "P.setActionHandler=function(action,handler){"
        + "try{var s=navigator.mediaSession;var m=s[K];if(!m){m=Object.create(null);Object.defineProperty(s,K,{value:m});}"
        + "if(typeof handler==='function')m[action]=handler;else delete m[action];}catch(e){}"
        + "return orig.apply(this,arguments);};}catch(e){}})();";

    private const string KeptHandler =
        "var K=Symbol.for('deckle.media');var kept=(navigator.mediaSession&&navigator.mediaSession[K])||{};";

    private const string ReadMediaScript =
        "(function(){" + PickMedia + KeptHandler
        + "var m=navigator.mediaSession&&navigator.mediaSession.metadata;"
        + "return JSON.stringify({title:(m&&m.title)?m.title:document.title,artist:(m&&m.artist)?m.artist:'',"
        + "position:e?e.currentTime:0,duration:(e&&isFinite(e.duration))?e.duration:0,paused:e?e.paused:true,"
        + "hasVideo:!!document.querySelector('video'),hasNext:!!kept.nexttrack||!!document.querySelector('.ytp-next-button'),"
        + "hasPrevious:!!kept.previoustrack});})()";

    private const string TogglePlayScript =
        "(function(){" + PickMedia + "if(!e)return;if(e.paused)e.play();else e.pause();})()";

    private const string PauseAllScript =
        "(function(){[].slice.call(document.querySelectorAll('video,audio')).forEach(function(x){x.pause();});})()";

    private const string RestartScript =
        "(function(){" + PickMedia + KeptHandler
        + "if(kept.previoustrack){try{kept.previoustrack({action:'previoustrack'});}catch(x){}return;}"
        + "if(e)e.currentTime=0;})()";

    private const string NextScript =
        "(function(){" + KeptHandler
        + "if(kept.nexttrack){try{kept.nexttrack({action:'nexttrack'});}catch(x){}return;}"
        + "var b=document.querySelector('.ytp-next-button');if(b)b.click();})()";

    // The script that opens or closes picture-in-picture for the video a selector finds: the card's takes the
    // first video of the page, the page menu's the one the right click reached.
    private static string PictureInPictureFor(string selector) =>
        "(function(){var v=" + selector + ";if(!v)return;"
        + "if(document.pictureInPictureElement)document.exitPictureInPicture();"
        + "else v.requestPictureInPicture().catch(function(){});})()";

    // The browser's own picture-in-picture: the video that plays goes into the window
    // (answers true when it asked), and comes out of it again. Not a toggle: a window
    // the person opened is never closed by it.
    private const string EnterPictureInPictureScript =
        "(function(){if(document.pictureInPictureElement)return false;"
        + "var v=[].slice.call(document.querySelectorAll('video')).find(function(x){return !x.paused&&!x.ended});"
        + "if(!v||v.disablePictureInPicture)return false;"
        + "v.requestPictureInPicture().catch(function(){});return true;})()";

    private const string ExitPictureInPictureScript =
        "(function(){if(document.pictureInPictureElement)document.exitPictureInPicture().catch(function(){});})()";

    private static readonly string PictureInPictureScript = PictureInPictureFor("document.querySelector('video')");

    private static async Task RegisterMediaScriptAsync(CoreWebView2 core)
    {
        await core.AddScriptToExecuteOnDocumentCreatedAsync(MediaSessionScript);
        await core.AddScriptToExecuteOnDocumentCreatedAsync(VideoMarkScript);
    }

    private readonly HashSet<Guid> _mediaDismissed = [];
    private DispatcherQueueTimer? _mediaTimer;
    private PanelItem? _mediaItem;
    private bool _mediaPausedByCard;
    private bool _mediaReading;
    private MediaReading? _mediaLast;
    private bool _mediaSeeking;
    private bool _mediaSeekShowing;
    private string _mediaShownTitle = "";
    private string _mediaShownArtist = "";

    private void WireMedia()
    {
        WireMediaSeek();
        _mediaTimer = DispatcherQueue.CreateTimer();
        _mediaTimer.Interval = TimeSpan.FromSeconds(1);
        _mediaTimer.IsRepeating = true;
        _mediaTimer.Tick += (_, _) => _ = ReadMediaAsync();
    }

    private void StopMediaTimer() => _mediaTimer?.Stop();

    // A page began or stopped playing sound. The card follows the one that
    // began last; a page paused from the card keeps it until it is closed.
    private void OnPlayingChanged(PanelItem panel)
    {
        if (panel.IsPlaying)
        {
            _mediaDismissed.Remove(panel.Item.Id);
            _mediaItem = panel;
            _mediaPausedByCard = false;
        }
        else if (_mediaItem == panel && !_mediaPausedByCard)
        {
            _mediaItem = AllItems.FirstOrDefault(p => p.IsPlaying);
        }
        UpdateMediaCard();
    }

    // An item closed takes its card with it.
    private void ForgetMedia(PanelItem panel)
    {
        _mediaDismissed.Remove(panel.Item.Id);
        if (_mediaItem != panel) return;
        _mediaItem = AllItems.FirstOrDefault(p => p != panel && p.IsPlaying);
        _mediaPausedByCard = false;
        UpdateMediaCard();
    }

    // The card shows with the panel open (the rail has no room for it).
    private void UpdateMediaCard()
    {
        if (_mediaTimer is null) return;
        bool show = _mediaItem is { } item && !_mediaDismissed.Contains(item.Item.Id);
        MediaCard.Visibility = show && _pane.IsOpen ? Visibility.Visible : Visibility.Collapsed;
        MediaRailButton.Visibility = show && !_pane.IsOpen ? Visibility.Visible : Visibility.Collapsed;
        if (!show)
        {
            _mediaTimer.Stop();
            return;
        }
        ShowMediaTexts(null);
        ShowMediaIcon();
        // The card reads the page each second only while it plays: a page paused
        // (from the card or its own) has nothing to follow, and each read wakes
        // the stall watch, which must rest when nothing happens. A gesture on the
        // card reads it again itself, and the page playing again restarts this.
        if (!_mediaItem.IsPlaying) _mediaTimer.Stop();
        else if (!_mediaTimer.IsRunning) _mediaTimer.Start();
        _ = ReadMediaAsync();
    }

    private async Task ReadMediaAsync()
    {
        if (_mediaReading || _mediaItem?.View?.CoreWebView2 is not { } core) return;
        _mediaReading = true;
        try
        {
            BrowserActivity.MediaRead();
            MediaReading? reading = MediaReading.Parse(await core.ExecuteScriptAsync(ReadMediaScript));
            if (reading is null || _mediaItem?.View?.CoreWebView2 != core) return;
            ShowMedia(reading, core.IsMuted);
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or InvalidOperationException or ObjectDisposedException)
        {
            // The page is gone or reloading: the next read tries again.
        }
        finally
        {
            _mediaReading = false;
        }
    }

    // The site name the panel's row of the item shows (data, not wording).
    private static string PanelSiteLabel(PanelItem panel) =>
        SiteName.Display(Uri.TryCreate(panel.Item.Url, UriKind.Absolute, out Uri? uri) ? uri : null);

    // The site's icon of the item that plays, the globe while it has none.
    private void ShowMediaIcon()
    {
        ImageSource? icon = _mediaItem?.Icon;
        MediaSiteIcon.Source = icon;
        MediaSiteIcon.Visibility = icon is null ? Visibility.Collapsed : Visibility.Visible;
        MediaSiteGlyph.Visibility = icon is null ? Visibility.Visible : Visibility.Collapsed;
        MediaRailIcon.Source = icon;
        MediaRailIcon.Visibility = MediaSiteIcon.Visibility;
        MediaRailGlyph.Visibility = MediaSiteGlyph.Visibility;
    }

    // The title with the artist after a dash; the tooltip holds the whole text and the site.
    private void ShowMediaTexts(MediaReading? reading)
    {
        string title = reading is { Title.Length: > 0 } ? reading.Title : _mediaItem?.Tooltip ?? "";
        string artist = reading?.Artist ?? "";
        _mediaShownTitle = title;
        _mediaShownArtist = artist;
        string line = artist.Length > 0 ? $"{title} \u2013 {artist}" : title;
        string site = _mediaItem is { } item ? PanelSiteLabel(item) : "";
        MediaTitleText.Text = line;
        Microsoft.UI.Xaml.Controls.ToolTipService.SetToolTip(MediaTitleButton, site.Length > 0 ? $"{line}\n{site}" : line);
        Microsoft.UI.Xaml.Controls.ToolTipService.SetToolTip(MediaRailButton, line);
    }

    private void ShowMedia(MediaReading reading, bool muted)
    {
        _mediaLast = reading;
        ShowMediaTexts(reading);
        ShowMediaIcon();
        MediaSeekSlider.Visibility = reading.Duration > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (!_mediaSeeking)
        {
            _mediaSeekShowing = true;
            MediaSeekSlider.Maximum = Math.Max(1, reading.Duration);
            MediaSeekSlider.Value = Math.Min(reading.Position, MediaSeekSlider.Maximum);
            _mediaSeekShowing = false;
            MediaPositionText.Text = MediaReading.FormatTime(reading.Position);
        }
        MediaDurationText.Text = reading.Duration > 0 ? "/ " + MediaReading.FormatTime(reading.Duration) : "";
        MediaPlayPauseIcon.Glyph = MediaRailState.Glyph = reading.Paused ? Glyphs.Transport.Play : Glyphs.Transport.Pause;
        string playPause = BrowserText.Get(reading.Paused ? "Media_Play" : "Media_Pause");
        Microsoft.UI.Xaml.Controls.ToolTipService.SetToolTip(MediaPlayPauseButton, playPause);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(MediaPlayPauseButton, playPause);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(MediaRailButton, playPause);
        MediaMuteIcon.Glyph = muted ? Glyphs.Browser.Mute : Glyphs.Browser.Volume;
        string mute = BrowserText.Get(muted ? "Media_Unmute" : "Media_Mute");
        Microsoft.UI.Xaml.Controls.ToolTipService.SetToolTip(MediaMuteButton, mute);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(MediaMuteButton, mute);
        MediaNextButton.IsEnabled = reading.HasNext;
        MediaNextButton.Visibility = reading.HasNext ? Visibility.Visible : Visibility.Collapsed;
        MediaPreviousButton.Visibility = reading.HasPrevious ? Visibility.Visible : Visibility.Collapsed;
        MediaPipButton.IsEnabled = reading.HasVideo;
    }

    // Runs a script on the page that plays, then reads the card again.
    private async Task RunMediaScriptAsync(string script)
    {
        if (_mediaItem?.View?.CoreWebView2 is not { } core) return;
        try { await core.ExecuteScriptAsync(script); }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or InvalidOperationException or ObjectDisposedException)
        {
            return;
        }
        await ReadMediaAsync();
    }

    private static string SeekScript(double seconds) =>
        "(function(){" + PickMedia + "if(e)e.currentTime=" + seconds.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + ";})()";

    // A drag or a click on the bar sets the time when the pointer is released;
    // a key or the automation's value sets it at once.
    private void WireMediaSeek()
    {
        MediaSeekSlider.AddHandler(UIElement.PointerPressedEvent,
            new Microsoft.UI.Xaml.Input.PointerEventHandler((_, _) => _mediaSeeking = true), true);
        Microsoft.UI.Xaml.Input.PointerEventHandler release = (_, _) => CommitMediaSeek();
        MediaSeekSlider.AddHandler(UIElement.PointerReleasedEvent, release, true);
        MediaSeekSlider.AddHandler(UIElement.PointerCaptureLostEvent, release, true);
    }

    private void OnMediaSeekChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (_mediaSeekShowing) return;
        MediaPositionText.Text = MediaReading.FormatTime(e.NewValue);
        if (!_mediaSeeking) CommitMediaSeek();
    }

    private void CommitMediaSeek()
    {
        if (_mediaItem is null) return;
        _mediaSeeking = false;
        using var gesture = new GestureScope(BrowserGesture.MediaSeek);
        _ = RunMediaScriptAsync(SeekScript(MediaSeekSlider.Value));
    }

    private void OnMediaTitleClick(object sender, RoutedEventArgs e)
    {
        using var gesture = new GestureScope(BrowserGesture.MediaSelect);
        if (_mediaItem is { } item) SelectItem(item);
        else gesture.Outcome = "refused";
    }

    private void OnMediaPlayPauseClick(object sender, RoutedEventArgs e)
    {
        using var gesture = new GestureScope(BrowserGesture.MediaPlayPause);
        _mediaPausedByCard = _mediaLast is { Paused: false };
        _ = RunMediaScriptAsync(TogglePlayScript);
    }

    // Previous calls the page's previoustrack handler when it set one, else it
    // restarts the media.
    private void OnMediaPreviousClick(object sender, RoutedEventArgs e)
    {
        using var gesture = new GestureScope(BrowserGesture.MediaPrevious);
        _ = RunMediaScriptAsync(RestartScript);
    }

    // Next calls the page's nexttrack handler, else presses the site's own next
    // button (the button is disabled when it has neither).
    private void OnMediaNextClick(object sender, RoutedEventArgs e)
    {
        using var gesture = new GestureScope(BrowserGesture.MediaNext);
        _ = RunMediaScriptAsync(NextScript);
    }

    private void OnMediaMuteClick(object sender, RoutedEventArgs e)
    {
        using var gesture = new GestureScope(BrowserGesture.MediaMute);
        if (_mediaItem?.View?.CoreWebView2 is not { } core)
        {
            gesture.Outcome = "refused";
            return;
        }
        core.IsMuted = !core.IsMuted;
        if (_mediaLast is { } last) ShowMedia(last, core.IsMuted);
    }

    // Picture-in-picture is the page's own (a video only); the engine may
    // refuse a request that no key or click of the page made.
    private void OnMediaPipClick(object sender, RoutedEventArgs e)
    {
        using var gesture = new GestureScope(BrowserGesture.MediaPictureInPicture);
        _ = RunMediaScriptAsync(PictureInPictureScript);
    }

    // The tab being left plays a video with sound: the video goes on in a
    // picture-in-picture window (AutoPictureInPicture says when). The mark is
    // set before the script answers, so a quick return finds it; it is taken
    // back when the page did not ask.
    private void LeaveForPictureInPicture(PanelItem previous)
    {
        if (previous.View?.CoreWebView2 is not { } core) return;
        if (AutoPictureInPicture.OnLeave(previous.IsPlaying, core.IsMuted) != PictureInPictureMove.Enter) return;
        previous.PictureInPictureEntered = true;
        _ = EnterPictureInPictureAsync(previous, core);
    }

    private static async Task EnterPictureInPictureAsync(PanelItem panel, CoreWebView2 core)
    {
        try
        {
            if (await core.ExecuteScriptAsync(EnterPictureInPictureScript) != "true") panel.PictureInPictureEntered = false;
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or InvalidOperationException or ObjectDisposedException)
        {
            panel.PictureInPictureEntered = false;
        }
    }

    // The tab is shown again: a window the browser opened closes, a window the
    // person opened stays.
    private static void ReturnFromPictureInPicture(PanelItem next)
    {
        bool entered = next.PictureInPictureEntered;
        next.PictureInPictureEntered = false;
        if (AutoPictureInPicture.OnReturn(entered) != PictureInPictureMove.Exit) return;
        if (next.View?.CoreWebView2 is { } core) _ = core.ExecuteScriptAsync(ExitPictureInPictureScript);
    }

    // Close pauses what plays and hides the card, until a page starts again.
    private void OnMediaCloseClick(object sender, RoutedEventArgs e)
    {
        using var gesture = new GestureScope(BrowserGesture.MediaClose);
        if (_mediaItem is not { } item) return;
        _mediaDismissed.Add(item.Item.Id);
        _mediaPausedByCard = false;
        UpdateMediaCard();
        if (item.View?.CoreWebView2 is { } core) _ = core.ExecuteScriptAsync(PauseAllScript);
    }
}
