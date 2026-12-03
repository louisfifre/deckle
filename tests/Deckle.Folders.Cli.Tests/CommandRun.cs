using Xunit;
using System.Text.Json;

namespace Deckle.Folders.Cli.Tests;

// A temporary data root and folder of the test's own, and a way to call the
// command handler as the command line would, without a process.
internal sealed class CommandRun : IDisposable
{
    public string Root { get; } = Directory.CreateDirectory(
        Path.Combine(Path.GetTempPath(), "deckle-folders-cli-tests", Guid.NewGuid().ToString("N"))).FullName;

    public string DataRoot => Directory.CreateDirectory(Path.Combine(Root, "module")).FullName;

    public string Folder => Directory.CreateDirectory(Path.Combine(Root, "photos")).FullName;

    public string File(string name, string content = "x")
    {
        string path = Path.Combine(Folder, name);
        System.IO.File.WriteAllText(path, content);
        return path;
    }

    public (int Exit, string Text) Call(params string[] args)
    {
        var output = new StringWriter();
        int exit = new AgentCommandHandler(DataRoot).Run(args, output);
        return (exit, output.ToString().TrimEnd());
    }

    // The JSON a successful call printed.
    public JsonElement Ok(params string[] args)
    {
        (int exit, string text) = Call(args);
        Assert.Equal(0, exit);
        return JsonDocument.Parse(text).RootElement;
    }

    // The error and the reason a failed call printed.
    public (string Error, string Reason) Fails(params string[] args)
    {
        (int exit, string text) = Call(args);
        Assert.Equal(1, exit);
        JsonElement root = JsonDocument.Parse(text).RootElement;
        Assert.Equal(["error", "reason"], root.EnumerateObject().Select(p => p.Name));
        return (root.GetProperty("error").GetString()!, root.GetProperty("reason").GetString()!);
    }

    public void Dispose()
    {
        try { Directory.Delete(Root, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
}
