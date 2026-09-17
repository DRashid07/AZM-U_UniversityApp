FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/Azmiu.Shared/Azmiu.Shared.csproj src/Azmiu.Shared/
COPY src/Azmiu.Web/Azmiu.Web.csproj src/Azmiu.Web/
RUN dotnet restore src/Azmiu.Web/Azmiu.Web.csproj
COPY src/Azmiu.Shared/ src/Azmiu.Shared/
COPY src/Azmiu.Web/ src/Azmiu.Web/
RUN dotnet publish src/Azmiu.Web/Azmiu.Web.csproj -c Release -o /app /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

# curl yalnız konteyner healthcheck-i üçündür (docker-compose.app.yml); Container Apps HTTP probe-u özü edir.
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*

ENV ASPNETCORE_HTTP_PORTS=8080 \
    DOTNET_EnableDiagnostics=0
COPY --from=build --chown=app:app /app .
RUN mkdir -p /app/keys && chown app:app /app/keys
USER app
EXPOSE 8080
ENTRYPOINT ["dotnet", "Azmiu.Web.dll"]
