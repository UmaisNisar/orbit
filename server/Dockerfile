# ORBIT API — multi-stage build
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/Orbit.Core/Orbit.Core.csproj src/Orbit.Core/
COPY src/Orbit.Api/Orbit.Api.csproj src/Orbit.Api/
RUN dotnet restore src/Orbit.Api/Orbit.Api.csproj -r linux-x64 -p:PublishReadyToRun=true
COPY src/ src/
# ReadyToRun precompiles the app so the first requests after a cold start don't wait on the JIT.
RUN dotnet publish src/Orbit.Api/Orbit.Api.csproj -c Release -r linux-x64 --self-contained false \
      -p:PublishReadyToRun=true -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_gcServer=0 \
    DOTNET_TieredPGO=1
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "Orbit.Api.dll"]
