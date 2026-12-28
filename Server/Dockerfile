# Build from the repository root:
# docker build -f Server/Dockerfile -t iran-life-online-server .

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Server/IRAN-LIFE-ONLINE.Server.csproj Server/
RUN dotnet restore Server/IRAN-LIFE-ONLINE.Server.csproj

COPY Server/ Server/
RUN dotnet publish Server/IRAN-LIFE-ONLINE.Server.csproj \
    --configuration Release \
    --output /app/publish \
    --no-restore \
    /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

COPY --from=build /app/publish .
RUN mkdir -p /app/data && chown app:app /app/data

ENV ASPNETCORE_URLS=http://+:8080
ENV GameServer__DataDirectory=/app/data
EXPOSE 8080

USER app
ENTRYPOINT ["dotnet", "IRAN-LIFE-ONLINE.Server.dll"]
