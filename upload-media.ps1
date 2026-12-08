# Pushes the media already on this machine (App_Data/Gallery, App_Data/recordings, wwwroot/images/messages)
# into the project's Vercel Blob store, using the same keys the site reads ("gallery/", "recordings/", "messages/").
#
# No static secret is needed. This script runs outside Vercel, so it asks the Vercel CLI for a short-lived
# development OIDC token and hands it to the app as VERCEL_OIDC_TOKEN - the same credential the deployed site
# gets from the platform. A BLOB_READ_WRITE_TOKEN is still honoured if one exists, but nothing requires it.
param(
    [string]$Configuration = 'Release',
    [string]$Project = 'jc-stream'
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

# The store id and access mode drive where uploads go; the app reads them from its configuration.
foreach ($name in @('BLOB_STORE_ID', 'BLOB_PUBLIC_BASE_URL', 'BLOB_ACCESS')) {
    if ([string]::IsNullOrWhiteSpace([Environment]::GetEnvironmentVariable($name))) {
        $value = Read-EnvValue $name
        if (-not [string]::IsNullOrWhiteSpace($value)) { Set-Item -Path "Env:$name" -Value $value }
    }
}

$credential = 'the platform OIDC token'
if ([string]::IsNullOrWhiteSpace($env:VERCEL_OIDC_TOKEN)) {
    $fromFile = Read-EnvValue 'VERCEL_OIDC_TOKEN'
    if (-not [string]::IsNullOrWhiteSpace($fromFile)) { $env:VERCEL_OIDC_TOKEN = $fromFile }
}
if ([string]::IsNullOrWhiteSpace($env:VERCEL_OIDC_TOKEN) -and (Get-Command vercel -ErrorAction SilentlyContinue)) {
    Write-Host "Asking the Vercel CLI for a short-lived OIDC token for $Project..."
    try {
        $raw = (& vercel project token $Project --json 2>$null) -join "`n"
        $token = ($raw | ConvertFrom-Json -ErrorAction Stop).token
        if (-not [string]::IsNullOrWhiteSpace($token)) { $env:VERCEL_OIDC_TOKEN = $token.Trim() }
    }
    catch { Write-Host "The Vercel CLI did not return a token: $($_.Exception.Message)" }
}
if ([string]::IsNullOrWhiteSpace($env:VERCEL_OIDC_TOKEN)) {
    # Only reachable when the CLI is missing or not signed in: a pasted read-write token still works.
    $staticToken = Read-EnvValue 'BLOB_READ_WRITE_TOKEN'
    if (-not [string]::IsNullOrWhiteSpace($staticToken)) {
        $env:BLOB_READ_WRITE_TOKEN = $staticToken
        $credential = 'a read-write token from .env.local'
    }
}
if ([string]::IsNullOrWhiteSpace($env:VERCEL_OIDC_TOKEN) -and [string]::IsNullOrWhiteSpace($env:BLOB_READ_WRITE_TOKEN)) {
    throw 'No upload credential. Sign in with `vercel login` in this folder (the CLI then mints a short-lived OIDC token), or set VERCEL_OIDC_TOKEN. Nothing is uploaded without one.'
}
if ([string]::IsNullOrWhiteSpace($env:BLOB_STORE_ID) -and [string]::IsNullOrWhiteSpace($env:BLOB_PUBLIC_BASE_URL) -and [string]::IsNullOrWhiteSpace($env:BLOB_READ_WRITE_TOKEN)) {
    throw 'No Blob store configured. Set BLOB_STORE_ID (Vercel > Storage > jc-stream-files) in the environment or in .env.local.'
}

$dll = Join-Path $PSScriptRoot "bin/$Configuration/net10.0/CovenantMedia.dll"
if (-not (Test-Path $dll)) { throw "Build first: dotnet build -c $Configuration" }

$folders = @(
    @{ Path = 'App_Data/Gallery'; Prefix = 'gallery/' },
    @{ Path = 'App_Data/recordings'; Prefix = 'recordings/' },
    @{ Path = 'wwwroot/images/messages'; Prefix = 'messages/' }
)

Write-Host "Uploading with $credential."
foreach ($folder in $folders) {
    $full = Join-Path $PSScriptRoot $folder.Path
    if (-not (Test-Path $full)) { Write-Host "skip $($folder.Path) (not present)"; continue }
    Write-Host "uploading $($folder.Path) -> $($folder.Prefix)"
    & dotnet $dll --upload-media $full $folder.Prefix
    if ($LASTEXITCODE -ne 0) { throw "Upload failed for $($folder.Path)." }
}

Write-Host 'Done. /health should report storage "vercel-blob" with storageWritable true.'
