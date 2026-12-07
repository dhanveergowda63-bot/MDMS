using System.Net;

namespace Mdms.Messaging.Email;


internal sealed record EmailContent(string Subject, string TextBody, string HtmlBody);


/// The wording of every email. Values are HTML-encoded in the HTML version,
/// so a name like "&lt;script&gt;" shows as text instead of running.

internal static class EmailTemplates
{
    public static EmailContent Credentials(string name, string email, string password, string loginUrl)
    {
        string text =
            $"""
            Hello {name},

            An MDMS account has been created for you.

            Email: {email}
            Password: {password}

            Log in at {loginUrl}
            After you log in, change this password in Profile > Security.

            If you were not expecting this email, contact your administrator.
            """;

        string html =
            $"""
            <p>Hello {Encode(name)},</p>
            <p>An MDMS account has been created for you.</p>
            <p>Email: <strong>{Encode(email)}</strong><br>
            Password: <strong>{Encode(password)}</strong></p>
            <p><a href="{Encode(loginUrl)}">Log in to MDMS</a></p>
            <p>After you log in, change this password in Profile &gt; Security.</p>
            <p>If you were not expecting this email, contact your administrator.</p>
            """;

        return new EmailContent("Your MDMS account", text, html);
    }

    public static EmailContent PasswordReset(string name, string resetUrl, TimeSpan validFor)
    {
        int minutes = (int)validFor.TotalMinutes;

        string text =
            $"""
            Hello {name},

            We received a request to reset your MDMS password.
            Open this link to choose a new one:

            {resetUrl}

            The link is valid for {minutes} minutes and works once.
            If you did not ask for this, ignore this email. Your password stays the same.
            """;

        string html =
            $"""
            <p>Hello {Encode(name)},</p>
            <p>We received a request to reset your MDMS password.</p>
            <p><a href="{Encode(resetUrl)}">Choose a new password</a></p>
            <p>The link is valid for {minutes} minutes and works once.</p>
            <p>If you did not ask for this, ignore this email. Your password stays the same.</p>
            """;

        return new EmailContent("Reset your MDMS password", text, html);
    }

    public static EmailContent Notification(string name, string title, string message, string appUrl)
    {
        string text =
            $"""
            Hello {name},

            {message}

            Open MDMS to see the details: {appUrl}

            You get this email because email notifications are on in Profile > Notifications.
            """;

        string html =
            $"""
            <p>Hello {Encode(name)},</p>
            <p>{Encode(message)}</p>
            <p><a href="{Encode(appUrl)}">Open MDMS</a></p>
            <p>You get this email because email notifications are on in Profile &gt; Notifications.</p>
            """;

        return new EmailContent($"MDMS: {title}", text, html);
    }

    private static string Encode(string value) => WebUtility.HtmlEncode(value);
}