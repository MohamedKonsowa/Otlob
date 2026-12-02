# Build from the repository root:  docker build -f Otlob.API/Dockerfile .
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Restore first so the package layer is cached between code changes.
COPY Otlob.sln ./
COPY Otlob.API/Otlob.API.csproj Otlob.API/
COPY Otlob.Core/Otlob.Core.csproj Otlob.Core/
COPY Otlob.Repository/Otlob.Repository.csproj Otlob.Repository/
COPY Otlob.Service/Otlob.Service.csproj Otlob.Service/
RUN dotnet restore Otlob.API/Otlob.API.csproj

COPY Otlob.API/ Otlob.API/
COPY Otlob.Core/ Otlob.Core/
COPY Otlob.Repository/ Otlob.Repository/
COPY Otlob.Service/ Otlob.Service/
RUN dotnet publish Otlob.API/Otlob.API.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .

# Uploads, saved emails and logs are written here; the app runs as the non-root "app" user.
RUN mkdir -p /app/App_Data/uploads /app/App_Data/emails /app/logs && chown -R app:app /app/App_Data /app/logs
USER app

ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "Otlob.API.dll"]
