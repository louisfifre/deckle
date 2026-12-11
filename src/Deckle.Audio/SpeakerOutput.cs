using System.Runtime.InteropServices;
using System.Threading;
using Deckle.Audio.Internal;
using Deckle.Core;

namespace Deckle.Audio;

public static class SpeakerOutput
{
    private const uint WAVE_MAPPER    = 0xFFFFFFFF;
    private const uint CALLBACK_EVENT = 0x00050000;
    private const uint WHDR_DONE      = 0x00000001;

    private const long StallGraceMs = 5000;

    public static bool Play(float[] samples, int sampleRate, CancellationToken ct)
    {
        if (samples is null || samples.Length == 0)
        {
            DeckleAudioSource.Log.PlaybackSkipped("empty_clip");
            return false;
        }

        long durationMs = sampleRate > 0 ? samples.Length * 1000L / sampleRate : 0;
        byte[] pcm = PcmConversion.FloatToPcm16(samples);

        var wfx = new WAVEFORMATEX
        {
            wFormatTag      = 1,
            nChannels       = 1,
            nSamplesPerSec  = (uint)sampleRate,
            nAvgBytesPerSec = (uint)(sampleRate * 2),
            nBlockAlign     = 2,
            wBitsPerSample  = 16,
            cbSize          = 0,
        };

        System.IntPtr hEvent = WaveDeviceInterop.CreateEvent(
            System.IntPtr.Zero, bManualReset: false, bInitialState: false, null);
        if (hEvent == System.IntPtr.Zero)
        {
            DeckleAudioSource.Log.PlaybackFailed(
                "create_event", 0, "none", Marshal.GetLastWin32Error(), ResolveDevice().Name, sampleRate);
            return false;
        }

        uint err = NativeMethods.waveOutOpen(
            out System.IntPtr hWaveOut, WAVE_MAPPER, ref wfx, hEvent,
            System.IntPtr.Zero, CALLBACK_EVENT);
        if (err != 0)
        {
            DeckleAudioSource.Log.PlaybackFailed(
                "open", err, WaveDeviceInterop.MmsysName(err), 0, ResolveDevice().Name, sampleRate);
            NativeMethods.CloseHandle(hEvent);
            return false;
        }

        uint hdrSize = (uint)Marshal.SizeOf<WAVEHDR>();
        System.IntPtr buf    = Marshal.AllocHGlobal(pcm.Length);
        System.IntPtr hdrPtr = Marshal.AllocHGlobal((int)hdrSize);
        bool prepared = false;

        var clock = System.Diagnostics.Stopwatch.StartNew();
        bool started = false;
        string outcome = "failed";
        try
        {
            Marshal.Copy(pcm, 0, buf, pcm.Length);
            Marshal.StructureToPtr(new WAVEHDR
            {
                lpData         = buf,
                dwBufferLength = (uint)pcm.Length,
            }, hdrPtr, fDeleteOld: false);

            uint prepareErr = NativeMethods.waveOutPrepareHeader(hWaveOut, hdrPtr, hdrSize);
            if (prepareErr != 0)
            {
                DeckleAudioSource.Log.PlaybackFailed(
                    "prepare_header", prepareErr, WaveDeviceInterop.MmsysName(prepareErr), 0,
                    ResolveDevice().Name, sampleRate);
                return false;
            }
            prepared = true;

            uint writeErr = NativeMethods.waveOutWrite(hWaveOut, hdrPtr, hdrSize);
            if (writeErr != 0)
            {
                DeckleAudioSource.Log.PlaybackFailed(
                    "write", writeErr, WaveDeviceInterop.MmsysName(writeErr), 0,
                    ResolveDevice().Name, sampleRate);
                return false;
            }

            WaveDeviceIdentity device = ResolveDevice();
            DeckleAudioSource.Log.PlaybackStarted(device.Name, device.DeviceId, sampleRate, durationMs);
            started = true;

            bool done = false;
            bool stallReported = false;
            while (!ct.IsCancellationRequested)
            {
                WAVEHDR hdr = Marshal.PtrToStructure<WAVEHDR>(hdrPtr);
                if ((hdr.dwFlags & WHDR_DONE) != 0)
                {
                    done = true;
                    break;
                }
                if (!stallReported && clock.ElapsedMilliseconds > durationMs + StallGraceMs)
                {
                    stallReported = true;
                    DeckleAudioSource.Log.PlaybackStalled(
                        "done_flag_timeout", clock.ElapsedMilliseconds, durationMs);
                }
                NativeMethods.WaitForSingleObject(hEvent, 100);
            }
            outcome = done ? "completed" : "cancelled";
        }
        finally
        {
            NativeMethods.waveOutReset(hWaveOut);
            if (prepared)
                NativeMethods.waveOutUnprepareHeader(hWaveOut, hdrPtr, hdrSize);
            NativeMethods.waveOutClose(hWaveOut);
            Marshal.FreeHGlobal(buf);
            Marshal.FreeHGlobal(hdrPtr);
            NativeMethods.CloseHandle(hEvent);

            if (started)
                DeckleAudioSource.Log.PlaybackCompleted(outcome, clock.ElapsedMilliseconds);
        }

        return true;
    }

    private static WaveDeviceIdentity ResolveDevice()
        => DeckleAudioSource.Log.IsEnabled()
            ? WaveDeviceInterop.ResolvePlayback()
            : WaveDeviceIdentity.Unresolved(-1);
}
