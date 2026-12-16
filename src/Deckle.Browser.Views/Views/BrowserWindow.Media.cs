using Deckle.Catalog;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Microsoft.Web.WebView2.Core;

namespace Deckle.Browser.Views;

public sealed partial class BrowserWindow
{
    private const string PickMedia =
        "var els=[].slice.call(document.querySelectorAll('video,audio'));"
        + "var e=els.find(function(x){return !x.paused&&!x.ended})||els[0];";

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

    private static string PictureInPictureFor(string selector) =>
        "(function(){var v=" + selector + ";if(!v)return;"
        + "if(document.pictureInPictureElement)document.exitPictureInPicture();"
        + "else v.requestPictureInPicture().catch(function(){});})()";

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

    private void ForgetMedia(PanelItem panel)
    {
        _mediaDismissed.Remove(panel.Item.Id);
        if (_mediaItem != panel) return;
        _mediaItem = AllItems.FirstOrDefault(p => p != panel && p.IsPlaying);
        _mediaPausedByCard = false;
        UpdateMediaCard();
    }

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
        }
        finally
        {
            _mediaReading = false;
        }
    }

    private static string PanelSiteLabel(PanelItem panel) =>
        SiteName.Display(Uri.TryCreate(panel.Item.Url, UriKind.Absolute, out Uri? uri) ? uri : null);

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

    private void OnMediaPreviousClick(object sender, RoutedEventArgs e)
    {
        using var gesture = new GestureScope(BrowserGesture.MediaPrevious);
        _ = RunMediaScriptAsync(RestartScript);
    }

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

    private void OnMediaPipClick(object sender, RoutedEventArgs e)
    {
        using var gesture = new GestureScope(BrowserGesture.MediaPictureInPicture);
        _ = RunMediaScriptAsync(PictureInPictureScript);
    }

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

    private static void ReturnFromPictureInPicture(PanelItem next)
    {
        bool entered = next.PictureInPictureEntered;
        next.PictureInPictureEntered = false;
        if (AutoPictureInPicture.OnReturn(entered) != PictureInPictureMove.Exit) return;
        if (next.View?.CoreWebView2 is { } core) _ = core.ExecuteScriptAsync(ExitPictureInPictureScript);
    }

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
