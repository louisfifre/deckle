using System;
using System.Collections.Concurrent;
using System.Globalization;
using Microsoft.Windows.ApplicationModel.Resources;

namespace Deckle.Localization;

public static class Loc
{
    // Use the Windows App SDK ResourceLoader, not the UWP one: that needs package identity and Deckle runs unpackaged.
    private static readonly Lazy<ResourceLoader> _loader =
        new(static () => new ResourceLoader());

    private static readonly ConcurrentDictionary<string, ResourceLoader> _libLoaders = new();

    public static string Get(string key)
    {
        string? s;
        try
        {
            s = _loader.Value.GetString(key);
        }
        catch (Exception)
        {
            s = null;
        }
#if DEBUG
        if (string.IsNullOrEmpty(s))
        {
            return "[!" + key + "]";
        }
#endif
        return s ?? string.Empty;
    }

    public static string Format(string key, params object?[] args)
        => string.Format(CultureInfo.CurrentCulture, Get(key), args);

    public static string GetFrom(string library, string key)
    {
        string? s = TryGetFrom(library, key);
#if DEBUG
        if (string.IsNullOrEmpty(s))
        {
            return "[!" + library + "/" + key + "]";
        }
#endif
        return s ?? string.Empty;
    }

    public static string? GetFromOptional(string library, string key)
    {
        string? s = TryGetFrom(library, key);
        return string.IsNullOrEmpty(s) ? null : s;
    }

    private static string? TryGetFrom(string library, string key)
    {
        try
        {
            ResourceLoader loader = _libLoaders.GetOrAdd(library, static lib =>
                new ResourceLoader(ResourceLoader.GetDefaultResourceFilePath(), lib + "/Resources"));
            return loader.GetString(key);
        }
        catch
        {
            return null;
        }
    }
}
