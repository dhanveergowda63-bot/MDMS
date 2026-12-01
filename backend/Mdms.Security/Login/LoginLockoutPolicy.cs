namespace Mdms.Security.Login;

/// <summary>The lockout fields of a user row (users.failed_logins, users.locked_until).</summary>
public readonly record struct LockoutState(int FailedLogins, DateTimeOffset? LockedUntil);

/// <summary>
/// Account lockout after repeated wrong passwords. Pure logic: the login endpoint loads the
/// state from the user row, calls these methods and saves the returned state.
/// </summary>
public sealed class LoginLockoutPolicy(TimeProvider time)
{
    public const int MaxFailedAttempts = 5;
    public static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    public bool IsLocked(LockoutState state) =>
        state.LockedUntil is { } until && until > time.GetUtcNow();

    /// <summary>Counts a wrong password; locks the account on the 5th one in a row.</summary>
    public LockoutState RegisterFailure(LockoutState state)
    {
        // A lock that has run out starts a fresh count.
        int previous = state.LockedUntil is { } until && until <= time.GetUtcNow() ? 0 : state.FailedLogins;
        int failed = previous + 1;

        return failed >= MaxFailedAttempts
            ? new LockoutState(0, time.GetUtcNow().Add(LockoutDuration))
            : new LockoutState(failed, null);
    }

    public static LockoutState RegisterSuccess() => new(0, null);
}
