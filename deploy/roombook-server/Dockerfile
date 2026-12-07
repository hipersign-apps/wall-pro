# 1.9 Hipersign RoomBook server: the Wall Pro control server in its booking-only role, for Linux.
# On-premise (the customer's own server) or one container per customer in Hipersign's cloud.
# Build from the repository root:  docker build -f deploy/roombook-server/Dockerfile -t hipersign/roombook .
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY server/ server/
RUN dotnet publish server/WallPro.Server.csproj -c Release -o /out -p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app/server
COPY --from=build /out/ /app/server/
COPY console/ /app/console/
# The RoomBook Panel app (served to door panels at /app/roombook-panel.apk), when built beside it:
COPY deploy/roombook-server/android/ /app/android/
ENV WALLPRO_ROLE=booking \
    WALLPRO_DATA=/data \
    ConsolePath=/app/console \
    HttpPort=8080
VOLUME /data
EXPOSE 8080
# Data (settings, rooms, panels, bookings, licence) lives in /data: keep it on a volume and back it up.
ENTRYPOINT ["dotnet", "WallPro.Server.dll", "--Urls", "http://0.0.0.0:8080"]
