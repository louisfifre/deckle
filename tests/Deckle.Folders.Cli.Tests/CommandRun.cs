using Xunit;
using System.Text.Json;

namespace Deckle.Folders.Cli.Tests;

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

    public FakeDescriber Describer { get; } = new();

    public AsideBin Bin => _bin ??= new AsideBin(Directory.CreateDirectory(Path.Combine(Root, "bin")).FullName);

    public Dictionary<string, DateTime> Taken { get; } = new(StringComparer.OrdinalIgnoreCase);

    private AsideBin? _bin;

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

    public string[] Lines(params string[] args) =>
        Call(args).Text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);

    public JsonElement Ok(params string[] args)
    {
        (int exit, string text) = Call(args);
        Assert.Equal(0, exit);
        return JsonDocument.Parse(text.Split('\n').Last()).RootElement;
    }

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

internal sealed class FakeDescriber : IPhotoDescriber
{
    public PhotoDescriptionFailure? NotReady { get; set; }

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
