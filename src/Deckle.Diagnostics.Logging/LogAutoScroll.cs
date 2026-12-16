using System;

namespace Deckle.Diagnostics.Logging;

public sealed class LogAutoScroll
{
    public const double BottomTolerance = 2.0;

    private double _lastOffset = double.NaN;
    private double _lastExtent = double.NaN;
    private bool _pausedByScrolling;

    public bool IsFollowing { get; private set; } = true;

    public void SetFollowing(bool following)
    {
        IsFollowing = following;
        _pausedByScrolling = false;
    }

    public bool Observe(double offset, double scrollableHeight, double extentHeight)
    {
        bool contentChanged = !double.IsNaN(_lastExtent)
            && Math.Abs(extentHeight - _lastExtent) > BottomTolerance;
        bool movedUp = !double.IsNaN(_lastOffset)
            && offset < _lastOffset - BottomTolerance;
        _lastOffset = offset;
        _lastExtent = extentHeight;

        bool atBottom = scrollableHeight - offset <= BottomTolerance;
        if (atBottom)
        {
            if (IsFollowing || !_pausedByScrolling) return false;
            IsFollowing = true;
            _pausedByScrolling = false;
            return true;
        }

        if (IsFollowing && movedUp && !contentChanged)
        {
            IsFollowing = false;
            _pausedByScrolling = true;
            return true;
        }

        return false;
    }
}
