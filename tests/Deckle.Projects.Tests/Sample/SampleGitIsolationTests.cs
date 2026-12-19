using System.Diagnostics;
using Xunit;

namespace Deckle.Projects.Tests;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class MachineGitConfigurationCollection
{
    public const string Name = "machine git configuration";
}

[Collection(MachineGitConfigurationCollection.Name)]
[Trait("Category", "regression")]
public sealed class SampleGitIsolationTests : IDisposable
{
    private static readonly string[] Variables =
        ["GIT_CONFIG_GLOBAL", "GIT_AUTHOR_NAME", "GIT_AUTHOR_EMAIL", "GIT_COMMITTER_NAME", "GIT_COMMITTER_EMAIL"];

    private readonly ScratchFolder _scratch = new();
    private readonly Dictionary<string, string?> _saved = Variables.ToDictionary(v => v, Environment.GetEnvironmentVariable);

    public void Dispose()
    {
        foreach ((string name, string? value) in _saved) Environment.SetEnvironmentVariable(name, value);
        _scratch.Dispose();
    }

    [Fact]
    public async Task TheSampleIsCommittedAndTaggedUnderItsOwnNameWhateverTheMachinesGitSetup()
    {
        Assert.SkipUnless(SampleGit.IsAvailable, "git is not on the PATH");

        string hostile = _scratch.File(
            "[hook \"refuse-message\"]\n\tevent = commit-msg\n\tcommand = exit 1\n"
            + "[hook \"refuse-commit\"]\n\tevent = pre-commit\n\tcommand = exit 1\n"
            + "[user]\n\tname = Intruder\n\temail = intruder@example.invalid\n",
            "hostile.gitconfig");
        Environment.SetEnvironmentVariable("GIT_CONFIG_GLOBAL", hostile);
        foreach (string variable in (string[])["GIT_AUTHOR_NAME", "GIT_COMMITTER_NAME"])
            Environment.SetEnvironmentVariable(variable, "Intruder");
        foreach (string variable in (string[])["GIT_AUTHOR_EMAIL", "GIT_COMMITTER_EMAIL"])
            Environment.SetEnvironmentVariable(variable, "intruder@example.invalid");

        ProjectsSample sample = ProjectsSampleWorld.Create(_scratch.Path);

        foreach ((string name, string? value) in _saved) Environment.SetEnvironmentVariable(name, value);
        string deckle = sample.PathOf(SampleProjectNames.Deckle);
        ProjectReading reading = await new ProjectReader().ReadAsync(deckle, CancellationToken.None);

        Assert.Equal("v0.131.0", reading.Version.Tag);
        Assert.Equal(3, reading.UncommittedFiles);
        Assert.Equal("Sample <sample@example.invalid>", Git(deckle, "log", "-1", "--format=%an <%ae>"));
    }

    private static string Git(string folder, params string[] arguments)
    {
        var start = new ProcessStartInfo("git")
        {
            WorkingDirectory = folder,
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (string argument in arguments) start.ArgumentList.Add(argument);
        using Process process = Process.Start(start)!;
        string output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return output.Trim();
    }
}
