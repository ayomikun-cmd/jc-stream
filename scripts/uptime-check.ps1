<#
  Checks that the public site answers and that its database schema is current.
  Run it from Windows Task Scheduler every 15 minutes; it writes one line to a
  log and exits non-zero when the site is unhealthy, so Task Scheduler can also
  send its own notification.

  Usage
    powershell -ExecutionPolicy Bypass -File .\scripts\uptime-check.ps1
    powershell -ExecutionPolicy Bypass -File .\scripts\uptime-check.ps1 -SiteUrl https://rccgjc-001-site1.htempurl.com

  Create the scheduled task once (adjust the path):
    schtasks /Create /SC MINUTE /MO 15 /TN "JC Stream uptime" ^
      /TR "powershell -ExecutionPolicy Bypass -File \"C:\Users\HP\OneDrive\Desktop\JC Stream\scripts\uptime-check.ps1\"" /F
#>
[CmdletBinding()]
param(
    [string]$SiteUrl,
    [string]$LogPath
)

$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($SiteUrl)) { $SiteUrl = [Environment]::GetEnvironmentVariable('JC_SITE_URL', 'Process') }
if ([string]::IsNullOrWhiteSpace($SiteUrl)) { throw 'Set JC_SITE_URL or pass -SiteUrl.' }
$SiteUrl = $SiteUrl.TrimEnd('/')
if ([string]::IsNullOrWhiteSpace($LogPath)) { $LogPath = Join-Path $PSScriptRoot 'uptime.log' }

$state = 'down'
$detail = ''
try {
    $response = Invoke-WebRequest -Uri "$SiteUrl/health" -UseBasicParsing -TimeoutSec 30
    $body = $response.Content | ConvertFrom-Json
    if ($body.schema -eq 'current') { $state = 'up' }
    else { $detail = "HTTP $($response.StatusCode), database $($body.database), schema $($body.schema), pending $($body.pendingMigrations)" }
}
catch {
    # A degraded site answers 503, which Windows PowerShell raises as an error; read the body from it.
    $failed = $_.Exception.Response
    if ($failed) {
        try {
            $reader = New-Object System.IO.StreamReader($failed.GetResponseStream())
            $body = $reader.ReadToEnd() | ConvertFrom-Json
            $reader.Dispose()
            $detail = "HTTP $($failed.StatusCode.value__), database $($body.database), schema $($body.schema), pending $($body.pendingMigrations)"
        }
        catch { $detail = $_.Exception.Message }
    }
    else { $detail = $_.Exception.Message }
}

$line = '{0} {1} {2}' -f (Get-Date -Format 'yyyy-MM-dd HH:mm:ss'), $state.ToUpperInvariant(), $detail
Add-Content -LiteralPath $LogPath -Value $line

$recent = Get-Content -LiteralPath $LogPath -Tail 200
if ($recent.Count -gt 200) { $recent | Select-Object -Last 200 | Set-Content -LiteralPath $LogPath }
if ($state -eq 'up') { exit 0 }

Write-Host $line -ForegroundColor Red
exit 2
