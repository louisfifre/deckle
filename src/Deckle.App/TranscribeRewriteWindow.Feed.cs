using System.Text;
using Deckle.Transcription;
using Microsoft.UI.Dispatching;

namespace Deckle.App;

public sealed partial class TranscribeRewriteWindow
{
    private static readonly TimeSpan FeedInterval = TimeSpan.FromMilliseconds(250);

    private readonly StringBuilder _pendingUtterances = new();
    private DispatcherQueueTimer? _feedTimer;
    private bool _feedStarted;
    private bool _feedParagraph;

    private void StartUtteranceFeed()
    {
        _pendingUtterances.Clear();
        _feedStarted = false;
        _feedParagraph = false;
        _feedTimer ??= CreateFeedTimer();
        _feedTimer.Start();
    }

    private void StopUtteranceFeed()
    {
        _feedTimer?.Stop();
        FlushUtterances();
    }

    private void QueueUtterance(TranscribedUtterance utterance)
    {
        if (!_running) return;
        if (_feedStarted) _pendingUtterances.Append(_feedParagraph ? "\r\r" : " ");
        _pendingUtterances.Append(utterance.Text);
        _feedStarted = true;
        _feedParagraph = utterance.EndedOnSilence;
    }

    private void FlushUtterances()
    {
        if (_pendingUtterances.Length == 0) return;
        AppendText(_pendingUtterances.ToString());
        _pendingUtterances.Clear();
    }

    private DispatcherQueueTimer CreateFeedTimer()
    {
        DispatcherQueueTimer timer = DispatcherQueue.CreateTimer();
        timer.Interval = FeedInterval;
        timer.IsRepeating = true;
        timer.Tick += (_, _) => FlushUtterances();
        return timer;
    }
}
