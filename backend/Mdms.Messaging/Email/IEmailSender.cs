namespace Mdms.Messaging.Email;

//Sends the emails MDMS needs. Other projects depend on this, not on MailKit

public interface IEmailSender
{
    // Tells a new user their login email and first password.
    // Called right after the account is created.

    Task SendCredentialsAsync(
        string toEmail,
        string toName,
        string password,
        CancellationToken cancellationToken = default);
    
    // Sends the link /reset-password/{rawToken}. Only the hash of the token is
    // stored in the database, the raw token exists only in this email.
    // app picks the frontend from Email:AppBaseUrls (null = the default AppBaseUrl).

     Task SendPasswordResetAsync(
        string toEmail,
        string toName,
        string rawToken,
        TimeSpan validFor,
        string? app = null,
        CancellationToken cancellationToken = default);


    // Sends a notification (bill, payment, alert) as an email.
    // Only called when the user has email notifications turned on.

    Task SendNotificationAsync(
        string toEmail,
        string toName,
        string title,
        string message,
        CancellationToken cancellationToken = default);

    Task SendNotificationAsync(
        string toEmail,
        string toName,
        string title,
        string message,
        string destinationPath,
        CancellationToken cancellationToken) =>
        SendNotificationAsync(toEmail, toName, title, message, cancellationToken);
}
