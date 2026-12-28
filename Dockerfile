# Backend API image (multi-stage: SDK to build, ASP.NET runtime to run).
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY src/ src/
RUN dotnet publish src/ClientOps.Api/ClientOps.Api.csproj -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=build /app .
# ASPNETCORE_HTTP_PORTS is respected by the host; 8080 is the container default.
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER app
ENTRYPOINT ["dotnet", "ClientOps.Api.dll"]
