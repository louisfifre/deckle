using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;
using Windows.UI.Core;
using Microsoft.UI.Input;

namespace Deckle.Folders.Views;

// What the group draws, to read and to edit; the writes are in PropertiesEditor.
internal sealed partial class PropertiesEditor
{
    // The names a person reads: the built-in ones are resources, the person's
    // own is what they typed.
    private static string NameOf(ItemProperty property) => property.Id switch
    {
        ItemProperty.DescriptionId => FoldersText.Get("Properties_Name_Description"),
        ItemProperty.TagsId => FoldersText.Get("Properties_Name_Tags"),
        ItemProperty.MarkId => FoldersText.Get("Properties_Name_Mark"),
        _ => property.Name,
    };

    private static string WordOf(string markLabel) =>
        FoldersText.Get(markLabel == MarkLabels.Delete ? "Marks_Delete" : "Marks_Keep");

    private void Render()
    {
        if (!_loaded) return;
        _content.Children.Clear();
        _boxes.Clear();
        _keepToggle = null;
        _deleteToggle = null;
        _description = null;
        _newName = null;
        if (_editing) RenderEditing();
        else RenderReading();
        if (_section is not null)
        {
            _section.Visibility = _editing || ReadingValues().Any() ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    internal IEnumerable<ItemPropertyValue> ReadingValues() =>
        _values.Where(v => v.HasValue && !(DescriptionShownApart && v.Property.Id == ItemProperty.DescriptionId));

    // The properties that have a value, each name with its value after it.
    private void RenderReading()
    {
        var grid = new Grid { ColumnSpacing = 12, RowSpacing = 8 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(88) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        int row = 0;
        foreach (ItemPropertyValue value in ReadingValues())
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            TextBlock name = Caption(NameOf(value.Property));
            name.Foreground = Resource<Brush>("TextFillColorSecondaryBrush");
            UIElement shown = value.Property.Kind switch
            {
                PropertyKind.Text => TextValue(value),
                PropertyKind.Mark => new TextBlock { Text = WordOf(value.Labels[0]), Style = Resource<Style>("CaptionTextBlockStyle") },
                _ => LabelChips.Build(value.Labels, null),
            };
            Grid.SetRow(name, row);
            Grid.SetRow((FrameworkElement)shown, row);
            Grid.SetColumn((FrameworkElement)shown, 1);
            grid.Children.Add(name);
            grid.Children.Add((FrameworkElement)shown);
            row++;
        }
        _content.Children.Add(grid);
    }

    private static UIElement TextValue(ItemPropertyValue value)
    {
        var text = new StackPanel { Spacing = 2 };
        text.Children.Add(new TextBlock
        {
            Text = value.Text ?? "",
            Style = Resource<Style>("CaptionTextBlockStyle"),
            TextWrapping = TextWrapping.Wrap,
            IsTextSelectionEnabled = true,
        });
        if (value.Model.Length > 0) text.Children.Add(ModelLine(value.Model));
        return text;
    }

    // A description a model wrote says so, until the person changes it.
    private static TextBlock ModelLine(string model)
    {
        TextBlock line = Caption(FoldersText.Format("Properties_Description_Model_Format", model));
        line.Foreground = Resource<Brush>("TextFillColorSecondaryBrush");
        return line;
    }

    // Every property, empty ones included, then Add a property.
    private void RenderEditing()
    {
        foreach (ItemPropertyValue value in _values)
        {
            var block = new StackPanel { Spacing = 4 };
            TextBlock name = Caption(NameOf(value.Property));
            name.Foreground = Resource<Brush>("TextFillColorSecondaryBrush");
            block.Children.Add(name);
            switch (value.Property.Kind)
            {
                case PropertyKind.Text: EditText(block, value); break;
                case PropertyKind.Mark: EditMark(block, value); break;
                default: EditLabels(block, value); break;
            }
            _content.Children.Add(block);
        }
        _content.Children.Add(AddPropertyBlock());
    }

    private void EditText(StackPanel block, ItemPropertyValue value)
    {
        if (!SingleItem)
        {
            TextBlock note = Caption(FoldersText.Get("Properties_Description_SelectOne"));
            note.TextWrapping = TextWrapping.Wrap;
            block.Children.Add(note);
            return;
        }

        string shown = value.Text ?? "";
        _descriptionKept = shown;
        var box = new TextBox
        {
            Text = shown,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            MinHeight = 72,
            PlaceholderText = FoldersText.Get("Properties_Description_Placeholder"),
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(box, NameOf(value.Property));
        _description = box;
        block.Children.Add(box);

        // The model's name stays while the text is the model's.
        TextBlock? model = null;
        if (value.Model.Length > 0)
        {
            model = ModelLine(value.Model);
            block.Children.Add(model);
            box.TextChanged += (_, _) =>
                model.Visibility = string.Equals(box.Text.Trim(), shown.Trim(), StringComparison.Ordinal) ? Visibility.Visible : Visibility.Collapsed;
        }

        box.LostFocus += (_, _) => SaveDescription();
        box.KeyDown += (_, e) =>
        {
            if (!SavesOnKey(e.Key, CtrlDown())) return;
            e.Handled = true;
            SaveDescription();
        };
    }

    // Ctrl+Enter saves the description where it stands.
    private static bool SavesOnKey(VirtualKey key, bool ctrl) => key == VirtualKey.Enter && ctrl;

    private void EditLabels(StackPanel block, ItemPropertyValue value)
    {
        string id = value.Property.Id;
        if (value.Labels.Count > 0) block.Children.Add(LabelChips.Build(value.Labels, label => _ = RemoveLabelAsync(id, label)));

        var box = new AutoSuggestBox
        {
            PlaceholderText = FoldersText.Format("Properties_Labels_Add_Format", NameOf(value.Property)),
            ItemsSource = Offered(id, value.Labels, ""),
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(box, FoldersText.Format("Properties_Labels_Add_Format", NameOf(value.Property)));
        box.TextChanged += (sender, args) =>
        {
            if (args.Reason == AutoSuggestionBoxTextChangeReason.UserInput) sender.ItemsSource = Offered(id, value.Labels, sender.Text);
        };
        box.QuerySubmitted += async (sender, args) =>
            await SubmitQueryAsync(sender, id, args.ChosenSuggestion as string ?? args.QueryText);
        _boxes[id] = box;
        block.Children.Add(box);
    }

    // What a choice or Enter in a property's box does: the label is given to
    // every item, new or already offered.
    private async Task SubmitQueryAsync(AutoSuggestBox box, string propertyId, string text)
    {
        box.Text = "";
        await AddLabelAsync(propertyId, text);
    }

    // The property's list of labels, filtered by what is typed, without the
    // ones the items carry already.
    private List<string> Offered(string propertyId, IReadOnlyList<string> carried, string typed) =>
    [
        .. _store.LabelsOffered(propertyId).Where(l =>
            !carried.Contains(l, StringComparer.OrdinalIgnoreCase)
            && l.Contains(typed.Trim(), StringComparison.CurrentCultureIgnoreCase)),
    ];

    // A press of Keep or Delete, once the toggle has taken its new state: the
    // mark when it is on, none when the press released it.
    private Task PressMarkAsync(FileMark pressed)
    {
        ToggleButton? toggle = pressed == FileMark.Keep ? _keepToggle : _deleteToggle;
        if (toggle is null || _keepToggle is null || _deleteToggle is null) return Task.CompletedTask;
        return SetMarkAsync(toggle.IsChecked == true ? pressed : FileMark.None, _keepToggle, _deleteToggle);
    }

    // Keep and Delete, one at most.
    private void EditMark(StackPanel block, ItemPropertyValue value)
    {
        string? held = value.Labels.FirstOrDefault();
        var buttons = new Grid { ColumnSpacing = 8 };
        buttons.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        buttons.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        ToggleButton keep = MarkToggle(PhotoGlyphs.Keep, FoldersText.Get("Marks_Keep"), held == MarkLabels.Keep);
        ToggleButton delete = MarkToggle(PhotoGlyphs.Delete, FoldersText.Get("Marks_Delete"), held == MarkLabels.Delete);
        Grid.SetColumn(delete, 1);
        _keepToggle = keep;
        _deleteToggle = delete;
        keep.Click += async (_, _) => await PressMarkAsync(FileMark.Keep);
        delete.Click += async (_, _) => await PressMarkAsync(FileMark.Delete);
        buttons.Children.Add(keep);
        buttons.Children.Add(delete);
        block.Children.Add(buttons);
    }

    private static ToggleButton MarkToggle(string glyph, string text, bool on)
    {
        var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        content.Children.Add(new FontIcon { Glyph = glyph, FontSize = 16 });
        content.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
        var button = new ToggleButton { Content = content, IsChecked = on, HorizontalAlignment = HorizontalAlignment.Stretch };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, text);
        return button;
    }

    // At the end: a name, and Add; a refusal says why in words.
    private UIElement AddPropertyBlock()
    {
        var block = new StackPanel { Spacing = 4 };
        block.Children.Add(new TextBlock { Text = FoldersText.Get("Properties_Add"), Style = Resource<Style>("BodyStrongTextBlockStyle") });

        var row = new Grid { ColumnSpacing = 8 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var name = new TextBox { PlaceholderText = FoldersText.Get("Properties_Add_Placeholder") };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(name, FoldersText.Get("Properties_Add_Placeholder"));
        var add = new Button { Content = FoldersText.Get("Properties_Add_Button") };
        Grid.SetColumn(add, 1);
        row.Children.Add(name);
        row.Children.Add(add);
        block.Children.Add(row);

        var refusal = new TextBlock
        {
            Style = Resource<Style>("CaptionTextBlockStyle"),
            Foreground = Resource<Brush>("SystemFillColorCriticalBrush"),
            TextWrapping = TextWrapping.Wrap,
            Visibility = Visibility.Collapsed,
        };
        block.Children.Add(refusal);

        _newName = name;
        _refusal = refusal;
        add.Click += async (_, _) => await AddPropertyAsync();
        name.KeyDown += async (_, e) =>
        {
            if (e.Key != VirtualKey.Enter) return;
            e.Handled = true;
            await AddPropertyAsync();
        };
        name.TextChanged += (_, _) => refusal.Visibility = Visibility.Collapsed;
        return block;
    }

    private static bool CtrlDown() =>
        InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control).HasFlag(CoreVirtualKeyStates.Down);

    private static TextBlock Caption(string text) =>
        new() { Text = text, Style = Resource<Style>("CaptionTextBlockStyle") };

    private static T Resource<T>(string key) => (T)Application.Current.Resources[key];
}
