# Uploads recorded-service audio into App_Data/recordings on the site, which is
# where the app serves /recordings/{file} from. Skips files already on the server
# with the same size.
[CmdletBinding()]
param([string]$LocalDir = 'publish\recordings-2026-11-19\App_Data\recordings')

# curl writes progress and "directory missing" notes to stderr, which PowerShell
# would otherwise treat as a terminating error; failures are caught by exit code.
$ErrorActionPreference = 'Continue'
. (Join-Path $PSScriptRoot 'host-credentials.ps1')

$siteRoot = if ($env:JC_REMOTE_ROOT) { $env:JC_REMOTE_ROOT.TrimEnd('/') } else { '/site1' }
$ftpBase = 'ftp://{0}:21' -f $env:JC_FTP_HOST
$cfg = Join-Path $env:TEMP ('jc-rec-' + [guid]::NewGuid() + '.curl')
Set-Content -LiteralPath $cfg -Encoding ASCII -Value @('silent', 'show-error', ('user = "{0}:{1}"' -f $env:JC_FTP_USER, $env:JC_FTP_PASS))

function Encode-Path([string]$p) {
    return (($p -split '/' | ForEach-Object { [uri]::EscapeDataString($_) }) -join '/')
}

$remoteDir = 'App_Data/recordings'
$listing = @{}
$url = '{0}{1}/{2}/' -f $ftpBase, $siteRoot, (Encode-Path $remoteDir)
$out = ''
& curl.exe -K $cfg --connect-timeout 10 --max-time 90 $url 2>$null | Out-Null
if ($LASTEXITCODE -eq 0) { $out = & curl.exe -K $cfg --connect-timeout 10 --max-time 90 $url 2>$null | Out-String }
foreach ($line in ($out -split "`r?`n")) {
    if ($line -match '^\s*\S+\s+\S+\s+(?<dir><DIR>|(?<size>\d+))\s+(?<name>.+?)\s*$') {
        if ($Matches['dir'] -ne '<DIR>') { $listing[$Matches['name']] = [long]$Matches['size'] }
    }
}
Write-Host ('remote {0} already holds {1} file(s)' -f $remoteDir, $listing.Count)

$files = Get-ChildItem -LiteralPath $LocalDir -File
$up = 0
foreach ($f in $files) {
    if ($listing[$f.Name] -eq $f.Length) { Write-Host ("    current: {0}" -f $f.Name); continue }
    $u = '{0}{1}/{2}/{3}' -f $ftpBase, $siteRoot, (Encode-Path $remoteDir), [uri]::EscapeDataString($f.Name)
    & curl.exe -K $cfg --ftp-create-dirs --connect-timeout 20 --max-time 1800 -T $f.FullName $u 2>$null | Out-Null
    if ($LASTEXITCODE -ne 0) { throw ("upload failed (curl {0}) for {1}" -f $LASTEXITCODE, $f.Name) }
    $up++
    Write-Host ("    uploaded: {0} ({1:N1} MB)" -f $f.Name, ($f.Length / 1MB))
}
Remove-Item -LiteralPath $cfg -Force -ErrorAction SilentlyContinue
Write-Host ('{0} uploaded, {1} already current' -f $up, ($files.Count - $up))
