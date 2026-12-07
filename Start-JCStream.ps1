# Run from PowerShell. Requires the .NET 10 SDK and a reachable Postgres database (the site uses Neon).
# The connection string comes from DATABASE_URL, from .env.local (written by `vercel env pull`), or -DatabaseUrl.
param([string]$DatabaseUrl = $env:DATABASE_URL, [int]$Port = 5041)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot

if([string]::IsNullOrWhiteSpace($DatabaseUrl)){
 $envFile = Join-Path $PSScriptRoot '.env.local'
 if(Test-Path $envFile){
  $line = Get-Content -LiteralPath $envFile | Where-Object { $_ -match '^\s*DATABASE_URL\s*=' } | Select-Object -First 1
  if($line){ $DatabaseUrl = ($line -replace '^\s*DATABASE_URL\s*=\s*','').Trim().Trim('"').Trim("'") }
 }
}
if([string]::IsNullOrWhiteSpace($DatabaseUrl)){
 throw 'No database configured. Set DATABASE_URL to your Postgres URL (or pass -DatabaseUrl). Neon shows it in the project dashboard.'
}
$env:DATABASE_URL=$DatabaseUrl
$env:ConnectionStrings__MediaDatabase=$null

$secret=Read-Host 'Choose the media-admin password for this session' -AsSecureString
$env:Admin__Password=[System.Net.NetworkCredential]::new('', $secret).Password
if([string]::IsNullOrWhiteSpace($env:Admin__Password)){throw 'An admin password is required.'}
$env:ASPNETCORE_ENVIRONMENT='Development'
try {
 dotnet restore
 if($LASTEXITCODE -ne 0){throw 'Package restore failed.'}
 dotnet run --no-launch-profile -- --migrate
 if($LASTEXITCODE -ne 0){throw 'Database setup failed. Check DATABASE_URL and that the Postgres host is reachable.'}
 Write-Host "Open http://localhost:$Port - Media team username: media-admin"
 dotnet run --no-launch-profile --urls "http://localhost:$Port"
} finally { Remove-Item Env:Admin__Password -ErrorAction SilentlyContinue }
