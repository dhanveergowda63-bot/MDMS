# MDMS backend

ASP.NET Core Web API shared by both frontends (`web-react/` and `web-csharp/`). It is the only part that connects to PostgreSQL.

Planned layout:

```
backend/
  Mdms.sln
  Mdms.Api/         controllers, auth, role and zone policies, audit logging
  Mdms.Data/        EF Core DbContext, entities, migrations (used by Mdms.Api only)
  Mdms.Contracts/   request and response DTOs shared with web-csharp
```

Secrets (JWT key, database password, SMTP password) go in `dotnet user-secrets` or `.env`, never in git.
