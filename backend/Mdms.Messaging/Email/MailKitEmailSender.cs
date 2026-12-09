using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Mdms.Messaging.Email;

// Sends email over SMTP with MailKit, using the settings in <see cref="EmailOptions"/>.
public sealed class MailKitEmailSender(
    IOptions<EmailOptions> options,
    ILogger<MailKitEmailSender> logger) : IEmailSender
{
    private readonly EmailOptions _options = options.Value;

    public Task SendCredentialsAsync(
        string toEmail,
        string toName,
        string password,
        CancellationToken cancellationToken = default)
    {
        EmailContent content = EmailTemplates.Credentials(toName, toEmail, password, AppUrl("/login"));
        return SendAsync(toEmail, toName, content, cancellationToken);
    }

    public Task SendPasswordResetAsync(
        string toEmail,
        string toName,
        string rawToken,
        TimeSpan validFor,
        string? app = null,
        CancellationToken cancellationToken = default)
    {
        string resetUrl = AppUrl($"/reset-password/{Uri.EscapeDataString(rawToken)}", app);
        EmailContent content = EmailTemplates.PasswordReset(toName, resetUrl, validFor);
        return SendAsync(toEmail, toName, content, cancellationToken);
    }

    public Task SendNotificationAsync(
        string toEmail,
        string toName,
        string title,
        string message,
        CancellationToken cancellationToken = default) =>
        SendNotificationAsync(toEmail, toName, title, message, "/", cancellationToken);

    public Task SendNotificationAsync(
        string toEmail,
        string toName,
        string title,
        string message,
        string destinationPath,
        CancellationToken cancellationToken)
    {
        EmailContent content = EmailTemplates.Notification(toName, title, message, AppUrl(destinationPath));
        return SendAsync(toEmail, toName, content, cancellationToken);
    }


    private string AppUrl(string path, string? app = null) => _options.BaseUrlFor(app).TrimEnd('/') + path;

    private async Task SendAsync(
        string toEmail,
        string toName,
        EmailContent content,
        CancellationToken cancellationToken)
    {
        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(_options.FromName, _options.FromAddress));
        message.To.Add(new MailboxAddress(toName, toEmail));
        message.Subject = content.Subject;
        message.Body = new BodyBuilder
        {
            TextBody = content.TextBody,
            HtmlBody = content.HtmlBody,
        }.ToMessageBody();

        // Always encrypted: STARTTLS fails instead of falling back to plain text.
        SecureSocketOptions security = _options.UseSslOnConnect
            ? SecureSocketOptions.SslOnConnect
            : SecureSocketOptions.StartTls;

        using var client = new SmtpClient();
        await client.ConnectAsync(_options.Host, _options.Port, security, cancellationToken);
        await client.AuthenticateAsync(_options.Username, _options.Password, cancellationToken);
        await client.SendAsync(new SendRequest(message), cancellationToken);
        await client.DisconnectAsync(true, cancellationToken);

        // Never log the password, the token or the body: they are secrets.
        logger.LogInformation("Sent \"{Subject}\" email", content.Subject);
    }
}
