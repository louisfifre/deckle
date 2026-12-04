namespace PenpotMcp.Tools;

public static class Instructions
{
    public const string Base =
        "The person's interface designs, in their own Penpot. As soon as a conversation turns to an interface, look here before building anything; run the application only when its real use must be seen. One file holds one application. The application's design system is a file of its own, linked as a library; each of its components carries a note: the name of its control in the code, or « écart » with its reason. A file's pages run in sections, each opened by its title page: 🖼️ Couverture (cover and announcements), 📐 Références (references: the application as it stands), 🚧 Travail en cours (work in progress: one exploration page per Anytype task), 🗄️ Archives (archives, newest first). Draw on an exploration page, and put it in references once the person agrees. Nothing is ever deleted. This server is not validated by Louis yet: say so when a result looks wrong.";

    public static string For(bool drawThroughApi, bool exportThroughApi) =>
        Base
        + (drawThroughApi
            ? " A variant set is drawn as a board holding one child board per variant, on a reference page of the design system, then made with make_component and its variants."
              + " Fix a drawing in place with change_shapes, and start a variant of a screen from the screen with copy_board."
              + " A change to a component reaches the files that use it once the person opens them in Penpot and accepts the library update."
            : " Drawing, and copying a reference page into an exploration, go through Penpot's own MCP, with the file open in a browser tab.")
        + (exportThroughApi
            ? " To see a drawing as Penpot draws it, call show_boards: it returns the image of a board, or of every board of a page."
            : " Images of boards come from export_shape of Penpot's own MCP, with the file open in a browser tab.");
}
