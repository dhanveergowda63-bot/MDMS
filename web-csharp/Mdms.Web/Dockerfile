# MDMS Web (ASP.NET Core MVC + Razor). Built from the repository root:
#   docker compose build web
# Talks to the API over HTTP only (ApiSettings__BaseUrl); never to PostgreSQL or RabbitMQ.

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Project files first, so package restore is cached until a .csproj changes.
COPY web-csharp/Mdms.Web/Mdms.Web.csproj web-csharp/Mdms.Web/
COPY backend/Mdms.Contracts/Mdms.Contracts.csproj backend/Mdms.Contracts/
RUN dotnet restore web-csharp/Mdms.Web/Mdms.Web.csproj

COPY web-csharp/Mdms.Web/ web-csharp/Mdms.Web/
COPY backend/Mdms.Contracts/ backend/Mdms.Contracts/
RUN dotnet publish web-csharp/Mdms.Web/Mdms.Web.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "Mdms.Web.dll"]
