<#
  Checks that the public site answers, that its database schema is current and
  that native image resizing is available. Run it from Windows Task Scheduler
  every 15 minutes; it writes one line to a log and exits non-zero when the site
  is unhealthy, so Task Scheduler can also send its own notification.

  A site that serves pages but reports imageLibrary "unavailable" on /health is
  logged as DEGRADED and still exits non-zero: resizing is off because the
  native library did not load, which is normally a skia-native.zip that did not
  unpack into App_Data/native.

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

# Reads a field that older deployments of the site may not expose yet.
function Get-HealthField($Payload, [string]$Name) {
    if ($null -eq $Payload) { return $null }
    $property = $Payload.PSObject.Properties[$Name]
    if ($null -eq $property) { return $null }
    return $property.Value
}

$state = 'down'
$detail = ''
try {
    $response = Invoke-WebRequest -Uri "$SiteUrl/health" -UseBasicParsing -TimeoutSec 30
    $body = $response.Content | ConvertFrom-Json
    $image = Get-HealthField $body 'imageLibrary'
    $imageNote = Get-HealthField $body 'imageNote'
    if ($body.schema -ne 'current') {
        $detail = "HTTP $($response.StatusCode), database $($body.database), schema $($body.schema), pending $($body.pendingMigrations)"
    }
    elseif ($image -and $image -ne 'ok') {
        $state = 'degraded'
        $detail = "HTTP $($response.StatusCode), image library $image"
        if ($imageNote) { $detail = "$detail, $imageNote" }
    }
    else { $state = 'up' }
}
catch {
    # A degraded site answers 503, which Windows PowerShell raises as an error. It keeps the body in
    # ErrorDetails; the response stream is already drained there, so only use it as a fallback.
    $failed = $_.Exception.Response
    $status = if ($failed) { [int]$failed.StatusCode } else { $null }
    $raw = $_.ErrorDetails.Message
    if ([string]::IsNullOrWhiteSpace($raw) -and $failed) {
        try {
            $reader = New-Object System.IO.StreamReader($failed.GetResponseStream())
            $raw = $reader.ReadToEnd()
            $reader.Dispose()
        }
        catch { $raw = $null }
    }
    if ([string]::IsNullOrWhiteSpace($raw)) { $detail = $_.Exception.Message }
    else {
        try {
            $body = $raw | ConvertFrom-Json
            $detail = "HTTP $status, database $($body.database), schema $($body.schema), pending $($body.pendingMigrations)"
            $image = Get-HealthField $body 'imageLibrary'
            if ($image -and $image -ne 'ok') { $detail = "$detail, image library $image" }
        }
        catch { $detail = $_.Exception.Message }
    }
}

$line = '{0} {1} {2}' -f (Get-Date -Format 'yyyy-MM-dd HH:mm:ss'), $state.ToUpperInvariant(), $detail
Add-Content -LiteralPath $LogPath -Value $line

$recent = Get-Content -LiteralPath $LogPath -Tail 200
if ($recent.Count -gt 200) { $recent | Select-Object -Last 200 | Set-Content -LiteralPath $LogPath }
if ($state -eq 'up') { exit 0 }

if ($state -eq 'degraded') {
    Write-Host $line -ForegroundColor Yellow
    Write-Host 'Image resizing is off: check that skia-native.zip unpacked into App_Data/native.' -ForegroundColor Yellow
}
else { Write-Host $line -ForegroundColor Red }
exit 2
