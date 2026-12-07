# One-off diagnostic: report the Postgres host, port and database name the app will use, and whether this
# machine can open a TCP connection to that host. The password never leaves this script: only the host, port,
# database name and the result of the connection test are printed.
param([string]$DatabaseUrl = $env:DATABASE_URL)

$ErrorActionPreference = 'Stop'

if ([string]::IsNullOrWhiteSpace($DatabaseUrl)) {
    $envFile = Join-Path $PSScriptRoot '.env.local'
    if (Test-Path $envFile) {
        $line = Get-Content -LiteralPath $envFile | Where-Object { $_ -match '^\s*DATABASE_URL\s*=' } | Select-Object -First 1
        if ($line) { $DatabaseUrl = ($line -replace '^\s*DATABASE_URL\s*=\s*','').Trim().Trim('"').Trim("'") }
    }
}
if ([string]::IsNullOrWhiteSpace($DatabaseUrl)) { 'no DATABASE_URL: pass -DatabaseUrl or set the variable'; exit 1 }

$hostOnly = $null; $port = 5432; $database = $null
if ($DatabaseUrl -match '^postgres(ql)?://') {
    $uri = [Uri]$DatabaseUrl
    $hostOnly = $uri.Host
    $port = if ($uri.Port -gt 0) { $uri.Port } else { 5432 }
    $database = $uri.AbsolutePath.Trim('/')
} else {
    # A key=value connection string: Host=…;Port=…;Database=…
    $find = {
        param($pattern)
        foreach ($piece in ($DatabaseUrl -split ';')) {
            if ($piece -match "^\s*(?i)$pattern\s*=\s*(?<v>.+?)\s*$") { return $Matches['v'] }
        }
        return $null
    }
    $hostOnly = & $find 'Host|Server'
    $configuredPort = & $find 'Port'
    if ($configuredPort) { $port = [int]$configuredPort }
    $database = & $find 'Database|Initial Catalog'
}
if ([string]::IsNullOrWhiteSpace($hostOnly)) { 'could not read the host from DATABASE_URL'; exit 1 }

"server-host: $hostOnly"
"server-port: $port"
"database: $database"
"tls: the app connects with sslmode=require"

$tcp = New-Object System.Net.Sockets.TcpClient
try {
    $ok = $tcp.ConnectAsync($hostOnly, $port).Wait(10000)
    if ($ok -and $tcp.Connected) { "tcp-$port-reachable: yes" } else { "tcp-$port-reachable: no" }
}
catch { "tcp-$port-reachable: no ($($_.Exception.GetType().Name))" }
finally { $tcp.Dispose() }

# A refused connect to a Neon host usually means a firewall or a bad host name, not a wrong password:
# Postgres only sees the password after TCP and TLS succeed.
