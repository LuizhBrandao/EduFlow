# Stage 1: Build & Publish
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["EduFlow.slnx", "./"]
COPY ["src/EduFlow.Domain/EduFlow.Domain.csproj", "src/EduFlow.Domain/"]
COPY ["src/EduFlow.Application/EduFlow.Application.csproj", "src/EduFlow.Application/"]
COPY ["src/EduFlow.Infrastructure/EduFlow.Infrastructure.csproj", "src/EduFlow.Infrastructure/"]
COPY ["src/EduFlow.Api/EduFlow.Api.csproj", "src/EduFlow.Api/"]
RUN dotnet restore "src/EduFlow.Api/EduFlow.Api.csproj"

COPY . .
WORKDIR "/src/src/EduFlow.Api"
RUN dotnet publish "EduFlow.Api.csproj" -c Release -o /app/publish --no-restore /p:UseAppHost=false

# Stage 2: Runtime mínimo e seguro (non-root)
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080

COPY --from=build --chown=app:app /app/publish .
USER app

ENTRYPOINT ["dotnet", "EduFlow.Api.dll"]
