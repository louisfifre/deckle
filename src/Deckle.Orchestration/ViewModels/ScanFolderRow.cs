using CommunityToolkit.Mvvm.Input;

namespace Deckle.Orchestration;

public sealed partial class ScanFolderRow
{
    private readonly Action<ScanFolderRow> _onRemoved;

    public string Path { get; }

    public string RemoveName => OrchestrationText.Format(
        "OrchestrationPage_RemoveFolderButton_NameFormat", Path);

    public ScanFolderRow(string path, Action<ScanFolderRow> onRemoved)
    {
        Path = path;
        _onRemoved = onRemoved;
    }

    [RelayCommand]
    private void Remove() => _onRemoved(this);
}
