using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace Deckle.Folders.Views;

internal sealed partial class PropertiesEditor
{
    private readonly ItemPropertyStore _store;
    private readonly FileMarkQueue _queue;
    private readonly IReadOnlyList<string> _paths;
    private readonly ToggleButton _edit;
    private readonly StackPanel _content = new() { Spacing = 12 };
    private readonly TaskCompletionSource _first = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Dictionary<string, AutoSuggestBox> _boxes = new(StringComparer.Ordinal);

    private StackPanel? _section;
    private IReadOnlyList<ItemPropertyValue> _values = [];
    private bool _loaded;
    private bool _editing;
    private TextBox? _description;
    private string _descriptionKept = "";
    private TextBox? _newName;
    private TextBlock? _refusal;
    private ToggleButton? _keepToggle;
    private ToggleButton? _deleteToggle;

    public PropertiesEditor(ItemPropertyStore store, FileMarkQueue queue, IReadOnlyList<string> paths)
    {
        _store = store;
        _queue = queue;
        _paths = paths;

        var label = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        label.Children.Add(new FontIcon { Glyph = FoldersGlyphs.Edit, FontSize = 16 });
        label.Children.Add(new TextBlock { Text = FoldersText.Get("Properties_Edit"), VerticalAlignment = VerticalAlignment.Center });
        _edit = new ToggleButton { Content = label };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(_edit, FoldersText.Get("Properties_Edit"));
        ToolTipService.SetToolTip(_edit, FoldersText.Get("Properties_Edit_Tip"));
        _edit.Click += async (_, _) => await SetEditingAsync(_edit.IsChecked == true);
    }

    public bool IsEditing => _editing;

    public bool DescriptionShownApart { get; set; }

    public event Action<bool>? EditingChanged;

    public void CaptionReadOnly(DetailsSheet sheet)
    {
        var caption = new TextBlock
        {
            Text = FoldersText.Get("Properties_ReadFromFile"),
            Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"],
            Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
            Visibility = _editing ? Visibility.Visible : Visibility.Collapsed,
        };
        if (!sheet.InsertUnderLastTitle(caption)) return;
        EditingChanged += on => caption.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
    }

    public Task Ready => _first.Task;

    public void Attach(DetailsSheet sheet)
    {
        sheet.AddToHead(_edit);
        sheet.Handle = this;
        sheet.Element.KeyDown += async (_, e) =>
        {
            if (e.Handled || !EscapeLeaves(e.Key)) return;
            e.Handled = true;
            await SetEditingAsync(false);
        };
    }

    private bool EscapeLeaves(VirtualKey key) => key == VirtualKey.Escape && _editing;

    public void PlaceSection(DetailsSheet sheet)
    {
        _section = sheet.SectionOf(FoldersText.Get("Properties_Section"), _content);
        _section.Visibility = Visibility.Collapsed;
    }

    public async Task LoadAsync()
    {
        await ReadAsync();
        _loaded = true;
        Render();
        _first.TrySetResult();
    }

    public async Task RefreshAsync()
    {
        if (!_loaded || _editing) return;
        await ReadAsync();
        if (!_editing) Render();
    }

    public async Task SetEditingAsync(bool on)
    {
        if (on == _editing) { _edit.IsChecked = on; return; }
        if (!on)
        {
            SaveDescription();
            await ReadAsync();
        }
        _editing = on;
        _edit.IsChecked = on;
        EditingChanged?.Invoke(on);
        if (!on) _refusal = null;
        Render();
        if (on) FocusFirstControl();
    }

    private async Task ReadAsync()
    {
        string[] paths = [.. _paths];
        IReadOnlyList<ItemPropertyValue> values = await _queue.Run(() => _store.ReadMany(paths).Single().Properties);
        _values = values;
    }

    private bool SingleItem => _paths.Count == 1;

    private async Task WriteAsync(Action<ItemPropertyStore, string> write, bool render)
    {
        string[] paths = [.. _paths];
        await _queue.Run(() =>
        {
            foreach (string path in paths) write(_store, path);
        });
        await ReadAsync();
        if (render) Render();
    }

    internal Task AddLabelAsync(string propertyId, string label)
    {
        if (string.IsNullOrWhiteSpace(label)) return Task.CompletedTask;
        return AddAndFocusAsync(propertyId, label);
    }

    private async Task AddAndFocusAsync(string propertyId, string label)
    {
        await WriteAsync((store, path) => store.AddLabel(path, propertyId, label), render: true);
        if (_boxes.TryGetValue(propertyId, out AutoSuggestBox? box)) box.Focus(FocusState.Programmatic);
    }

    private Task RemoveLabelAsync(string propertyId, string label) =>
        WriteAsync((store, path) => store.RemoveLabel(path, propertyId, label), render: true);

    private async Task SetMarkAsync(FileMark mark, ToggleButton keep, ToggleButton delete)
    {
        keep.IsChecked = mark == FileMark.Keep;
        delete.IsChecked = mark == FileMark.Delete;
        await WriteAsync((store, path) => store.SetMark(path, mark), render: false);
    }

    private void SaveDescription()
    {
        if (_description is not { } box || !SingleItem) return;
        string text = box.Text;
        if (string.Equals(text, _descriptionKept, StringComparison.Ordinal)) return;
        _descriptionKept = text;
        string path = _paths[0];
        DateTimeOffset now = DateTimeOffset.Now;
        _ = _queue.Run(() => _store.SetDescription(path, text, now));
    }

    private async Task AddPropertyAsync()
    {
        if (_newName is not { } box) return;
        ItemProperty? created = _store.Create(box.Text, out PropertyRefusal refusal);
        if (created is null)
        {
            if (_refusal is { } line)
            {
                line.Text = FoldersText.Get(refusal switch
                {
                    PropertyRefusal.EmptyName => "Properties_Refusal_Empty",
                    PropertyRefusal.BuiltInName => "Properties_Refusal_BuiltIn",
                    _ => "Properties_Refusal_Taken",
                });
                line.Visibility = Visibility.Visible;
            }
            return;
        }
        await ReadAsync();
        Render();
        _boxes.GetValueOrDefault(created.Id)?.Focus(FocusState.Programmatic);
    }

    private void FocusFirstControl()
    {
        if (_description is { } box) box.Focus(FocusState.Programmatic);
        else if (_boxes.Values.FirstOrDefault() is { } first) first.Focus(FocusState.Programmatic);
    }
}
