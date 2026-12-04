<#
.SYNOPSIS
  Deletes the database and recreates it with fresh demo data (30 days ending today).
#>
$ErrorActionPreference = "Stop"
dotnet run --project (Join-Path $PSScriptRoot "src\ShiftOps.Api") -- --reseed
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
