using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace Deckle.Folders.Views;

// The properties of the item or the items selected, in the Details pane (spec,
// Looking at files 10 to 12; Giving labels and properties 1 to 3): the first
// group, which shows the properties that have a value, and, after the button
// Edit at the top of the pane, every property of it, empty ones included, for
// the person to fill or change.
//
// To read, a property sits after its name: Description as text, Tags and the
// person's properties as labels side by side in a wrapping ItemsRepeater, Mark
// as its word. To edit, the name sits above its control: a multi-line TextBox
// for the description (saved when it loses focus and on Ctrl+Enter), the labels
// as chips with a button that removes each and an AutoSuggestBox that offers the
// property's labels and creates a new one (Enter or a choice adds it), Keep and
// Delete as two toggle buttons for a file, and at the end "Add a property".
// Edit again, or Esc, leaves it.
//
// Several items selected: labels and marks apply to every one. The description
// edits for one item only. Reads and writes of the store go through the queue
// the marks' store is used from, in order and off the UI thread, so a mark given
// in Files or Media and the one read here are the same.
//
// The panel is built in two steps because a file's panel is: Attach puts the
// button at the top at once, PlaceSection adds the group after what the panel
// already holds, and the group fills when the first read comes back.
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

    // Raised once Edit is turned on or off: the groups of the file's type,
    // which Edit leaves read-only, say so while it is on (CaptionReadOnly).
    public event Action<bool>? EditingChanged;

    // The short caption under the title of a group of the file's type (the
    // camera, a video's length, a song's tags), shown only in Edit: those
    // values come from the file and are not edited here (spec, Looking at
    // files 10, 13). The group keeps its place after the editable ones.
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

    // Completes when the first read has filled the group.
    public Task Ready => _first.Task;

    // Edit at the top of the pane, and Esc anywhere in it leaving Edit.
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

    // Esc leaves Edit, and does nothing when the person is not editing.
    private bool EscapeLeaves(VirtualKey key) => key == VirtualKey.Escape && _editing;

    // The group joins the panel after what it holds now, hidden until it has
    // a value to show or the person edits.
    public void PlaceSection(DetailsSheet sheet)
    {
        _section = sheet.SectionOf(FoldersText.Get("Properties_Section"), _content);
        _section.Visibility = Visibility.Collapsed;
    }

    // Reads the item or the items again and draws what they hold.
    public async Task LoadAsync()
    {
        await ReadAsync();
        _loaded = true;
        Render();
        _first.TrySetResult();
    }

    // The group reads the item again when its mark or its labels were set
    // elsewhere in the tool (a key, a menu); nothing while Edit is on, which
    // would pull the controls from under the person's hands.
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
            // What was typed is saved, and what was written reads back
            // before the group is drawn again.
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

    // Writes to every item selected, in the queue, then reads back.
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

    // Keep or Delete as the toggle was pressed; pressing the one that holds
    // takes the mark off. A folder in a selection takes none.
    private async Task SetMarkAsync(FileMark mark, ToggleButton keep, ToggleButton delete)
    {
        keep.IsChecked = mark == FileMark.Keep;
        delete.IsChecked = mark == FileMark.Delete;
        await WriteAsync((store, path) => store.SetMark(path, mark), render: false);
    }

    // Writes the description when the text is not the one read: the store
    // keeps a model's name for a text left as it was.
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
