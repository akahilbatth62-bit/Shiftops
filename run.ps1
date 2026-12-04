<#
.SYNOPSIS
  Starts ShiftOps. By default runs the API and the React dev server locally
  (each in its own window). With -Docker it runs everything in Docker instead.

.EXAMPLE
  .\run.ps1            # API http://localhost:5080/swagger, app http://localhost:5173
  .\run.ps1 -Docker    # app http://localhost:3000, API http://localhost:5080/swagger
#>
param([switch]$Docker)

$ErrorActionPreference = "Stop"
$root = $PSScriptRoot

if ($Docker) {
    if (-not (Get-Command docker -ErrorAction SilentlyContinue)) {
        Write-Host "Docker not found. Install Docker Desktop, or run .\run.ps1 without -Docker." -ForegroundColor Red; exit 1
    }
    $envFile = Join-Path $root ".env"
    if (-not (Test-Path $envFile)) {
        # Generate strong random secrets for this machine only (.env is git-ignored).
        $bytes = New-Object byte[] 48
        [System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
        $jwt = [Convert]::ToBase64String($bytes)
        $sa = "So_" + ([guid]::NewGuid().ToString("N").Substring(0, 16)) + "!9a"
        "MSSQL_SA_PASSWORD=$sa`nJWT_KEY=$jwt" | Set-Content -Path $envFile -Encoding ascii
        Write-Host "Created .env with random secrets."
    }
    Push-Location $root
    try {
        Write-Host "Starting SQL Server, API and client... first run downloads images and takes a few minutes."
        Write-Host "App: http://localhost:3000   Swagger: http://localhost:5080/swagger" -ForegroundColor Green
        docker compose up --build
    } finally { Pop-Location }
    exit
}

$api = Join-Path $root "src\ShiftOps.Api"
$client = Join-Path $root "client"

Write-Host "Starting API on http://localhost:5080 (Swagger at /swagger)..."
Start-Process powershell -ArgumentList "-NoExit", "-Command", "Set-Location '$api'; dotnet run --launch-profile http"

Write-Host "Starting React app on http://localhost:5173..."
Start-Process powershell -ArgumentList "-NoExit", "-Command", "Set-Location '$client'; npm run dev"

Start-Sleep -Seconds 8
Start-Process "http://localhost:5173"
Write-Host "Both servers are running in their own windows. Close those windows to stop them." -ForegroundColor Green
