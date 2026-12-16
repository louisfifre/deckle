using System.Text;
using System.Text.RegularExpressions;
using MimeKit.Text;

namespace Deckle.Mail.Sorting.Reading;

internal static partial class HtmlText
{
    private static readonly HashSet<HtmlTagId> DroppedTags = [HtmlTagId.Head, HtmlTagId.Script, HtmlTagId.Style, HtmlTagId.Title];

    private static readonly HashSet<HtmlTagId> LineBreakTags =
    [
        HtmlTagId.Br, HtmlTagId.P, HtmlTagId.Div, HtmlTagId.TR, HtmlTagId.LI,
        HtmlTagId.H1, HtmlTagId.H2, HtmlTagId.H3, HtmlTagId.H4, HtmlTagId.H5, HtmlTagId.H6,
        HtmlTagId.Table, HtmlTagId.BlockQuote,
    ];

    private static readonly HashSet<HtmlTagId> SpaceTags = [HtmlTagId.TD, HtmlTagId.TH];

    private static readonly string[] HiddenStyles = ["display:none", "visibility:hidden", "font-size:0"];

    public static string Convert(string html)
    {
        var text = new StringBuilder();
        var skipping = new Stack<string>();
        var depth = 0;

        using var reader = new StringReader(html);
        var tokenizer = new HtmlTokenizer(reader) { DecodeCharacterReferences = true };

        while (tokenizer.ReadNextToken(out var token))
        {
            if (token is HtmlTagToken tag)
            {
                if (skipping.Count > 0)
                {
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
