using System.Security.Cryptography;
using System.Text;

namespace Deckle.Transcription;

public enum DictationRecoveryReadStatus
{
    Missing,

    Restored,

    Unreadable,
}

public sealed class DictationRecoveryStore(string filePath)
{
    private readonly object _gate = new();

    private int _writeFailures;

    public string FilePath { get; } = filePath;

    public bool Exists => File.Exists(FilePath);

    public bool TryWrite(string text)
    {
        lock (_gate)
        {
            string tmp = FilePath + ".tmp";
            try
            {
                string? directory = Path.GetDirectoryName(FilePath);
                if (!string.IsNullOrEmpty(directory))
                    Directory.CreateDirectory(directory);

                byte[] plain = Encoding.UTF8.GetBytes(text);
                byte[] sealedBytes = ProtectedData.Protect(plain, optionalEntropy: null, DataProtectionScope.CurrentUser);
                File.WriteAllBytes(tmp, sealedBytes);
                File.Move(tmp, FilePath, overwrite: true);
                if (_writeFailures > 0)
                {
                    DeckleWhispSource.Log.DictationRecoveryWriteRecovered(_writeFailures);
                    _writeFailures = 0;
                }
                return true;
            }
            catch (Exception ex)
            {
                if (_writeFailures++ == 0)
                    DeckleWhispSource.Log.DictationRecoveryWriteFailed(ex.GetType().Name, ex.Message);
                else
                    DeckleWhispSource.Log.DictationRecoveryWriteRetryFailed(ex.GetType().Name, ex.Message);
                TryDeleteQuietly(tmp);
                return false;
            }
        }
    }

    public DictationRecoveryReadStatus TryRead(out string text)
    {
        text = string.Empty;
        lock (_gate)
        {
            if (!File.Exists(FilePath))
                return DictationRecoveryReadStatus.Missing;

            try
            {
                byte[] sealedBytes = File.ReadAllBytes(FilePath);
                byte[] plain = ProtectedData.Unprotect(sealedBytes, optionalEntropy: null, DataProtectionScope.CurrentUser);
                text = Encoding.UTF8.GetString(plain);
                return DictationRecoveryReadStatus.Restored;
            }
            catch (Exception ex) when (ex is CryptographicException or IOException or UnauthorizedAccessException)
            {
                DeckleWhispSource.Log.DictationRecoveryReadFailed(ex.GetType().Name, ex.Message);
                return DictationRecoveryReadStatus.Unreadable;
            }
        }
    }

    public bool Delete()
    {
        lock (_gate)
        {
            try
            {
                File.Delete(FilePath);
                return true;
            }
            catch (Exception ex)
            {
                DeckleWhispSource.Log.DictationRecoveryDeleteFailed(ex.GetType().Name, ex.Message);
                return false;
            }
        }
    }

    private static void TryDeleteQuietly(string path)
    {
        try { File.Delete(path); }
        catch (Exception ex)
        {
            DeckleWhispSource.Log.TeardownExceptionIgnored("recovery_temp_delete", ex.GetType().Name, ex.Message);
        }
    }
}
