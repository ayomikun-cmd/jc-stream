# Hosted website maintenance

The site is live at https://rccgjc-001-site1.htempurl.com/. Adding rccgjc.org to the hosting panel does not register or purchase the domain. Purchase it from a registrar first, then set the registrar's nameservers to NS1.SITE4NOW.NET, NS2.SITE4NOW.NET and NS3.SITE4NOW.NET. Add the verified name to AllowedHosts, enable its SSL certificate and test HTTPS before sharing it.

## Installing this update

Upload JC-Stream-Improvements.zip to /site1 and extract there. This update excludes appsettings files, web.config and App_Data: your hosted passwords, configuration and uploaded albums remain in place. If the host refuses to replace a running DLL, stop the site in its settings, extract the update and turn it back on. Do not upload the Private-Backups folder.

## Moving existing laptop services

Run Transfer-HostedContent.ps1 from the outputs folder on your laptop. It saves a private JSON backup before asking privately for your SQL password. It imports only into empty hosted content tables, in one transaction. It preserves publication/live flags, recordings, transcripts and drafts, and remaps speaker/series relationships. Hosted service IDs may differ from laptop IDs. A second run refuses to duplicate content. If the local live service is no longer broadcasting, turn its live flag off in Admin.

## Gallery and database backups

Before each update and after adding important content, use SmarterASP's database backup/export controls to save a copy of the hosted SQL database. Download /site1/App_Data/Gallery through the file manager, including albums.json and every photo. Keep copies outside /site1 and outside publicly served folders, preferably on a second device. These are manual backups; scheduled backups and a restore drill are not yet configured. A services JSON export does not include Gallery photos or database migration history.

## English and Yoruba messages

Set OpenAI:ApiKey privately in the hosted appsettings.Production.json (or OpenAI__ApiKey in hosting environment settings). Never send the key in chat. In Admin, edit a service and save first. Under Create a short message, upload a representative English/Yoruba audio clip smaller than 25 MB, accept the processing notice and generate a private draft. Review Yoruba wording, names and Scripture references before copying approved text into the public description. Generation incurs provider charges. Automatic whole-service processing is not configured, and Yoruba accuracy must be checked with an actual church recording.

## Phone and live playback checks

Test Home, Gallery, Watch and Listen on a real phone over Wi-Fi and mobile data. Check portrait/landscape, tap brightness, menu, playback after returning from another tab, and a stopped broadcast. Listen has a larger buffer and a video-feed fallback, but a fresh live test is still needed to confirm whether the audio interruptions are resolved. Streaming media and admin pages are never cached for offline use.
