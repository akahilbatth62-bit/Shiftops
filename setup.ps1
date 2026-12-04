<#
.SYNOPSIS
  One-time setup for ShiftOps on Windows: checks tools, restores packages,
  stores a development JWT key in user-secrets and creates the demo database.

.EXAMPLE
  .\setup.ps1                     # SQLite (no SQL Server needed)
  .\setup.ps1 -SqlServer "Server=localhost,1433;Database=ShiftOps;User Id=sa;Password=...;TrustServerCertificate=True"
  .\setup.ps1 -NoSeed             # restore only (used by CI)
#>
param(
    [string]$SqlServer = "",
    [switch]$NoSeed
)

$ErrorActionPreference = "Stop"
$root = $PSScriptRoot
$api = Join-Path $root "src\ShiftOps.Api"

function Step($text) { Write-Host "`n==> $text" -ForegroundColor Cyan }
function Fail($text) { Write-Host "ERROR: $text" -ForegroundColor Red; exit 1 }
function Check-Exit($what) { if ($LASTEXITCODE -ne 0) { Fail "$what failed (exit code $LASTEXITCODE)." } }

Step "Checking prerequisites"
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    Fail ".NET SDK not found. Install the .NET 10 SDK: winget install Microsoft.DotNet.SDK.10"
}
$sdks = (& dotnet --list-sdks) -join "`n"
if ($sdks -notmatch '(?m)^(1[0-9]|[2-9][0-9])\.') {
    Fail ".NET 10 (or newer) SDK required. Installed:`n$sdks`nInstall: winget install Microsoft.DotNet.SDK.10"
}
if (-not (Get-Command node -ErrorAction SilentlyContinue)) {
    Fail "Node.js not found. Install Node 22 LTS: winget install OpenJS.NodeJS.LTS"
}
Write-Host "dotnet $(& dotnet --version), node $(& node --version)"

Step "Restoring .NET tools and packages"
Push-Location $root
try {
    dotnet tool restore; Check-Exit "dotnet tool restore"
    dotnet restore ShiftOps.slnx; Check-Exit "dotnet restore"
} finally { Pop-Location }

Step "Installing client packages (npm ci)"
Push-Location (Join-Path $root "client")
try { npm ci; Check-Exit "npm ci" } finally { Pop-Location }

Step "Storing a development JWT signing key in user-secrets (never committed to git)"
$existing = (& dotnet user-secrets list --project $api) -join "`n"
if ($existing -notmatch "Jwt:Key") {
    $bytes = New-Object byte[] 48
    [System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
    dotnet user-secrets set "Jwt:Key" ([Convert]::ToBase64String($bytes)) --project $api | Out-Null
    Check-Exit "dotnet user-secrets set"
    Write-Host "JWT key created."
} else {
    Write-Host "JWT key already set."
}

if ($SqlServer) {
    Step "Configuring SQL Server"
    dotnet user-secrets set "Database:Provider" "SqlServer" --project $api | Out-Null
    dotnet user-secrets set "ConnectionStrings:SqlServer" $SqlServer --project $api | Out-Null
    Write-Host "Database provider: SQL Server"
} else {
    Write-Host "Database provider: SQLite (file src\ShiftOps.Api\shiftops.db)"
}

if (-not $NoSeed) {
    Step "Creating the database and loading 30 days of demo data"
    dotnet run --project $api -- --reseed; Check-Exit "Database seed"
}

Write-Host "`nSetup complete. Start the app with:  .\run.ps1" -ForegroundColor Green
