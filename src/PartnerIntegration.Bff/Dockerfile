# ---- Build stage ----
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /source

# Copy csproj files and restore first (better layer caching).
COPY PartnerIntegration.sln ./
COPY src/PartnerIntegration.Bff/PartnerIntegration.Bff.csproj src/PartnerIntegration.Bff/
COPY tests/PartnerIntegration.Bff.Tests/PartnerIntegration.Bff.Tests.csproj tests/PartnerIntegration.Bff.Tests/
RUN dotnet restore src/PartnerIntegration.Bff/PartnerIntegration.Bff.csproj

# Copy the rest and publish.
COPY . .
RUN dotnet publish src/PartnerIntegration.Bff/PartnerIntegration.Bff.csproj \
    -c Release -o /app --no-restore

# ---- Runtime stage ----
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
COPY --from=build /app ./

# Run as the non-root user provided by the base image.
USER $APP_UID

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

ENTRYPOINT ["dotnet", "PartnerIntegration.Bff.dll"]
