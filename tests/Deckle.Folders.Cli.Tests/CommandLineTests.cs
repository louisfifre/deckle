using Xunit;
using System.Text.Json;

namespace Deckle.Folders.Cli.Tests;

// How the command line is read, and the help it prints.
[Trait("Category", "unit")]
public sealed class CommandLineTests
{
    [Fact]
    public void AnInputMayBeWrittenWithAnEqualsSignOrAValueThatStartsWithDashes()
    {
        using var run = new CommandRun();
        string file = run.File("a.jpg");

        run.Ok("props", "set-text", $"--path={file}", "--property=description", "--value", "--odd--");

        Assert.Equal("--odd--", run.Ok("props", "get", "--path", file).GetProperty("properties").EnumerateArray()
            .Single(p => p.GetProperty("id").GetString() == "description").GetProperty("text").GetString());
    }

    [Fact]
    public void AMissingInputIsNamed()
    {
        using var run = new CommandRun();

        var (error, reason) = run.Fails("props", "add-label", "--path", run.File("a.jpg"), "--label", "x");

        Assert.Equal("The command could not read its inputs.", error);
        Assert.Equal("The input --property is missing.", reason);
    }

    [Fact]
    public void AnUnknownInputAValuelessInputAndARepeatedInputAreRefused()
    {
        using var run = new CommandRun();

        Assert.Contains("is not one of this command's inputs", run.Fails("props", "get", "--file", "x").Reason);
        Assert.Equal("The input --path has no value.", run.Fails("props", "get", "--path").Reason);
        Assert.Equal("The input --path is given twice.", run.Fails("props", "get", "--path", "a", "--path", "b").Reason);
        Assert.Contains("is not an input", run.Fails("props", "get", "stray").Reason);
    }

    [Fact]
    public void AnUnknownOrMissingCommandFailsInJson()
    {
        using var run = new CommandRun();

        Assert.Equal("The command is not known.", run.Fails("props", "explode").Error);
        Assert.Equal("The command is not known.", run.Fails("nope").Error);
        Assert.Equal("No command was given.", run.Fails().Error);
    }

    [Theory]
    [InlineData("--help")]
    [InlineData("help")]
    [InlineData("props")]
    public void HelpListsEveryCommandInPlainEnglish(string word)
    {
        using var run = new CommandRun();

        (int exit, string text) = run.Call(word);

        Assert.Equal(0, exit);
        Assert.False(text.StartsWith('{'));
        foreach (CommandSpec spec in CommandCatalog.All) Assert.Contains(Wording.Get(spec.UsageKey), text);
    }

    [Fact]
    public void EachCommandHasItsOwnHelpWithItsInputs()
    {
        using var run = new CommandRun();

        foreach (CommandSpec spec in CommandCatalog.All)
        {
            (int exit, string text) = run.Call(spec.Name.Length == 0 ? [spec.Group, "--help"] : [spec.Group, spec.Name, "--help"]);

            Assert.Equal(0, exit);
            Assert.Contains(Wording.Get(spec.UsageKey), text);
            Assert.Contains(Wording.Get(spec.SummaryKey), text);
            foreach (CommandInput input in spec.Inputs) Assert.Contains(Wording.Get(input.WordingKey), text);
        }
    }

    [Fact]
    public void EveryWordingKeyTheCatalogUsesExists()
    {
        foreach (CommandSpec spec in CommandCatalog.All)
        {
            Assert.NotEmpty(Wording.Get(spec.UsageKey));
            Assert.NotEmpty(Wording.Get(spec.SummaryKey));
            foreach (CommandInput input in spec.Inputs) Assert.NotEmpty(Wording.Get(input.WordingKey));
        }
    }
}
