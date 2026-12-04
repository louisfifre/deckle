using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using MimeKit;
using MimeKit.Utils;

namespace Deckle.Mail.Sorting.Reading;

/// <summary>
/// Reads one raw MIME message into the facts the core takes as given, plus the plain
/// text a model will read. Reads nothing else: no network, no image, no link.
/// </summary>
public static partial class MailReader
{
    // Below this many non-blank characters, a mail has no text a person could read.
    private const int MinimumReadableCharacters = 20;

    // Outlook's signature pictures are small; a bigger "image001.png" is a real photo.
    private const int SignatureImageLimitBytes = 100 * 1024;

    static MailReader()
    {
        // .NET knows only Unicode and Latin-1 on its own; windows-1252 and the other legacy
        // charsets of real mail (the euro sign is 0x80 there) need the code pages provider.
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    /// <summary>Reads a raw message, as an IMAP server returns it.</summary>
    public static ReadMail Read(Stream mime, string mailboxId)
    {
        ArgumentNullException.ThrowIfNull(mime);
        return Read(MimeMessage.Load(mime), mailboxId);
    }

    /// <summary>Reads an already parsed message.</summary>
    public static ReadMail Read(MimeMessage message, string mailboxId)
    {
        ArgumentNullException.ThrowIfNull(message);

        // Nothing inside an encrypted part is readable or inspected.
        var encrypted = IsEncrypted(message);
        var parts = encrypted ? [] : LeafParts(message.Body);

        var html = encrypted ? null : message.HtmlBody;
        // An invitation sent as a lone text/calendar part has no other body: its
        // event (summary, start, place) is the text a model must read.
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
            // The IMAP reader will pass the server's internal date instead; the Date header is what a raw file has.
            ReceivedAt: message.Date,
            // Subject is already decoded (RFC 2047) by MimeKit; a missing one is an empty sentence.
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
            // List-Unsubscribe is what a bulk sender must carry, whatever its content.
            BulkHeaders = message.Headers.Contains("List-Unsubscribe"),
            // Auto-Submitted: no means a person sent it; any other value is a machine's.
            AutoReply = message.Headers["Auto-Submitted"] is { } auto && !auto.Trim().Equals("no", StringComparison.OrdinalIgnoreCase),
            To = message.To.Mailboxes.Select(m => m.ToString()).ToList(),
            Cc = message.Cc.Mailboxes.Select(m => m.ToString()).ToList(),
        };
    }

    // The calendar part that stands for the body: one not sent as a file.
    private static string? CalendarBody(List<(MimeEntity Part, Multipart? Parent)> parts) =>
        parts.Select(leaf => leaf.Part).OfType<TextPart>()
            .FirstOrDefault(part => part.ContentType.IsMimeType("text", "calendar") && !IsSentAsFile(part))?.Text;

    private static bool IsSentAsFile(MimePart part) =>
        part.ContentDisposition?.Disposition == ContentDisposition.Attachment || !string.IsNullOrEmpty(part.FileName);

    // MimeKit strips the angle brackets of message ids; the core's ids keep them.
    private static string Bracket(string id) => $"<{id.Trim('<', '>')}>";

    private static string MessageId(MimeMessage message)
    {
        if (!string.IsNullOrWhiteSpace(message.MessageId))
        {
            return Bracket(message.MessageId);
        }

        // No Message-ID: the same raw headers must give the same id, so a mail read twice stays one mail.
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(message.Headers.ToString() ?? ""));
        return $"<{Convert.ToHexStringLower(hash)}@deckle.invalid>";
    }

    private static string DeliveredTo(MimeMessage message)
    {
        // The address it reached, even through an alias: Delivered-To, else X-Original-To, else the first recipient.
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
            // Some mailers encode the whole From, name and address, as one RFC 2047
            // word, which MimeKit takes for a bare local part. Decoded, the raw header
            // holds it; failing that, the envelope sender does. The core needs an
            // address: corrections are kept per sender.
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
            // Enveloped data is encrypted; a signed pkcs7-mime is only signed.
            || (body.ContentType.IsMimeType("application", "pkcs7-mime")
                && !(body.ContentType.Parameters["smime-type"] is "signed-data" or "certs-only")));

    // Every leaf of the MIME tree with its parent, like MimeMessage.BodyParts, which does not say the
    // parent. A multipart/encrypted is never opened: what is inside is not ours to inspect.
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
        // Only the topmost header counts: the receiving server adds it last, so
        // it sits first, while any header below it may have been written by the
        // sender itself. Which server's headers to trust (its authserv-id) is the
        // IMAP reader's to pin once the provider's headers are seen.
        var results = message.Headers.FirstOrDefault(h => h.Id == HeaderId.AuthenticationResults)?.Value;

        // No header at all means the server checked nothing: unknown is not a
        // failure, or every mail of a server that does not write it would be
        // marked unverified and could only be dropped.
        if (results is null)
        {
            return true;
        }

        // A DMARC verdict decides alone; without one, SPF or DKIM must have passed.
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

    // A real file, as opposed to the body, its pictures and the machinery of signatures.
    private static bool IsFile(MimeEntity part, Multipart? parent, HashSet<string> contentIds)
    {
        // The parts of a delivery report (its status, the returned mail or its
        // headers) are the report itself, written by a server, not a file someone sent.
        if (parent?.ContentType.IsMimeType("multipart", "report") == true)
        {
            return false;
        }

        // A forwarded mail attached whole is a file.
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

        // The body itself, in either form, is not a file unless explicitly sent as one.
        if (!attached && (type.IsMimeType("text", "plain") || type.IsMimeType("text", "html")))
        {
            return false;
        }

        // Signatures prove the mail; a calendar alternative only repeats the
        // invitation in the body, and a calendar part not sent as a file is the body.
        if (type.IsMimeType("application", "pkcs7-signature") || type.IsMimeType("application", "pgp-signature")
            || type.IsMimeType("application", "x-pkcs7-signature")
            || (type.IsMimeType("text", "calendar") && (parent?.ContentType.IsMimeType("multipart", "alternative") == true || !IsSentAsFile(mime))))
        {
            return false;
        }

        if (type.IsMimeType("image", "*"))
        {
            // Pictures of the body: referenced by the HTML, marked inline, or an Outlook signature icon.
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
