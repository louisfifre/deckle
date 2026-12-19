using System.Text.Json;

namespace Deckle.Projects;

internal static class PackageJsonManifest
{
    private static readonly JsonDocumentOptions Options = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public static string? Version(string text)
    {
        using JsonDocument document = JsonDocument.Parse(text.TrimStart('﻿'), Options);
        if (document.RootElement.ValueKind != JsonValueKind.Object) return null;
        if (!document.RootElement.TryGetProperty("version", out JsonElement version)) return null;
        return version.ValueKind == JsonValueKind.String ? VersionText.Plain(version.GetString()) : null;
    }
}
