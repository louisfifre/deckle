using System.Runtime.InteropServices;

[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.System32)]

namespace Deckle.Audio.Internal;

// Structs must match the pinned PortAudio headers byte for byte or Pa_OpenStream refuses; WASAPI names are UTF-8.
internal static unsafe partial class PortAudioInterop
{
    public const string Library = "portaudio";

    public const int NoError                    = 0;
    public const int NotInitialized             = -10000;
    public const int UnanticipatedHostError     = -9999;
    public const int InvalidChannelCount        = -9998;
    public const int InvalidSampleRate          = -9997;
    public const int InvalidDevice              = -9996;
    public const int InvalidFlag                = -9995;
    public const int SampleFormatNotSupported   = -9994;
    public const int BadIODeviceCombination     = -9993;
    public const int InsufficientMemory         = -9992;
    public const int BufferTooBig               = -9991;
    public const int BufferTooSmall             = -9990;
    public const int NullCallback               = -9989;
    public const int BadStreamPtr               = -9988;
    public const int TimedOut                   = -9987;
    public const int InternalError              = -9986;
    public const int DeviceUnavailable          = -9985;
    public const int IncompatibleHostApiSpecificStreamInfo = -9984;
    public const int StreamIsStopped            = -9983;
    public const int StreamIsNotStopped         = -9982;
    public const int InputOverflowed            = -9981;

    public const int NoDevice = -1;

    public const int HostApiWasapi = 13;

    public const uint SampleFormatFloat32 = 0x00000001;

    public const uint StreamFlagClipOff = 0x00000001;

    public const uint FramesPerBufferUnspecified = 0;

    [StructLayout(LayoutKind.Sequential)]
    public struct PaDeviceInfo
    {
        public int StructVersion;
        public byte* Name;
        public int HostApi;
        public int MaxInputChannels;
        public int MaxOutputChannels;
        public double DefaultLowInputLatency;
        public double DefaultLowOutputLatency;
        public double DefaultHighInputLatency;
        public double DefaultHighOutputLatency;
        public double DefaultSampleRate;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct PaHostApiInfo
    {
        public int StructVersion;
        public int Type;
        public byte* Name;
        public int DeviceCount;
        public int DefaultInputDevice;
        public int DefaultOutputDevice;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct PaStreamParameters
    {
        public int Device;
        public int ChannelCount;
        public uint SampleFormat;
        public double SuggestedLatency;
        public void* HostApiSpecificStreamInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct PaHostErrorInfo
    {
        public int HostApiType;
        public int ErrorCode;
        public byte* ErrorText;
    }

    public const uint WasapiFlagExclusive = 1 << 0;

    // Raw mode on a device without it fails Initialize: paInvalidDevice with host error AUDCLNT_E_RAW_MODE_UNSUPPORTED.
    public const int WasapiStreamOptionNone = 0;
    public const int WasapiStreamOptionRaw  = 1;

    [StructLayout(LayoutKind.Sequential)]
    public struct PaWasapiStreamInfo
    {
        public uint Size;
        public int HostApiType;
        public uint Version;
        public uint Flags;
        public uint ChannelMask;
        public nint HostProcessorOutput;
        public nint HostProcessorInput;
        public int ThreadPriority;
        public int StreamCategory;
        public int StreamOption;
        public int PassthroughFormatId;
        public uint PassthroughEncodedSamplesPerSec;
        public uint PassthroughEncodedChannelCount;
        public uint PassthroughAverageBytesPerSec;

        public static PaWasapiStreamInfo Create(uint flags, int streamOption) => new()
        {
            Size = (uint)sizeof(PaWasapiStreamInfo),
            HostApiType = HostApiWasapi,
            Version = 1,
            Flags = flags,
            StreamOption = streamOption,
        };
    }

    [LibraryImport(Library)]
    public static partial int Pa_Initialize();

    [LibraryImport(Library)]
    public static partial int Pa_Terminate();

    [LibraryImport(Library)]
    public static partial byte* Pa_GetErrorText(int errorCode);

    [LibraryImport(Library)]
    public static partial PaHostErrorInfo* Pa_GetLastHostErrorInfo();

    [LibraryImport(Library)]
    public static partial int Pa_HostApiTypeIdToHostApiIndex(int type);

    [LibraryImport(Library)]
    public static partial int Pa_GetDeviceCount();

    [LibraryImport(Library)]
    public static partial PaHostApiInfo* Pa_GetHostApiInfo(int hostApi);

    [LibraryImport(Library)]
    public static partial int Pa_HostApiDeviceIndexToDeviceIndex(int hostApi, int hostApiDeviceIndex);

    [LibraryImport(Library)]
    public static partial PaDeviceInfo* Pa_GetDeviceInfo(int device);

    [LibraryImport(Library)]
    public static partial int Pa_OpenStream(
        nint* stream,
        PaStreamParameters* inputParameters,
        PaStreamParameters* outputParameters,
        double sampleRate,
        uint framesPerBuffer,
        uint streamFlags,
        nint streamCallback,
        nint userData);

    [LibraryImport(Library)]
    public static partial int Pa_StartStream(nint stream);

    [LibraryImport(Library)]
    public static partial int Pa_StopStream(nint stream);

    [LibraryImport(Library)]
    public static partial int Pa_AbortStream(nint stream);

    [LibraryImport(Library)]
    public static partial int Pa_CloseStream(nint stream);

    [LibraryImport(Library)]
    public static partial int Pa_ReadStream(nint stream, void* buffer, uint frames);

    // Returns frames readable without blocking, or a negative PaError when the device is gone; C long is 32 bits on Windows.
    [LibraryImport(Library)]
    public static partial int Pa_GetStreamReadAvailable(nint stream);

    [LibraryImport(Library)]
    public static partial PaStreamInfo* Pa_GetStreamInfo(nint stream);

    [StructLayout(LayoutKind.Sequential)]
    public struct PaStreamInfo
    {
        public int StructVersion;
        public double InputLatency;
        public double OutputLatency;
        public double SampleRate;
    }

    [LibraryImport(Library)]
    public static partial int PaWasapi_UpdateDeviceList();

    [LibraryImport(Library)]
    public static partial int PaWasapi_GetIMMDevice(int device, nint* immDevice);

    [LibraryImport(Library)]
    public static partial int PaWasapi_IsLoopback(int device);

    public static string ErrorText(int error)
        => Marshal.PtrToStringUTF8((nint)Pa_GetErrorText(error)) ?? error.ToString(System.Globalization.CultureInfo.InvariantCulture);

    public static string? Utf8(byte* text) => Marshal.PtrToStringUTF8((nint)text);

    // IMMDevice vtable: 3 IUnknown slots, Activate 3, OpenPropertyStore 4, GetId 5; the id string is CoTaskMem-allocated.
    private const int ImmDevice_GetId = 5;

    public static string? EndpointIdOf(nint immDevice)
    {
        if (immDevice == 0) return null;
        nint* vtbl = *(nint**)immDevice;
        var getId = (delegate* unmanaged<nint, char**, int>)vtbl[ImmDevice_GetId];
        char* id = null;
        int hr = getId(immDevice, &id);
        if (hr < 0 || id == null) return null;
        try { return new string(id); }
        finally { Marshal.FreeCoTaskMem((nint)id); }
    }
}
