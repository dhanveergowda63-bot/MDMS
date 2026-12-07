using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace Mdms.Security.Tokens;

/// <summary>
/// Makes refresh tokens. The raw token goes to the client; only its SHA-256 hash is stored.
/// SHA-256 (not PBKDF2) is enough: the token is 256 random bits, there is nothing to guess.
/// </summary>
public static class RefreshTokens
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
