namespace Mdms.Security.Passwords;

/// <summary>Hash, salt and iteration count as stored in users and password_history.</summary>
public sealed record PasswordHash(byte[] Hash, byte[] Salt, int Iterations);

public interface IPasswordHasher
{
    /// <summary>Hashes a new password with a fresh random salt.</summary>
    PasswordHash Hash(string password);

    /// <summary>Checks a password against a stored hash in constant time.</summary>
    bool Verify(string password, PasswordHash stored);

    /// <summary>
    /// Burns the same time as <see cref="Verify"/> when the user does not exist,
    /// so login response time does not reveal which emails are registered.
    /// </summary>
    void VerifyAgainstDummy(string password);

    /// <summary>True when the stored hash used fewer iterations than the current setting.</summary>
    bool NeedsRehash(PasswordHash stored);
}
