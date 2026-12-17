using System;
using Deckle.Diagnostics;

namespace Deckle.Notifications;

public sealed class ToastWithdrawIncident
{
    private readonly object _gate = new();
    private bool _failing;

    public void Failed(Exception ex)
    {
        ArgumentNullException.ThrowIfNull(ex);
        lock (_gate)
        {
            if (_failing) return;
            _failing = true;
            DeckleNotificationsSource.Log.ToastWithdrawFailed(ExceptionTypeName.Of(ex), ex.Message);
        }
    }

    public void Succeeded()
    {
        lock (_gate)
        {
            if (!_failing) return;
            _failing = false;
            DeckleNotificationsSource.Log.ToastWithdrawRecovered();
        }
    }
}
