# Backups and uptime

Everything the church has published lives on the Vercel site and its accounts: Neon Postgres holds services,
gallery albums, testimonies, requests and settings, and the Vercel Blob store holds the uploaded audio,
photos and posters. A deploy never deletes uploads, but that also means there is exactly one copy of them.
This is how to keep a second copy and know when the site is down.

## A full backup

Two ways to the same zip:

- **From the panel:** sign in to `/Admin`, open **Backups**, and press **Download full backup (.zip)**.
- **From this PC, unattended:**

  ```powershell
  $env:JC_SITE_URL = 'https://jesuscovenant.vercel.app'
  $env:JC_ADMIN_USERNAME = 'media-admin'
  $env:JC_ADMIN_PASSWORD = '<the media team password>'
  powershell -ExecutionPolicy Bypass -File .\backup.ps1
  ```

  It saves `backups\jc-stream-backup-<date>.zip` and keeps the newest 8. Pass `-OutDir` to write
  somewhere else (for example a OneDrive folder) and `-Keep 12` to hold more.

The zip contains:

| Entry | What it is |
| --- | --- |
| `content.json` | Every table: services and transcripts, speakers, series, gallery albums and photos, pastoral notes, testimonies, care requests, events, giving accounts, ministries, bulletins, subscribers, theme, settings. |
| `App_Data/recordings/` | Uploaded sermon MP3s. |
| `App_Data/Gallery/` | Gallery photos (uploaded ones, after WebP optimisation). |
| `wwwroot/images/messages/` | Replay posters (copied from the media store). |
| `manifest.json` | When it was made and how many rows and files it holds. |

Replay posters are kept only in the media store: Vercel Blob in production. No poster file is committed
under `wwwroot/images/messages`, and `/images/messages/{file}` always reads the store, so a poster that
is replaced there shows straight away.

**Keep it private.** It contains drafts, transcripts and people's prayer and care requests. Never put it
in the repository (the `backups/` folder is ignored) and never share a link to it.

Run it at least monthly, and straight after a big upload (a convention, a thanksgiving service).

## Restoring

1. **Database.** The hosting control panel has SQL Server backup/restore. That is the complete route:
   restore the database from its most recent backup.
2. **If there is no database backup**, use the zip's `content.json` on an empty database:

   ```powershell
   dotnet .\CovenantMedia.dll --import-content .\content.json
   ```

   This restores speakers, series, services (including audio links and transcripts), gallery albums with
   their photos, and pastoral notes. It refuses to run against a database that already has content, so
   empty it first. Other tables (testimonies, requests, events, settings) are in `content.json` as a
   reference and must be re-entered if no SQL backup exists.

   Gallery photos are pointed at files that really exist in the media store. An older backup names
   pictures such as `worship.jpg` that used to sit in `wwwroot/images`; the import finds the same picture
   in the store (a WebP under the same name counts), and copies it from `wwwroot/images` when it is only
   there. Any photo with no file anywhere is listed on screen, because its album page will show a gap.
3. **Files.** Copy the zip's `App_Data/recordings`, `App_Data/Gallery` and `wwwroot/images/messages`
   folders back to the same paths on the hosting account.
4. **Gallery entries missing** after a restore: `/Admin/Gallery` → *Recover photos from the gallery
   folder* rebuilds entries from the files on disk. Then open **Replays** and re-attach any sermon audio
   the panel flags.

`App_Data/gallery-albums.json` is the gallery manifest: it lists each album's date, description, visibility
and photos, so a restore can rebuild the gallery. It is only a record, not the live gallery. After edits in
**Admin → Gallery**, refresh it so the file matches the site:

```powershell
dotnet .\CovenantMedia.dll --export-gallery-manifest .\App_Data\gallery-albums.json
```

The command refuses to overwrite a file, so write to a new name and replace the old one when it looks right.

## Uptime

`/health` answers `200` when the app runs, the database is reachable and the schema is current, and `503`
otherwise. Two layers are worth having:

- **On this PC:** `scripts\uptime-check.ps1` writes one line per check to `scripts\uptime.log` and exits
  non-zero when the site is unhealthy. `scripts\schedule-tasks.ps1` creates the two tasks for you: the
  health check every 15 minutes, and `scripts\backup-scheduled.ps1` for a full backup every Sunday at
  06:00. It needs no administrator rights and can be run again safely.

  ```powershell
  powershell -ExecutionPolicy Bypass -File .\scripts\schedule-tasks.ps1
  ```

  Task Scheduler can email or notify on a non-zero exit.
- **Outside the building:** a free external monitor (for example an uptime service that pings
  `https://<site>/health` every five minutes) catches the case where this PC is off or the host is down.
  Point it at `/health`, not the homepage, so a database failure is reported too.

## What is monitored already

- The deploy script verifies the build, the schema, the generated sitemap and the podcast feed over HTTP
  before it reports `DEPLOYMENT VERIFIED`.
- `/Admin/Insights` shows anonymous page and player counts kept on the server, so a page that suddenly
  stops being visited is visible.
