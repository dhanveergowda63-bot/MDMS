# Mdms.Security

Authentication and authorization for the MDMS API: password hashing, JWT access tokens, the current user, role policies and CORS.

## Wire it into the API

Reference the project from `Mdms.Api`:

```bash
dotnet add Mdms.Api reference Mdms.Security
```

`Program.cs`:

```csharp
using Mdms.Security;

builder.Services.AddMdmsSecurity(builder.Configuration);
// ...
var app = builder.Build();
app.UseRouting();
app.UseMdmsSecurity();   // CORS, authentication, authorization
app.MapControllers();
```

## Configuration

`appsettings.json` (no secrets here):

```json
"Jwt": {
  "Issuer": "mdms-api",
  "Audience": "mdms-clients",
  "AccessTokenMinutes": 60
},
"Cors": {
  "AllowedOrigins": [ "http://localhost:5173" ]
}
```

The signing key goes in user-secrets locally (or `Jwt__SigningKey` in `.env` for docker-compose, see `/.env.example`):

```bash
cd backend/Mdms.Api
dotnet user-secrets init
dotnet user-secrets set "Jwt:SigningKey" "<at least 32 random characters>"
```

The app refuses to start when `Jwt` or `Cors` is missing or invalid.

## What you get

| Service | Use it for |
|---|---|
| `IPasswordHasher` | `Hash` a new password; `Verify` at login; `VerifyAgainstDummy` when the email is unknown; `NeedsRehash` after a successful login |
| `IJwtTokenService` | `CreateAccessToken(userId, role, zoneId)` after a successful login |
| `ICurrentUser` | `UserId`, `Role`, `ZoneId` of the caller; `RequireZoneId()` for every zone-scoped query |
| `Policies.*` | `[Authorize(Policy = Policies.ZoneAdmin)]` and friends |
| `Roles.*` | role strings, same values as `users.role` |

Rules:

- **Every endpoint needs a token by default.** Mark public ones (login, forgot/reset password) with `[AllowAnonymous]`.
- **Zone scope comes from the token.** Use `currentUser.RequireZoneId()`, never a `zoneId` from the route, query or body.
- **Passwords:** PBKDF2-HMAC-SHA256, 600,000 iterations, 16-byte random salt, 32-byte hash, compared in constant time. Store `Hash`, `Salt` and `Iterations` in `users.password_hash`, `users.salt` and `users.kdf_iterations`.
- **Token claims:** `sub` (user id), `role`, `zoneId` (not set for enterprise), `jti`. Signed with HS256.
- `ICurrentUser` throws `UnauthorizedAccessException` when the claims are missing or invalid; the API's exception handler should map it to 401.
