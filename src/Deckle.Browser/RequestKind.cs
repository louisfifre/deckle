namespace Deckle.Browser;

public static class RequestKind
{
    public static string ToAdblockType(string? webResourceContextName) => webResourceContextName switch
    {
        "Document" => "document",
        "Script" => "script",
        "Image" => "image",
        "Stylesheet" => "stylesheet",
        "Font" => "font",
        "Media" => "media",
        "TextTrack" => "media",
        "XmlHttpRequest" => "xmlhttprequest",
        "Fetch" => "xmlhttprequest",
        "Websocket" => "websocket",
        "Ping" => "ping",
        _ => "other",
    };

    public static bool IsNeverBlocked(string? webResourceContextName) => webResourceContextName == "Document";
}
