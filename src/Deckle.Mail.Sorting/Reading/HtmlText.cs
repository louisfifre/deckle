using System.Text;
using System.Text.RegularExpressions;
using MimeKit.Text;

namespace Deckle.Mail.Sorting.Reading;

/// <summary>
/// Turns the HTML of a mail into the text a person sees. Nothing a mail points to is
/// fetched: images and links are only dropped or read as written.
/// </summary>
internal static partial class HtmlText
{
    // Content a person never reads in the page itself.
    private static readonly HashSet<HtmlTagId> DroppedTags = [HtmlTagId.Head, HtmlTagId.Script, HtmlTagId.Style, HtmlTagId.Title];

    // These end the line, so two blocks never run into one word.
    private static readonly HashSet<HtmlTagId> LineBreakTags =
    [
        HtmlTagId.Br, HtmlTagId.P, HtmlTagId.Div, HtmlTagId.TR, HtmlTagId.LI,
        HtmlTagId.H1, HtmlTagId.H2, HtmlTagId.H3, HtmlTagId.H4, HtmlTagId.H5, HtmlTagId.H6,
        HtmlTagId.Table, HtmlTagId.BlockQuote,
    ];

    // Cells of a row stay on one line, apart.
    private static readonly HashSet<HtmlTagId> SpaceTags = [HtmlTagId.TD, HtmlTagId.TH];

    // Styles that hide text from a person while the model would still read it.
    private static readonly string[] HiddenStyles = ["display:none", "visibility:hidden", "font-size:0"];

    public static string Convert(string html)
    {
        var text = new StringBuilder();
        var skipping = new Stack<string>(); // names of the open elements whose content is dropped, innermost last
        var depth = 0; // how many elements of the same name are open inside the dropped one

        using var reader = new StringReader(html);
        // Decoding here turns &amp; and &eacute; into the characters a person reads.
        var tokenizer = new HtmlTokenizer(reader) { DecodeCharacterReferences = true };

        while (tokenizer.ReadNextToken(out var token))
        {
            if (token is HtmlTagToken tag)
            {
                if (skipping.Count > 0)
                {
                    // Count only the dropped element's own name, to know where it closes.
                    if (string.Equals(tag.Name, skipping.Peek(), StringComparison.OrdinalIgnoreCase) && !tag.IsEmptyElement)
                    {
                        depth += tag.IsEndTag ? -1 : 1;
                        if (depth == 0)
                        {
                            skipping.Pop();
                        }
                    }

                    continue;
                }

                if (!tag.IsEndTag && !tag.IsEmptyElement && !IsVoid(tag.Id) && (DroppedTags.Contains(tag.Id) || IsHidden(tag)))
                {
                    skipping.Push(tag.Name);
                    depth = 1;
                    continue;
                }

                if (LineBreakTags.Contains(tag.Id))
                {
                    text.Append('\n');
                }
                else if (SpaceTags.Contains(tag.Id))
                {
                    text.Append(' ');
                }
            }
            else if (token is HtmlDataToken data && skipping.Count == 0)
            {
                // Source line breaks and non-breaking spaces are only spaces; the tags above make the line breaks.
                text.Append(AnyWhitespace().Replace(data.Data, " "));
            }
        }

        return Tidy(text.ToString());
    }

    private static bool IsVoid(HtmlTagId id) =>
        id is HtmlTagId.Br or HtmlTagId.Image or HtmlTagId.Input or HtmlTagId.HR or HtmlTagId.Meta or HtmlTagId.Link;

    private static bool IsHidden(HtmlTagToken tag)
    {
        foreach (var attribute in tag.Attributes)
        {
            if (!string.Equals(attribute.Name, "style", StringComparison.OrdinalIgnoreCase) || attribute.Value is null)
            {
                continue;
            }

            // Spaces ignored: "display: none" hides as much as "display:none".
            var style = new string(attribute.Value.Where(c => !char.IsWhiteSpace(c)).ToArray());
            if (HiddenStyles.Any(hidden => style.Contains(hidden, StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }
        }

        return false;
    }

    private static string Tidy(string raw)
    {
        var text = SpaceRun().Replace(raw, " ");
        text = LineEdge().Replace(text, "\n");
        text = BlankLines().Replace(text, "\n\n");
        return text.Trim();
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex AnyWhitespace();

    [GeneratedRegex(" {2,}")]
    private static partial Regex SpaceRun();

    [GeneratedRegex(" *\n *")]
    private static partial Regex LineEdge();

    [GeneratedRegex(@"\n{3,}")]
    private static partial Regex BlankLines();
}
