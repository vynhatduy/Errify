FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY Directory.Build.props .editorconfig ./
COPY src/Host/Errify.Web/ src/Host/Errify.Web/

ENV DOTNET_SYSTEM_NET_DISABLEIPV6=1

RUN dotnet restore src/Host/Errify.Web/Errify.Web.csproj
RUN dotnet publish src/Host/Errify.Web/Errify.Web.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
EXPOSE 8080
ENV ASPNETCORE_HTTP_PORTS=8080
ENV DOTNET_SYSTEM_NET_DISABLEIPV6=1

COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "Errify.Web.dll"]
