# 15 Dec 2026: Hipersign Sign Pro Cloud — one customer's Sign Pro server, run by Hipersign.
# The same control server as Wall Pro, in its "signage-cloud" role: Sign Pro only; updates, engine, maintenance,
# branding and SNMP are Hipersign's. Build from the repository root:
#   docker build -f deploy/signpro-cloud/Dockerfile -t hipersign/signpro-cloud:<version> .
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY server/ server/
ARG VERSION=0.9.0
RUN dotnet publish server/WallPro.Server.csproj -c Release -o /out -p:UseAppHost=false -p:Version=$VERSION

FROM mcr.microsoft.com/dotnet/aspnet:8.0
# 30 Dec 2026: ffmpeg makes the lighter copies of videos for weak boxes (LightVideos) and shows RTSP cameras on screens.
# tzdata: the account's time zone comes from TZ (set per customer by new-customer.sh).
RUN apt-get update && apt-get install -y --no-install-recommends tzdata ffmpeg && rm -rf /var/lib/apt/lists/*
WORKDIR /app/server
COPY --from=build /out/ /app/server/
COPY console/ /app/console/
# The player apps the screens download (/app/sign-player.apk, /app/sign-player.exe), when put here before the build:
#   apps/android/HipersignSignPlayer.apk   apps/connect/HipersignSignPlayer-Setup.exe
COPY deploy/signpro-cloud/apps/android/ /app/android/
COPY deploy/signpro-cloud/apps/connect/ /app/connect/
ENV WALLPRO_ROLE=signage-cloud \
    WALLPRO_DATA=/data \
    ConsolePath=/app/console \
    HttpPort=8080 \
    HttpsPort=0 \
    TZ=Asia/Kolkata
VOLUME /data
EXPOSE 8080
HEALTHCHECK --interval=60s --timeout=5s --retries=3 CMD ["bash", "-c", "exec 3<>/dev/tcp/127.0.0.1/8080"]
ENTRYPOINT ["dotnet", "WallPro.Server.dll", "--Urls", "http://0.0.0.0:8080"]
