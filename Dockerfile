# Single-service image for Render (or any container host):
# the ASP.NET Core API also serves the built React app from wwwroot.
#
#   docker build -t shiftops .
#   docker run -p 10000:10000 -e PORT=10000 -e Jwt__Key=<32+ random chars> shiftops
#
# (docker-compose.yml uses src/ShiftOps.Api/Dockerfile + client/Dockerfile instead,
#  for the SQL Server setup with a separate nginx front end.)

# ---- 1. Build the React client ----
FROM node:22-alpine AS client
WORKDIR /client
COPY client/package.json client/package-lock.json ./
RUN npm ci
COPY client/ ./
RUN npm run build

# ---- 2. Build and publish the API ----
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS api
WORKDIR /repo
COPY global.json ./
COPY src/ShiftOps.Api/ShiftOps.Api.csproj src/ShiftOps.Api/
RUN dotnet restore src/ShiftOps.Api/ShiftOps.Api.csproj
COPY src/ShiftOps.Api/ src/ShiftOps.Api/
RUN dotnet publish src/ShiftOps.Api/ShiftOps.Api.csproj -c Release -o /app --no-restore

# ---- 3. Runtime: small ASP.NET image with the API + the static UI ----
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=api /app ./
COPY --from=client /client/dist ./wwwroot

# Defaults suit a free 512 MB instance; every value can be overridden by the host.
#  - SQLite in /tmp (always writable); the database is rebuilt with fresh demo data on every start.
#  - Workstation GC + conserve-memory keep the .NET process small.
ENV ASPNETCORE_ENVIRONMENT=Production \
    PORT=10000 \
    Database__Provider=Sqlite \
    ConnectionStrings__Sqlite="Data Source=/tmp/shiftops.db" \
    Database__ResetOnStartup=true \
    DOTNET_gcServer=0 \
    DOTNET_GCConserveMemory=5

EXPOSE 10000
USER $APP_UID
ENTRYPOINT ["dotnet", "ShiftOps.Api.dll"]
