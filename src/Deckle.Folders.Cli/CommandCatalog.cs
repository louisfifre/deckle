namespace Deckle.Folders.Cli;

// Every command, in the order --help lists them.
internal static class CommandCatalog
{
    private static readonly CommandInput Path = new("path", "Input.Path");
    private static readonly CommandInput PathFile = new("path", "Input.PathFile");
    private static readonly CommandInput Property = new("property", "Input.Property");
    private static readonly CommandInput Label = new("label", "Input.Label");
    private static readonly CommandInput Folder = new("folder", "Input.Folder");
    private static readonly CommandInput Files = new("files", "Input.Files", Required: false);
    private static readonly CommandInput Confirm = new("confirm", "Input.Confirm", Required: false, IsFlag: true);

    public static IReadOnlyList<CommandSpec> All { get; } =
    [
        new("props", "get", "Command.PropsGet.Usage", "Command.PropsGet.Summary", [Path], PropsCommands.Get),
        new("props", "set-text", "Command.PropsSetText.Usage", "Command.PropsSetText.Summary",
            [Path, new("property", "Input.PropertyText"), new("value", "Input.Value")], PropsCommands.SetText),
        new("props", "add-label", "Command.PropsAddLabel.Usage", "Command.PropsAddLabel.Summary",
            [Path, Property, Label], PropsCommands.AddLabel),
        new("props", "remove-label", "Command.PropsRemoveLabel.Usage", "Command.PropsRemoveLabel.Summary",
            [Path, Property, Label], PropsCommands.RemoveLabel),
        new("props", "create", "Command.PropsCreate.Usage", "Command.PropsCreate.Summary",
            [new("name", "Input.Name")], PropsCommands.Create),
        new("labels", "list", "Command.LabelsList.Usage", "Command.LabelsList.Summary", [Property], LabelsCommands.List),
        new("mark", "set", "Command.MarkSet.Usage", "Command.MarkSet.Summary",
            [PathFile, new("mark", "Input.Mark")], MarkCommands.Set),
        new("mark", "list", "Command.MarkList.Usage", "Command.MarkList.Summary",
            [Folder], MarkCommands.List),
        new("describe", "", "Command.Describe.Usage", "Command.Describe.Summary",
            [new("path", "Input.PathPhoto", Required: false), new("folder", "Input.FolderPhotos", Required: false)], DescribeCommands.Run),
        new("rename", "plan", "Command.RenamePlan.Usage", "Command.RenamePlan.Summary", [Folder, Files], RenameCommands.Plan),
        new("rename", "apply", "Command.RenameApply.Usage", "Command.RenameApply.Summary", [Folder, Files, Confirm], RenameCommands.Apply),
        new("sort", "", "Command.Sort.Usage", "Command.Sort.Summary",
            [Folder, new("apply-marks", "Input.ApplyMarks", IsFlag: true), Confirm], SortCommands.Run),
    ];
}
