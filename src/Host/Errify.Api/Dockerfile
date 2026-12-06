FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY Directory.Build.props .editorconfig ./
COPY src/ src/

ENV DOTNET_SYSTEM_NET_DISABLEIPV6=1

RUN dotnet restore src/Host/Errify.Api/Errify.Api.csproj
RUN dotnet publish src/Host/Errify.Api/Errify.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
EXPOSE 8080
ENV ASPNETCORE_HTTP_PORTS=8080
ENV DOTNET_SYSTEM_NET_DISABLEIPV6=1

COPY --from=build /app/publish .
RUN mkdir -p /var/errify/dictation-audio && chown -R "$APP_UID:$APP_UID" /var/errify/dictation-audio
USER $APP_UID
ENTRYPOINT ["dotnet", "Errify.Api.dll"]
