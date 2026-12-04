# Multi-stage build: the big SDK image compiles, the small ASP.NET runtime image runs.
# Build from the repository root:  docker build -f src/ShiftOps.Api/Dockerfile .

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /repo
# Copy only project files first so `dotnet restore` is cached until dependencies change.
COPY global.json ./
COPY src/ShiftOps.Api/ShiftOps.Api.csproj src/ShiftOps.Api/
RUN dotnet restore src/ShiftOps.Api/ShiftOps.Api.csproj
COPY src/ShiftOps.Api/ src/ShiftOps.Api/
RUN dotnet publish src/ShiftOps.Api/ShiftOps.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app ./
ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production
EXPOSE 8080
# The base image already runs as the non-root "app" user.
USER $APP_UID
ENTRYPOINT ["dotnet", "ShiftOps.Api.dll"]
