using System.IO;
using System.Text.Json;
using Deckle.Core;
using Deckle.Security;

namespace Deckle.Anytype;

public sealed record AnytypeCredentials(string ApiUrl, string ApiVersion, string ApiKey, string SpaceId)
{
    private const string ModuleId = "anytype";
    private const string FileName = "credentials.json";

    public const string ApiKeySecretName = "anytype-api-key";

    private bool PrintMembers(System.Text.StringBuilder builder)
    {
        builder.Append("ApiUrl = ").Append(ApiUrl)
            .Append(", ApiVersion = ").Append(ApiVersion)
            .Append(", ApiKey = ").Append(MaskedKey)
            .Append(", SpaceId = ").Append(SpaceId);
        return true;
    }

    internal const string MaskedKey = "***";

    internal sealed record Dto(string? api_url, string? api_version, string? api_key, string? space_id)
    {
        private bool PrintMembers(System.Text.StringBuilder builder)
        {
            builder.Append("api_url = ").Append(api_url)
                .Append(", api_version = ").Append(api_version)
                .Append(", api_key = ").Append(api_key is null ? "null" : MaskedKey)
                .Append(", space_id = ").Append(space_id);
            return true;
        }
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public static AnytypeCredentials Load() => Load(SecretVault.CreateDefault());

    public static AnytypeCredentials Load(ISecretVault vault)
    {
        ArgumentNullException.ThrowIfNull(vault);

        string path = Path.Combine(AppPaths.GetModuleDirectory(ModuleId), FileName);

        if (!File.Exists(path))
            throw new InvalidOperationException(
                $"Anytype credentials not found at {UserProfilePath.Mask(path)}. Expected api_version and space_id (plus api_url and api_key for the legacy Desktop pairing).");

        Dto? dto;
        try
        {
            dto = JsonSerializer.Deserialize<Dto>(File.ReadAllText(path), JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException(
                $"Anytype credentials at {UserProfilePath.Mask(path)} are not valid JSON: {ex.Message}");
        }

        vault.TryGet(ApiKeySecretName, out string? vaultApiKey);
        return Resolve(dto, vaultApiKey, path);
    }

    internal static AnytypeCredentials Resolve(Dto? dto, string? vaultApiKey, string path)
    {
        if (dto is null ||
            string.IsNullOrWhiteSpace(dto.api_version) ||
            string.IsNullOrWhiteSpace(dto.space_id))
        {
            throw new InvalidOperationException(
                $"Anytype credentials at {UserProfilePath.Mask(path)} are incomplete. Expected non-empty api_version and space_id.");
        }

        if (!string.IsNullOrWhiteSpace(vaultApiKey))
        {
            DeckleAnytypeSource.Log.CredentialsResolved("headless");
            return new AnytypeCredentials(
                BackendHealthProbe.DefaultBaseUrl, dto.api_version, vaultApiKey, dto.space_id);
        }

        if (!string.IsNullOrWhiteSpace(dto.api_key) && !string.IsNullOrWhiteSpace(dto.api_url))
        {
            DeckleAnytypeSource.Log.CredentialsResolved("desktop");
            return new AnytypeCredentials(dto.api_url, dto.api_version, dto.api_key, dto.space_id);
        }

        throw new InvalidOperationException(
            $"No Anytype API key found: the vault holds no '{ApiKeySecretName}' secret and {UserProfilePath.Mask(path)} carries no api_key/api_url pair. Provision the headless backend (mint an API key into the vault) or the legacy Desktop pairing.");
    }
}
