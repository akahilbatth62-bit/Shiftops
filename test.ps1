<#
.SYNOPSIS
  Runs every test: .NET unit + integration tests (xUnit) and React tests (Vitest).
  Integration tests use in-memory SQLite unless TEST_SQLSERVER_CONNECTION is set.
#>
$ErrorActionPreference = "Stop"
$root = $PSScriptRoot
$failed = $false

Write-Host "`n==> Backend tests (xUnit)" -ForegroundColor Cyan
Push-Location $root
try { dotnet test ShiftOps.slnx --nologo; if ($LASTEXITCODE -ne 0) { $failed = $true } } finally { Pop-Location }

Write-Host "`n==> Frontend tests (Vitest)" -ForegroundColor Cyan
Push-Location (Join-Path $root "client")
try { npm test; if ($LASTEXITCODE -ne 0) { $failed = $true } } finally { Pop-Location }

if ($failed) { Write-Host "`nSome tests FAILED." -ForegroundColor Red; exit 1 }
Write-Host "`nAll tests passed." -ForegroundColor Green
