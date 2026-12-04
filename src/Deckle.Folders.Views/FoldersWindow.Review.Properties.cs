namespace Deckle.Folders.Views;

// What the self-check drives in the properties of the Details pane (spec,
// Looking at files 10 to 12; Giving labels and properties 1 to 3): the same
// handlers Edit, a label's box and Add a property reach, and the words the
// group draws. Each step waits for the panel's first read.
public sealed partial class FoldersWindow
{
    private async Task<PropertiesEditor> PropertiesEditorForReviewAsync()
    {
        for (int attempt = 0; attempt < 60; attempt++)
        {
            if (DetailsSheet.HandleOf(DetailsHost.Content as Microsoft.UI.Xaml.UIElement) is PropertiesEditor editor)
            {
                await editor.Ready.WaitAsync(TimeSpan.FromSeconds(10));
                return editor;
            }
            await Task.Delay(150);
        }
        throw new InvalidOperationException("The details pane holds no properties for this selection.");
    }

    // Edit as its button toggles it.
    public async Task SetPropertiesEditForReviewAsync(bool on) =>
        await (await PropertiesEditorForReviewAsync()).SetEditingAsync(on);

    // Keep or Delete pressed in Edit, as its toggle is.
    public async Task PressMarkForReviewAsync(FileMark mark)
    {
        if (!await (await PropertiesEditorForReviewAsync()).PressMarkForReviewAsync(mark))
            throw new InvalidOperationException("The pane offers no Keep or Delete toggle for this selection.");
    }

    // The label typed in the property's box and Enter pressed.
    public async Task AddLabelForReviewAsync(string propertyName, string label)
    {
        PropertiesEditor editor = await PropertiesEditorForReviewAsync();
        if (!await editor.SubmitLabelForReviewAsync(propertyName, label))
            throw new InvalidOperationException($"The pane offers no box to add a label to {propertyName}.");
    }

    // The name typed in Add a property and Add pressed; the refusal in words,
    // or null when the property was created.
    public async Task<string?> AddPropertyForReviewAsync(string name) =>
        await (await PropertiesEditorForReviewAsync()).AddPropertyForReviewAsync(name);

    // The description typed in its box and saved as Ctrl+Enter saves it, or as
    // the box losing focus does.
    public async Task TypeDescriptionForReviewAsync(string text, bool ctrlEnter)
    {
        if (!(await PropertiesEditorForReviewAsync()).TypeDescriptionForReview(text, ctrlEnter))
            throw new InvalidOperationException("The pane offers no description box for this selection.");
    }

    // The description the store holds for the selected item now.
    public async Task<string> StoredDescriptionForReviewAsync() =>
        await (await PropertiesEditorForReviewAsync()).StoredDescriptionForReviewAsync();

    // Esc pressed in the pane; whether it left Edit.
    public async Task<bool> PressEscapeForReviewAsync() =>
        await (await PropertiesEditorForReviewAsync()).PressEscapeForReviewAsync();

    // Whether the pane is in Edit.
    public async Task<bool> PropertiesEditingForReviewAsync() =>
        (await PropertiesEditorForReviewAsync()).IsEditing;

    // The remove button of that label's chip pressed; whether the chip went.
    public async Task<bool> RemoveLabelChipForReviewAsync(string label) =>
        await (await PropertiesEditorForReviewAsync()).RemoveLabelChipForReviewAsync(label);

    // Every text the properties' group draws now.
    public async Task<IReadOnlyList<string>> PropertiesTextsForReviewAsync() =>
        (await PropertiesEditorForReviewAsync()).TextsForReview();

    // Whether the pane holds Edit and its properties group for this
    // selection, waiting for the panel to be built as the other steps do.
    public async Task<bool> PropertiesEditorPresentForReviewAsync()
    {
        for (int attempt = 0; attempt < 40; attempt++)
        {
            if (DetailsSheet.HandleOf(DetailsHost.Content as Microsoft.UI.Xaml.UIElement) is PropertiesEditor editor)
            {
                await editor.Ready.WaitAsync(TimeSpan.FromSeconds(10));
                return true;
            }
            await Task.Delay(150);
        }
        return false;
    }

    // The titles of the sections the pane shows, top to bottom (the head, which
    // is no section, left out), once the panel's first read is in.
    public async Task<IReadOnlyList<string>> DetailsSectionTitlesForReviewAsync()
    {
        await PropertiesEditorPresentForReviewAsync();
        return DetailsSheet.SectionTitles(DetailsHost.Content as Microsoft.UI.Xaml.UIElement);
    }

    // Null when the pane holds no group of the file's type with its caption;
    // else whether the caption "Read from the file" shows now.
    public async Task<bool?> DetailsReadFromFileShownForReviewAsync()
    {
        await PropertiesEditorPresentForReviewAsync();
        return DetailsSheet.LineShown(DetailsHost.Content as Microsoft.UI.Xaml.UIElement, FoldersText.Get("Properties_ReadFromFile"));
    }

    public async Task<bool> DetailsButtonShownForReviewAsync(string text)
    {
        await PropertiesEditorPresentForReviewAsync();
        return DetailsSheet.ButtonShown(DetailsHost.Content as Microsoft.UI.Xaml.UIElement, text);
    }

    // The size the pane of a selected folder shows, waiting for the measure;
    // null when the pane draws no size row, or when the grey shape still
    // stands in its place after the wait.
    public async Task<string?> DetailsFolderSizeForReviewAsync(TimeSpan wait)
    {
        DateTime until = DateTime.UtcNow + wait;
        while (true)
        {
            var panel = DetailsHost.Content as Microsoft.UI.Xaml.UIElement;
            if (!FolderSizeCell.Exists(panel)) return null;
            if (FolderSizeCell.TextIn(panel) is { } text) return text;
            if (DateTime.UtcNow >= until) return null;
            await Task.Delay(150);
        }
    }

    // Whether the pane of a folder just selected shows the grey shape (the
    // measure is not over); false once the size is there.
    public bool DetailsFolderSizePendingForReview() =>
        DetailsHost.Content is Microsoft.UI.Xaml.UIElement panel
        && FolderSizeCell.Exists(panel) && FolderSizeCell.TextIn(panel) is null;
}
