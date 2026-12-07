# Pushes the media already on this machine (App_Data/Gallery, App_Data/recordings, wwwroot/images/messages)
# into the project's Vercel Blob store, using the same keys the site reads ("gallery/", "recordings/", "messages/").
# Needs BLOB_READ_WRITE_TOKEN in the environment or in .env.local:
#   Vercel > Storage > jc-stream-files > Quickstart shows the token; add it as a project environment variable.
param([string]$Configuration = 'Release')
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

if ([string]::IsNullOrWhiteSpace($env:BLOB_READ_WRITE_TOKEN)) {
    $envFile = Join-Path $PSScriptRoot '.env.local'
    if (Test-Path $envFile) {
        $line = Get-Content -LiteralPath $envFile | Where-Object { $_ -match '^\s*BLOB_READ_WRITE_TOKEN\s*=' } | Select-Object -First 1
        if ($line) { $env:BLOB_READ_WRITE_TOKEN = ($line -replace '^\s*BLOB_READ_WRITE_TOKEN\s*=\s*','').Trim().Trim('"').Trim("'") }
    }
}
if ([string]::IsNullOrWhiteSpace($env:BLOB_READ_WRITE_TOKEN)) {
    throw 'Set BLOB_READ_WRITE_TOKEN first (Vercel > Storage > jc-stream-files > Quickstart). Nothing is uploaded without it.'
}

$dll = Join-Path $PSScriptRoot "bin/$Configuration/net10.0/CovenantMedia.dll"
if (-not (Test-Path $dll)) { throw "Build first: dotnet build -c $Configuration" }

$folders = @(
    @{ Path = 'App_Data/Gallery'; Prefix = 'gallery/' },
    @{ Path = 'App_Data/recordings'; Prefix = 'recordings/' },
    @{ Path = 'wwwroot/images/messages'; Prefix = 'messages/' }
)

foreach ($folder in $folders) {
    $full = Join-Path $PSScriptRoot $folder.Path
    if (-not (Test-Path $full)) { Write-Host "skip $($folder.Path) (not present)"; continue }
    Write-Host "uploading $($folder.Path) -> $($folder.Prefix)"
    & dotnet $dll --upload-media $full $folder.Prefix
    if ($LASTEXITCODE -ne 0) { throw "Upload failed for $($folder.Path)." }
}

Write-Host 'Done. /health should report storage "vercel-blob" with storageWritable true.'
