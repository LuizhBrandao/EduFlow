# Stage 1: Build & Publish
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["src/EduFlow.Domain/EduFlow.Domain.csproj", "src/EduFlow.Domain/"]
COPY ["src/EduFlow.Application/EduFlow.Application.csproj", "src/EduFlow.Application/"]
COPY ["src/EduFlow.Infrastructure/EduFlow.Infrastructure.csproj", "src/EduFlow.Infrastructure/"]
COPY ["src/EduFlow.Api/EduFlow.Api.csproj", "src/EduFlow.Api/"]
RUN dotnet restore "src/EduFlow.Api/EduFlow.Api.csproj"

COPY src/ ./src/
WORKDIR "/src/src/EduFlow.Api"
RUN dotnet publish "EduFlow.Api.csproj" -c Release -o /app/publish --no-restore /p:UseAppHost=false

# Stage 2: Runtime enxuto e endurecido (non-root + patches de segurança SO aplicados)
FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine AS final
RUN apk update && apk upgrade --no-cache && apk add --no-cache icu-libs wget && rm -rf /var/cache/apk/*
WORKDIR /app

ENV ASPNETCORE_HTTP_PORTS=8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_RUNNING_IN_CONTAINER=true \
    DOTNET_EnableDiagnostics=0 \
    DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=false

EXPOSE 8080

COPY --from=build --chown=app:app /app/publish .
USER app

HEALTHCHECK --interval=15s --timeout=5s --start-period=10s --retries=3 \
  CMD wget --no-verbose --tries=1 --spider http://127.0.0.1:8080/health/live || exit 1

ENTRYPOINT ["dotnet", "EduFlow.Api.dll"]
