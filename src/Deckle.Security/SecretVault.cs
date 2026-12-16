using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using Deckle.Core;

namespace Deckle.Security;

public sealed class SecretVault : ISecretVault
{
    private const int SchemaVersion = 1;
    private static readonly TimeSpan MutexTimeout = TimeSpan.FromSeconds(5);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private readonly string _path;
    private readonly string _mutexName;

    public SecretVault(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        _path = System.IO.Path.GetFullPath(filePath);
        _mutexName = DeriveMutexName(_path);
    }

    public static SecretVault CreateDefault() => new(AppPaths.SecretsFilePath);

    public string Path => _path;

    public bool TryGet(string name, out string? value)
    {
        ValidateName(name);
        return Load().TryGetValue(name, out value);
    }

    public bool Contains(string name)
    {
        ValidateName(name);
        return Load().ContainsKey(name);
    }

    public void Set(string name, string value)
    {
        ValidateName(name);
        ArgumentNullException.ThrowIfNull(value);
        Mutate(secrets =>
        {
            secrets[name] = value;
            return true;
        });
    }

    public bool Remove(string name)
    {
        ValidateName(name);
        bool removed = false;
        Mutate(secrets => removed = secrets.Remove(name));
        return removed;
    }

    private void Mutate(Func<Dictionary<string, string>, bool> mutate)
    {
        using var processMutex = new Mutex(initiallyOwned: false, _mutexName);
        bool acquired = false;
        try
        {
            try
            {
                acquired = processMutex.WaitOne(MutexTimeout);
            }
            catch (AbandonedMutexException)
            {
                acquired = true;
            }

            if (!acquired)
                throw new SecretVaultException(
                    $"Timed out acquiring the vault lock for {UserProfilePath.Mask(_path)}; another instance may be writing.");

            Dictionary<string, string> secrets = Load();
            if (mutate(secrets))
                Save(secrets);
        }
        finally
        {
            if (acquired) processMutex.ReleaseMutex();
        }
    }

    private Dictionary<string, string> Load()
    {
        if (!File.Exists(_path))
            return new Dictionary<string, string>(StringComparer.Ordinal);

        byte[] cipher;
        try
        {
            cipher = File.ReadAllBytes(_path);
        }
        catch (Exception ex)
        {
            throw new SecretVaultException($"Could not read the secret vault at {UserProfilePath.Mask(_path)}.", ex);
        }

        byte[] plain;
        try
        {
            plain = ProtectedData.Unprotect(cipher, optionalEntropy: null, DataProtectionScope.CurrentUser);
        }
        catch (CryptographicException ex)
        {
            throw new SecretVaultException(
                $"The secret vault at {UserProfilePath.Mask(_path)} could not be decrypted — it may have been written by a different Windows account, or it is corrupt.",
                ex);
        }

        try
        {
            VaultData? data = JsonSerializer.Deserialize<VaultData>(Encoding.UTF8.GetString(plain), JsonOptions);
            return data?.Secrets ?? new Dictionary<string, string>(StringComparer.Ordinal);
        }
        catch (JsonException ex)
        {
            throw new SecretVaultException($"The secret vault at {UserProfilePath.Mask(_path)} holds unreadable data.", ex);
        }
    }

    private void Save(Dictionary<string, string> secrets)
    {
        var data = new VaultData { Version = SchemaVersion, Secrets = secrets };

        byte[] cipher;
        try
        {
            byte[] plain = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(data, JsonOptions));
            cipher = ProtectedData.Protect(plain, optionalEntropy: null, DataProtectionScope.CurrentUser);
        }
        catch (CryptographicException ex)
        {
            throw new SecretVaultException($"Could not encrypt the secret vault for {UserProfilePath.Mask(_path)}.", ex);
        }

        try
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(_path)!);
            string tmp = _path + ".tmp";
            File.WriteAllBytes(tmp, cipher);
            File.Move(tmp, _path, overwrite: true);
        }
        catch (Exception ex)
        {
            throw new SecretVaultException($"Could not write the secret vault at {UserProfilePath.Mask(_path)}.", ex);
        }
    }

    private static void ValidateName(string name)
        => ArgumentException.ThrowIfNullOrWhiteSpace(name);

    private static string DeriveMutexName(string fullPath)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(fullPath.ToLowerInvariant()));
        return "Deckle-Secrets-" + Convert.ToHexString(hash, 0, 8);
    }

    private sealed class VaultData
    {
        public int Version { get; set; } = SchemaVersion;
        public Dictionary<string, string> Secrets { get; set; } = new(StringComparer.Ordinal);
    }
}
