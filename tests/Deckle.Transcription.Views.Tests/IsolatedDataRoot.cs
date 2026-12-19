using System.Runtime.CompilerServices;
using Deckle.Core;
using Xunit;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace Deckle.Transcription.Views.Tests;

internal static class IsolatedDataRoot
{
    public static string Path { get; } = System.IO.Path.Combine(
        System.IO.Path.GetTempPath(), "Deckle.Transcription.Views.Tests", Guid.NewGuid().ToString("N"));

    [ModuleInitializer]
    internal static void Initialize()
    {
        Environment.SetEnvironmentVariable(AppPaths.DataRootEnvVar, Path);
        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            try { Directory.Delete(Path, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        };
    }
}
