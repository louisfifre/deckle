using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Windows.System;

namespace Deckle.Folders.Views;

internal sealed partial class PropertiesEditor
{
    internal async Task<bool> SubmitLabelForReviewAsync(string propertyName, string label)
    {
        ItemPropertyValue? value = _values.FirstOrDefault(v => string.Equals(NameOf(v.Property), propertyName, StringComparison.Ordinal));
        if (value is null || !_boxes.TryGetValue(value.Property.Id, out AutoSuggestBox? box)) return false;
        box.Text = label;
        await SubmitQueryAsync(box, value.Property.Id, label);
        return true;
    }

    internal async Task<bool> PressMarkForReviewAsync(FileMark mark)
    {
        ToggleButton? toggle = mark == FileMark.Keep ? _keepToggle : _deleteToggle;
        if (toggle is null) return false;
        toggle.IsChecked = toggle.IsChecked != true;
        await PressMarkAsync(mark);
        return true;
    }

    internal async Task<string?> AddPropertyForReviewAsync(string name)
    {
        if (_newName is not { } box || _refusal is null) return null;
        box.Text = name;
        await AddPropertyAsync();
        return _refusal is { Visibility: Visibility.Visible } refusal ? refusal.Text : null;
    }

    internal bool TypeDescriptionForReview(string text, bool ctrlEnter)
    {
        if (_description is not { } box) return false;
        box.Text = text;
        if (ctrlEnter)
        {
            if (!SavesOnKey(VirtualKey.Enter, true)) return false;
            SaveDescription();
        }
        else
        {
            SaveDescription();
        }
        return true;
    }

    internal async Task<string> StoredDescriptionForReviewAsync()
    {
        string[] paths = [.. _paths];
        IReadOnlyList<ItemPropertyValue> values = await _queue.Run(() => _store.ReadMany(paths).Single().Properties);
        return values.FirstOrDefault(v => v.Property.Id == ItemProperty.DescriptionId)?.Text ?? "";
    }

    internal async Task<bool> PressEscapeForReviewAsync()
    {
        if (!EscapeLeaves(VirtualKey.Escape)) return false;
        await SetEditingAsync(false);
        return true;
    }

    internal async Task<bool> RemoveLabelChipForReviewAsync(string label)
    {
        _content.UpdateLayout();
        string name = FoldersText.Format("Properties_Label_Remove_Format", label);
        Button? button = FindButton(_content, name);
        if (button is null) return false;
        new Microsoft.UI.Xaml.Automation.Peers.ButtonAutomationPeer(button).Invoke();
        for (int attempt = 0; attempt < 20; attempt++)
        {
            await Task.Delay(150);
            _content.UpdateLayout();
            if (FindButton(_content, name) is null) return true;
        }
        return false;

        static Button? FindButton(DependencyObject element, string name)
        {
            if (element is Button button && Microsoft.UI.Xaml.Automation.AutomationProperties.GetName(button) == name) return button;
            int count = VisualTreeHelper.GetChildrenCount(element);
            for (int i = 0; i < count; i++)
            {
                if (FindButton(VisualTreeHelper.GetChild(element, i), name) is { } found) return found;
            }
            return null;
        }
    }

    internal IReadOnlyList<string> TextsForReview()
    {
        _content.UpdateLayout();
        var texts = new List<string>();
        Collect(_content, texts);
        return texts;

        static void Collect(DependencyObject element, List<string> texts)
        {
            if (element is TextBlock { Text.Length: > 0 } block) texts.Add(block.Text);
            int count = VisualTreeHelper.GetChildrenCount(element);
            for (int i = 0; i < count; i++) Collect(VisualTreeHelper.GetChild(element, i), texts);
        }
    }
}
