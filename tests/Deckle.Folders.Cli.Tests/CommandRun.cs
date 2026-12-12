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

    // What the seams answer: the fake model, the bin that sets files aside,
    // and the date each photo was taken, by file name.
    public FakeDescriber Describer { get; } = new();

    public AsideBin Bin => _bin ??= new AsideBin(Directory.CreateDirectory(Path.Combine(Root, "bin")).FullName);

    public Dictionary<string, DateTime> Taken { get; } = new(StringComparer.OrdinalIgnoreCase);

    private AsideBin? _bin;

    // Stands for Ctrl+C: cancel it before a call to stop a measuring.
    public CancellationTokenSource Stop { get; } = new();

    public (int Exit, string Text) Call(params string[] args)
    {
        var output = new StringWriter();
        var services = new AgentServices(
            () => new DescribeKit(Describer, () => Describer.NotReady),
            Bin,
            photo => Taken.TryGetValue(photo.Name, out DateTime taken) ? taken : null);
        int exit = new AgentCommandHandler(DataRoot, services).Run(args, output, Stop.Token);
        return (exit, output.ToString().TrimEnd());
    }

    // Every line a call printed: its progress lines, then its document.
    public string[] Lines(params string[] args) =>
        Call(args).Text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);

    // The JSON a successful call printed: its last line.
    public JsonElement Ok(params string[] args)
    {
        (int exit, string text) = Call(args);
        Assert.Equal(0, exit);
        return JsonDocument.Parse(text.Split('\n').Last()).RootElement;
    }

    // The error and the reason a failed call printed.
    public (string Error, string Reason) Fails(params string[] args)
    {
        (int exit, string text) = Call(args);
        Assert.Equal(1, exit);
        JsonElement root = JsonDocument.Parse(text.Split('\n').Last()).RootElement;
        Assert.Equal(["error", "reason"], root.EnumerateObject().Select(p => p.Name));
        return (root.GetProperty("error").GetString()!, root.GetProperty("reason").GetString()!);
    }

    public void Dispose()
    {
        try { Directory.Delete(Root, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
}

// A model that answers a fixed sentence per photo, or says why it cannot.
internal sealed class FakeDescriber : IPhotoDescriber
{
    public PhotoDescriptionFailure? NotReady { get; set; }

    // Set to make every photo fail with this reason.
    public PhotoDescriptionFailure? Fails { get; set; }

    public List<string> Described { get; } = [];

    public Task<PhotoDescriptionResult> DescribeAsync(string photoPath, CancellationToken cancellationToken)
    {
        lock (Described) Described.Add(Path.GetFileName(photoPath));
        return Task.FromResult(Fails is { } failure
            ? PhotoDescriptionResult.Failed(failure)
            : PhotoDescriptionResult.Of(new PhotoDescription("A fake " + Path.GetFileName(photoPath), "fake-model", DateTimeOffset.Now)));
    }
}

// Stands for the Recycle Bin: a file goes to a folder of its own, a file named
// in Refuse stays where it is.
internal sealed class AsideBin(string folder) : IRecycleBin
{
    public HashSet<string> Refuse { get; } = new(StringComparer.OrdinalIgnoreCase);

    public List<string> Sent { get; } = [];

    public void Recycle(IReadOnlyList<string> paths, Action<int, RecycleOutcome> onEach, CancellationToken cancel)
    {
        for (int i = 0; i < paths.Count; i++)
        {
            string name = Path.GetFileName(paths[i]);
            if (Refuse.Contains(name))
            {
                onEach(i, new RecycleOutcome(RecycleStatus.Refused));
                continue;
            }
            string to = Path.Combine(folder, name);
            File.Move(paths[i], to);
            Sent.Add(name);
            onEach(i, new RecycleOutcome(RecycleStatus.Recycled, 0, to));
        }
    }
}
