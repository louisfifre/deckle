namespace Deckle.Folders.Cli;

// labels list.
internal static class LabelsCommands
{
    public static object List(CommandContext context)
    {
        ItemPropertyStore store = context.Properties();
        ItemProperty property = PropertyLookup.FindLabels(store, context.Input("property"));
        return new
        {
            property = PropertyLookup.Describe(property),
            labels = store.LabelsOffered(property.Id).ToArray(),
        };
    }
}
