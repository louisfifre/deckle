namespace Deckle.Folders.Views;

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

    public async Task SetPropertiesEditForReviewAsync(bool on) =>
        await (await PropertiesEditorForReviewAsync()).SetEditingAsync(on);

    public async Task PressMarkForReviewAsync(FileMark mark)
    {
        if (!await (await PropertiesEditorForReviewAsync()).PressMarkForReviewAsync(mark))
            throw new InvalidOperationException("The pane offers no Keep or Delete toggle for this selection.");
    }

    public async Task AddLabelForReviewAsync(string propertyName, string label)
    {
        PropertiesEditor editor = await PropertiesEditorForReviewAsync();
        if (!await editor.SubmitLabelForReviewAsync(propertyName, label))
            throw new InvalidOperationException($"The pane offers no box to add a label to {propertyName}.");
    }

    public async Task<string?> AddPropertyForReviewAsync(string name) =>
        await (await PropertiesEditorForReviewAsync()).AddPropertyForReviewAsync(name);

    public async Task TypeDescriptionForReviewAsync(string text, bool ctrlEnter)
    {
        if (!(await PropertiesEditorForReviewAsync()).TypeDescriptionForReview(text, ctrlEnter))
            throw new InvalidOperationException("The pane offers no description box for this selection.");
    }

    public async Task<string> StoredDescriptionForReviewAsync() =>
        await (await PropertiesEditorForReviewAsync()).StoredDescriptionForReviewAsync();

    public async Task<bool> PressEscapeForReviewAsync() =>
        await (await PropertiesEditorForReviewAsync()).PressEscapeForReviewAsync();

    public async Task<bool> PropertiesEditingForReviewAsync() =>
        (await PropertiesEditorForReviewAsync()).IsEditing;

    public async Task<bool> RemoveLabelChipForReviewAsync(string label) =>
        await (await PropertiesEditorForReviewAsync()).RemoveLabelChipForReviewAsync(label);

    public async Task<IReadOnlyList<string>> PropertiesTextsForReviewAsync() =>
        (await PropertiesEditorForReviewAsync()).TextsForReview();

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

    public async Task<IReadOnlyList<string>> DetailsSectionTitlesForReviewAsync()
    {
        await PropertiesEditorPresentForReviewAsync();
        return DetailsSheet.SectionTitles(DetailsHost.Content as Microsoft.UI.Xaml.UIElement);
    }

    public async Task<bool?> DetailsReadFromFileShownForReviewAsync()
    {
        await PropertiesEditorPresentForReviewAsync();
        return DetailsSheet.LineShown(DetailsHost.Content as Microsoft.UI.Xaml.UIElement, FoldersText.Get("Properties_ReadFromFile"));
    }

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

    public bool DetailsFolderSizePendingForReview() =>
        DetailsHost.Content is Microsoft.UI.Xaml.UIElement panel
        && FolderSizeCell.Exists(panel) && FolderSizeCell.TextIn(panel) is null;
}
