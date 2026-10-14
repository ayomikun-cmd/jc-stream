JC Stream update — October 10, 2026

This website update includes Facebook Live and YouTube Live playback. Use the original church photos supplied; no face edits or AI image changes are included.

Important: Apply the database update before extracting the website update. It adds the album fields and monthly-theme scripture field required by this version, plus the prepared album/message content.

1. Extract JC-Stream-Database-Update-2026-10-10.zip in the JC Stream folder.
2. Open PowerShell in the extracted folder. Run:
   powershell.exe -NoProfile -ExecutionPolicy Bypass -File ".\Setup-HostedDatabase.ps1" -CheckOnly
3. If the check identifies the hosted database, run:
   powershell.exe -NoProfile -ExecutionPolicy Bypass -File ".\Setup-HostedDatabase.ps1"
   Enter the SQL database password when prompted. Wait for SUCCESS.
4. In SmarterASP, stop the website application pool. Upload JC-Stream-Website-Update-2026-10-10.zip into /site1 and extract it there, allowing the included files to be overwritten. Keep the site's existing appsettings.Production.json and web.config.
5. Start/recycle the application pool, then test the homepage, Gallery, Admin, and Watch Live.

For the Sunday Facebook test, stream to the church Facebook Page using the church's existing OBS setup. Once the public live post appears, copy its URL into Admin > Services > edit the service > Live video URL. Mark the service Published and Live now, save, and open Watch Live on a phone. Never paste the OBS stream key. Facebook may block its embedded player for some viewers; the page provides a link to watch on Facebook.

For YouTube, use the same steps with the public YouTube watch/live URL. OBS sends the stream directly to the chosen platform; the website uses the public playback URL.
