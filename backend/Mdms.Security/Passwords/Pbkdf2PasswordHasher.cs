using System.Security.Cryptography;

namespace Mdms.Security.Passwords;

/// <summary>PBKDF2-HMAC-SHA256 with a per-user random salt (OWASP 2023 iteration count).</summary>
public sealed class Pbkdf2PasswordHasher : IPasswordHasher
{
    public const int DefaultIterations = 600_000;
    public const int SaltSize = 16;
    public const int HashSize = 32;

    // Bounds the work an attacker can force per request with a huge password.
    public const int MaxPasswordLength = 256;

    private static readonly HashAlgorithmName Algorithm = HashAlgorithmName.SHA256;

    private readonly int _iterations;
    private readonly Lazy<PasswordHash> _dummy;

    public Pbkdf2PasswordHasher() : this(DefaultIterations)
    {
    }

    public Pbkdf2PasswordHasher(int iterations)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(iterations, 10_000);
        _iterations = iterations;
        _dummy = new Lazy<PasswordHash>(() => Hash("dummy-password-for-timing"));
    }

    public PasswordHash Hash(string password)
    {
        ValidateInput(password);
        byte[] salt = RandomNumberGenerator.GetBytes(SaltSize);
        byte[] hash = Derive(password, salt, _iterations);
        return new PasswordHash(hash, salt, _iterations);
    }

    public bool Verify(string password, PasswordHash stored)
    {
        ArgumentNullException.ThrowIfNull(stored);
        if (string.IsNullOrEmpty(password) || password.Length > MaxPasswordLength)
        {
            return false;
        }
        if (stored.Hash.Length != HashSize || stored.Salt.Length == 0 || stored.Iterations <= 0)
        {
            return false;
        }

        byte[] candidate = Derive(password, stored.Salt, stored.Iterations);
        return CryptographicOperations.FixedTimeEquals(candidate, stored.Hash);
    }

    public void VerifyAgainstDummy(string password)
    {
        string input = string.IsNullOrEmpty(password) || password.Length > MaxPasswordLength
            ? "x"
            : password;
        _ = Verify(input, _dummy.Value);
    }

    public bool NeedsRehash(PasswordHash stored)
    {
        ArgumentNullException.ThrowIfNull(stored);
        return stored.Iterations < _iterations;
    }

    private static byte[] Derive(string password, byte[] salt, int iterations) =>
        Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, Algorithm, HashSize);

    private static void ValidateInput(string password)
    {
        ArgumentException.ThrowIfNullOrEmpty(password);
        if (password.Length > MaxPasswordLength)
        {
            throw new ArgumentException(
                $"Password must be at most {MaxPasswordLength} characters.", nameof(password));
        }
    }
}
