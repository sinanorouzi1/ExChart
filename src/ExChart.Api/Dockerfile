# syntax=docker/dockerfile:1

# ---- build -------------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
ENV DOTNET_CLI_TELEMETRY_OPTOUT=1 \
    DOTNET_NOLOGO=1
WORKDIR /src

# Restore first so source-only edits reuse the cached NuGet layer. Central package
# management and the shared build properties must be present for the restore.
COPY Directory.Build.props Directory.Packages.props ./
COPY src/ExChart.Domain/ExChart.Domain.csproj src/ExChart.Domain/
COPY src/ExChart.Analytics/ExChart.Analytics.csproj src/ExChart.Analytics/
COPY src/ExChart.Infrastructure/ExChart.Infrastructure.csproj src/ExChart.Infrastructure/
COPY src/ExChart.Api/ExChart.Api.csproj src/ExChart.Api/
RUN dotnet restore src/ExChart.Api/ExChart.Api.csproj

COPY src/ src/
RUN dotnet publish src/ExChart.Api/ExChart.Api.csproj \
      -c Release \
      -o /app/publish \
      --no-restore \
      /p:UseAppHost=false

# ---- runtime -----------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS final
WORKDIR /app

# curl is only used by the compose health check.
RUN apt-get update \
 && apt-get install -y --no-install-recommends curl \
 && rm -rf /var/lib/apt/lists/*

ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_NOLOGO=1
EXPOSE 8080

COPY --from=build --chown=$APP_UID /app/publish .
USER $APP_UID
ENTRYPOINT ["dotnet", "ExChart.Api.dll"]

# ---- migrations --------------------------------------------------------------
# One-shot target: applies the checked-in EF Core migration, then exits. Used by
# the compose `migrate` service; the API itself never migrates at startup.
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS migrate
ENV PATH="$PATH:/root/.dotnet/tools" \
    DOTNET_CLI_TELEMETRY_OPTOUT=1 \
    DOTNET_NOLOGO=1
WORKDIR /src
RUN dotnet tool install --global dotnet-ef --version 9.0.4
COPY . .
RUN dotnet restore src/ExChart.Infrastructure/ExChart.Infrastructure.csproj \
 && dotnet build src/ExChart.Infrastructure/ExChart.Infrastructure.csproj -c Debug --no-restore
ENTRYPOINT ["dotnet", "ef", "database", "update", "--project", "src/ExChart.Infrastructure", "--no-build"]
