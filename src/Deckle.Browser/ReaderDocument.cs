using System.Net;

namespace Deckle.Browser;

public static class ReaderDocument
{
    public const string Marker = "data-deckle-reader";

    public const string Css = """
        :root { color-scheme: light dark; }
        html { background: Canvas; color: CanvasText; }
        body { margin: 0; padding: 48px 24px 96px; font-family: "Segoe UI Variable Text", "Segoe UI", system-ui, sans-serif; font-size: 1.125rem; line-height: 1.6; overflow-wrap: break-word; }
        main { max-width: 70ch; margin: 0 auto; }
        h1 { font-family: "Segoe UI Variable Display", "Segoe UI", system-ui, sans-serif; font-size: 2rem; line-height: 1.25; margin: 0 0 8px; }
        h2, h3, h4 { line-height: 1.3; margin: 1.6em 0 0.5em; }
        .byline { margin: 0 0 32px; opacity: 0.7; font-size: 0.95rem; }
        p, ul, ol, blockquote, figure, pre { margin: 0 0 1em; }
        img, video, svg { max-width: 100%; height: auto; }
        figure { margin-left: 0; margin-right: 0; }
        blockquote { margin-left: 0; padding-left: 1em; border-left: 3px solid color-mix(in srgb, CanvasText 30%, transparent); }
        pre { overflow-x: auto; padding: 12px; background: color-mix(in srgb, CanvasText 8%, transparent); }
        a { color: LinkText; }
        a:visited { color: VisitedText; }
        @media (forced-colors: active) {
          html { background: Canvas; color: CanvasText; }
          pre { background: Canvas; border: 1px solid CanvasText; }
          blockquote { border-left-color: CanvasText; }
        }
        """;

    public static string Build(string title, string? byline, string contentHtml)
    {
        string name = WebUtility.HtmlEncode(title);
        string by = string.IsNullOrWhiteSpace(byline) ? "" : $"<p class=\"byline\">{WebUtility.HtmlEncode(byline.Trim())}</p>";
        return $"<!doctype html><html {Marker}=\"\"><head><meta charset=\"utf-8\">"
            + "<meta http-equiv=\"Content-Security-Policy\" content=\"default-src 'none'; img-src * data:; media-src *; style-src 'unsafe-inline'\">"
            + $"<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\"><title>{name}</title><style>{Css}</style></head>"
            + $"<body><main><h1>{name}</h1>{by}<article>{contentHtml}</article></main></body></html>";
    }
}
