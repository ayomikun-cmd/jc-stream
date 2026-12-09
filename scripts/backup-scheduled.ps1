# Runs the full backup from Task Scheduler, which starts with no environment and no one to type a
# password. The admin sign-in is read from admin-credentials.txt in the project folder and passed to
# backup.ps1. Nothing is printed from that file.
#
#   powershell -ExecutionPolicy Bypass -File .\scripts\backup-scheduled.ps1
#   powershell -ExecutionPolicy Bypass -File .\scripts\backup-scheduled.ps1 -OutDir 'C:\Users\HP\JC Backups'
#
# A failed run writes backups\backup-failure.log and exits non-zero, so Task Scheduler can notify.
[CmdletBinding()]
param(
    [string]$OutDir,
    [string]$SiteUrl = 'https://jesuscovenant.vercel.app'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($OutDir)) { $OutDir = Join-Path $root 'backups' }
$log = Join-Path $OutDir 'backup-failure.log'

$credentialFile = Join-Path $root 'admin-credentials.txt'
if (-not (Test-Path -LiteralPath $credentialFile)) { throw "Missing $credentialFile." }

$username = $null
$password = $null
foreach ($line in Get-Content -LiteralPath $credentialFile) {
    if ($line -match '^\s*Username\s*:\s*(\S.*?)\s*$') { $username = $Matches[1] }
    elseif ($line -match '^\s*Password\s*:\s*(\S.*?)\s*$') { $password = $Matches[1] }
}
if ([string]::IsNullOrWhiteSpace($username) -or [string]::IsNullOrWhiteSpace($password)) {
    throw 'admin-credentials.txt has no Username or Password line.'
}

try {
    & (Join-Path $root 'backup.ps1') -SiteUrl $SiteUrl -OutDir $OutDir -Username $username -Password $password
    exit 0
}
catch {
    if (-not (Test-Path -LiteralPath $OutDir)) { New-Item -ItemType Directory -Path $OutDir | Out-Null }
    Add-Content -LiteralPath $log -Value ('{0} backup failed: {1}' -f (Get-Date -Format 'yyyy-MM-dd HH:mm:ss'), $_.Exception.Message)
    throw
}
