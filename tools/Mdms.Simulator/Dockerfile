# MDMS smart meter simulator (.NET console app). Built from the repository root:
#   docker compose --profile simulator build simulator
# Sends cumulative readings for the active meters to the API's ingestion endpoint
# (README: "Smart meter simulator"). Optional: compose starts it only with the "simulator" profile.

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Project files first, so package restore is cached until a .csproj changes.
COPY tools/Mdms.Simulator/Mdms.Simulator.csproj tools/Mdms.Simulator/
COPY backend/Mdms.Contracts/Mdms.Contracts.csproj backend/Mdms.Contracts/
RUN dotnet restore tools/Mdms.Simulator/Mdms.Simulator.csproj

COPY tools/Mdms.Simulator/ tools/Mdms.Simulator/
COPY backend/Mdms.Contracts/ backend/Mdms.Contracts/
RUN dotnet publish tools/Mdms.Simulator/Mdms.Simulator.csproj -c Release -o /app --no-restore

# runtime, not aspnet: a plain console app without ASP.NET Core.
FROM mcr.microsoft.com/dotnet/runtime:10.0
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
ENTRYPOINT ["dotnet", "Mdms.Simulator.dll"]
