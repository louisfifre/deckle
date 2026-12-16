using Deckle.Core;

namespace Deckle.Hosting.SelfCheck;

public readonly record struct SelfCheckGateResult(bool Allowed, string Reason);

public static class SelfCheckDataRootGate
{
    public static SelfCheckGateResult Evaluate(string? dataRootVariable, string defaultRoot)
    {
        if (string.IsNullOrWhiteSpace(dataRootVariable))
            return new(false, $"{AppPaths.DataRootEnvVar} is not set: the self-check would run on the default data root.");

        string root, normalDefault;
        try
        {
            root = Normalize(dataRootVariable);
            normalDefault = Normalize(defaultRoot);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return new(false, $"{AppPaths.DataRootEnvVar} is not a usable path: {ex.Message}");
        }

        if (string.Equals(root, normalDefault, StringComparison.OrdinalIgnoreCase))
            return new(false, $"{AppPaths.DataRootEnvVar} is the default data root: the self-check never runs on it.");

        if (root.StartsWith(normalDefault + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            return new(false, $"{AppPaths.DataRootEnvVar} is inside the default data root: the self-check needs a root of its own.");

        return new(true, "");
    }

    private static string Normalize(string path)
        => Path.GetFullPath(path.Trim()).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
}
