using Deckle.Catalog;
using Deckle.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Folders.Views;

internal sealed partial class AddressBar
{
    private const double IconBoxSize = 20;

    private Flyout? _picker;

    public event Action<string, IconChoice>? IconChosen;

    public bool IsIconPickerOpen => _picker?.IsOpen == true;

    public void ShowIcon(AddedFolder root)
    {
        AddedFolder current = Folders?.Find(root.Path) ?? root;
        RootIcon.BoxSize = IconBoxSize;
        RootIcon.Choice = current.Icon;
        string label = FoldersText.Format("Address_Icon_Format", current.Name);
        ToolTipService.SetToolTip(IconButton, label);
        AutomationProperties.SetName(IconButton, label);
    }

    public void OpenIconPicker()
    {
        if (_place is null || IsIconPickerOpen) return;
        LeaveTextMode();
        string rootPath = _place.Root.Path;
        AddedFolder root = Folders?.Find(rootPath) ?? _place.Root;
        _picker = IconPicker.CreateFlyout(root.Icon, FoldersText.Get, choice => IconChosen?.Invoke(rootPath, choice));
        _picker.Closed += (_, _) => _picker = null;
        _picker.ShowAt(IconButton);
    }

    public void CloseIconPicker() => _picker?.Hide();

    private void OnIconClick(object sender, RoutedEventArgs e) => OpenIconPicker();
}
