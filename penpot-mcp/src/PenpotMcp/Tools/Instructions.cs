namespace PenpotMcp.Tools;

public static class Instructions
{
    public const string Base =
        "The person's interface designs, in their own Penpot. As soon as a conversation turns to an interface, look here before building anything; run the application only when its real use must be seen. One file holds one application. Its design system is a separate file linked as a library, where each component carries a note: the name of its control in the code, or « écart » with its reason. A file's pages run in sections: cover and announcements, references (the application as it stands), work in progress (one exploration page per Anytype task), archives (newest first). Work happens on an exploration; a reference changes only through put_in_reference, once the person agrees. Nothing is ever deleted. This server is not validated by Louis yet: say so when a result looks wrong.";

    public static string For(bool drawThroughApi, bool exportThroughApi) =>
        Base
        + (drawThroughApi ? "" : " Drawing goes through Penpot's own MCP, with the file open in a browser tab.")
        + (exportThroughApi ? "" : " Images of boards come from export_shape of Penpot's own MCP, with the file open in a browser tab.");
}
