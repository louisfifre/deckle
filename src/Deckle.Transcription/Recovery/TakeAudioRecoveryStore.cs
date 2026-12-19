using System.Buffers.Binary;
using System.Security.Cryptography;
using Deckle.Diagnostics;

namespace Deckle.Transcription;

public enum TakeAudioReadStatus
{
    Missing,

    Restored,

    Unreadable,
}

public readonly record struct TakeAudioRead(
    TakeAudioReadStatus Status,
    float[] Samples,
    int Records,
    bool TailLost)
{
    public static TakeAudioRead Missing { get; } = new(TakeAudioReadStatus.Missing, [], 0, false);

    public static TakeAudioRead Unreadable { get; } = new(TakeAudioReadStatus.Unreadable, [], 0, false);

    public double Seconds => Samples.Length / (double)TakeAudioRecoveryStore.SampleRate;
}

public sealed class TakeAudioRecoveryStore(string filePath)
{
    internal const int SampleRate = 16_000;

    private const int Version = 1;
    private const int Channels = 1;
    private const int BitsPerSample = 16;
    private const int HeaderLength = 4 + 4 * 4;

    private const int MaxRecordLength = 16 * 1024 * 1024;

    private static ReadOnlySpan<byte> Magic => "DKTA"u8;

    private readonly object _gate = new();

    private FileStream? _stream;

    private int _writeFailures;

    public string FilePath { get; } = filePath;

    public string AttemptedFilePath { get; } = Path.ChangeExtension(filePath, ".attempted");

    public bool Exists => File.Exists(FilePath);

    public bool AttemptedExists => File.Exists(AttemptedFilePath);

    public bool TryBegin()
    {
        lock (_gate)
        {
            CloseStream();
            _writeFailures = 0;
            try
            {
                string? directory = Path.GetDirectoryName(FilePath);
                if (!string.IsNullOrEmpty(directory))
                    Directory.CreateDirectory(directory);

                var stream = new FileStream(
                    FilePath, FileMode.Create, FileAccess.Write, FileShare.Read);
                try
                {
                    Span<byte> header = stackalloc byte[HeaderLength];
                    Magic.CopyTo(header);
                    BinaryPrimitives.WriteInt32LittleEndian(header[4..], Version);
                    BinaryPrimitives.WriteInt32LittleEndian(header[8..], SampleRate);
                    BinaryPrimitives.WriteInt32LittleEndian(header[12..], Channels);
                    BinaryPrimitives.WriteInt32LittleEndian(header[16..], BitsPerSample);
                    stream.Write(header);
                    stream.Flush();
                }
                catch
                {
                    stream.Dispose();
                    throw;
                }

                _stream = stream;
                return true;
            }
            catch (Exception ex)
            {
                DeckleWhispSource.Log.TakeAudioWriteFailed(ExceptionTypeName.Of(ex), ex.Message);
                return false;
            }
        }
    }

    public bool TryAppend(ReadOnlySpan<float> samples)
    {
        lock (_gate)
        {
            FileStream? stream = _stream;
            if (stream is null) return false;
            if (samples.IsEmpty) return true;

            long position = stream.Position;
            byte[] pcm = new byte[samples.Length * 2];
            try
            {
                for (int i = 0; i < samples.Length; i++)
                {
                    int value = (int)MathF.Round(samples[i] * 32768f);
                    BinaryPrimitives.WriteInt16LittleEndian(
                        pcm.AsSpan(i * 2), (short)Math.Clamp(value, short.MinValue, short.MaxValue));
                }

                byte[] sealedBlock = ProtectedData.Protect(
                    pcm, optionalEntropy: null, DataProtectionScope.CurrentUser);
                byte[] record = new byte[4 + sealedBlock.Length];
                BinaryPrimitives.WriteInt32LittleEndian(record, sealedBlock.Length);
                sealedBlock.CopyTo(record, 4);

                stream.Write(record);
                stream.Flush();

                if (_writeFailures > 0)
                {
                    DeckleWhispSource.Log.TakeAudioWriteRecovered(_writeFailures);
                    _writeFailures = 0;
                }
                return true;
            }
            catch (Exception ex)
            {
                if (_writeFailures++ == 0)
                    DeckleWhispSource.Log.TakeAudioWriteFailed(ExceptionTypeName.Of(ex), ex.Message);
                else
                    DeckleWhispSource.Log.TakeAudioWriteRetryFailed(ExceptionTypeName.Of(ex), ex.Message);

                try
                {
                    stream.SetLength(position);
                    stream.Position = position;
                }
                catch (Exception truncateEx)
                {
                    DeckleWhispSource.Log.TeardownExceptionIgnored(
                        "take_audio_truncate", ExceptionTypeName.Of(truncateEx), truncateEx.Message);
                    CloseStream();
                }
                return false;
            }
            finally
            {
                CryptographicOperations.ZeroMemory(pcm);
            }
        }
    }

    public void Close()
    {
        lock (_gate) CloseStream();
    }

    public TimeSpan? AttemptedAge
    {
        get
        {
            try
            {
                return File.Exists(AttemptedFilePath)
                    ? DateTime.UtcNow - File.GetLastWriteTimeUtc(AttemptedFilePath)
                    : null;
            }
            catch (Exception ex)
            {
                DeckleWhispSource.Log.TeardownExceptionIgnored("take_audio_attempt_age", ExceptionTypeName.Of(ex), ex.Message);
                return null;
            }
        }
    }

    public long Length
    {
        get
        {
            try { return File.Exists(FilePath) ? new FileInfo(FilePath).Length : 0; }
            catch (Exception ex)
            {
                DeckleWhispSource.Log.TeardownExceptionIgnored("take_audio_length", ExceptionTypeName.Of(ex), ex.Message);
                return 0;
            }
        }
    }

    public TakeAudioRead TryRead() => ReadFrom(FilePath);

    public TakeAudioRead TryReadAttempted() => ReadFrom(AttemptedFilePath);

    public bool Delete()
    {
        lock (_gate)
        {
            CloseStream();
            return DeleteFile(FilePath);
        }
    }

    public bool DeleteAttempted()
    {
        lock (_gate) return DeleteFile(AttemptedFilePath);
    }

    public bool MarkAttempted()
    {
        lock (_gate)
        {
            CloseStream();
            try
            {
                File.Move(FilePath, AttemptedFilePath, overwrite: false);
                try { File.SetLastWriteTimeUtc(AttemptedFilePath, DateTime.UtcNow); }
                catch (Exception stampEx) when (stampEx is IOException or UnauthorizedAccessException)
                {
                    DeckleWhispSource.Log.TeardownExceptionIgnored(
                        "take_audio_stamp_attempted", ExceptionTypeName.Of(stampEx), stampEx.Message);
                }
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                DeckleWhispSource.Log.TeardownExceptionIgnored(
                    "take_audio_mark_attempted", ExceptionTypeName.Of(ex), ex.Message);
                return false;
            }
        }
    }

    public bool RestoreAttempted()
    {
        lock (_gate)
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    DeleteFile(AttemptedFilePath);
                    return false;
                }

                File.Move(AttemptedFilePath, FilePath, overwrite: false);
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                DeckleWhispSource.Log.TeardownExceptionIgnored(
                    "take_audio_restore_attempted", ExceptionTypeName.Of(ex), ex.Message);
                return File.Exists(AttemptedFilePath);
            }
        }
    }

    private TakeAudioRead ReadFrom(string path)
    {
        lock (_gate)
        {
            if (!File.Exists(path))
                return TakeAudioRead.Missing;

            try
            {
                using var stream = new FileStream(
                    path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);

                Span<byte> header = stackalloc byte[HeaderLength];
                if (stream.ReadAtLeast(header, HeaderLength, throwOnEndOfStream: false) < HeaderLength
                    || !header[..4].SequenceEqual(Magic)
                    || BinaryPrimitives.ReadInt32LittleEndian(header[4..]) != Version
                    || BinaryPrimitives.ReadInt32LittleEndian(header[8..]) != SampleRate
                    || BinaryPrimitives.ReadInt32LittleEndian(header[12..]) != Channels
                    || BinaryPrimitives.ReadInt32LittleEndian(header[16..]) != BitsPerSample)
                {
                    DeckleWhispSource.Log.TakeAudioReadFailed("InvalidData", "header");
                    return TakeAudioRead.Unreadable;
                }

                var blocks = new List<float[]>();
                int total = 0;
                bool tailLost = false;
                Span<byte> lengthBytes = stackalloc byte[4];
                while (true)
                {
                    int got = stream.ReadAtLeast(lengthBytes, 4, throwOnEndOfStream: false);
                    if (got == 0) break;

                    int length = BinaryPrimitives.ReadInt32LittleEndian(lengthBytes);
                    if (got < 4 || length <= 0 || length > MaxRecordLength)
                    {
                        tailLost = true;
                        break;
                    }

                    byte[] sealedBlock = new byte[length];
                    if (stream.ReadAtLeast(sealedBlock, length, throwOnEndOfStream: false) < length)
                    {
                        tailLost = true;
                        break;
                    }

                    byte[] pcm;
                    try
                    {
                        pcm = ProtectedData.Unprotect(
                            sealedBlock, optionalEntropy: null, DataProtectionScope.CurrentUser);
                    }
                    catch (CryptographicException ex)
                    {
                        DeckleWhispSource.Log.TakeAudioReadFailed(ExceptionTypeName.Of(ex), ex.Message);
                        if (blocks.Count == 0) return TakeAudioRead.Unreadable;
                        tailLost = true;
                        break;
                    }

                    if (pcm.Length % 2 != 0)
                    {
                        CryptographicOperations.ZeroMemory(pcm);
                        tailLost = true;
                        break;
                    }

                    var block = new float[pcm.Length / 2];
                    for (int i = 0; i < block.Length; i++)
                        block[i] = BinaryPrimitives.ReadInt16LittleEndian(pcm.AsSpan(i * 2)) / 32768f;
                    CryptographicOperations.ZeroMemory(pcm);

                    blocks.Add(block);
                    total += block.Length;
                }

                var samples = new float[total];
                int offset = 0;
                foreach (float[] block in blocks)
                {
                    block.CopyTo(samples, offset);
                    offset += block.Length;
                }
                return new TakeAudioRead(TakeAudioReadStatus.Restored, samples, blocks.Count, tailLost);
            }
            catch (Exception ex) when (ex is CryptographicException or IOException or UnauthorizedAccessException)
            {
                DeckleWhispSource.Log.TakeAudioReadFailed(ExceptionTypeName.Of(ex), ex.Message);
                return TakeAudioRead.Unreadable;
            }
        }
    }

    private static bool DeleteFile(string path)
    {
        try
        {
            File.Delete(path);
            return true;
        }
        catch (Exception ex)
        {
            DeckleWhispSource.Log.TakeAudioDeleteFailed(ExceptionTypeName.Of(ex), ex.Message);
            return false;
        }
    }

    private void CloseStream()
    {
        FileStream? stream = _stream;
        _stream = null;
        if (stream is null) return;
        try { stream.Dispose(); }
        catch (Exception ex)
        {
            DeckleWhispSource.Log.TeardownExceptionIgnored("take_audio_close", ExceptionTypeName.Of(ex), ex.Message);
        }
    }
}
