using System.Runtime.InteropServices;
using static Deckle.Shell.Taskbar.TaskbarNativeMethods;

namespace Deckle.Shell.Taskbar;

internal static class TaskbarHookInjector
{
    private const string TaskbarWindowClass = "Shell_TrayWnd";
    private const string HookExport = "DeckleTaskbarHookProc";
    private const string GetMessageExport = "DeckleTaskbarGetMessageProc";

    internal const string InjectMessageName = "Deckle.Taskbar.Inject.v1";

    public static InjectionResult Inject(string dllPath)
    {
        nint taskbar = FindWindow(TaskbarWindowClass, null);
        if (taskbar == 0) return InjectionResult.Failed("find_taskbar_window", Marshal.GetLastWin32Error());

        uint threadId = GetWindowThreadProcessId(taskbar, out _);
        if (threadId == 0) return InjectionResult.Failed("get_taskbar_thread", Marshal.GetLastWin32Error());

        if (!NativeLibrary.TryLoad(dllPath, out nint module))
            return InjectionResult.Failed("load_dll", Marshal.GetLastWin32Error());

        try
        {
            if (!NativeLibrary.TryGetExport(module, HookExport, out nint procedure))
                return InjectionResult.Failed("find_hook_export", Marshal.GetLastWin32Error());

            uint message = RegisterWindowMessage(InjectMessageName);
            if (message == 0) return InjectionResult.Failed("register_message", Marshal.GetLastWin32Error());

            nint hook = SetWindowsHookEx(WH_CALLWNDPROC, procedure, module, threadId);
            if (hook == 0) return InjectionResult.Failed("install_hook", Marshal.GetLastWin32Error());

            try
            {
                nint sent = SendMessageTimeout(taskbar, message, 0, 0, SMTO_ABORTIFHUNG | SMTO_BLOCK, 5000, out _);
                if (sent == 0) return InjectionResult.Failed("send_message", Marshal.GetLastWin32Error());
            }
            finally
            {
                UnhookWindowsHookEx(hook);
            }
            return InjectionResult.Success;
        }
        finally
        {
            NativeLibrary.Free(module);
        }
    }
    public static InjectionResult InjectIntoThreads(
        string dllPath, int processId, Func<bool> hasConnected, TimeSpan perThreadWait)
    {
        if (!NativeLibrary.TryLoad(dllPath, out nint module))
            return InjectionResult.Failed("load_dll", Marshal.GetLastWin32Error());

        try
        {
            if (!NativeLibrary.TryGetExport(module, GetMessageExport, out nint procedure))
                return InjectionResult.Failed("find_hook_export", Marshal.GetLastWin32Error());

            uint message = RegisterWindowMessage(InjectMessageName);
            System.Diagnostics.Process process;
            try { process = System.Diagnostics.Process.GetProcessById(processId); }
            catch (ArgumentException) { return InjectionResult.Failed("find_process", 0); }

            using (process)
            {
                InjectionResult last = InjectionResult.Failed("no_thread", 0);
                foreach (System.Diagnostics.ProcessThread thread in process.Threads)
                {
                    uint threadId = (uint)thread.Id;
                    nint hook = SetWindowsHookEx(WH_GETMESSAGE, procedure, module, threadId);
                    if (hook == 0)
                    {
                        last = InjectionResult.Failed("install_hook", Marshal.GetLastWin32Error());
                        continue;
                    }

                    try
                    {
                        PostThreadMessage(threadId, message, 0, 0);
                        var wait = System.Diagnostics.Stopwatch.StartNew();
                        while (wait.Elapsed < perThreadWait && !hasConnected())
                            Thread.Sleep(20);
                    }
                    finally
                    {
                        UnhookWindowsHookEx(hook);
                    }

                    if (hasConnected()) return InjectionResult.Success;
                    last = InjectionResult.Failed("no_thread_answered", 0);
                }
                return last;
            }
        }
        finally
        {
            NativeLibrary.Free(module);
        }
    }
}

internal readonly record struct InjectionResult(bool Succeeded, string Step, int Win32Error)
{
    public static InjectionResult Success { get; } = new(true, "", 0);

    public static InjectionResult Failed(string step, int win32Error) => new(false, step, win32Error);
}


