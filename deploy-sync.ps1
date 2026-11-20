# Syncs wwwroot (and any other folder) to the site over FTP without re-uploading
# files whose size already matches. One directory listing per remote folder, and
# every URL segment is percent-encoded, so names with spaces or other characters
# do not break curl.
[CmdletBinding()]
param(
    [string]$LocalRoot = 'publish\deploy\wwwroot',
    [string]$RemoteRoot = 'wwwroot'
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'host-credentials.ps1')

$siteRoot = if ($env:JC_REMOTE_ROOT) { $env:JC_REMOTE_ROOT.TrimEnd('/') } else { '/site1' }
$ftpBase = 'ftp://{0}:21' -f $env:JC_FTP_HOST
$cfg = Join-Path $env:TEMP ('jc-sync-' + [guid]::NewGuid() + '.curl')
Set-Content -LiteralPath $cfg -Encoding ASCII -Value @('silent', 'show-error', ('user = "{0}:{1}"' -f $env:JC_FTP_USER, $env:JC_FTP_PASS))

function Encode-Path([string]$p) {
    return (($p -split '/' | ForEach-Object { [uri]::EscapeDataString($_) }) -join '/')
}

function Get-RemoteListing([string]$remoteDir) {
    $url = '{0}{1}/{2}' -f $ftpBase, $siteRoot, (Encode-Path $remoteDir)
    if (-not $url.EndsWith('/')) { $url += '/' }
    $map = @{}
    $out2 = & curl.exe -K $cfg --connect-timeout 10 --max-time 90 $url 2>&1 | Out-String
    foreach ($line in ($out2 -split "`r?`n")) {
        if ($line -match '^\s*\S+\s+\S+\s+(?<dir><DIR>|(?<size>\d+))\s+(?<name>.+?)\s*$') {
            $map[$Matches['name']] = if ($Matches['dir'] -eq '<DIR>') { -1 } else { [long]$Matches['size'] }
        }
    }
    return $map
}

$localFiles = Get-ChildItem -LiteralPath $LocalRoot -Recurse -File
$listings = @{}
$uploaded = 0; $same = 0
$failed = New-Object System.Collections.Generic.List[string]
$n = 0

foreach ($f in $localFiles) {
    $rel = $f.FullName.Substring((Resolve-Path $LocalRoot).Path.Length).TrimStart('\') -replace '\\', '/'
    $remoteRel = "$RemoteRoot/$rel"
    $dir = if ($remoteRel.Contains('/')) { $remoteRel.Substring(0, $remoteRel.LastIndexOf('/')) } else { '' }
    if (-not $listings.ContainsKey($dir)) { $listings[$dir] = Get-RemoteListing $dir }
    $name = $remoteRel.Substring($remoteRel.LastIndexOf('/') + 1)
    $remoteSize = $listings[$dir][$name]

    if ($null -ne $remoteSize -and $remoteSize -eq $f.Length) { $same++; continue }

    $url = '{0}{1}/{2}' -f $ftpBase, $siteRoot, (Encode-Path $remoteRel)
    & curl.exe -K $cfg --ftp-create-dirs --connect-timeout 15 --max-time 300 -T $f.FullName $url 2>&1 | Out-Null
    if ($LASTEXITCODE -ne 0) { $failed.Add(('{0} (curl {1})' -f $remoteRel, $LASTEXITCODE)) } else { $uploaded++ }
    $n++
    if ($n % 25 -eq 0) { Write-Host ('    progress: {0}/{1} checked, {2} uploaded, {3} already current' -f $n, $localFiles.Count, $uploaded, $same) }
}

Remove-Item -LiteralPath $cfg -Force -ErrorAction SilentlyContinue
Write-Host ('checked {0}: uploaded {1}, already current {2}, failed {3}' -f $localFiles.Count, $uploaded, $same, $failed.Count)
foreach ($x in $failed) { Write-Host "FAILED $x" -ForegroundColor Red }
if ($failed.Count -gt 0) { exit 1 }
