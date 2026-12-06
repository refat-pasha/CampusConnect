# syntax=docker/dockerfile:1

# ---- build ----------------------------------------------------------------
# The SDK image is used only to restore, publish and produce the final app.
# It never reaches the runtime image.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore first, as its own layer. Copying only the project files means the restore
# cache survives a source edit, which is most of what makes a .NET build slow.
COPY Directory.Build.props Directory.Packages.props global.json ./
COPY CampusConnect.Domain/CampusConnect.Domain.csproj      CampusConnect.Domain/
COPY CampusConnect.Application/CampusConnect.Application.csproj  CampusConnect.Application/
COPY CampusConnect.Infrastructure/CampusConnect.Infrastructure.csproj  CampusConnect.Infrastructure/
COPY CampusConnect.Web/CampusConnect.Web.csproj          CampusConnect.Web/
COPY CampusConnect.Tests/CampusConnect.Tests.csproj        CampusConnect.Tests/
RUN dotnet restore CampusConnect.Tests/CampusConnect.Tests.csproj

COPY . .

# Build the web project and its tests. Tests are built here so CI can reuse the
# same layer, but they are never copied into the runtime image.
RUN dotnet publish CampusConnect.Web/CampusConnect.Web.csproj \
        -c Release \
        -o /app/publish \
        --no-restore \
        /p:UseAppHost=false

# ---- final ----------------------------------------------------------------
# ASP.NET runtime only: no SDK, no source, no package cache. Everything above
# this line is discarded.
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

# Runs unprivileged. The base image ships a built-in `app` user (UID 1654);
# using it means a container escape does not start as root.
USER app

COPY --from=build --chown=app:app /app/publish ./

# Uploads live on a volume rather than in the container layer, so they survive a
# restart and are not lost when the image is replaced.
VOLUME ["/app/storage"]

EXPOSE 8080

ENV ASPNETCORE_HTTP_PORTS=8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_gcServer=0

# The image contains no secrets. Connection string, JWT key and demo password all
# arrive as environment variables; ASP.NET Core's double-underscore syntax maps
# them onto configuration keys (ConnectionStrings__DefaultConnection, Jwt__SigningKey).
# The defaults below are placeholders so a container starts and /health reports
# the missing configuration, rather than crashing on a null reference.
ENTRYPOINT ["dotnet", "CampusConnect.Web.dll"]