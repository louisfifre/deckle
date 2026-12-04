using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;

namespace Deckle.Folders.Views;

// What the self-check drives in the group: the same handlers a pointer and a
// keyboard reach, and the words the group draws.
internal sealed partial class PropertiesEditor
{
    // The label given in the property's box as Enter gives it. False when the
    // property is not in the group or Edit is not on.
    internal async Task<bool> SubmitLabelForReviewAsync(string propertyName, string label)
    {
        ItemPropertyValue? value = _values.FirstOrDefault(v => string.Equals(NameOf(v.Property), propertyName, StringComparison.Ordinal));
        if (value is null || !_boxes.TryGetValue(value.Property.Id, out AutoSuggestBox? box)) return false;
        box.Text = label;
        await SubmitQueryAsync(box, value.Property.Id, label);
        return true;
    }

    // Keep or Delete pressed as a click on its toggle presses it. False when
    // Edit is not on or the selection holds no file.
    internal async Task<bool> PressMarkForReviewAsync(FileMark mark)
    {
        ToggleButton? toggle = mark == FileMark.Keep ? _keepToggle : _deleteToggle;
        if (toggle is null) return false;
        toggle.IsChecked = toggle.IsChecked != true;
        await PressMarkAsync(mark);
        return true;
    }

    // The name typed and Add pressed; the refusal in words, or null when the
    // property was created. Null too when Edit is not on.
    internal async Task<string?> AddPropertyForReviewAsync(string name)
    {
        if (_newName is not { } box || _refusal is not { } refusal) return null;
        box.Text = name;
        await AddPropertyAsync();
        return refusal.Visibility == Visibility.Visible ? refusal.Text : null;
    }

    // Every text the group draws now, chips and names included.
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
