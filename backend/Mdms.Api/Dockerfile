# MDMS API (ASP.NET Core Web API). Built from the repository root:
#   docker compose build api
# On start it applies the migrations, seeds an empty database, reprices the seeded bills,
# then serves the API on port 8080.

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Project files first, so package restore is cached until a .csproj changes.
COPY backend/Mdms.Api/Mdms.Api.csproj backend/Mdms.Api/
COPY backend/Mdms.Contracts/Mdms.Contracts.csproj backend/Mdms.Contracts/
COPY backend/Mdms.Data/Mdms.Data.csproj backend/Mdms.Data/
COPY backend/Mdms.Messaging/Mdms.Messaging.csproj backend/Mdms.Messaging/
COPY backend/Mdms.Security/Mdms.Security.csproj backend/Mdms.Security/
RUN dotnet restore backend/Mdms.Api/Mdms.Api.csproj

COPY backend/Mdms.Api/ backend/Mdms.Api/
COPY backend/Mdms.Contracts/ backend/Mdms.Contracts/
COPY backend/Mdms.Data/ backend/Mdms.Data/
COPY backend/Mdms.Messaging/ backend/Mdms.Messaging/
COPY backend/Mdms.Security/ backend/Mdms.Security/
RUN dotnet publish backend/Mdms.Api/Mdms.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
# The PostgreSQL driver (Npgsql) looks for this Kerberos library at start-up; without it every
# run logs "libgssapi_krb5.so.2: cannot open shared object file". Not used otherwise.
RUN apt-get update \
    && apt-get install -y --no-install-recommends libgssapi-krb5-2 \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /app .
# The demo data the seed reads (Seed__DbJsonPath points here).
COPY web-react/db.json /app/seed/db.json

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
USER $APP_UID

# Migrate -> seed (only with Seed__DevPassword set; skipped when the database already has data)
# -> reprice seeded bills (only bills without a breakdown) -> run. A failing step stops the container.
ENTRYPOINT ["sh", "-c", "dotnet Mdms.Api.dll --migrate && if [ -n \"$Seed__DevPassword\" ]; then dotnet Mdms.Api.dll --seed; else echo 'Seed__DevPassword not set: seed skipped'; fi && dotnet Mdms.Api.dll --reprice-seeded-bills && exec dotnet Mdms.Api.dll"]
