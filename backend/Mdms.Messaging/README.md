# Mdms.Messaging

Email for the MDMS API: the credentials email for new users and the password reset email. Sent over SMTP with MailKit.

## Wire it into the API

Reference the project from `Mdms.Api`:

```bash
dotnet add Mdms.Api reference Mdms.Messaging
```

`Program.cs`:

```csharp
using Mdms.Messaging;

builder.Services.AddMdmsMessaging(builder.Configuration);
```

## Configuration

`appsettings.json` (no secrets here):

```json
"Email": {
  "Host": "smtp.ethereal.email",
  "Port": 587,
  "UseSslOnConnect": false,
  "Username": "<your ethereal username>",
  "FromAddress": "no-reply@mdms.local",
  "FromName": "MDMS",
  "AppBaseUrl": "http://localhost:5173",
  "AppBaseUrls": { "csharp": "http://localhost:5210" }
}
```

The SMTP password goes in user-secrets locally (or `Email__Password` in `.env`, see `/.env.example`):

```bash
cd backend/Mdms.Api
dotnet user-secrets set "Email:Password" "<your ethereal password>"
```

The app refuses to start when the `Email` section is missing or invalid.

### Test mail account (Ethereal)

For development we use [Ethereal](https://ethereal.email), a fake SMTP service: emails are caught and never delivered to real people. Click **Create Ethereal Account**, copy the SMTP username and password into the settings above, and open **Messages** on the Ethereal site to read what was sent.

## What you get

| Service | Use it for |
|---|---|
| `IEmailSender.SendCredentialsAsync(email, name, password)` | Right after creating a zone admin or a customer |
| `IEmailSender.SendPasswordResetAsync(email, name, rawToken, validFor, app)` | Forgot password: sends the link `{base}/reset-password/{rawToken}`. `base` is `AppBaseUrls[app]`, or `AppBaseUrl` when `app` is missing or unknown. Clients send only the key (`ForgotPasswordRequest.App`, e.g. `"csharp"`), never a URL |
| `PasswordResetService` | Forgot password (`RequestResetAsync`), opening the reset page (`CheckLinkAsync`) and saving the new password (`ResetPasswordAsync`). Links last 30 minutes, work once, and only their SHA-256 hash is stored |

Rules:

- **The connection is always encrypted** (STARTTLS on 587, or TLS on 465 with `UseSslOnConnect: true`). Plain-text SMTP is never used, because emails contain passwords and reset links.
- **Never log** passwords, tokens or email bodies. The sender logs only the subject.
- **Store only the hash of a reset token.** The raw token exists only in the email.