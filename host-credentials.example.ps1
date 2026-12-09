# TEMPLATE ONLY - no real values here. Copy this file to host-credentials.ps1 and
# fill in the address. backup.ps1 and scripts/uptime-check.ps1 read it.
#
# The site is deployed by pushing to main; Vercel builds and releases it. There is
# no FTP upload step, so no FTP host, user or password is needed.
#
# host-credentials.ps1 is listed in .gitignore. I never print its contents.

# --- the public address, used by backup.ps1 and the uptime check ---
$env:JC_SITE_URL = 'https://jesuscovenant.vercel.app'
