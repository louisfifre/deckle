using Microsoft.UI.Xaml;

namespace Deckle.Contributions;

public sealed record ContributedWindow
{
    public required string Name { get; init; }

    public required Func<Window> Create { get; init; }

    public required Action<Window> Show { get; init; }

    public string? TrayLabelKey { get; init; }

    public bool DeveloperOnly { get; init; }

    public Action<Window, bool>? SetRecordingState { get; init; }

    public Action<Window>? OnClosed { get; init; }
}
