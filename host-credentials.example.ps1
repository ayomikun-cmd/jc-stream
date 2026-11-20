# TEMPLATE ONLY - no real values here. Copy this file to host-credentials.ps1,
# fill in the real values, and give me the go-ahead. deploy.ps1 is then run like:
#
#   powershell -ExecutionPolicy Bypass -Command ". '.\host-credentials.ps1'; & '.\deploy.ps1' -DryRun"
#
# host-credentials.ps1 is ignored by the deploy package and listed in .gitignore.
# I never print the contents of the file; the values only ever exist in the
# PowerShell process that runs the deploy.

# --- required: FTP / FTPS / SFTP details from SmarterASP ---
# Control Panel -> Websites -> your site -> "rccgjc-001" (or FTP Accounts).
$env:JC_FTP_HOST = 'ftp.example.com'
$env:JC_FTP_USER = 'site1user'
$env:JC_FTP_PASS = 'your-password'
$env:JC_SITE_URL = 'https://rccgjc-001-site1.htempurl.com'

# --- optional, defaults already match this site ---
# $env:JC_FTP_PORT      = '21'
# $env:JC_TRANSFER      = 'ftp'      # ftp | ftps (explicit TLS) | sftp
# $env:JC_REMOTE_ROOT   = '/site1'   # folder holding CovenantMedia.dll
# $env:JC_WEB_ROOT      = 'wwwroot'
# $env:JC_SFTP_INSECURE = '0'

# --- optional: only if the host allows remote SQL from this computer ---
# Lets me run database-update-*.sql for you instead of you using the panel.
# $env:JC_SQL_CONNECTION = 'Server=tcp:sqlXXXX.smarterasp.net,1433;Database=xxxx;User Id=xxxx;Password=xxxx;Encrypt=True;TrustServerCertificate=True'
