using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Deckle.Audio.Internal;
using Deckle.Diagnostics;

namespace Deckle.Audio;

public sealed class AudioFileDecoder
{
    private const int TargetSampleRate    = 16000;
    private const uint TargetChannels     = 1;
    private const uint TargetBitsPerSample = 32;

    // Media Foundation requires an MTA apartment on the calling thread; call off the UI thread
    public static AudioFileDecodeResult Decode(string path)
    {
        var sw = Stopwatch.StartNew();
        DeckleAudioSource.Log.AudioFileDecodeStarted(ExtensionOf(path));
        try
        {
            return DecodeChecked(path, sw);
        }
        catch (System.Exception ex)
        {
            DeckleAudioSource.Log.AudioFileDecodeCrashed(ExceptionTypeName.Of(ex), ex.Message, sw.ElapsedMilliseconds);
            throw;
        }
    }

    private static AudioFileDecodeResult DecodeChecked(string path, Stopwatch sw)
    {
        if (!File.Exists(path))
            return Fail(AudioFileDecodeStatus.FileNotFound, MediaFoundationInterop.S_OK, sw, path);

        // CoInitializeEx S_OK and S_FALSE both succeed and each needs a CoUninitialize; RPC_E_CHANGED_MODE means the thread is STA.
        int coHr = MediaFoundationInterop.CoInitializeEx(0, MediaFoundationInterop.COINIT_MULTITHREADED);
        if (coHr == MediaFoundationInterop.RPC_E_CHANGED_MODE)
        {
            throw new System.InvalidOperationException(
                "AudioFileDecoder.Decode must run on an MTA thread; the calling thread is STA.");
        }
        bool coInitialized = coHr >= 0;

        try
        {
            int mfHr = MediaFoundationInterop.MFStartup(
                MediaFoundationInterop.MF_VERSION, MediaFoundationInterop.MFSTARTUP_FULL);
            if (mfHr < 0)
                return Fail(AudioFileDecodeStatus.ReadError, mfHr, sw, path);

            try
            {
                return DecodeCore(path, sw);
            }
            finally
            {
                MediaFoundationInterop.MFShutdown();
            }
        }
        finally
        {
            if (coInitialized) MediaFoundationInterop.CoUninitialize();
        }
    }

    private static AudioFileDecodeResult DecodeCore(string path, Stopwatch sw)
    {
        nint reader = 0;
        try
        {
            int hr = MediaFoundationInterop.MFCreateSourceReaderFromURL(path, 0, out reader);
            if (hr < 0)
                return Fail(MapReaderCreationError(hr), hr, sw, path);

            MediaFoundationInterop.SourceReaderSetStreamSelection(
                reader, MediaFoundationInterop.MF_SOURCE_READER_ALL_STREAMS, false);
            hr = MediaFoundationInterop.SourceReaderSetStreamSelection(
                reader, MediaFoundationInterop.MF_SOURCE_READER_FIRST_AUDIO_STREAM, true);
            if (hr < 0)
            {
                var status = hr == MediaFoundationInterop.MF_E_INVALIDSTREAMNUMBER
                    ? AudioFileDecodeStatus.NoAudioTrack
                    : MapGenericError(hr);
                return Fail(status, hr, sw, path);
            }

            hr = ConfigureOutputType(reader);
            if (hr < 0)
                return Fail(MapSetTypeError(hr), hr, sw, path);

            (int readHr, ReadOnlyMemory<float> pcm) = ReadAllSamples(reader);
            if (readHr < 0)
                return Fail(MapGenericError(readHr), readHr, sw, path);

            sw.Stop();
            double durationSeconds = pcm.Length / (double)TargetSampleRate;
            DeckleAudioSource.Log.AudioFileDecoded();
            DeckleAudioSource.Log.AudioFileDecodedDetail(
                path, durationSeconds, pcm.Length, sw.ElapsedMilliseconds);
            return new AudioFileDecodeResult(AudioFileDecodeStatus.Decoded, pcm, durationSeconds);
        }
        finally
        {
            if (reader != 0) Marshal.Release(reader);
        }
    }

    private static int ConfigureOutputType(nint reader)
    {
        int hr = MediaFoundationInterop.MFCreateMediaType(out nint mediaType);
        if (hr < 0) return hr;

        try
        {
            hr = MediaFoundationInterop.MediaTypeSetGuid(
                mediaType, MediaFoundationInterop.MF_MT_MAJOR_TYPE, MediaFoundationInterop.MFMediaType_Audio);
            if (hr < 0) return hr;
            hr = MediaFoundationInterop.MediaTypeSetGuid(
                mediaType, MediaFoundationInterop.MF_MT_SUBTYPE, MediaFoundationInterop.MFAudioFormat_Float);
            if (hr < 0) return hr;
            hr = MediaFoundationInterop.MediaTypeSetUInt32(
                mediaType, MediaFoundationInterop.MF_MT_AUDIO_BITS_PER_SAMPLE, TargetBitsPerSample);
            if (hr < 0) return hr;
            hr = MediaFoundationInterop.MediaTypeSetUInt32(
                mediaType, MediaFoundationInterop.MF_MT_AUDIO_SAMPLES_PER_SECOND, TargetSampleRate);
            if (hr < 0) return hr;
            hr = MediaFoundationInterop.MediaTypeSetUInt32(
                mediaType, MediaFoundationInterop.MF_MT_AUDIO_NUM_CHANNELS, TargetChannels);
            if (hr < 0) return hr;

            hr = MediaFoundationInterop.SourceReaderSetCurrentMediaType(
                reader, MediaFoundationInterop.MF_SOURCE_READER_FIRST_AUDIO_STREAM, mediaType);
            if (hr < 0) return hr;

            int getHr = MediaFoundationInterop.SourceReaderGetCurrentMediaType(
                reader, MediaFoundationInterop.MF_SOURCE_READER_FIRST_AUDIO_STREAM, out nint actualType);
            if (getHr >= 0 && actualType != 0) Marshal.Release(actualType);

            return hr;
        }
        finally
        {
            Marshal.Release(mediaType);
        }
    }

    private static (int hr, ReadOnlyMemory<float> pcm) ReadAllSamples(nint reader)
    {
        var samples = new PcmBuffer(initialCapacity: TargetSampleRate * 8);

        while (true)
        {
            int hr = MediaFoundationInterop.SourceReaderReadSample(
                reader, MediaFoundationInterop.MF_SOURCE_READER_FIRST_AUDIO_STREAM,
                out uint flags, out nint sample);

            if (hr < 0)
            {
                if (sample != 0) Marshal.Release(sample);
                return (hr, ReadOnlyMemory<float>.Empty);
            }

            if ((flags & MediaFoundationInterop.MF_SOURCE_READERF_ERROR) != 0)
            {
                if (sample != 0) Marshal.Release(sample);
                return (MediaFoundationInterop.E_FAIL, ReadOnlyMemory<float>.Empty);
            }

            if ((flags & MediaFoundationInterop.MF_SOURCE_READERF_ENDOFSTREAM) != 0)
            {
                if (sample != 0) Marshal.Release(sample);
                break;
            }

            if ((flags & MediaFoundationInterop.MF_SOURCE_READERF_CURRENTMEDIATYPECHANGED) != 0)
            {
                int getHr = MediaFoundationInterop.SourceReaderGetCurrentMediaType(
                    reader, MediaFoundationInterop.MF_SOURCE_READER_FIRST_AUDIO_STREAM, out nint changedType);
                if (getHr >= 0 && changedType != 0) Marshal.Release(changedType);
            }

            if (sample == 0)
                continue;

            try
            {
                int convHr = MediaFoundationInterop.SampleConvertToContiguousBuffer(sample, out nint buffer);
                if (convHr < 0)
                    return (convHr, ReadOnlyMemory<float>.Empty);

                try
                {
                    int lockHr = MediaFoundationInterop.BufferLock(buffer, out nint data, out uint byteLength);
                    if (lockHr < 0)
                        return (lockHr, ReadOnlyMemory<float>.Empty);

                    try
                    {
                        int floatCount = (int)(byteLength / sizeof(float));
                        samples.Append(data, floatCount);
                    }
                    finally
                    {
                        MediaFoundationInterop.BufferUnlock(buffer);
                    }
                }
                finally
                {
                    Marshal.Release(buffer);
                }
            }
            finally
            {
                Marshal.Release(sample);
            }
        }

        return (MediaFoundationInterop.S_OK, samples.WrittenMemory);
    }

    private static AudioFileDecodeStatus MapReaderCreationError(int hr) => hr switch
    {
        MediaFoundationInterop.MF_E_UNSUPPORTED_BYTESTREAM_TYPE => AudioFileDecodeStatus.UnsupportedFormat,
        MediaFoundationInterop.MF_E_UNSUPPORTED_SCHEME          => AudioFileDecodeStatus.UnsupportedFormat,
        _                                                       => MapGenericError(hr),
    };

    private static AudioFileDecodeStatus MapSetTypeError(int hr) => hr switch
    {
        MediaFoundationInterop.MF_E_TOPO_CODEC_NOT_FOUND => AudioFileDecodeStatus.UnsupportedFormat,
        MediaFoundationInterop.MF_E_INVALIDMEDIATYPE     => AudioFileDecodeStatus.UnsupportedFormat,
        MediaFoundationInterop.MF_E_INVALIDSTREAMNUMBER  => AudioFileDecodeStatus.NoAudioTrack,
        _                                                => MapGenericError(hr),
    };

    private static AudioFileDecodeStatus MapGenericError(int hr) =>
        IsProtectedContent(hr) ? AudioFileDecodeStatus.ProtectedContent : AudioFileDecodeStatus.ReadError;

    // The Source Reader reports protected content as NS_E_NOT_LICENSED or NS_E_DRM_* (0xC00D2700-0xC00D28FF)
    private static bool IsProtectedContent(int hr)
    {
        uint code = unchecked((uint)hr);
        return code == 0xC00D00CDu
            || (code >= 0xC00D2700u && code <= 0xC00D28FFu);
    }

    private static AudioFileDecodeResult Fail(AudioFileDecodeStatus status, int hr, Stopwatch sw, string path)
    {
        sw.Stop();
        DeckleAudioSource.Log.AudioFileDecodeFailed(ReasonOf(status), hr, sw.ElapsedMilliseconds);
        DeckleAudioSource.Log.AudioFileDecodeFailedDetail(path);
        return new AudioFileDecodeResult(status, ReadOnlyMemory<float>.Empty, 0);
    }

    private static string ReasonOf(AudioFileDecodeStatus status) => status switch
    {
        AudioFileDecodeStatus.FileNotFound      => "file_not_found",
        AudioFileDecodeStatus.UnsupportedFormat => "unsupported_format",
        AudioFileDecodeStatus.NoAudioTrack      => "no_audio_track",
        AudioFileDecodeStatus.ProtectedContent  => "protected_content",
        AudioFileDecodeStatus.ReadError         => "read_error",
        _                                       => "decoded",
    };

    private static string ExtensionOf(string path)
    {
        string? extension = string.IsNullOrEmpty(path) ? null : Path.GetExtension(path);
        return string.IsNullOrEmpty(extension) ? "none" : extension.ToLowerInvariant();
    }
}
