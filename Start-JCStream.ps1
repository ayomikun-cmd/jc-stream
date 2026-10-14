# Run from PowerShell. Requires .NET 10 and a reachable SQL Server instance.
param([string]$ConnectionString = 'Server=(localdb)\CovenantMediaDev;Database=CovenantMedia;Trusted_Connection=True;TrustServerCertificate=True;Connect Timeout=60', [int]$Port = 5041)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$env:ConnectionStrings__MediaDatabase=$ConnectionString
$secret=Read-Host 'Choose the media-admin password for this session' -AsSecureString
$env:Admin__Password=[System.Net.NetworkCredential]::new('', $secret).Password
if([string]::IsNullOrWhiteSpace($env:Admin__Password)){throw 'An admin password is required.'}
$env:ASPNETCORE_ENVIRONMENT='Development'
try {
 dotnet restore
 if($LASTEXITCODE -ne 0){throw 'Package restore failed.'}
 dotnet run --no-launch-profile -- --migrate
 if($LASTEXITCODE -ne 0){throw 'Database setup failed. Check the connection string and SQL Server.'}
 Write-Host "Open http://localhost:$Port - Media team username: media-admin"
 dotnet run --no-launch-profile --urls "http://localhost:$Port"
} finally { Remove-Item Env:Admin__Password -ErrorAction SilentlyContinue }

