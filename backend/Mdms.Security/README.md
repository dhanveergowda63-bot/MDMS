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

### Phase 1 preview: authentication off

Phase 1 has no real login (the frontends use a dev role switcher), so the API must answer without a token. In `appsettings.Development.json` only:

```json
"Security": {
  "RequireAuthentication": false
}
```

With the flag off:

- no fallback policy: endpoints without `[Authorize]` are public;
- no JWT bearer scheme and no `Jwt` validation, so no signing key is needed;
- `[Authorize(Policy = ...)]` endpoints still return 401 (nobody is signed in), so don't put them on Phase 1 endpoints;
- `ICurrentUser` throws (there is no user), so Phase 1 queries take the zone or customer from the route or query instead;
- a warning is logged at startup.

The app refuses to start with the flag off outside Development. Leave the flag out (default `true`) from Phase 2 on.

## What you get

| Service | Use it for |
|---|---|
| `IPasswordHasher` | `Hash` a new password; `Verify` at login; `VerifyAgainstDummy` when the email is unknown; `NeedsRehash` after a successful login |
| `IJwtTokenService` | `CreateAccessToken(userId, role, zoneId)` after a successful login |
| `ICurrentUser` | `UserId`, `Role`, `ZoneId` of the caller; `RequireZoneId()` for every zone-scoped query |
| `Policies.*` | `[Authorize(Policy = Policies.ZoneAdmin)]` and friends |
| `Roles.*` | role strings, same values as `users.role` |
| `PasswordPolicy.Validate(password, email)` | every place a password is set: create user, change, reset. Same rules as the React forms plus a common-password list |
| `LoginLockoutPolicy` | `IsLocked`, `RegisterFailure`, `RegisterSuccess` on `users.failed_logins` / `users.locked_until` (5 failures lock for 15 minutes) |
| `RateLimitPolicies.Auth` | `[EnableRateLimiting(RateLimitPolicies.Auth)]` on login, forgot and reset password (10 per minute per IP) |
| `CsvEscaper` | every CSV export: blocks formula injection and quotes cells |

`UseMdmsSecurity()` also adds security headers (`nosniff`, `X-Frame-Options: DENY`, a block-all CSP except on `/swagger`, `/scalar` and `/openapi`, `Cache-Control: no-store`), HSTS outside Development, and a 300 requests per minute per IP limit on every endpoint.

Rules:

- **Every endpoint needs a token by default** (unless the Phase 1 flag above is off). Mark public ones (login, forgot/reset password) with `[AllowAnonymous]`.
- **Zone scope comes from the token.** Use `currentUser.RequireZoneId()`, never a `zoneId` from the route, query or body.
- **Passwords:** PBKDF2-HMAC-SHA256, 600,000 iterations, 16-byte random salt, 32-byte hash, compared in constant time. Store `Hash`, `Salt` and `Iterations` in `users.password_hash`, `users.salt` and `users.kdf_iterations`.
- **Token claims:** `sub` (user id), `role`, `zoneId` (not set for enterprise), `jti`. Signed with HS256.
- `ICurrentUser` throws `UnauthorizedAccessException` when the claims are missing or invalid; the API's exception handler should map it to 401.
- **Login order:** rate limit, then find the user (unknown email: `VerifyAgainstDummy` and the same error), then `IsLocked` (locked: same error, no password check), then `Verify`, then `RegisterFailure` or `RegisterSuccess` and save.
- **Behind a reverse proxy** the rate limits see the proxy's IP; add `UseForwardedHeaders` before `UseMdmsSecurity` if the API is deployed behind one.
