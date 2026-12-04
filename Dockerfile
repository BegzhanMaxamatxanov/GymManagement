FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore only what the API needs (the test project is not part of the image).
COPY src/GymManagement.Domain/GymManagement.Domain.csproj src/GymManagement.Domain/
COPY src/GymManagement.Application/GymManagement.Application.csproj src/GymManagement.Application/
COPY src/GymManagement.Persistence/GymManagement.Persistence.csproj src/GymManagement.Persistence/
COPY src/GymManagement.Api/GymManagement.Api.csproj src/GymManagement.Api/
RUN dotnet restore src/GymManagement.Api/GymManagement.Api.csproj

COPY src/ src/
RUN dotnet publish src/GymManagement.Api/GymManagement.Api.csproj -c Release -o /app/publish /p:UseAppHost=false

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

# curl is used by the container health check.
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*

COPY --from=build /app/publish .

# Uploads are the only path the unprivileged application user may write to.
RUN mkdir -p /app/wwwroot/uploads && chown $APP_UID /app/wwwroot/uploads
USER $APP_UID

ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080

HEALTHCHECK --interval=15s --timeout=5s --start-period=30s --retries=3 CMD curl -fsS http://127.0.0.1:8080/health || exit 1

ENTRYPOINT ["dotnet", "GymManagement.Api.dll"]
