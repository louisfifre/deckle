using Deckle.Hosting;
using Xunit;

namespace Deckle.Hosting.Tests;

// An app of the suite hands off at its start only when it runs from the
// current\ folder of an installed copy whose next\ holds a complete build of
// the same app: a false positive would make a checkout's build exit at every
// start, and a build of another app in next\ must never be swapped in.
[Trait("Category", "integration")]
public sealed class StagedUpdateTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "Deckle-StagedUpdate-" + Guid.NewGuid().ToString("N")[..8]);

    public StagedUpdateTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch (IOException) { }
    }

    [Fact]
    public void A_staged_build_of_the_app_beside_current_is_pending()
    {
        string current = Stage(StagedUpdate.CurrentFolderName, "DeckleMail.exe");
        Stage(StagedUpdate.NextFolderName, "DeckleMail.exe");
        File.WriteAllText(Path.Combine(_root, StagedUpdate.ApplyScriptName), "");

        Assert.Equal(_root, StagedUpdate.FindPendingRoot(current + Path.DirectorySeparatorChar, "DeckleMail.exe"));
    }

    [Fact]
    public void A_staged_build_of_another_app_is_not_pending()
    {
        string current = Stage(StagedUpdate.CurrentFolderName, "DeckleMail.exe");
        Stage(StagedUpdate.NextFolderName, "DeckleBrowser.exe");
        File.WriteAllText(Path.Combine(_root, StagedUpdate.ApplyScriptName), "");

        Assert.Null(StagedUpdate.FindPendingRoot(current, "DeckleMail.exe"));
    }

    [Fact]
    public void Nothing_is_pending_without_the_helper()
    {
        string current = Stage(StagedUpdate.CurrentFolderName, "DeckleMail.exe");
        Stage(StagedUpdate.NextFolderName, "DeckleMail.exe");

        Assert.Null(StagedUpdate.FindPendingRoot(current, "DeckleMail.exe"));
    }

    [Fact]
    public void A_build_output_folder_is_never_an_installed_copy()
    {
        string release = Stage("release", "DeckleMail.exe");
        Stage(StagedUpdate.NextFolderName, "DeckleMail.exe");
        File.WriteAllText(Path.Combine(_root, StagedUpdate.ApplyScriptName), "");

        Assert.Null(StagedUpdate.FindPendingRoot(release, "DeckleMail.exe"));
    }

    private string Stage(string folder, string exe)
    {
        string path = Path.Combine(_root, folder);
        Directory.CreateDirectory(path);
        File.WriteAllText(Path.Combine(path, exe), "");
        return path;
    }
}
