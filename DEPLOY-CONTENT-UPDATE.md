# RCCG Jesus Covenant update

The website source is updated and builds successfully. These packages are prepared, but have not been uploaded to SmarterASP yet.

The update covers unique public page titles and descriptions, the offline next-service display on Watch live, six distinct gallery captions and screen-reader descriptions, the pastor portrait on About, the three WhatsApp messages, and 14 compressed WebP photos. The footer includes a Media team sign-in link, and Install app is hidden when the site is running as an installed app. The 14 photos total about 3.1 MB in WebP instead of 23.6 MB in their original formats.

The transferred backup contains eight services, but none has an audio or video recording URL. The Messages search and speaker/series filters remain hidden until there are at least three recorded services. The three short pastoral messages are included separately in the Messages archive. A recording file or a stable public recording link is still needed to publish the first full service recording.

## Apply the update

1. Extract `JC-Stream-Database-Update-Tool.zip` on your computer. This package is for PowerShell on your computer; do not upload it to the website.
2. Open PowerShell and run the command below, changing only the folder path if you extracted the package somewhere else:

   ```powershell
   powershell.exe -NoProfile -ExecutionPolicy Bypass -File "C:\Users\HP\OneDrive\Desktop\JC Stream\JC-Stream-Database-Update-Tool\Setup-HostedDatabase.ps1"
   ```

3. Enter the SQL database password when prompted. Wait for `SUCCESS: Hosted database migrations completed.` This applies one new, one-time migration: it publishes the three supplied short messages and updates only the original gallery descriptions. It does not replace account settings or the transferred services.
4. In SmarterASP, stop the `rccgjc-001` app pool. In File Manager open `/site1`, upload and extract `JC-Stream-Website-Update.zip`, then start the app pool again. Do not upload or replace `appsettings.Production.json` or `web.config`.
5. Refresh `/Home/About`, `/Services`, `/Gallery`, and `/Live/Watch`. The pastor portrait should appear on the About page; the three short messages should appear under Messages.

If the migration script does not print its success line, stop there and share the error text without including the password.
