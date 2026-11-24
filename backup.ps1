<#
  Downloads a full backup of the church site: content.json plus every uploaded
  sermon MP3, gallery photo and poster, as one zip from the admin panel.

  The zip is private. It contains drafts, transcripts and care requests, so it
  stays in the backups folder on this PC (or OneDrive) and is never shared.

  Usage
    powershell -ExecutionPolicy Bypass -File .\backup.ps1
    powershell -ExecutionPolicy Bypass -File .\backup.ps1 -Keep 12
    powershell -ExecutionPolicy Bypass -File .\backup.ps1 -OutDir 'C:\Users\HP\OneDrive\JC Backups'

  Sign-in details come from the environment (or are asked for once):
    JC_SITE_URL         https://rccgjc-001-site1.htempurl.com
    JC_ADMIN_USERNAME   media-admin
    JC_ADMIN_PASSWORD   the media team password (never commit or paste it)
#>
[CmdletBinding()]
param(
    [string]$SiteUrl,
    [string]$OutDir = 'backups',
    [int]$Keep = 8,
    [string]$Username,
    [string]$Password
)

$ErrorActionPreference = 'Stop'
function Get-EnvValue { param([string]$Name) $v = [Environment]::GetEnvironmentVariable($Name, 'Process'); if ([string]::IsNullOrWhiteSpace($v)) { return '' } return $v }

if ([string]::IsNullOrWhiteSpace($SiteUrl)) { $SiteUrl = Get-EnvValue 'JC_SITE_URL' }
if ([string]::IsNullOrWhiteSpace($SiteUrl)) { throw 'Set JC_SITE_URL or pass -SiteUrl.' }
$SiteUrl = $SiteUrl.TrimEnd('/')
if ($SiteUrl -notlike 'https://*') { throw 'The admin cookie is HTTPS-only, so the site URL must start with https://.' }

if ([string]::IsNullOrWhiteSpace($Username)) { $Username = Get-EnvValue 'JC_ADMIN_USERNAME' }
if ([string]::IsNullOrWhiteSpace($Username)) { $Username = Read-Host 'Admin username' }
if ([string]::IsNullOrWhiteSpace($Password)) { $Password = Get-EnvValue 'JC_ADMIN_PASSWORD' }
if ([string]::IsNullOrWhiteSpace($Password)) { $secure = Read-Host 'Admin password' -AsSecureString; $Password = [Runtime.InteropServices.Marshal]::PtrToStringAuto([Runtime.InteropServices.Marshal]::SecureStringToBSTR($secure)) }

$session = New-Object Microsoft.PowerShell.Commands.WebRequestSession
Write-Host "Signing in to $SiteUrl"
$login = Invoke-WebRequest -Uri "$SiteUrl/Admin/Account/Login" -WebSession $session -UseBasicParsing
if ($login.Content -notmatch 'name="__RequestVerificationToken"[^>]*value="([^"]+)"') { throw 'The sign-in page did not offer a request token.' }
$token = $Matches[1]
$response = Invoke-WebRequest -Uri "$SiteUrl/Admin/Account/Login" -Method Post -WebSession $session -UseBasicParsing -Body @{
    Username = $Username
    Password = $Password
    __RequestVerificationToken = $token
}
# A successful sign-in redirects to the media admin; a failure redraws the form with a password field.
if ($response.Content -match 'name="Password"') { throw 'Sign-in failed. Check the username and password; wait 15 minutes after several failed attempts.' }

if (-not (Test-Path -LiteralPath $OutDir)) { New-Item -ItemType Directory -Path $OutDir | Out-Null }
$stamp = Get-Date -Format 'yyyy-MM-dd-HHmm'
$file = Join-Path $OutDir ("jc-stream-backup-$stamp.zip")
Write-Host 'Downloading the backup archive; this can take a few minutes.'
Invoke-WebRequest -Uri "$SiteUrl/Admin/Backup/Download" -WebSession $session -UseBasicParsing -OutFile $file

$bytes = [System.IO.File]::ReadAllBytes($file)
if ($bytes.Length -lt 4 -or $bytes[0] -ne 0x50 -or $bytes[1] -ne 0x4B) {
    Remove-Item -LiteralPath $file -Force
    throw 'The download was not a zip file. Is the site signed in and up to date?'
}
Write-Host ("Saved {0} ({1:N1} MB)" -f $file, ($bytes.Length / 1MB)) -ForegroundColor Green

# Keep the newest few archives and say what went.
$old = Get-ChildItem -LiteralPath $OutDir -Filter 'jc-stream-backup-*.zip' | Sort-Object LastWriteTime -Descending | Select-Object -Skip $Keep
foreach ($gone in $old) { Remove-Item -LiteralPath $gone.FullName -Force; Write-Host ("Removed old backup {0}" -f $gone.Name) }
Write-Host 'Keep at least one copy somewhere other than this PC.'
