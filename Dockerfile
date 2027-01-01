# Build stage
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy solution-level props for Central Package Management
COPY Directory.Build.props Directory.Packages.props ./

# Copy csproj files and restore
COPY src/AISupportBot.API/AISupportBot.API.csproj src/AISupportBot.API/
COPY src/AISupportBot.Application/AISupportBot.Application.csproj src/AISupportBot.Application/
COPY src/AISupportBot.Infrastructure/AISupportBot.Infrastructure.csproj src/AISupportBot.Infrastructure/
RUN dotnet restore src/AISupportBot.API/AISupportBot.API.csproj

# Copy source and publish
COPY src/ src/
RUN dotnet publish src/AISupportBot.API/AISupportBot.API.csproj \
    -c Release \
    -o /app/publish \
    --no-restore

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_ENVIRONMENT=Production

COPY --from=build /app/publish .
USER $APP_UID
ENTRYPOINT ["dotnet", "AISupportBot.API.dll"]
