using System.Reflection;
using System.Text.Json;

namespace Deckle.Anytype;

public sealed class SpaceTerms
{
    private readonly Dto _dto;

    private SpaceTerms(Dto dto, string language)
    {
        _dto = dto;
        Language = language;
    }

    public string Language { get; }

    public string TypeName(string typeKey) =>
        _dto.types is not null
        && _dto.types.TryGetValue(typeKey, out TypeDto? type)
        && !string.IsNullOrWhiteSpace(type?.name)
            ? type.name
            : throw Missing($"types.{typeKey}.name");

    public string TypePluralName(string typeKey) =>
        _dto.types is not null
        && _dto.types.TryGetValue(typeKey, out TypeDto? type)
        && !string.IsNullOrWhiteSpace(type?.plural)
            ? type.plural
            : throw Missing($"types.{typeKey}.plural");

    public string PropertyName(string propertyKey) =>
        TryPropertyName(propertyKey) ?? throw Missing($"properties.{propertyKey}");

    public string? TryPropertyName(string propertyKey) =>
        _dto.properties is not null
        && _dto.properties.TryGetValue(propertyKey, out string? name)
        && !string.IsNullOrWhiteSpace(name)
            ? name
            : null;

    public string OptionName(string propertyKey, string optionKey) =>
        TryOptionName(propertyKey, optionKey) ?? throw Missing($"options.{propertyKey}.{optionKey}");

    public string? TryOptionName(string propertyKey, string optionKey) =>
        _dto.options is not null
        && _dto.options.TryGetValue(propertyKey, out Dictionary<string, string>? options)
        && options.TryGetValue(optionKey, out string? name)
        && !string.IsNullOrWhiteSpace(name)
            ? name
            : null;

    public IEnumerable<string> TypeKeys => _dto.types?.Keys ?? Enumerable.Empty<string>();
    public IEnumerable<string> PropertyKeys => _dto.properties?.Keys ?? Enumerable.Empty<string>();
    public IEnumerable<(string Property, string Option)> OptionKeys =>
        (_dto.options ?? []).SelectMany(p => p.Value.Keys.Select(o => (p.Key, o)));

    public static SpaceTerms Load(Assembly assembly, string resourcePrefix, string language)
    {
        string resource = $"{resourcePrefix}.{language}.json";
        using Stream? stream = assembly.GetManifestResourceStream(resource);
        if (stream is null)
            throw new InvalidOperationException(
                $"Fichier de termes introuvable pour la langue « {language} » ({resource}).");

        Dto? dto = JsonSerializer.Deserialize<Dto>(stream);
        return dto is null
            ? throw new InvalidOperationException($"Fichier de termes vide pour « {language} » ({resource}).")
            : new SpaceTerms(dto, language);
    }

    public static IReadOnlyList<SpaceTerms> LoadAll(Assembly assembly, string resourcePrefix, string displayLanguage)
    {
        string head = resourcePrefix + ".";
        IEnumerable<string> others = assembly.GetManifestResourceNames()
            .Where(n => n.StartsWith(head, StringComparison.Ordinal) && n.EndsWith(".json", StringComparison.Ordinal))
            .Select(n => n[head.Length..^".json".Length])
            .Where(l => l.Length > 0 && !l.Contains('.') && l != displayLanguage)
            .Order(StringComparer.Ordinal);

        return [Load(assembly, resourcePrefix, displayLanguage), .. others.Select(l => Load(assembly, resourcePrefix, l))];
    }

    private InvalidOperationException Missing(string path) =>
        new($"Terme manquant « {path} » dans la langue « {Language} ».");

    internal sealed record TypeDto(string? name, string? plural);

    internal sealed record Dto(
        string? language,
        Dictionary<string, TypeDto>? types,
        Dictionary<string, string>? properties,
        Dictionary<string, Dictionary<string, string>>? options);
}
