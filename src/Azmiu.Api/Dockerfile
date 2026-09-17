FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/Azmiu.Shared/Azmiu.Shared.csproj src/Azmiu.Shared/
COPY src/Azmiu.Api/Azmiu.Api.csproj src/Azmiu.Api/
RUN dotnet restore src/Azmiu.Api/Azmiu.Api.csproj
COPY src/Azmiu.Shared/ src/Azmiu.Shared/
COPY src/Azmiu.Api/ src/Azmiu.Api/
RUN dotnet publish src/Azmiu.Api/Azmiu.Api.csproj -c Release -o /app /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

# curl yalnız konteyner healthcheck-i üçündür (docker-compose.app.yml); Container Apps HTTP probe-u özü edir.
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*

ENV ASPNETCORE_HTTP_PORTS=8080 \
    DOTNET_EnableDiagnostics=0
COPY --from=build --chown=app:app /app .
# Docker-də Data Protection açarları bu qovluğa (volume) yazılır — DataProtection__FileSystemPath=/app/keys,
# bulud faylları isə /app/uploads-a — Storage__Local__Path. Volume boş qovluğun sahibliyini image-dən götürür:
# qovluqlar əvvəlcədən yaradılmasa, root-a yazılır və `app` istifadəçisi fayl yaza bilmir.
RUN mkdir -p /app/keys /app/uploads && chown app:app /app/keys /app/uploads
USER app
EXPOSE 8080
ENTRYPOINT ["dotnet", "Azmiu.Api.dll"]
