using System;
using System.IO;

namespace Deckle.Core;

public static class DefaultDataRoot
{
    public static string Resolve()
    {
        string localAppData = Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData,
            Environment.SpecialFolderOption.Create);
        if (!string.IsNullOrWhiteSpace(localAppData))
            return Path.Combine(localAppData, AppPaths.AppFolderName);

        return Path.Combine(AppContext.BaseDirectory, AppPaths.AppFolderName);
    }
}
