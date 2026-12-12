# Backups and uptime

Everything the church has published lives in two accounts: Neon Postgres holds the services, gallery albums,
testimonies, requests and settings, and a Vercel Blob store holds the uploaded audio, photos and posters. A
deploy never deletes uploads, so the store is the only copy of them. This is how to keep a second copy and how
to know when the site is down.

The earlier SmarterASP account is retired. Do not look for a database backup or an FTP folder there.

## A full backup

Two ways to the same zip:

- **From the panel:** sign in to `/Admin`, open **Backup** (`/Admin/Backup`), and press **Download full backup
  (.zip)**.
- **From this PC, unattended:**

  ```powershell
  $env:JC_SITE_URL = 'https://jesuscovenant.vercel.app'
  $env:JC_ADMIN_USERNAME = 'media-admin'
  $env:JC_ADMIN_PASSWORD = '<the media team password>'
  powershell -ExecutionPolicy Bypass -File .\backup.ps1
  ```

  It saves `backups\jc-stream-backup-<date>.zip` and keeps the newest 8. Pass `-OutDir` to write somewhere else
  (for example a OneDrive folder) and `-Keep 12` to hold more.

Both routes read the files from the media store, because the container has no disk of its own. The download
refuses to start when the site cannot list the store, so you never get a zip that quietly misses all the
uploads. The panel page says why when that happens.

The zip contains:

| Entry | What it is |
| --- | --- |
| `content.json` | Every table: services and transcripts, speakers, series, gallery albums and photos, pastoral notes, testimonies, care requests, events, giving accounts, ministries, pastor profiles, bulletins, subscribers, the theme and settings. |
| `App_Data/recordings/` | Uploaded sermon MP3s, from the store. |
| `App_Data/Gallery/` | Gallery photos, from the store (WebP ones after optimisation). |
| `wwwroot/images/messages/` | Replay posters, from the store. |
| `wwwroot/images/events/` | Event flyers, from the store. |
| `manifest.json` | When it was made, which store it read, and how many rows it holds. |

No poster is committed under `wwwroot/images/messages`. The site always reads a poster from the store, so a
replaced poster shows straight away.

**Keep it private.** It contains drafts, transcripts and people's prayer and care requests. Never put it in
the repository (the `backups/` folder is ignored) and never share a link to it.

Run it at least monthly, and straight after a big upload (a convention, a thanksgiving service).

## Restoring

Work in this order. A database restore needs no download, and a file restore needs no deploy.

1. **Database, from Neon.** Neon keeps a change history, so the fastest complete route is to roll the database
   back to an earlier minute. In the Neon console, open the project, select the branch, then
   **Postgres database → Backup & Restore → Restore from history**, and choose the time. Neon keeps the state
   from before the restore in its own branch, so you can go back if the chosen time is wrong. The history window
   is a project setting under **Settings → Postgres**: 6 hours on the free plan (up to 1 GB of changes), and up
   to 7 or 30 days on a paid plan. Nothing has to be deployed afterwards; the site reads the restored database
   on its next request.

2. **Database, from `content.json`,** when the moment you need is older than the history window. Use an empty
   database: build once, then run the command with the database variables set.

   ```powershell
   dotnet build -c Release
   dotnet .\bin\Release\net10.0\CovenantMedia.dll --import-content .\content.json
   ```

   It restores speakers, series and services (with audio links and transcripts) and stops with
   `Destination already contains content` if the database holds any of them. It also restores gallery albums
   with their photos and pastoral notes, but only when those two tables are empty. Events, giving accounts,
   ministries and pastor profiles are merged in: an existing row with the same title, account number or name is
   updated, not duplicated. Testimonies, care requests, bulletins, subscribers, the theme and settings are in
   `content.json` for reference only and must be typed in again. `--import-extras <file>` does the merged
   categories alone on a database that already has its services.

   Gallery photos are pointed at files that really exist in the store. An older backup names pictures such as
   `worship.jpg` that used to sit in `wwwroot/images`; the import finds the same picture in the store (a WebP
   under the same name counts), and copies it from `wwwroot/images` when it is only there. Any photo with no file
   anywhere is listed on screen, because its album page will show a gap.

3. **Files.** Unzip the backup over this folder, so the three media folders land on their usual paths, then send
   them to the store:

   ```powershell
   powershell -ExecutionPolicy Bypass -File .\upload-media.ps1 -Folders gallery,posters
   powershell -ExecutionPolicy Bypass -File .\upload-media.ps1 -Folders recordings
   ```

   The script sets the database and store variables and asks the Vercel CLI for a short-lived token, so it needs
   `vercel login` once. Recordings are large, so they go in their own run. A file already in the store is
   uploaded again, which is harmless.

4. **Gallery entries missing.** Open `/Admin/Gallery` and press *Recover photos from the gallery folder*. It
   reads the store, and puts files that no album lists into a new published album called "Recovered photos",
   up to 100 at a time. It takes `.jpg`, `.jpeg` and `.png` files only, so an optimised WebP photo needs its
   album restored from `content.json` instead. Then open **Replays** and re-attach any sermon audio the panel
   flags.

5. **Check.** Open `/health` and a service page, a gallery album and a replay. `/health` answers `200` only when
   the database is reachable, the schema is current and the store is writable.

`App_Data/gallery-albums.json` is the gallery manifest: it lists each album's date, description, visibility and
photos, so a restore can rebuild the gallery. It is only a record, not the live gallery. After edits in
**Admin → Gallery**, refresh it so the file matches the site:

```powershell
dotnet .\bin\Release\net10.0\CovenantMedia.dll --export-gallery-manifest .\App_Data\gallery-albums.json
```

The command refuses to overwrite a file, so write to a new name and replace the old one when it looks right. To
put the manifest's albums back, use `--adopt-gallery <manifest>`. It replaces an album's date, description,
visibility and address with the manifest's value, and adds photos it does not have; it never removes a photo.

## Uptime

`/health` answers `200` when the app runs, the database is reachable, the schema is current and the store is
writable, and `503` otherwise. The JSON names the part that failed. Two layers are worth having:

- **On this PC:** `scripts\uptime-check.ps1` writes one line per check to `scripts\uptime.log` and exits non-zero
  when the site is unhealthy. `scripts\schedule-tasks.ps1` creates the two tasks for you: the health check every
  15 minutes, and `scripts\backup-scheduled.ps1` for a full backup every Sunday at 06:00. It needs no
  administrator rights and can be run again safely.

  ```powershell
  powershell -ExecutionPolicy Bypass -File .\scripts\schedule-tasks.ps1
  ```

  Task Scheduler can notify you on a non-zero exit.
- **Outside the building:** a free external monitor catches the case where this PC is off or Vercel is down.
  UptimeRobot is a good fit: the free plan needs no card, checks every 5 minutes, and includes keyword checks.
  Sign up at https://dashboard.uptimerobot.com/sign-up and add one monitor:

  | Field | Value |
  | --- | --- |
  | Monitor type | Keyword |
  | URL | `https://jesuscovenant.vercel.app/health` |
  | Keyword | `"database":"ok"` — and tick the box that says the keyword must exist |
  | Interval | 5 minutes |
  | Alert contact | the media team's email address |

  Point it at `/health`, not the homepage. The homepage can answer while the database is down; `/health`
  answers `503` and names the failed part. A keyword monitor also catches a `200` that hides a broken schema or
  a store that cannot be written. Add a second monitor on the homepage only if you also want to know that the
  pages themselves load.

## What is watched already

- `/Admin/Insights` shows anonymous page and player counts kept on the server, so a page that suddenly stops
  being visited is visible.
- The backup page counts services, albums, photos, testimonies, requests and files in the store, so one glance
  shows whether a backup is complete.
- Vercel keeps the earlier deployment, and the Vercel dashboard can send it back to production in one click if
  a deploy breaks the site.
