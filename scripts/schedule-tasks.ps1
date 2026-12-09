# Creates the two Windows scheduled tasks the site needs: a health check every 15 minutes and a full
# backup every Sunday morning. Run it once on this PC; it repeats no work if the tasks already exist.
#
#   powershell -ExecutionPolicy Bypass -File .\scripts\schedule-tasks.ps1
#
# Both tasks run as the signed-in user and need no administrator rights. The backup task starts with no
# environment, so backup-scheduled.ps1 reads the sign-in from admin-credentials.txt.
[CmdletBinding()]
param(
    [string]$SiteUrl = 'https://jesuscovenant.vercel.app',
    [string]$BackupTime = '06:00'
)

$ErrorActionPreference = 'Stop'
$scripts = $PSScriptRoot
$powershell = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'

$settings = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries `
    -StartWhenAvailable -MultipleInstances IgnoreNew -ExecutionTimeLimit (New-TimeSpan -Hours 2)

# Health check: every 15 minutes, for as long as the PC is on.
$check = $null
if (Get-ScheduledTask -TaskName 'JC Stream uptime' -ErrorAction SilentlyContinue) {
    $check = Get-ScheduledTask -TaskName 'JC Stream uptime'
    Write-Host 'Update: JC Stream uptime'
    Unregister-ScheduledTask -TaskName 'JC Stream uptime' -Confirm:$false
}
$checkAction = New-ScheduledTaskAction -Execute $powershell `
    -Argument ('-NoProfile -ExecutionPolicy Bypass -File "{0}" -SiteUrl {1}' -f (Join-Path $scripts 'uptime-check.ps1'), $SiteUrl)
$checkTrigger = New-ScheduledTaskTrigger -Once -At (Get-Date).AddMinutes(1) `
    -RepetitionInterval (New-TimeSpan -Minutes 15)
Register-ScheduledTask -TaskName 'JC Stream uptime' -Action $checkAction -Trigger $checkTrigger `
    -Settings $settings -Description 'Writes one line to scripts\uptime.log and exits non-zero when the church site is unhealthy.' | Out-Null
Write-Host 'Created: JC Stream uptime (every 15 minutes)'

# Full backup: every Sunday, keeping the newest eight zips in backups\.
if (Get-ScheduledTask -TaskName 'JC Stream backup' -ErrorAction SilentlyContinue) {
    Write-Host 'Update: JC Stream backup'
    Unregister-ScheduledTask -TaskName 'JC Stream backup' -Confirm:$false
}
$backupAction = New-ScheduledTaskAction -Execute $powershell `
    -Argument ('-NoProfile -ExecutionPolicy Bypass -File "{0}"' -f (Join-Path $scripts 'backup-scheduled.ps1'))
$backupTrigger = New-ScheduledTaskTrigger -Weekly -DaysOfWeek Sunday -At $BackupTime
Register-ScheduledTask -TaskName 'JC Stream backup' -Action $backupAction -Trigger $backupTrigger `
    -Settings $settings -Description 'Downloads the full site backup into backups\ and keeps the newest eight.' | Out-Null
Write-Host "Created: JC Stream backup (Sunday $BackupTime)"
