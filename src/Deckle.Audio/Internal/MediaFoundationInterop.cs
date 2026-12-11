using System.Runtime.InteropServices;

namespace Deckle.Audio.Internal;

// No [ComImport] interfaces: mixing a classic RCW cast with the WinUI projection throws 'element not found'
internal static unsafe class MediaFoundationInterop
{
    public const uint MF_VERSION     = 0x00020070;
    public const uint MFSTARTUP_FULL = 0;

    // Media Foundation requires an MTA apartment on the decode thread (COINIT_MULTITHREADED)
    public const uint COINIT_MULTITHREADED = 0x0;

    public const uint MF_SOURCE_READER_ALL_STREAMS        = 0xFFFFFFFE;
    public const uint MF_SOURCE_READER_FIRST_AUDIO_STREAM = 0xFFFFFFFD;

    public const uint MF_SOURCE_READERF_ERROR                   = 0x00000001;
    public const uint MF_SOURCE_READERF_ENDOFSTREAM             = 0x00000002;
    public const uint MF_SOURCE_READERF_CURRENTMEDIATYPECHANGED = 0x00000020;
    public const uint MF_SOURCE_READERF_STREAMTICK              = 0x00000100;

    public const int S_OK               = 0;
    public const int S_FALSE            = 1;
    public const int E_FAIL             = unchecked((int)0x80004005);
    public const int RPC_E_CHANGED_MODE = unchecked((int)0x80010106);
    public const int MF_E_INVALIDSTREAMNUMBER         = unchecked((int)0xC00D36B3);
    public const int MF_E_INVALIDMEDIATYPE            = unchecked((int)0xC00D36B4);
    public const int MF_E_UNSUPPORTED_SCHEME          = unchecked((int)0xC00D3E9C);
    public const int MF_E_UNSUPPORTED_BYTESTREAM_TYPE = unchecked((int)0xC00D3E9D);
    public const int MF_E_TOPO_CODEC_NOT_FOUND        = unchecked((int)0xC00D5212);

    public static readonly Guid MF_MT_MAJOR_TYPE =
        new("48eba18e-f8c9-4687-bf11-0a74c9f96a8f");
    public static readonly Guid MF_MT_SUBTYPE =
        new("f7e34c9a-42e8-4714-b74b-cb29d72c35e5");
    public static readonly Guid MF_MT_AUDIO_BITS_PER_SAMPLE =
        new("f2deb57f-40fa-4764-aa33-ed4f2d1ff669");
    public static readonly Guid MF_MT_AUDIO_SAMPLES_PER_SECOND =
        new("5faeeae7-0290-4c31-9e8a-c534f68d9dba");
    public static readonly Guid MF_MT_AUDIO_NUM_CHANNELS =
        new("37e48bf5-645e-4c5b-89de-ada9e29b696a");

    public static readonly Guid MFMediaType_Audio =
        new("73647561-0000-0010-8000-00aa00389b71");
    public static readonly Guid MFAudioFormat_Float =
        new("00000003-0000-0010-8000-00aa00389b71");

    private const int SourceReader_SetStreamSelection  = 4;
    private const int SourceReader_GetCurrentMediaType = 6;
    private const int SourceReader_SetCurrentMediaType = 7;
    private const int SourceReader_ReadSample          = 9;

    private const int Attributes_SetUINT32 = 21;
    private const int Attributes_SetGUID   = 24;

    private const int Sample_ConvertToContiguousBuffer = 41;

    private const int Buffer_Lock   = 3;
    private const int Buffer_Unlock = 4;

    [DllImport("ole32.dll", ExactSpelling = true)]
    public static extern int CoInitializeEx(nint pvReserved, uint dwCoInit);

    [DllImport("ole32.dll", ExactSpelling = true)]
    public static extern void CoUninitialize();

    [DllImport("mfplat.dll", ExactSpelling = true)]
    public static extern int MFStartup(uint version, uint dwFlags);

    [DllImport("mfplat.dll", ExactSpelling = true)]
    public static extern int MFShutdown();

    [DllImport("mfplat.dll", ExactSpelling = true)]
    public static extern int MFCreateMediaType(out nint ppMFType);

    [DllImport("mfreadwrite.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    public static extern int MFCreateSourceReaderFromURL(
        string pwszURL, nint pAttributes, out nint ppSourceReader);

    public static int SourceReaderSetStreamSelection(nint reader, uint streamIndex, bool selected)
    {
        var vtbl = *(nint**)reader;
        var fn = (delegate* unmanaged<nint, uint, int, int>)vtbl[SourceReader_SetStreamSelection];
        return fn(reader, streamIndex, selected ? 1 : 0);
    }

    public static int SourceReaderSetCurrentMediaType(nint reader, uint streamIndex, nint mediaType)
    {
        var vtbl = *(nint**)reader;
        var fn = (delegate* unmanaged<nint, uint, nint, nint, int>)vtbl[SourceReader_SetCurrentMediaType];
        return fn(reader, streamIndex, 0, mediaType);
    }

    public static int SourceReaderGetCurrentMediaType(nint reader, uint streamIndex, out nint mediaType)
    {
        var vtbl = *(nint**)reader;
        var fn = (delegate* unmanaged<nint, uint, nint*, int>)vtbl[SourceReader_GetCurrentMediaType];
        nint typePtr;
        int hr = fn(reader, streamIndex, &typePtr);
        mediaType = typePtr;
        return hr;
    }

    public static int SourceReaderReadSample(nint reader, uint streamIndex, out uint streamFlags, out nint sample)
    {
        var vtbl = *(nint**)reader;
        var fn = (delegate* unmanaged<nint, uint, uint, uint*, uint*, long*, nint*, int>)vtbl[SourceReader_ReadSample];
        uint actualIndex;
        uint flags;
        long timestamp;
        nint samplePtr;
        int hr = fn(reader, streamIndex, 0, &actualIndex, &flags, &timestamp, &samplePtr);
        streamFlags = flags;
        sample = samplePtr;
        return hr;
    }

    public static int MediaTypeSetGuid(nint mediaType, Guid key, Guid value)
    {
        var vtbl = *(nint**)mediaType;
        var fn = (delegate* unmanaged<nint, Guid*, Guid*, int>)vtbl[Attributes_SetGUID];
        return fn(mediaType, &key, &value);
    }

    public static int MediaTypeSetUInt32(nint mediaType, Guid key, uint value)
    {
        var vtbl = *(nint**)mediaType;
        var fn = (delegate* unmanaged<nint, Guid*, uint, int>)vtbl[Attributes_SetUINT32];
        return fn(mediaType, &key, value);
    }

    public static int SampleConvertToContiguousBuffer(nint sample, out nint buffer)
    {
        var vtbl = *(nint**)sample;
        var fn = (delegate* unmanaged<nint, nint*, int>)vtbl[Sample_ConvertToContiguousBuffer];
        nint bufferPtr;
        int hr = fn(sample, &bufferPtr);
        buffer = bufferPtr;
        return hr;
    }

    public static int BufferLock(nint buffer, out nint data, out uint currentLength)
    {
        var vtbl = *(nint**)buffer;
        var fn = (delegate* unmanaged<nint, nint*, uint*, uint*, int>)vtbl[Buffer_Lock];
        nint dataPtr;
        uint maxLength;
        uint curLength;
        int hr = fn(buffer, &dataPtr, &maxLength, &curLength);
        data = dataPtr;
        currentLength = curLength;
        return hr;
    }

    public static int BufferUnlock(nint buffer)
    {
        var vtbl = *(nint**)buffer;
        var fn = (delegate* unmanaged<nint, int>)vtbl[Buffer_Unlock];
        return fn(buffer);
    }
}
