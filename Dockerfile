FROM mcr.microsoft.com/dotnet/sdk:10.0.405 AS build
WORKDIR /src
COPY src/Siga.Api/Siga.Api.csproj src/Siga.Api/packages.lock.json src/Siga.Api/
COPY src/Siga.Web/Siga.Web.csproj src/Siga.Web/packages.lock.json src/Siga.Web/
COPY global.json ./
RUN dotnet restore src/Siga.Web/Siga.Web.csproj --locked-mode
COPY src/Siga.Api/ src/Siga.Api/
COPY src/Siga.Web/ src/Siga.Web/
RUN dotnet publish src/Siga.Api -c Release --no-restore -o /out/api && \
    dotnet publish src/Siga.Web -c Release --no-restore -o /out/web

FROM mcr.microsoft.com/dotnet/aspnet:10.0.16
WORKDIR /app
RUN apt-get update && apt-get install -y --no-install-recommends curl && rm -rf /var/lib/apt/lists/*
COPY --from=build /out/api/ /app/api/
COPY --from=build /out/web/ /app/web/
COPY scripts/start-render.sh /app/start-render.sh
ENV ASPNETCORE_ENVIRONMENT=Production Siga__Render=true DOTNET_gcServer=0
USER app
EXPOSE 10000
ENTRYPOINT ["bash", "/app/start-render.sh"]
