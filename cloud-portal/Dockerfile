# Hipersign cloud portal: Hipersign staff create and look after Sign Pro Cloud customers here (signpro.hipersign.com).
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY CloudPortal.csproj .
RUN dotnet restore
COPY . .
RUN dotnet publish -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_URLS=http://0.0.0.0:8080 PORTAL_DATA=/data
# group 1654 = the "app" user's group in the .NET image; the host agent gives this group its socket
USER app
VOLUME /data
HEALTHCHECK --interval=30s --timeout=5s CMD bash -c 'exec 3<>/dev/tcp/127.0.0.1/8080' || exit 1
ENTRYPOINT ["dotnet", "HipersignCloudPortal.dll"]
