# One command to push the current site to SmarterASP.
#
#   powershell -ExecutionPolicy Bypass -File .\update.ps1
#
# Reads the FTP details from host-credentials.ps1 (gitignored), publishes the
# site, uploads any new sermon MP3s from App_Data\recordings, puts
# app_offline.htm down, uploads the binaries, brings the site back, verifies the
# DLL, applies database-update-*.sql when JC_SQL_CONNECTION is set, then syncs
# wwwroot. Live configuration files (appsettings*.json, web.config) are never
# uploaded.
#
# Optional: -SkipBuild to reuse the last Release build.
[CmdletBinding()]
param([switch]$SkipBuild)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Push-Location $root
try {
    if (-not (Test-Path '.\host-credentials.ps1')) {
        throw 'host-credentials.ps1 is missing. Copy host-credentials.example.ps1, fill it in, and try again.'
    }
    . '.\host-credentials.ps1'

    Write-Host "`n=== 1/2 deploy binaries ===" -ForegroundColor Cyan
    $deployArgs = @('-ExecutionPolicy', 'Bypass', '-File', '.\deploy.ps1', '-FullPublish')
    if ($SkipBuild) { $deployArgs += '-SkipBuild' }
    & powershell @deployArgs
    if ($LASTEXITCODE -ne 0) { throw "deploy.ps1 failed with exit code $LASTEXITCODE" }

    Write-Host "`n=== 2/2 sync wwwroot ===" -ForegroundColor Cyan
    & powershell -ExecutionPolicy Bypass -File '.\deploy-sync.ps1'
    if ($LASTEXITCODE -ne 0) { throw "deploy-sync.ps1 failed with exit code $LASTEXITCODE" }

    Write-Host "`nDone. Check https://rccgjc-001-site1.htempurl.com/health" -ForegroundColor Green
}
finally { Pop-Location }
