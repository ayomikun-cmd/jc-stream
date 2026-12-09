# Hosted website maintenance

The site is live at https://jesuscovenant.vercel.app/.

It runs as a container on Vercel, its database is Neon Postgres, and its uploaded files (gallery photos,
sermon audio and replay posters) are in a Vercel Blob store.

The earlier SmarterASP account (`rccgjc-001-site1.htempurl.com`) is retired. Do not use its control panel,
its FTP address or the old FTP scripts. The old address is attached to the Vercel project only to send
visitors to the current address.

## Deploying a change

Push to `main` on GitHub. Vercel builds the container and deploys it. There is no zip to upload and no app
pool to stop.

1. Commit and push.
2. Wait for the deployment in the Vercel dashboard, or run `vercel ls --environment production`.
3. Open `/health`. It answers `200` when the app runs, the database is reachable, the schema is current and
   the media store is writable. `503` means one of those is wrong, and the JSON says which one.
4. If the deploy left `/health` at `503`, use the Vercel dashboard to send the previous deployment back to
   production, then read the build log.

Database migrations run at start-up, so a deploy that adds a column also adds it to Neon. A failed migration
is logged and reported by `/health`; it does not stop the site.

## Updating content without a deploy

Most content changes need no deployment. Use the admin pages, or run a command with the production
`DATABASE_URL` and the Blob variables set:

- `--upload-media <folder> gallery/` (or `messages/`, `recordings/`) puts files that are already on this
  machine into the store.
- `--adopt-gallery <manifest>` puts store photos into gallery albums, and updates an album's description
  when the manifest has different text.
- `--move-gallery-photo <file> <album title>` moves a photo the store already holds to another album.
- `--add-service`, `--set-theme`, `--export-content`, `--import-content`.

## Backups

Take one before a big change and once a month.

- **Everything at once:** `/Admin/Backups` downloads a zip with `content.json` and every stored audio file,
  gallery photo and poster. `backup.ps1` does the same from this machine to `backups/`.
- **Keep it private.** The zip holds drafts, transcripts and people's prayer and care requests. Never put
  it in the repository and never share a link to it.
- Neon keeps its own point-in-time history for the database. Use it to go back to an earlier hour, and use
  the zip when a table has to be rebuilt.

Restoring is described in BACKUP-AND-RESTORE.md.

## English and Yoruba messages

Set `OpenAI__ApiKey` in the Vercel project's environment variables. Never send the key in chat.

In Admin, edit a service and save it first. Under **Create a short message**, upload a representative
English or Yoruba audio clip smaller than 25 MB, accept the processing notice and generate a private draft.
Review Yoruba wording, names and Scripture references before copying approved text into the public
description. Generation incurs provider charges. Automatic whole-service processing is not configured.

## Phone, gallery and live playback checks

Test Home, Gallery, Watch and Listen on a real phone over Wi-Fi and mobile data. Check portrait and
landscape, tap brightness, the menu, playback after returning from another tab, and a stopped broadcast.
Listen has a larger buffer and a video-feed fallback, but a fresh live test is still needed to confirm
whether the audio interruptions are resolved. Streaming media and admin pages are never cached for offline
use.

## Files in this folder

- `backup.ps1` — downloads the full backup zip to `backups/`.
- `upload-media.ps1` — sends local media files to the Blob store.
- `scripts/uptime-check.ps1` — checks `/health` and writes one line to a log.
- `Start-JCStream.ps1`, `start-local.ps1` — run the site on this machine.
