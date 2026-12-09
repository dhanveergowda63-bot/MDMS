# MDMS Worker (.NET Worker Service). Built from the repository root:
#   docker compose build worker
# Consumes meter command messages from RabbitMQ, runs the simulated handler and saves the
# result in PostgreSQL. It serves no HTTP port.

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Project files first, so package restore is cached until a .csproj changes.
COPY backend/Mdms.Worker/Mdms.Worker.csproj backend/Mdms.Worker/
COPY backend/Mdms.Contracts/Mdms.Contracts.csproj backend/Mdms.Contracts/
COPY backend/Mdms.Data/Mdms.Data.csproj backend/Mdms.Data/
COPY backend/Mdms.Messaging/Mdms.Messaging.csproj backend/Mdms.Messaging/
COPY backend/Mdms.Security/Mdms.Security.csproj backend/Mdms.Security/
RUN dotnet restore backend/Mdms.Worker/Mdms.Worker.csproj

COPY backend/Mdms.Worker/ backend/Mdms.Worker/
COPY backend/Mdms.Contracts/ backend/Mdms.Contracts/
COPY backend/Mdms.Data/ backend/Mdms.Data/
COPY backend/Mdms.Messaging/ backend/Mdms.Messaging/
COPY backend/Mdms.Security/ backend/Mdms.Security/
RUN dotnet publish backend/Mdms.Worker/Mdms.Worker.csproj -c Release -o /app --no-restore

# aspnet, not runtime: the Worker uses the Microsoft.AspNetCore.App shared framework.
FROM mcr.microsoft.com/dotnet/aspnet:10.0
# The PostgreSQL driver (Npgsql) looks for this Kerberos library at start-up.
RUN apt-get update \
    && apt-get install -y --no-install-recommends libgssapi-krb5-2 \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
ENTRYPOINT ["dotnet", "Mdms.Worker.dll"]
