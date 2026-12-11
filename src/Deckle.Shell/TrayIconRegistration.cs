using System.Runtime.InteropServices;
using Deckle.Core;

namespace Deckle.Shell;

internal interface INotifyIconApi
{
    bool Notify(uint message, ref NOTIFYICONDATA data);
    int LastError { get; }
}

internal enum TrayIconReaddOutcome { Added, RetryLater, GaveUp }

internal sealed class TrayIconRegistration(IntPtr window, INotifyIconApi api)
{
    public const uint IconId = 1;

    public const int MaxTipLength = 127;

    public const int MaxReaddAttempts = 10;

    private string _tip = "";
    private IntPtr _icon;
    private bool _added;
    private int _readdAttempts;
    private bool _readdSequenceClosed = true;

    public IntPtr Window => window;
    public bool IsAdded => _added;
    public string Tip => _tip;
    public IntPtr Icon => _icon;

    public int ReaddAttempts => _readdAttempts;

    public TrayIconReaddOutcome Add()
    {
        _readdAttempts = 1;
        _readdSequenceClosed = false;

        var data = BuildData(NativeMethods.NIF_MESSAGE | NativeMethods.NIF_ICON | NativeMethods.NIF_TIP);
        _added = api.Notify(NativeMethods.NIM_ADD, ref data);
        if (!_added) return TrayIconReaddOutcome.RetryLater;

        _readdSequenceClosed = true;
        return TrayIconReaddOutcome.Added;
    }

    public void Update(string tip, IntPtr icon)
    {
        _tip  = tip.Length > MaxTipLength ? tip[..MaxTipLength] : tip;
        _icon = icon;
        if (!_added) return;

        var data = BuildData(NativeMethods.NIF_ICON | NativeMethods.NIF_TIP);
        api.Notify(NativeMethods.NIM_MODIFY, ref data);
    }

    public TrayIconReaddOutcome Readd()
    {
        _readdAttempts = _readdSequenceClosed ? 1 : _readdAttempts + 1;
        _readdSequenceClosed = false;

        var data = BuildData(NativeMethods.NIF_MESSAGE | NativeMethods.NIF_ICON | NativeMethods.NIF_TIP);
        if (api.Notify(NativeMethods.NIM_ADD, ref data) || api.Notify(NativeMethods.NIM_MODIFY, ref data))
        {
            _added = true;
            _readdSequenceClosed = true;
            return TrayIconReaddOutcome.Added;
        }

        _added = false;
        if (_readdAttempts < MaxReaddAttempts) return TrayIconReaddOutcome.RetryLater;

        _readdSequenceClosed = true;
        return TrayIconReaddOutcome.GaveUp;
    }

    public void Delete()
    {
        if (!_added) return;
        var data = BuildData(0);
        api.Notify(NativeMethods.NIM_DELETE, ref data);
        _added = false;
    }

    private NOTIFYICONDATA BuildData(uint flags)
    {
        return new NOTIFYICONDATA
        {
            cbSize           = (uint)Marshal.SizeOf<NOTIFYICONDATA>(),
            hWnd             = window,
            uID              = IconId,
            uFlags           = flags,
            uCallbackMessage = NativeMethods.WM_TRAY,
            hIcon            = _icon,
            szTip            = _tip,
            szInfo           = "",
            szInfoTitle      = "",
        };
    }
}

internal sealed class Win32NotifyIconApi : INotifyIconApi
{
    public bool Notify(uint message, ref NOTIFYICONDATA data) =>
        NativeMethods.Shell_NotifyIcon(message, ref data);

    public int LastError => Marshal.GetLastWin32Error();
}
