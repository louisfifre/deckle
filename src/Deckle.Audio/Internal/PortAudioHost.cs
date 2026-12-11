using System.Collections.Concurrent;
using System.Runtime.InteropServices;

namespace Deckle.Audio.Internal;

internal readonly record struct PortAudioInputDevice(
    int Index,
    string EndpointId,
    string Name,
    int Channels,
    double SampleRate,
    double HighLatencySeconds,
    bool IsDefault);

// PortAudio is not thread-safe and its WASAPI host expects the COM apartment of the thread that initialised it
internal static class PortAudioHost
{
    private static readonly BlockingCollection<Action> s_queue = new();
    private static readonly object s_startGate = new();
    private static Thread? s_thread;

    private static bool s_initialized;
    private static int s_initError;
    private static int s_openStreams;

    public static T Invoke<T>(Func<T> work)
    {
        EnsureThread();
        if (Thread.CurrentThread == s_thread) return work();

        T result = default!;
        System.Runtime.ExceptionServices.ExceptionDispatchInfo? failure = null;
        using var done = new ManualResetEventSlim();
        s_queue.Add(() =>
        {
            try { result = work(); }
            catch (Exception ex) { failure = System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ex); }
            finally { done.Set(); }
        });
        done.Wait();
        failure?.Throw();
        return result;
    }

    public static int EnsureInitialized()
    {
        if (s_initialized) return 0;
        s_initError = PortAudioInterop.Pa_Initialize();
        s_initialized = s_initError == 0;
        return s_initError;
    }

    public static unsafe IReadOnlyList<PortAudioInputDevice> ListInputs()
    {
        if (EnsureInitialized() != 0) return [];
        if (s_openStreams == 0) RefreshDevices();

        int api = PortAudioInterop.Pa_HostApiTypeIdToHostApiIndex(PortAudioInterop.HostApiWasapi);
        if (api < 0) return [];
        PortAudioInterop.PaHostApiInfo* info = PortAudioInterop.Pa_GetHostApiInfo(api);
        if (info == null) return [];

        var devices = new List<PortAudioInputDevice>();
        for (int i = 0; i < info->DeviceCount; i++)
        {
            int index = PortAudioInterop.Pa_HostApiDeviceIndexToDeviceIndex(api, i);
            if (index < 0) continue;
            PortAudioInterop.PaDeviceInfo* device = PortAudioInterop.Pa_GetDeviceInfo(index);
            if (device == null || device->MaxInputChannels <= 0) continue;
            if (PortAudioInterop.PaWasapi_IsLoopback(index) == 1) continue;

            nint immDevice = 0;
            if (PortAudioInterop.PaWasapi_GetIMMDevice(index, &immDevice) != 0) continue;
            string? endpointId = PortAudioInterop.EndpointIdOf(immDevice);
            if (string.IsNullOrEmpty(endpointId)) continue;

            string name = PortAudioInterop.Utf8(device->Name)?.Trim() ?? "";
            devices.Add(new PortAudioInputDevice(
                index,
                endpointId,
                name.Length == 0 ? CaptureDeviceIdentity.UnknownName : name,
                device->MaxInputChannels,
                device->DefaultSampleRate,
                device->DefaultHighInputLatency,
                index == info->DefaultInputDevice));
        }
        return devices;
    }

    // PortAudio counts devices only at Pa_Initialize and refuses higher indexes; PaWasapi_UpdateDeviceList does not recount
    private static unsafe void RefreshDevices()
    {
        int updated = PortAudioInterop.PaWasapi_UpdateDeviceList();
        int api = PortAudioInterop.Pa_HostApiTypeIdToHostApiIndex(PortAudioInterop.HostApiWasapi);
        PortAudioInterop.PaHostApiInfo* info = api >= 0 ? PortAudioInterop.Pa_GetHostApiInfo(api) : null;
        bool consistent = updated == 0
            && info != null
            && info->DeviceCount > 0
            && info->DeviceCount == PortAudioInterop.Pa_GetDeviceCount();
        if (consistent) return;

        PortAudioInterop.Pa_Terminate();
        s_initialized = false;
        EnsureInitialized();
    }

    public static void StreamOpened() => s_openStreams++;
    public static void StreamClosed() => s_openStreams--;

    public static unsafe int ReasonOf(int paError)
    {
        if (paError >= 0) return paError;
        if (paError is not (PortAudioInterop.UnanticipatedHostError
                            or PortAudioInterop.InsufficientMemory
                            or PortAudioInterop.InvalidDevice
                            or PortAudioInterop.DeviceUnavailable
                            or PortAudioInterop.InvalidSampleRate
                            or PortAudioInterop.InvalidChannelCount
                            or PortAudioInterop.SampleFormatNotSupported))
            return paError;

        PortAudioInterop.PaHostErrorInfo* host = PortAudioInterop.Pa_GetLastHostErrorInfo();
        if (host == null || host->HostApiType != PortAudioInterop.HostApiWasapi || host->ErrorCode >= 0)
            return paError;
        return host->ErrorCode;
    }

    private static void EnsureThread()
    {
        if (s_thread is not null) return;
        lock (s_startGate)
        {
            if (s_thread is not null) return;
            var thread = new Thread(Run)
            {
                IsBackground = true,
                Name = "Deckle.Audio.PortAudio",
            };
            thread.SetApartmentState(ApartmentState.MTA);
            thread.Start();
            s_thread = thread;
        }
    }

    private static void Run()
    {
        // Enter the MTA before PortAudio's CoInitialize(STA): it then gets RPC_E_CHANGED_MODE, which PortAudio accepts.
        CoInitializeEx(0, COINIT_MULTITHREADED);
        foreach (Action work in s_queue.GetConsumingEnumerable())
            work();
    }

    private const uint COINIT_MULTITHREADED = 0x0;

    [DllImport("ole32.dll", ExactSpelling = true)]
    private static extern int CoInitializeEx(nint reserved, uint coInit);
}
