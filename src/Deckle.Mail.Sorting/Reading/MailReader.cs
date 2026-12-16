using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using MimeKit;
using MimeKit.Utils;

namespace Deckle.Mail.Sorting.Reading;

public static partial class MailReader
{
    private const int MinimumReadableCharacters = 20;

    private const int SignatureImageLimitBytes = 100 * 1024;

    static MailReader()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    public static ReadMail Read(Stream mime, string mailboxId)
    {
        ArgumentNullException.ThrowIfNull(mime);
        return Read(MimeMessage.Load(mime), mailboxId);
    }

    public static ReadMail Read(MimeMessage message, string mailboxId)
    {
        ArgumentNullException.ThrowIfNull(message);

        var encrypted = IsEncrypted(message);
        var parts = encrypted ? [] : LeafParts(message.Body);

        var html = encrypted ? null : message.HtmlBody;
        var text = encrypted ? "" : message.TextBody ?? (html is null ? CalendarBody(parts) ?? "" : HtmlText.Convert(html));

        var unreadable = encrypted ? UnreadableReason.Encrypted
            : CountNonBlank(text) < MinimumReadableCharacters && parts.Any(leaf => leaf.Part.ContentType.IsMimeType("image", "*"))
                ? UnreadableReason.ImagesOnly
                : (UnreadableReason?)null;

        var contentIds = html is null ? [] : CidReferences(html);

        var envelope = new Mail(
            Id: MessageId(message),
            MailboxId: mailboxId,
            DeliveredTo: DeliveredTo(message),
            From: Sender(message),
            ReceivedAt: message.Date,
            // MimeKit already decodes the subject (RFC 2047); a missing subject is an empty sentence.
            SubjectLine: message.Subject ?? "")
        {
            InReplyTo = message.InReplyTo is { Length: > 0 } reply ? Bracket(reply) : null,
            References = message.References.Select(Bracket).ToList(),
            HasAttachment = parts.Any(leaf => IsFile(leaf.Part, leaf.Parent, contentIds)),
            SenderVerified = IsSenderVerified(message),
        };

        return new ReadMail(envelope, text)
        {
            Unreadable = unreadable,
            BulkHeaders = message.Headers.Contains("List-Unsubscribe"),
            AutoReply = message.Headers["Auto-Submitted"] is { } auto && !auto.Trim().Equals("no", StringComparison.OrdinalIgnoreCase),
            To = message.To.Mailboxes.Select(m => m.ToString()).ToList(),
            Cc = message.Cc.Mailboxes.Select(m => m.ToString()).ToList(),
        };
    }

    private static string? CalendarBody(List<(MimeEntity Part, Multipart? Parent)> parts) =>
        parts.Select(leaf => leaf.Part).OfType<TextPart>()
            .FirstOrDefault(part => part.ContentType.IsMimeType("text", "calendar") && !IsSentAsFile(part))?.Text;

    private static bool IsSentAsFile(MimePart part) =>
        part.ContentDisposition?.Disposition == ContentDisposition.Attachment || !string.IsNullOrEmpty(part.FileName);

    private static string Bracket(string id) => $"<{id.Trim('<', '>')}>";

    private static string MessageId(MimeMessage message)
    {
        if (!string.IsNullOrWhiteSpace(message.MessageId))
        {
            return Bracket(message.MessageId);
        }

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(message.Headers.ToString() ?? ""));
        return $"<{Convert.ToHexStringLower(hash)}@deckle.invalid>";
    }

    private static string DeliveredTo(MimeMessage message)
    {
        var header = message.Headers["Delivered-To"] ?? message.Headers["X-Original-To"];
        var address = !string.IsNullOrWhiteSpace(header)
            ? (MailboxAddress.TryParse(header.Trim(), out var parsed) ? parsed.Address : header.Trim().Trim('<', '>'))
            : message.To.Mailboxes.FirstOrDefault()?.Address ?? "";
        return address.ToLowerInvariant();
    }

    private static MailSender Sender(MimeMessage message)
    {
        var from = message.From.Mailboxes.FirstOrDefault();
        if (from?.Address is not { } address || !address.Contains('@'))
        {
            // Some mailers encode the whole From as one RFC 2047 word, which MimeKit takes for a bare local part.
            foreach (var header in new[] { "From", "Return-Path" })
            {
                if (message.Headers[header] is { } raw
                    && Regex.Match(Rfc2047.DecodeText(Encoding.UTF8.GetBytes(raw)), @"^\s*(.*?)\s*<?([^<>\s@""]+@[^<>\s""]+?)>?\s*$") is { Success: true } parts)
                {
                    var name = parts.Groups[1].Value.Trim().Trim('"');
                    return new MailSender(parts.Groups[2].Value, name.Length == 0 ? null : name);
                }
            }

            return new MailSender("unknown@deckle.invalid", from?.Name);
        }

        return new MailSender(from.Address, string.IsNullOrWhiteSpace(from.Name) ? null : from.Name);
    }

    private static bool IsEncrypted(MimeMessage message) =>
        message.Body is { } body
        && (body.ContentType.IsMimeType("multipart", "encrypted")
            || (body.ContentType.IsMimeType("application", "pkcs7-mime")
                && !(body.ContentType.Parameters["smime-type"] is "signed-data" or "certs-only")));

    private static List<(MimeEntity Part, Multipart? Parent)> LeafParts(MimeEntity? entity, Multipart? parent = null)
    {
        var leaves = new List<(MimeEntity, Multipart?)>();
        switch (entity)
        {
            case null:
                break;
            case Multipart encrypted when encrypted.ContentType.IsMimeType("multipart", "encrypted"):
                break;
            case Multipart multipart:
                foreach (var child in multipart)
                {
                    leaves.AddRange(LeafParts(child, multipart));
                }

                break;
            default:
                leaves.Add((entity, parent));
                break;
        }

        return leaves;
    }

    private static bool IsSenderVerified(MimeMessage message)
    {
        var results = message.Headers.FirstOrDefault(h => h.Id == HeaderId.AuthenticationResults)?.Value;

        if (results is null)
        {
            return true;
        }

        var dmarc = Verdict("dmarc").Match(results);
        if (dmarc.Success)
        {
            return !dmarc.Groups[1].Value.Equals("fail", StringComparison.OrdinalIgnoreCase);
        }

        return Verdict("spf").Match(results) is { Success: true } spf && spf.Groups[1].Value.Equals("pass", StringComparison.OrdinalIgnoreCase)
            || Verdict("dkim").Match(results) is { Success: true } dkim && dkim.Groups[1].Value.Equals("pass", StringComparison.OrdinalIgnoreCase);
    }

    private static Regex Verdict(string method) => new($@"\b{method}\s*=\s*(\w+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static HashSet<string> CidReferences(string html) =>
        CidValue().Matches(html).Select(m => Uri.UnescapeDataString(m.Groups[1].Value)).ToHashSet(StringComparer.OrdinalIgnoreCase);

    [GeneratedRegex(@"cid:([^""'\s>)]+)", RegexOptions.IgnoreCase)]
    private static partial Regex CidValue();

    private static bool IsFile(MimeEntity part, Multipart? parent, HashSet<string> contentIds)
    {
        if (parent?.ContentType.IsMimeType("multipart", "report") == true)
        {
            return false;
        }

        if (part is MessagePart)
        {
            return part.ContentType.IsMimeType("message", "rfc822");
        }

        if (part is not MimePart mime)
        {
            return false;
        }

        var type = mime.ContentType;
        var attached = mime.ContentDisposition?.Disposition == ContentDisposition.Attachment;

        if (!attached && (type.IsMimeType("text", "plain") || type.IsMimeType("text", "html")))
        {
            return false;
        }

        if (type.IsMimeType("application", "pkcs7-signature") || type.IsMimeType("application", "pgp-signature")
            || type.IsMimeType("application", "x-pkcs7-signature")
            || (type.IsMimeType("text", "calendar") && (parent?.ContentType.IsMimeType("multipart", "alternative") == true || !IsSentAsFile(mime))))
        {
            return false;
        }

        if (type.IsMimeType("image", "*"))
        {
            if (!string.IsNullOrEmpty(mime.ContentId) && contentIds.Contains(mime.ContentId))
            {
                return false;
            }

            if (mime.ContentDisposition?.Disposition == ContentDisposition.Inline)
            {
                return false;
            }

            if (OutlookImageName().IsMatch(mime.FileName ?? "") && SizeOf(mime) < SignatureImageLimitBytes)
            {
                return false;
            }
        }

        return true;
    }

    [GeneratedRegex(@"^image\d+\.\w+$", RegexOptions.IgnoreCase)]
    private static partial Regex OutlookImageName();

    private static long SizeOf(MimePart part)
    {
        if (part.Content is null)
        {
            return 0;
        }

        using var sink = new CountingStream();
        part.Content.DecodeTo(sink);
        return sink.Length;
    }

    private static int CountNonBlank(string text) => text.Count(c => !char.IsWhiteSpace(c));

    private sealed class CountingStream : Stream
    {
        private long _length;

        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => _length;
        public override long Position { get => _length; set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => _length += count;
    }
}
