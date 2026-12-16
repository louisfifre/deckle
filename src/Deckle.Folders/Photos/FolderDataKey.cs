using System.Security.Cryptography;
using System.Text;

namespace Deckle.Folders;

internal static class FolderDataKey
{
    public static string Of(string normalizedFolder) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalizedFolder.ToLowerInvariant())))[..16].ToLowerInvariant();
}
