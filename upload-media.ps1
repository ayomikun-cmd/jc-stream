# Pushes the media already on this machine (App_Data/Gallery, App_Data/recordings, wwwroot/images/messages)
# into the project's Vercel Blob store, using the same keys the site reads ("gallery/", "recordings/", "messages/").
#
# No static secret is needed. This script runs outside Vercel, so it asks the Vercel CLI for a short-lived
# development OIDC token and hands it to the app as VERCEL_OIDC_TOKEN - the same credential the deployed site
# gets from the platform. A BLOB_READ_WRITE_TOKEN is still honoured if one exists, but nothing requires it.
param(
    [string]$Configuration = 'Release',
    [string]$Project = 'jesuscovenant',
    # Which folders to push this run, comma separated (folders=gallery,posters). Recordings are large, so they
    # are usually sent as their own run. A plain string because -File cannot pass an array.
    [string]$Folders = 'gallery,posters,recordings',
    # Mint a new token whenever the current one has less than this much life left. The dev token lives 12 hours
    # and each folder is a separate process, so this is what keeps a long run from dying on an expired token.
    [int]$RefreshBeforeMinutes = 30
)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

# .env.local is the gitignored file `vercel env pull` writes; the app reads these values from the environment.
function Read-EnvValue([string]$Name) {
    $file = Join-Path $PSScriptRoot '.env.local'
    if (-not (Test-Path -LiteralPath $file)) { return $null }
    foreach ($line in Get-Content -LiteralPath $file) {
        if ($line -match ('^\s*' + [regex]::Escape($Name) + '\s*=(.*)$')) {
            return $Matches[1].Trim().Trim('"').Trim("'")
        }
    }
    return $null
}

# Seconds since the epoch at which this JWT stops being accepted, or 0 when it cannot be read.
function Get-TokenExpiry([string]$Token) {
    if ([string]::IsNullOrWhiteSpace($Token)) { return 0 }
    try {
        $payload = ($Token.Split('.'))[1].Replace('-', '+').Replace('_', '/')
        switch ($payload.Length % 4) {
            2 { $payload += '==' }
            3 { $payload += '=' }
        }
        $claims = [System.Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($payload)) | ConvertFrom-Json
        return [long]$claims.exp
    }
    catch { return 0 }
}

# A dev token lives 12 hours, and `vercel env pull` leaves one behind in .env.local, so a token found there may
# already be dead - the Blob API answers those with 403 "Invalid token". Check the exp claim before trusting one.
function Test-OidcToken([string]$Token, [int]$SlackSeconds = 300) {
    return ((Get-TokenExpiry $Token) -gt ([DateTimeOffset]::UtcNow.ToUnixTimeSeconds() + $SlackSeconds))
}

function New-OidcToken {
    if (-not (Get-Command vercel -ErrorAction SilentlyContinue)) { return $null }
    try {
        $raw = (& vercel project token $Project --json 2>$null) -join "`n"
        $minted = ($raw | ConvertFrom-Json -ErrorAction Stop).token
        if (Test-OidcToken $minted) { return $minted }
        Write-Host 'The Vercel CLI returned a token that is missing or already expired.'
    }
    catch { Write-Host "The Vercel CLI did not return a token: $($_.Exception.Message)" }
    return $null
}

# The store id and access mode drive where uploads go; the app reads them from its configuration.
foreach ($name in @('BLOB_STORE_ID', 'BLOB_PUBLIC_BASE_URL', 'BLOB_ACCESS')) {
    if ([string]::IsNullOrWhiteSpace([Environment]::GetEnvironmentVariable($name))) {
        $value = Read-EnvValue $name
        if (-not [string]::IsNullOrWhiteSpace($value)) { Set-Item -Path "Env:$Name" -Value $value }
    }
}

$oidc = $env:VERCEL_OIDC_TOKEN
if (-not (Test-OidcToken $oidc)) {
    $fromFile = Read-EnvValue 'VERCEL_OIDC_TOKEN'
    if (Test-OidcToken $fromFile) { $oidc = $fromFile }
    else { $oidc = $null }
}
if (-not $oidc) {
    Write-Host "Asking the Vercel CLI for a short-lived OIDC token for $Project..."
    $oidc = New-OidcToken
}

$credential = 'the platform OIDC token'
if ($oidc) {
    $env:VERCEL_OIDC_TOKEN = $oidc
    $usingOidc = $true
}
else {
    # Only reachable when no valid OIDC token can be had: a pasted read-write token still works.
    $usingOidc = $false
    Remove-Item Env:VERCEL_OIDC_TOKEN -ErrorAction SilentlyContinue
    $staticToken = Read-EnvValue 'BLOB_READ_WRITE_TOKEN'
    if (-not [string]::IsNullOrWhiteSpace($staticToken)) {
        $env:BLOB_READ_WRITE_TOKEN = $staticToken
        $credential = 'a read-write token from .env.local'
    }
}
if (-not $usingOidc -and [string]::IsNullOrWhiteSpace($env:BLOB_READ_WRITE_TOKEN)) {
    throw 'No upload credential. Sign in with `vercel login` in this folder (the CLI then mints a short-lived OIDC token), or set VERCEL_OIDC_TOKEN. Nothing is uploaded without one.'
}
if ([string]::IsNullOrWhiteSpace($env:BLOB_STORE_ID) -and [string]::IsNullOrWhiteSpace($env:BLOB_PUBLIC_BASE_URL) -and [string]::IsNullOrWhiteSpace($env:BLOB_READ_WRITE_TOKEN)) {
    throw 'No Blob store configured. Set BLOB_STORE_ID (Vercel > Storage > jc-stream-files) in the environment or in .env.local.'
}

# Each folder is one long `dotnet --upload-media` call, so a single minted token has to cover the whole folder.
# Refresh before a folder starts when the current token is close to expiring (12 hours of audio-free comfort in
# practice, but a slow link or a re-run after a long pause should not be able to run into a dead token).
function Update-OidcToken {
    if (-not $usingOidc) { return }
    $minutesLeft = [int][math]::Floor(((Get-TokenExpiry $env:VERCEL_OIDC_TOKEN) - [DateTimeOffset]::UtcNow.ToUnixTimeSeconds()) / 60)
    if ($minutesLeft -gt $RefreshBeforeMinutes) { return }
    Write-Host "Refreshing the OIDC token (about $minutesLeft minute(s) left)..."
    $fresh = New-OidcToken
    if ($fresh) { $env:VERCEL_OIDC_TOKEN = $fresh }
    else { Write-Host 'Could not refresh; continuing with the token already in hand.' }
}

$dll = Join-Path $PSScriptRoot "bin/$Configuration/net10.0/CovenantMedia.dll"
if (-not (Test-Path $dll)) { throw "Build first: dotnet build -c $Configuration" }

# Not $folders: PowerShell variable names are case-insensitive, so that would collide with the -Folders parameter.
$targets = @(
    @{ Key = 'gallery'; Path = 'App_Data/Gallery'; Prefix = 'gallery/' },
    @{ Key = 'recordings'; Path = 'App_Data/recordings'; Prefix = 'recordings/' },
    @{ Key = 'posters'; Path = 'wwwroot/images/messages'; Prefix = 'messages/' }
)

$wanted = @($Folders.Split(',') | ForEach-Object { $_.Trim().ToLowerInvariant() } | Where-Object { $_ })
$known = @($targets | ForEach-Object { $_.Key })
$unknown = @($wanted | Where-Object { $known -notcontains $_ })
if ($unknown.Count) { throw "Unknown folder(s): $($unknown -join ', '). Use $($known -join ', ')." }

Write-Host "Uploading with $credential."
foreach ($folder in $targets) {
    if ($wanted -notcontains $folder.Key) { continue }
    $full = Join-Path $PSScriptRoot $folder.Path
    if (-not (Test-Path $full)) { Write-Host "skip $($folder.Path) (not present)"; continue }
    Update-OidcToken
    Write-Host "uploading $($folder.Path) -> $($folder.Prefix)"
    & dotnet $dll --upload-media $full $folder.Prefix
    if ($LASTEXITCODE -ne 0) { throw "Upload failed for $($folder.Path)." }
    # The token the app just used may have expired mid-run; the next folder starts with a fresh one.
    Update-OidcToken
}

Write-Host 'Done. /health should report storage "vercel-blob" with storageWritable true.'
