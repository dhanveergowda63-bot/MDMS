using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace Mdms.Messaging.PasswordReset;

// Makes reset tokens. The raw token goes in the email link; only its SHA-256 hash is stored

internal static class ResetTokens
{
    private const int TokenBytes = 32;
    public static (string RawToken, byte[] Hash) Create()
    {
        byte[] bytes = RandomNumberGenerator.GetBytes(TokenBytes);
        string rawToken = Base64Url.EncodeToString(bytes);
        return (rawToken, Hash(rawToken));
    }

    public static byte[] Hash(string rawToken) => SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));

}