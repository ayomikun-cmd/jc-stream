<#
  Starts the local copy of the JC Stream site for testing.

  What it does, in order:
    1. Makes sure the MSSQLLocalDB instance is running and actually answers a query
       (a stopped instance is the usual cause of the "post-login phase" timeout).
    2. Works out whether the DLL is missing or older than the source files.
    3. If a build is needed it stops the running site first, because the app locks the DLL.
    4. Builds, starts the site on http://127.0.0.1:5325, and waits until a page really returns 200.
    5. Prints the URL, the admin login, the log paths and the process id.

  Usage:
    powershell -ExecutionPolicy Bypass -File .\start-local.ps1
    powershell -ExecutionPolicy Bypass -File .\start-local.ps1 -Restart
    powershell -ExecutionPolicy Bypass -File .\start-local.ps1 -Port 5326

  Without -Restart, a site that is already answering is reused when no rebuild is needed.
#>
param(
    [int]$Port = 5325,
    [string]$AdminPassword = 'local-preview-only',
    [switch]$Restart,
    [int]$TimeoutSeconds = 180
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $root
$url = "http://127.0.0.1:$Port/"

function Write-Step($text) { Write-Host "==> $text" -ForegroundColor Cyan }

function Test-Site {
    try {
        $response = Invoke-WebRequest -Uri $url -UseBasicParsing -TimeoutSec 20
        return $response.StatusCode -eq 200
    } catch {
        return $false
    }
}

# --- 1. LocalDB ---------------------------------------------------------------
Write-Step 'Checking SQL Server LocalDB'
$info = (& sqllocaldb info MSSQLLocalDB 2>&1) -join "`n"
if ($info -notmatch 'State:\s+Running') {
    Write-Host '    MSSQLLocalDB is stopped; starting it.'
    & sqllocaldb start MSSQLLocalDB | Out-Null
}

$dbDeadline = (Get-Date).AddSeconds(90)
while ($true) {
    & sqlcmd -S '(localdb)\MSSQLLocalDB' -d CovenantMedia -l 20 -b -Q 'SET NOCOUNT ON; SELECT 1' *> $null
    if ($LASTEXITCODE -eq 0) { break }
    if ((Get-Date) -gt $dbDeadline) {
        throw 'The database did not answer within 90 seconds. Try: sqllocaldb stop MSSQLLocalDB; sqllocaldb start MSSQLLocalDB'
    }
    Start-Sleep -Seconds 3
}
Write-Host '    Database answered.'

# --- 2. Is the DLL stale? -----------------------------------------------------
$dll = Join-Path $root 'bin\Release\net10.0\CovenantMedia.dll'
$needsBuild = -not (Test-Path $dll)
if (-not $needsBuild) {
    $dllTime = (Get-Item $dll).LastWriteTimeUtc
    $newer = Get-ChildItem $root -Recurse -File -Include *.cs, *.cshtml, *.csproj |
        Where-Object { $_.FullName -notmatch '\\(bin|obj)\\' } |
        Where-Object { $_.LastWriteTimeUtc -gt $dllTime } |
        Select-Object -First 1
    $needsBuild = $null -ne $newer
}

# --- 3. What owns the port? ---------------------------------------------------
$listener = Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction SilentlyContinue | Select-Object -First 1
$isThisSite = $false
$ownerId = $null
if ($listener) {
    $ownerId = $listener.OwningProcess
    $owner = Get-CimInstance Win32_Process -Filter "ProcessId=$ownerId" -ErrorAction SilentlyContinue
    $isThisSite = $owner -and $owner.CommandLine -like '*CovenantMedia.dll*'
    if (-not $isThisSite) {
        throw "Port $Port is already used by another process ($($owner.Name)). Close it, or run with -Port 5326."
    }
    if (-not $needsBuild -and -not $Restart -and (Test-Site)) {
        Write-Host ''
        Write-Host "The site is already running at $url" -ForegroundColor Green
        Write-Host "Status log: $(Join-Path $root 'App_Data\local-site.log')"
        return
    }
    Write-Step "Stopping the running site (process $ownerId)"
    Stop-Process -Id $ownerId -Force
    Start-Sleep -Seconds 2
}

# --- 4. Build when needed -----------------------------------------------------
if ($needsBuild) {
    Write-Step 'Building (the DLL is missing or older than the source)'
    & dotnet build -c Release --no-restore
    if ($LASTEXITCODE -ne 0) { throw 'The build failed; fix the errors above and run the script again.' }
} else {
    Write-Host '==> DLL is up to date; skipping the build.'
}

# --- 5. Start and wait for a real page ---------------------------------------
Write-Step "Starting the site on $url"
$logDir = Join-Path $root 'App_Data'
New-Item -ItemType Directory -Force -Path $logDir | Out-Null
$log = Join-Path $logDir 'local-site.log'
$errLog = Join-Path $logDir 'local-site.err.log'

# Supplied to this run only; nothing is written to appsettings or .env files.
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:Admin__Password = $AdminPassword

$process = Start-Process -FilePath 'dotnet' `
    -ArgumentList @('bin/Release/net10.0/CovenantMedia.dll', '--urls', "http://127.0.0.1:$Port") `
    -WorkingDirectory $root `
    -RedirectStandardOutput $log `
    -RedirectStandardError $errLog `
    -PassThru

$deadline = (Get-Date).AddSeconds($TimeoutSeconds)
while (-not (Test-Site)) {
    if ($process.HasExited) {
        throw "The site exited during startup (code $($process.ExitCode)). See $errLog"
    }
    if ((Get-Date) -gt $deadline) {
        throw "The site did not answer within $TimeoutSeconds seconds. See $log and $errLog"
    }
    Start-Sleep -Seconds 2
}

Write-Host ''
Write-Host 'Site is up.' -ForegroundColor Green
Write-Host "  URL:   $url"
Write-Host "  Admin: ${url}Admin/Account/Login   (user media-admin, password $AdminPassword)"
Write-Host "  Log:   $log"
Write-Host "  Errors:$errLog"
Write-Host "  PID:   $($process.Id)   (stop with: Stop-Process -Id $($process.Id))"
Write-Host ''
Write-Host 'The admin password is supplied to this run only; it is not saved anywhere.'
