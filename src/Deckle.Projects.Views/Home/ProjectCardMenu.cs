using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Deckle.Projects.Views;

internal interface IProjectCardCommands
{
    void Move(string projectId, string? categoryId);

    void MoveToNewCategory(string projectId);

    void Rename(string projectId);

    void Remove(string projectId);
}

internal static class ProjectCardMenu
{
    public static MenuFlyout Build(ProjectsContext context, ProjectEntry project, IProjectCardCommands commands)
    {
        string id = project.Id;
        var menu = new MenuFlyout();

        bool folderMissing = context.Workspace.Readings.Get(id)?.Folder == FolderState.Missing;

        MenuFlyoutItem explorer = Item(ProjectsText.Get("Menu_OpenInExplorer"), ProjectsGlyphs.FolderOpen, () => context.Workspace.Opener.OpenInExplorer(project.Path));
        MenuFlyoutItem terminal = Item(ProjectsText.Get("Menu_OpenInTerminal"), ProjectsGlyphs.Keyboard, () => context.Workspace.Opener.OpenInTerminal(project.Path));
        if (folderMissing)
        {
            foreach (MenuFlyoutItem link in new[] { explorer, terminal })
            {
                link.IsEnabled = false;
                Describe(link, ProjectsText.Get("Project_Missing"));
            }
        }
        menu.Items.Add(explorer);
        menu.Items.Add(terminal);
        menu.Items.Add(new MenuFlyoutSeparator());

        var moveTo = new MenuFlyoutSubItem { Text = ProjectsText.Get("Menu_MoveTo"), Icon = new FontIcon { Glyph = ProjectsGlyphs.MoveToFolder } };
        foreach (ProjectCategory category in context.Store.Categories)
        {
            if (category.Id == project.CategoryId) continue;
            string categoryId = category.Id;
            moveTo.Items.Add(Item(category.Name, null, () => commands.Move(id, categoryId)));
        }
        if (moveTo.Items.Count > 0) moveTo.Items.Add(new MenuFlyoutSeparator());
        moveTo.Items.Add(Item(ProjectsText.Get("Menu_MoveToNewCategory"), null, () => commands.MoveToNewCategory(id)));
        if (project.CategoryId is not null)
            moveTo.Items.Add(Item(ProjectsText.Get("Menu_MoveToWithoutCategory"), null, () => commands.Move(id, null)));
        menu.Items.Add(moveTo);
        menu.Items.Add(new MenuFlyoutSeparator());

        menu.Items.Add(Item(ProjectsText.Get("Menu_Rename"), ProjectsGlyphs.Edit, () => commands.Rename(id)));

        MenuFlyoutItem remove = Item(ProjectsText.Get("Menu_Remove"), ProjectsGlyphs.Remove, () => commands.Remove(id));
        bool busy = context.Workspace.Board.ActiveRun(id) is not null;
        remove.IsEnabled = !busy;
        string hint = ProjectsText.Get("Menu_RemoveHint");
        Describe(remove, busy ? ProjectsText.Get("Menu_RemoveBusy") + " " + hint : hint);
        menu.Items.Add(remove);
        return menu;
    }

    private static void Describe(MenuFlyoutItem item, string text)
    {
        ToolTipService.SetToolTip(item, text);
        AutomationProperties.SetHelpText(item, text);
    }

    private static MenuFlyoutItem Item(string text, string? glyph, Action invoke)
    {
        var item = new MenuFlyoutItem { Text = text };
        if (glyph is not null) item.Icon = new FontIcon { Glyph = glyph };
        item.Click += (_, _) => invoke();
        return item;
    }
}
