namespace Mdms.Messaging.PasswordReset;

public enum ResetLinkStatus
{
    Valid,
    Expired,
    Used,
    Invalid,
}

public sealed record ResetPasswordResult(ResetLinkStatus LinkStatus, IReadOnlyList<string> PasswordErrors)
{
    public bool Succeeded => LinkStatus == ResetLinkStatus.Valid && PasswordErrors.Count == 0;

    public static ResetPasswordResult Success { get; } = new(ResetLinkStatus.Valid, []);

    public static ResetPasswordResult LinkProblem(ResetLinkStatus status) => new(status, []);

    public static ResetPasswordResult WeakPassword(IReadOnlyList<string> errors) => new(ResetLinkStatus.Valid, errors);
}
