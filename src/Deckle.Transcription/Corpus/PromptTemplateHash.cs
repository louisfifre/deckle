using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Deckle.Llm.Rewrite;

namespace Deckle.Transcription;

internal static class PromptTemplateHash
{
    private const char Separator = '';

    public static string Of(RewriteProfile? profile)
    {
        if (profile is null) return "";

        var sb = new StringBuilder((profile.SystemPrompt?.Length ?? 0) + 128);
        sb.Append(profile.Model ?? "");                                                              sb.Append(Separator);
        sb.Append(profile.SystemPrompt ?? "");                                                       sb.Append(Separator);
        sb.Append(profile.Temperature?.ToString("R", CultureInfo.InvariantCulture) ?? "");           sb.Append(Separator);
        sb.Append(profile.NumCtxK?.ToString(CultureInfo.InvariantCulture) ?? "");                    sb.Append(Separator);
        sb.Append(profile.TopP?.ToString("R", CultureInfo.InvariantCulture) ?? "");                  sb.Append(Separator);
        sb.Append(profile.RepeatPenalty?.ToString("R", CultureInfo.InvariantCulture) ?? "");

        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString()));
        return Convert.ToHexString(hash, 0, 8).ToLowerInvariant();
    }
}
