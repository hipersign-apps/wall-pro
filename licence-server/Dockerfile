# Hipersign licence server. Build: docker build -t hipersign-licence .   (from this folder)
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY . .
RUN dotnet publish -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_URLS=http://+:8080 LICENCE_DATA=/data LICENCE_SIGNING_KEY=/keys/hipersign-online-private.pem
VOLUME ["/data"]
EXPOSE 8080
USER app
ENTRYPOINT ["dotnet", "HipersignLicenceServer.dll"]
