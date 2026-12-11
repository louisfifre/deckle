using System;
using System.IO;

namespace Deckle.Core;

public static class ModuleDirectoryName
{
    public static bool IsSingleSegment(string? moduleId)
        => !string.IsNullOrWhiteSpace(moduleId)
           && moduleId is not ("." or "..")
           && moduleId.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;
}
