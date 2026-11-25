<#
  Deploys JC Stream to the SmarterASP site and then proves the new build is
  what is actually being served.

  Why this exists: the manual routine kept putting the extraction one folder too
  deep, or uploading while the running app still held CovenantMedia.dll, so the
  site silently kept serving the old build. This script fixes the order of
  operations and checks the result over HTTP instead of trusting the upload.

  What it does, in order
    1. Publishes (or reuses the last Release build) into a clean package folder.
    2. Uploads sermon audio from App_Data\recordings to App_Data/recordings on the
       site, skipping files already there at the same size. This happens before
       the site goes down, because audio is data and cannot lock the app.
    3. Drops app_offline.htm on the site so IIS releases CovenantMedia.dll.
    4. Uploads CovenantMedia.dll to the site root (/site1 by default).
    5. Uploads wwwroot file by file, creating any missing folders, but skips
       any file the server already holds at the same size, so a deploy that
       changes nothing only costs one directory listing per folder.
    6. Compares the remote DLL size with the local one.
    7. Deletes app_offline.htm, which starts the application again.
    8. Runs database-update-*.sql (or the file given with -SqlScript) through
       sqlcmd when JC_SQL_CONNECTION is set. Without it, this step says so and
       is skipped; the app still applies its EF migrations on start-up.
    9. Deletes leftover update archives and stray notes from the site root: only
       root-level files the build does not ship, and only .zip/.txt/.md/.html/.htm,
       never a folder and never a live config file. Each removal is printed.
   10. Fetches the homepage and the new assets until they appear, then compares
       their SHA-256 with the local files.

  Only idempotent SQL belongs in database-update-*.sql: every such file in the
  project root is re-run on each deploy, so each statement has to be safe to
  repeat (IF NOT EXISTS guards, MERGE, or targeted UPDATEs).

  Credentials come from environment variables. Nothing is stored in this file and
  nothing is written into the repository. The FTP password is handed to curl in a
  temporary config file (deleted on exit) instead of on the command line, where
  other local users could read it from the process list.

  Required environment variables
    JC_FTP_HOST     ftp.example.com           no scheme, no path
    JC_FTP_USER     site1user
    JC_FTP_PASS     ********                  never commit or paste this
    JC_SITE_URL     https://site.example.com  https preferred, trailing / ok

  Optional
    JC_FTP_PORT      21                      (22-style port for SFTP)
    JC_TRANSFER      ftp | ftps | sftp       default ftp; ftps = explicit TLS
    JC_REMOTE_ROOT   /site1                  folder that holds CovenantMedia.dll
    JC_WEB_ROOT      wwwroot                 the web folder name on the server
    JC_SFTP_INSECURE 1                       skip SFTP host-key check (avoid)
    JC_SQL_CONNECTION  Server=tcp:host,1433;Database=db;User Id=user;Password=***;Encrypt=True;TrustServerCertificate=True
                                           enables step 8; leave it unset and the SQL step is skipped

  Usage
    powershell -ExecutionPolicy Bypass -File .\deploy.ps1 -DryRun
    powershell -ExecutionPolicy Bypass -File .\deploy.ps1
    powershell -ExecutionPolicy Bypass -File .\deploy.ps1 -SkipBuild
    powershell -ExecutionPolicy Bypass -File .\deploy.ps1 -FullPublish
    powershell -ExecutionPolicy Bypass -File .\deploy.ps1 -VerifyOnly
    powershell -ExecutionPolicy Bypass -File .\deploy.ps1 -SkipRecordings
    powershell -ExecutionPolicy Bypass -File .\deploy.ps1 -SqlScript .\database-update-2026-11-19.sql
    powershell -ExecutionPolicy Bypass -File .\deploy.ps1 -SkipSql
    powershell -ExecutionPolicy Bypass -File .\deploy.ps1 -SkipCleanup
#>
[CmdletBinding()]
param(
    [string]$SiteUrl,
    [string]$PackageDir = 'publish\deploy',
    [switch]$SkipBuild,
    [switch]$FullPublish,
    [switch]$VerifyOnly,
    [switch]$DryRun,
    [string]$RecordingsDir = 'App_Data\recordings',
    [string]$SqlScript = '',
    [switch]$SkipRecordings,
    [switch]$SkipSql,
    [switch]$SkipCleanup,
    [int]$TimeoutSeconds = 240,
    [int]$PauseSeconds = 6
)

$ErrorActionPreference = 'Stop'
$script:failures = New-Object System.Collections.ArrayList
$script:curlConfig = $null

function Write-Step { param([string]$Text) Write-Host "`n==> $Text" -ForegroundColor Cyan }
function Write-Ok { param([string]$Text) Write-Host "    [ok]   $Text" -ForegroundColor Green }
function Write-Warn { param([string]$Text) Write-Host "    [warn] $Text" -ForegroundColor Yellow }
function Write-Bad {
    param([string]$Text)
    Write-Host "    [FAIL] $Text" -ForegroundColor Red
    [void]$script:failures.Add($Text)
}

function Get-EnvValue {
    param([string]$Name, [string]$Default = '')
    $v = [Environment]::GetEnvironmentVariable($Name, 'Process')
    if ([string]::IsNullOrWhiteSpace($v)) { return $Default }
    return $v
}

function Resolve-SiteUrl {
    param([string]$Explicit)
    $u = $Explicit
    if ([string]::IsNullOrWhiteSpace($u)) { $u = Get-EnvValue 'JC_SITE_URL' }
    if ([string]::IsNullOrWhiteSpace($u)) { throw 'Set JC_SITE_URL or pass -SiteUrl so the result can be verified.' }
    return $u.TrimEnd('/')
}

function Get-Sha256 { param([string]$Path) return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant() }

# Splits a .NET connection string so sqlcmd can be given plain flags. The
# password is never placed on the command line; it travels in SQLCMDPASSWORD.
function ConvertFrom-SqlConnectionString {
    param([string]$ConnectionString)
    $pairs = @{}
    foreach ($piece in ($ConnectionString -split ';')) {
        if ($piece -match '^\s*(?<key>[^=]+?)\s*=\s*(?<value>.*?)\s*$') {
            $pairs[$Matches['key'].ToLowerInvariant()] = $Matches['value']
        }
    }
    $firstValue = {
        param($names)
        foreach ($n in $names) { if ($pairs.ContainsKey($n) -and -not [string]::IsNullOrWhiteSpace($pairs[$n])) { return $pairs[$n] } }
        return $null
    }
    $server = & $firstValue @('server', 'data source', 'address', 'addr', 'network address')
    $database = & $firstValue @('database', 'initial catalog')
    $userName = & $firstValue @('user id', 'uid', 'user')
    $password = & $firstValue @('password', 'pwd')
    if ([string]::IsNullOrWhiteSpace($server)) { throw 'JC_SQL_CONNECTION has no Server/Data Source.' }
    if ([string]::IsNullOrWhiteSpace($database)) { throw 'JC_SQL_CONNECTION has no Database/Initial Catalog.' }
    $isTrue = { param($v) return ($v -in @('true', 'yes', 'sspi', '1')) }
    return [pscustomobject]@{
        Server           = ($server -replace '^(?i)tcp:', '')
        Database         = $database
        User             = $userName
        Password         = $password
        Integrated       = ((& $isTrue $pairs['integrated security']) -or (& $isTrue $pairs['trusted_connection']))
        Encrypt          = (& $isTrue $pairs['encrypt'])
        EncryptSpecified = $pairs.ContainsKey('encrypt')
        TrustCertificate = (& $isTrue $pairs['trustservercertificate'])
    }
}

function Get-CurlText {
    param([string]$Url)
    $tmp = Join-Path $env:TEMP ('jc-get-' + [guid]::NewGuid() + '.txt')
    try {
        & curl.exe -sS -L --max-time 30 -o $tmp $Url 2>&1 | Out-Null
        if ($LASTEXITCODE -ne 0) { throw ("curl exit {0} for {1}" -f $LASTEXITCODE, $Url) }
        return (Get-Content -LiteralPath $tmp -Raw -Encoding UTF8)
    }
    finally { if (Test-Path $tmp) { Remove-Item $tmp -Force } }
}

function Save-CurlFile {
    param([string]$Url, [string]$OutFile)
    & curl.exe -sS -L --max-time 30 -o $OutFile $Url 2>&1 | Out-Null
    return $LASTEXITCODE
}

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Push-Location $root

try {
    Write-Step 'Checking the tools this script needs'
    if (-not (Get-Command curl.exe -ErrorAction SilentlyContinue)) {
        throw 'curl.exe was not found. Windows 10 1803+ ships it; otherwise install curl first.'
    }
    Write-Ok ((& curl.exe --version) | Select-Object -First 1)

    if (-not $VerifyOnly) {

        # ---------------------------------------------------------- package
        Write-Step 'Preparing the package'
        if ($SkipBuild) {
            $sourceDllDir = Join-Path $root 'bin\Release\net10.0'
            $sourceWww = Join-Path $root 'wwwroot'
            if (-not (Test-Path (Join-Path $sourceDllDir 'CovenantMedia.dll'))) {
                throw "No Release build in $sourceDllDir and -SkipBuild was given."
            }
            Write-Ok "Using the existing build in $sourceDllDir"
        }
        else {
            $publishPath = Join-Path $root $PackageDir
            if (Test-Path $publishPath) { Remove-Item $publishPath -Recurse -Force }
            Write-Host "    dotnet publish -c Release -o $PackageDir"
            & dotnet publish -c Release -o $publishPath --nologo -v q | Out-Null
            if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed; fix the build before deploying.' }
            $sourceDllDir = $publishPath
            $sourceWww = Join-Path $publishPath 'wwwroot'
            Write-Ok 'publish completed'
        }

        $dll = Join-Path $sourceDllDir 'CovenantMedia.dll'
        if (-not (Test-Path $dll)) { throw "CovenantMedia.dll is missing from $sourceDllDir." }

        # nothing development-only may reach the server
        Get-ChildItem -Path $sourceWww -Recurse -Include *.map -File -ErrorAction SilentlyContinue |
            ForEach-Object { Remove-Item $_.FullName -Force }
        $demoDir = Join-Path $sourceWww 'demo'
        if (Test-Path $demoDir) { Remove-Item $demoDir -Recurse -Force }

        $mustHave = @(
            'css\refresh.css',
            'css\site-additions.css',
            'images\instagram-app.svg',
            'images\youtube-app.svg',
            'images\facebook-app.svg'
        )
        foreach ($rel in $mustHave) {
            if (Test-Path (Join-Path $sourceWww $rel)) { Write-Ok "package has wwwroot\$rel" }
            else { Write-Bad "package is missing wwwroot\$rel" }
        }
        Write-Ok ('DLL {0:N0} bytes, sha256 {1}' -f (Get-Item $dll).Length, (Get-Sha256 $dll).Substring(0, 16))

        # ------------------------------------------------------ credentials
        Write-Step 'Reading connection details from the environment'
        $ftpHost = Get-EnvValue 'JC_FTP_HOST'
        $ftpUser = Get-EnvValue 'JC_FTP_USER'
        $ftpPass = Get-EnvValue 'JC_FTP_PASS'
        $transfer = (Get-EnvValue 'JC_TRANSFER' 'ftp').ToLowerInvariant()
        $remoteRoot = (Get-EnvValue 'JC_REMOTE_ROOT' '/site1').TrimEnd('/')
        $webRootName = (Get-EnvValue 'JC_WEB_ROOT' 'wwwroot').Trim('/')

        $missing = @()
        foreach ($pair in @(@('JC_FTP_HOST', $ftpHost), @('JC_FTP_USER', $ftpUser), @('JC_FTP_PASS', $ftpPass))) {
            if ([string]::IsNullOrWhiteSpace($pair[1])) { $missing += $pair[0] }
        }
        if ($missing.Count -gt 0) {
            if ($DryRun) {
                Write-Warn ('not set: {0} - showing the plan with placeholders' -f ($missing -join ', '))
                if ([string]::IsNullOrWhiteSpace($ftpHost)) { $ftpHost = 'YOUR_HOST' }
                if ([string]::IsNullOrWhiteSpace($ftpUser)) { $ftpUser = 'YOUR_USER' }
                if ([string]::IsNullOrWhiteSpace($ftpPass)) { $ftpPass = 'YOUR_PASSWORD' }
            }
            else {
                throw ('Missing environment variable(s): {0}. See the header of this script.' -f ($missing -join ', '))
            }
        }

        $port = Get-EnvValue 'JC_FTP_PORT'
        if ([string]::IsNullOrWhiteSpace($port)) {
            if ($transfer -eq 'sftp') { $port = '22' } else { $port = '21' }
        }
        $baseUrl = ''
        switch ($transfer) {
            'ftp' { $baseUrl = ('ftp://{0}:{1}' -f $ftpHost, $port) }
            'ftps' { $baseUrl = ('ftp://{0}:{1}' -f $ftpHost, $port) }
            'sftp' { $baseUrl = ('sftp://{0}:{1}' -f $ftpHost, $port) }
            default { throw "JC_TRANSFER must be ftp, ftps or sftp (got '$transfer')." }
        }
        Write-Ok ('{0}://{1}:{2}  root "{3}"' -f $transfer, $ftpHost, $port, $remoteRoot)
        $shownSite = 'https://YOUR_SITE'
        try { $shownSite = Resolve-SiteUrl $SiteUrl } catch { if (-not $DryRun) { throw } }
        Write-Ok ("verified afterwards: $shownSite")

        $script:curlConfig = Join-Path $env:TEMP ('jc-deploy-' + [guid]::NewGuid() + '.curl')
        $cfg = @('silent', 'show-error', ('user = "{0}:{1}"' -f $ftpUser.Replace('"', '\"'), $ftpPass.Replace('"', '\"')))
        if ($transfer -eq 'ftps') { $cfg += 'ssl-reqd' }
        if ($transfer -eq 'sftp' -and (Get-EnvValue 'JC_SFTP_INSECURE' '') -eq '1') { $cfg += 'insecure' }
        Set-Content -LiteralPath $script:curlConfig -Value $cfg -Encoding ASCII
        $acl = Get-Acl $script:curlConfig
        $acl.SetAccessRuleProtection($true, $false)
        $acl.SetAccessRule((New-Object System.Security.AccessControl.FileSystemAccessRule(
                    [System.Security.Principal.WindowsIdentity]::GetCurrent().Name, 'FullControl', 'Allow')))
        Set-Acl -LiteralPath $script:curlConfig -AclObject $acl

        $files = New-Object System.Collections.ArrayList
        [void]$files.Add(@{ Local = $dll; Remote = 'CovenantMedia.dll' })
        $pdb = Join-Path $sourceDllDir 'CovenantMedia.pdb'
        if (Test-Path $pdb) { [void]$files.Add(@{ Local = $pdb; Remote = 'CovenantMedia.pdb' }) }
        # live configuration stays exactly as it is on the server; it is never
        # part of a deploy, even with -FullPublish
        $neverUpload = @('appsettings.json', 'appsettings.Development.json',
            'appsettings.Production.json', 'web.config', 'app_offline.htm',
            'host-credentials.ps1', 'host-credentials.example.ps1',
            # The host aborts a raw upload of this DLL; skia-native.zip carries it instead.
            'libSkiaSharp.dll')
        if ($FullPublish) {
            foreach ($f in Get-ChildItem -Path $sourceDllDir -File) {
                if ($f.Name -like 'CovenantMedia.dll' -or $f.Name -like 'CovenantMedia.pdb') { continue }
                # skia-native.zip carries the native image library (the host rejects the raw DLL).
                if ($f.Extension -eq '.zip' -and $f.Name -ne 'skia-native.zip') { continue }
                if ($neverUpload -contains $f.Name) { continue }
                [void]$files.Add(@{ Local = $f.FullName; Remote = $f.Name })
            }
        }
        foreach ($f in Get-ChildItem -Path $sourceWww -Recurse -File) {
            $rel = $f.FullName.Substring($sourceWww.Length).TrimStart('\') -replace '\\', '/'
            [void]$files.Add(@{ Local = $f.FullName; Remote = ($webRootName + '/' + $rel) })
        }
        $totalMb = ((($files | ForEach-Object { (Get-Item $_.Local).Length }) | Measure-Object -Sum).Sum / 1MB)
        Write-Ok ('{0} files staged ({1:N1} MB)' -f $files.Count, $totalMb)

        # ------------------------------------------------------ sermon audio
        # Audio lives outside the published build, so it is handled on its own:
        # uploaded before the site goes offline, and only when the size differs.
        $recordingsRemote = 'App_Data/recordings'
        $recordingsLocal = Join-Path $root $RecordingsDir
        $recFiles = @()
        if ($SkipRecordings) {
            Write-Warn 'sermon audio upload skipped (-SkipRecordings)'
        }
        elseif (-not (Test-Path $recordingsLocal)) {
            Write-Warn ('no sermon audio folder at {0}, so none is uploaded' -f $recordingsLocal)
        }
        else {
            $recFiles = @(Get-ChildItem -LiteralPath $recordingsLocal -File |
                Where-Object { $_.Extension -in @('.mp3', '.m4a') } | Sort-Object Name)
            if ($recFiles.Count -eq 0) { Write-Ok 'no sermon audio waiting to be uploaded' }
            else {
                $recMb = ((($recFiles | ForEach-Object { $_.Length }) | Measure-Object -Sum).Sum / 1MB)
                Write-Ok ('{0} sermon file(s) staged ({1:N1} MB) for {2}' -f $recFiles.Count, $recMb, $recordingsRemote)
            }
        }

        if ($DryRun) {
            Write-Step 'Dry run: nothing is uploaded'
            foreach ($f in $files) { Write-Host ('    -> {0}{1}/{2}' -f $baseUrl, $remoteRoot, $f.Remote) }
            foreach ($f in $recFiles) { Write-Host ('    -> {0}{1}/{2}/{3} ({4:N1} MB)' -f $baseUrl, $remoteRoot, $recordingsRemote, $f.Name, ($f.Length / 1MB)) }
            Write-Host '    -> wwwroot files already on the server at the same size would be skipped'
            if ($SkipCleanup) { Write-Host '    -> leftover cleanup skipped (-SkipCleanup)' }
            else { Write-Host '    -> leftover zips/notes in the site root would be deleted (folders and live config files stay)' }
            if (Get-EnvValue 'JC_SQL_CONNECTION') {
                Write-Host '    -> database update SQL would run through sqlcmd once the site is back online'
            }
            else {
                Write-Host '    -> JC_SQL_CONNECTION is not set, so the database update SQL would be skipped'
            }
            Write-Host "`nNo change was made. Re-run without -DryRun to deploy." -ForegroundColor Yellow
            return
        }

        # ----------------------------------------------------------- upload
        function Invoke-Remote {
            param([string[]]$CurlArgs)
            $all = @('-K', $script:curlConfig) + $CurlArgs
            # curl writes a protocol failure to stderr, and with $ErrorActionPreference = 'Stop' PowerShell turns
            # that into a terminating error. A best-effort delete of a file that is already gone answers 550, so
            # callers have to act on the exit code alone; the message must not abort the deploy.
            $previous = $ErrorActionPreference
            $ErrorActionPreference = 'Continue'
            $code = 0
            try { & curl.exe @all 2>$null | Out-Null; $code = $LASTEXITCODE }
            finally { $ErrorActionPreference = $previous }
            return $code
        }

        function Send-File {
            param([string]$LocalPath, [string]$Relative)
            $url = '{0}{1}/{2}' -f $baseUrl, $remoteRoot, $Relative
            $code = Invoke-Remote @('--ftp-create-dirs', '-T', $LocalPath, $url)
            if ($code -ne 0) { throw "Upload failed (curl $code) for $Relative" }
        }

        function Remove-Remote {
            param([string]$Relative)
            $url = '{0}{1}/' -f $baseUrl, $remoteRoot
            $cmd = 'DELE ' + $remoteRoot + '/' + $Relative
            if ($transfer -eq 'sftp') { $cmd = 'rm ' + $remoteRoot + '/' + $Relative }
            [void](Invoke-Remote @('-Q', $cmd, $url))
        }

        function ConvertTo-FtpPath {
            param([string]$Path)
            return (($Path -split '/' | ForEach-Object { [uri]::EscapeDataString($_) }) -join '/')
        }

        # One directory listing, so the size check costs a single request.
        function Get-RemoteFileSizes {
            param([string]$Directory)
            $sizes = @{}
            $url = '{0}{1}/{2}/' -f $baseUrl, $remoteRoot, (ConvertTo-FtpPath $Directory)
            $previous = $ErrorActionPreference
            $ErrorActionPreference = 'Continue'
            try { $raw = & curl.exe -K $script:curlConfig -sS --connect-timeout 15 --max-time 120 $url 2>$null | Out-String }
            finally { $ErrorActionPreference = $previous; $global:LASTEXITCODE = 0 }
            foreach ($line in ($raw -split "`r?`n")) {
                if ($line -match '^\s*\S+\s+\S+\s+(?<dir><DIR>|(?<size>\d+))\s+(?<name>.+?)\s*$' -and $Matches['dir'] -ne '<DIR>') {
                    $sizes[$Matches['name']] = [long]$Matches['size']
                }
            }
            return $sizes
        }

        # ------------------------------------------------------ sermon audio
        if ($recFiles.Count -gt 0) {
            Write-Step ('Uploading sermon audio to {0}' -f $recordingsRemote)
            $existing = Get-RemoteFileSizes $recordingsRemote
            Write-Ok ('the remote folder already holds {0} file(s)' -f $existing.Count)
            $sent = 0
            $current = 0
            foreach ($f in $recFiles) {
                if ($existing.ContainsKey($f.Name) -and $existing[$f.Name] -eq $f.Length) {
                    $current++
                    Write-Ok ('{0} is already there at the same size' -f $f.Name)
                    continue
                }
                $url = '{0}{1}/{2}/{3}' -f $baseUrl, $remoteRoot, (ConvertTo-FtpPath $recordingsRemote), [uri]::EscapeDataString($f.Name)
                $code = Invoke-Remote @('--ftp-create-dirs', '-T', $f.FullName, $url)
                if ($code -ne 0) { throw ("sermon audio upload failed (curl {0}) for {1}" -f $code, $f.Name) }
                $sent++
                Write-Ok ('{0} ({1:N1} MB)' -f $f.Name, ($f.Length / 1MB))
            }
            Write-Ok ('{0} uploaded, {1} already current' -f $sent, $current)
        }

        Write-Step 'Taking the site offline so the DLL is not locked'
        $offlineLocal = Join-Path $env:TEMP 'jc-app_offline.htm'
        Set-Content -LiteralPath $offlineLocal -Encoding UTF8 -Value '<!doctype html><title>Updating</title><h1>The site is being updated.</h1><p>Please refresh in a minute.</p>'
        Send-File -LocalPath $offlineLocal -Relative 'app_offline.htm'
        Write-Ok 'app_offline.htm uploaded; IIS releases the application'
        Start-Sleep -Seconds 3

        Write-Step 'Uploading'
        foreach ($f in ($files | Where-Object { $_.Remote -notlike "$webRootName/*" })) {
            Send-File -LocalPath $f.Local -Relative $f.Remote
            Write-Ok ('{0} -> {1}{2}/{3}' -f (Split-Path $f.Local -Leaf), $baseUrl, $remoteRoot, $f.Remote)
        }
        # Every web file used to be re-uploaded on each deploy, which is what made
        # a no-change run take twenty minutes. One directory listing per folder is
        # enough to spot the files the server already has at the same size.
        $webFiles = @($files | Where-Object { $_.Remote -like "$webRootName/*" })
        $webDirs = @($webFiles | ForEach-Object { $_.Remote -replace '/[^/]+$', '' } | Sort-Object -Unique)
        $remoteSizes = @{}
        foreach ($dir in $webDirs) { $remoteSizes[$dir] = Get-RemoteFileSizes $dir }
        Write-Ok ('checked {0} remote folder(s) under {1}/{2}' -f $webDirs.Count, $remoteRoot, $webRootName)

        $sent = 0
        $current = 0
        foreach ($f in $webFiles) {
            $dir = $f.Remote -replace '/[^/]+$', ''
            $name = ($f.Remote -split '/')[-1]
            $localSize = (Get-Item -LiteralPath $f.Local).Length
            # A folder that could not be listed comes back empty, so anything
            # still unknown is uploaded rather than assumed current.
            if ($remoteSizes.ContainsKey($dir) -and $remoteSizes[$dir].ContainsKey($name) -and
                $remoteSizes[$dir][$name] -eq $localSize) {
                $current++
                continue
            }
            Send-File -LocalPath $f.Local -Relative $f.Remote
            $sent++
            if ($sent % 25 -eq 0) { Write-Host ('       {0} uploaded so far' -f $sent) }
        }
        Write-Ok ('{0} web files uploaded, {1} already current under {2}{3}/{4}' -f $sent, $current, $baseUrl, $remoteRoot, $webRootName)

        Write-Step 'Confirming the DLL really sits at the site root'
        $localSize = (Get-Item $dll).Length
        $headers = & curl.exe -K $script:curlConfig -sS -I ('{0}{1}/CovenantMedia.dll' -f $baseUrl, $remoteRoot) 2>&1
        $remoteSize = $null
        foreach ($line in $headers) { if ($line -match '^Content-Length:\s*(\d+)') { $remoteSize = [int64]$Matches[1] } }
        if ($remoteSize -eq $localSize) { Write-Ok ('remote CovenantMedia.dll is {0:N0} bytes, same as the build' -f $remoteSize) }
        else { Write-Bad ('remote CovenantMedia.dll is {0} bytes but the build is {1}; the upload did not replace it' -f $remoteSize, $localSize) }

        $strayUrl = '{0}{1}/{2}/CovenantMedia.dll' -f $baseUrl, $remoteRoot, $webRootName
        # A missing file is the good outcome here, and curl reports that on stderr
        # with a non-zero exit code; keep PowerShell from treating it as fatal.
        $previousPreference = $ErrorActionPreference
        $ErrorActionPreference = 'Continue'
        $stray = & curl.exe -K $script:curlConfig -sS -I $strayUrl 2>$null
        $ErrorActionPreference = $previousPreference
        $global:LASTEXITCODE = 0
        $straySize = $null
        foreach ($line in $stray) { if ($line -match '^Content-Length:\s*(\d+)') { $straySize = [int64]$Matches[1] } }
        if ($straySize -eq $null) { Write-Ok 'no stray DLL under the web root' }
        else { Write-Warn ('a copy also sits at {0}; harmless, but delete it so a wrong path cannot hide a failed upload' -f $strayUrl) }

        Write-Step 'Bringing the site back online (this restarts the application)'
        Remove-Remote -Relative 'app_offline.htm'
        Start-Sleep -Seconds $PauseSeconds
        Write-Ok 'app_offline.htm removed; the next request starts the new build'

        # ------------------------------------------------------- database SQL
        # Runs after the new build is live, so any row a script inserts is read
        # by the code that expects it.
        Write-Step 'Applying database update SQL'
        if ($SkipSql) {
            Write-Warn 'database SQL skipped (-SkipSql)'
        }
        else {
            $connection = Get-EnvValue 'JC_SQL_CONNECTION'
            if ([string]::IsNullOrWhiteSpace($connection)) {
                Write-Warn 'JC_SQL_CONNECTION is not set, so no SQL was run. The app still applies its EF migrations on start-up; set the connection string in host-credentials.ps1 when a change needs raw SQL.'
            }
            else {
                $sqlFiles = @()
                if ($SqlScript) {
                    $scriptPath = Join-Path $root $SqlScript
                    if (-not (Test-Path $scriptPath)) { throw "No SQL file at $scriptPath." }
                    $sqlFiles = @(Get-Item $scriptPath)
                }
                else {
                    $sqlFiles = @(Get-ChildItem -Path $root -Filter 'database-update-*.sql' -File | Sort-Object Name)
                }

                if ($sqlFiles.Count -eq 0) {
                    Write-Ok 'no database-update-*.sql files to run'
                }
                elseif (-not (Get-Command sqlcmd.exe -ErrorAction SilentlyContinue)) {
                    Write-Bad 'sqlcmd.exe is not installed, so the database SQL was not run. Install the Microsoft sqlcmd utility, or run the file in the hosting panel.'
                }
                else {
                    $sql = ConvertFrom-SqlConnectionString $connection
                    $sqlArgs = @('-S', $sql.Server, '-d', $sql.Database, '-b', '-l', '60')
                    if ($sql.Integrated) { $sqlArgs += '-E' } else { $sqlArgs += @('-U', $sql.User) }
                    if ($sql.Encrypt) { $sqlArgs += '-N' }
                    if ($sql.TrustCertificate -or -not $sql.EncryptSpecified) { $sqlArgs += '-C' }
                    $previousSqlPassword = [Environment]::GetEnvironmentVariable('SQLCMDPASSWORD', 'Process')
                    if (-not $sql.Integrated) { $env:SQLCMDPASSWORD = $sql.Password }
                    try {
                        foreach ($sqlFile in $sqlFiles) {
                            Write-Host ('    sqlcmd -S {0} -d {1} -i {2}' -f $sql.Server, $sql.Database, $sqlFile.Name)
                            & sqlcmd.exe @sqlArgs -i $sqlFile.FullName 2>&1 | Out-String | Write-Host
                            if ($LASTEXITCODE -ne 0) { Write-Bad ('{0} did not apply cleanly (sqlcmd exit {1})' -f $sqlFile.Name, $LASTEXITCODE) }
                            else { Write-Ok ('{0} applied' -f $sqlFile.Name) }
                        }
                    }
                    finally {
                        if ($null -ne $previousSqlPassword) { $env:SQLCMDPASSWORD = $previousSqlPassword }
                        else { Remove-Item Env:SQLCMDPASSWORD -ErrorAction SilentlyContinue }
                    }
                }
            }
        }

        # ------------------------------------------------- leftover cleanup
        # Earlier manual uploads kept leaving update zips and read-me notes in the
        # site root, where they waste space and nothing ever requests them. This
        # stage removes only files that are clearly not part of the site:
        #   - root-level files only; folders are never touched
        #   - never a file this deploy just uploaded
        #   - never live configuration or anything the app loads by name
        #   - only the extensions an update archive or note has (.zip/.txt/.md/
        #     .html/.htm); everything else, known or unknown, is left alone
        # A failed delete is only a warning: leftovers are harmless and must not
        # turn a good deploy red.
        Write-Step 'Removing leftover update archives and stray notes from the site root'
        if ($SkipCleanup) {
            Write-Warn 'leftover cleanup skipped (-SkipCleanup)'
        }
        else {
            $protectedNames = @('appsettings.json', 'appsettings.Development.json',
                'appsettings.Production.json', 'web.config', 'app_offline.htm',
                'dotnet-tools.json', 'host-credentials.ps1', 'host-credentials.example.ps1',
                # The app unpacks this at start-up; it must survive a normal deploy too.
                'skia-native.zip')
            $shippedNames = @{}
            foreach ($f in $files) {
                if ($f.Remote -notlike "$webRootName/*") { $shippedNames[$f.Remote.ToLowerInvariant()] = $true }
            }
            $leftoverExtensions = @('.zip', '.txt', '.md', '.html', '.htm')

            $rootUrl = '{0}{1}/' -f $baseUrl, $remoteRoot
            $previous = $ErrorActionPreference
            $ErrorActionPreference = 'Continue'
            try { $raw = & curl.exe -K $script:curlConfig -sS --connect-timeout 15 --max-time 120 $rootUrl 2>$null | Out-String }
            finally { $ErrorActionPreference = $previous; $global:LASTEXITCODE = 0 }

            $candidates = @()
            foreach ($line in ($raw -split "`r?`n")) {
                if ($line -notmatch '^\s*\S+\s+\S+\s+(?<dir><DIR>|(?<size>\d+))\s+(?<name>.+?)\s*$') { continue }
                if ($Matches['dir'] -eq '<DIR>') { continue }
                $name = $Matches['name'].Trim()
                $lower = $name.ToLowerInvariant()
                if ($protectedNames -contains $lower) { continue }
                if ($shippedNames.ContainsKey($lower)) { continue }
                $ext = [System.IO.Path]::GetExtension($lower)
                if ($leftoverExtensions -notcontains $ext) { continue }
                # a quote or control character cannot be sent safely in an FTP command
                if ($name -match '[\"\x00-\x1f]') { Write-Warn ('leaving {0} alone: its name cannot be deleted over FTP' -f $name); continue }
                $candidates += [pscustomobject]@{ Name = $name; Size = [int64]$Matches['size']; Extension = $ext }
            }

            if ($candidates.Count -eq 0) {
                Write-Ok 'no leftover archives or stray notes in the site root'
            }
            else {
                $foundBytes = [int64]0
                foreach ($c in $candidates) { $foundBytes += $c.Size }
                Write-Ok ('{0} leftover file(s) found, {1:N1} MB' -f $candidates.Count, ($foundBytes / 1MB))
                $removed = 0
                $freed = [int64]0
                foreach ($e in ($candidates | Sort-Object Name)) {
                    $cmd = 'DELE ' + $remoteRoot + '/' + $e.Name
                    if ($transfer -eq 'sftp') { $cmd = 'rm "' + $remoteRoot + '/' + $e.Name + '"' }
                    $code = Invoke-Remote @('-Q', $cmd, $rootUrl)
                    if ($code -eq 0) {
                        $removed++
                        $freed += $e.Size
                        Write-Ok ('removed {0} ({1:N1} MB, {2} not part of the build)' -f $e.Name, ($e.Size / 1MB), $e.Extension)
                    }
                    else {
                        Write-Warn ('could not remove {0} (curl {1}); it is harmless and can be deleted from the hosting panel' -f $e.Name, $code)
                    }
                }
                if ($removed -gt 0) { Write-Ok ('{0} of {1} removed, {2:N1} MB freed' -f $removed, $candidates.Count, ($freed / 1MB)) }
            }
        }
    }

    # --------------------------------------------------- retired static files
    # The sitemap and robots file are generated by the application now. A copy left in wwwroot would be
    # served first and keep advertising the old address, so exactly these two names are removed.
    Write-Step 'Removing the retired static sitemap.xml and robots.txt from wwwroot'
    foreach ($name in @('sitemap.xml', 'robots.txt')) {
        $code = Remove-Remote ('{0}/{1}' -f $webRootName, $name)
        if ($code -eq 0) { Write-Ok ('removed {0}; the application serves it now' -f $name) }
        else { Write-Warn ('{0} was not there to remove (curl {1})' -f $name, $code) }
    }

    # ------------------------------------------------------- verification
    $site = Resolve-SiteUrl $SiteUrl
    Write-Step ("Verifying {0} over HTTP" -f $site)

    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    $pageOk = $false
    while ((Get-Date) -lt $deadline) {
        try {
            $body = Get-CurlText ('{0}/?deploycheck={1}' -f $site, (Get-Random))
            $hasCss = $body -match '/css/refresh\.css'
            # The social links are inline SVGs, so look for that markup rather than
            # an <img src="...instagram-app.svg"> that the templates no longer emit.
            $hasIcon = $body -match 'class="social-icon"|class="social-apps'
            if ($hasCss -and $hasIcon) { $pageOk = $true; break }
            $cssWord = 'no'; if ($hasCss) { $cssWord = 'yes' }
            $iconWord = 'no'; if ($hasIcon) { $iconWord = 'yes' }
            Write-Host ('    waiting: refresh.css {0}, social icon {1}' -f $cssWord, $iconWord)
        }
        catch { Write-Host ('    waiting: {0}' -f $_.Exception.Message) }
        Start-Sleep -Seconds 10
    }
    if ($pageOk) { Write-Ok 'homepage links /css/refresh.css and the social app icons' }
    else { Write-Bad 'homepage does not reference refresh.css + the social icons, so the old build is still running' }

    Write-Step 'Checking the database schema the new build reports'
    try {
        $healthRaw = Get-CurlText ('{0}/health?deploycheck={1}' -f $site, (Get-Random))
        $health = $healthRaw | ConvertFrom-Json
        if ($health.schema -eq 'current') {
            Write-Ok 'database reachable and schema current, so every migration in this build is applied'
        }
        elseif ($health.database -ne 'ok') {
            Write-Bad ('the application cannot reach its database ({0}), so nothing is reading or writing data' -f $health.database)
        }
        else {
            Write-Bad ('migrations did not apply: {0} still pending ({1}). The site is up on the old schema.' -f $health.pendingMigrations, $health.note)
        }
    }
    catch {
        Write-Bad ('/health did not answer, so the migration outcome is unknown (is this build uploaded?): {0}' -f $_.Exception.Message)
    }

    Write-Step 'Checking the generated sitemap and podcast feed'
    try {
        $sitemap = Get-CurlText ('{0}/sitemap.xml?deploycheck={1}' -f $site, (Get-Random))
        if ($sitemap -match '/Services/Details/' -and $sitemap -match '<lastmod>') { Write-Ok 'sitemap.xml is generated and lists published messages' }
        else { Write-Bad 'sitemap.xml is not the generated one; a static copy is probably still in wwwroot' }
        $feed = Get-CurlText ('{0}/podcast.xml?deploycheck={1}' -f $site, (Get-Random))
        if ($feed -match '<rss' -and $feed -match '<itunes:category') { Write-Ok 'podcast.xml is served as an iTunes-compatible RSS feed' }
        else { Write-Bad 'podcast.xml did not return the expected RSS feed' }
    }
    catch { Write-Bad ('the sitemap or podcast feed could not be fetched: {0}' -f $_.Exception.Message) }

    $assets = @(
        @{ Path = '/css/refresh.css'; File = (Join-Path $root 'wwwroot\css\refresh.css') },
        @{ Path = '/images/instagram-app.svg'; File = (Join-Path $root 'wwwroot\images\instagram-app.svg') },
        @{ Path = '/images/youtube-app.svg'; File = (Join-Path $root 'wwwroot\images\youtube-app.svg') },
        @{ Path = '/images/facebook-app.svg'; File = (Join-Path $root 'wwwroot\images\facebook-app.svg') }
    )
    foreach ($a in $assets) {
        $tmp = Join-Path $env:TEMP ('jc-asset-' + [guid]::NewGuid() + '.bin')
        try {
            $code = Save-CurlFile ('{0}{1}?v={2}' -f $site, $a.Path, (Get-Random)) $tmp
            if ($code -ne 0) { throw ('curl exit {0}' -f $code) }
            $len = (Get-Item $tmp).Length
            $remoteHash = Get-Sha256 $tmp
            if ((Test-Path $a.File) -and $remoteHash -eq (Get-Sha256 $a.File)) {
                Write-Ok ('{0} served {1:N0} bytes, matches the local file' -f $a.Path, $len)
            }
            else {
                $localNote = 'missing locally'
                if (Test-Path $a.File) { $localNote = ('{0:N0} bytes locally' -f (Get-Item $a.File).Length) }
                Write-Bad ('{0} does not match the local file (served {1:N0} bytes, sha256 {2}; {3})' -f $a.Path, $len, $remoteHash.Substring(0, 12), $localNote)
            }
        }
        catch { Write-Bad ('{0} could not be fetched: {1}' -f $a.Path, $_.Exception.Message) }
        finally { if (Test-Path $tmp) { Remove-Item $tmp -Force } }
    }
}
finally {
    if ($script:curlConfig -and (Test-Path $script:curlConfig)) { Remove-Item $script:curlConfig -Force }
    Pop-Location
}

Write-Host ''
if ($script:failures.Count -eq 0) {
    Write-Host 'DEPLOYMENT VERIFIED: the new build and assets are being served.' -ForegroundColor Green
    exit 0
}
Write-Host ('DEPLOYMENT NOT VERIFIED ({0} problem(s)):' -f $script:failures.Count) -ForegroundColor Red
$script:failures | ForEach-Object { Write-Host ('  - {0}' -f $_) -ForegroundColor Red }
exit 1
