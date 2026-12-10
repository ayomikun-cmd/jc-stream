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
- `--adopt-gallery <manifest>` puts store photos into gallery albums. The manifest owns each album's date,
  description, visibility and address, so a different value in the manifest replaces the one on the album.
  Photos are never removed. A corrected address needs a redirect for the old one: add a line to the retired
  album slugs in `Program.cs`.
- `--export-gallery-manifest <file>` writes the albums in the database back out as a manifest, so an edit
  made in Admin becomes the record a restore uses. The file must not exist yet.
- `--move-gallery-photo <files> <album title>` moves photos the store already holds to another album. The
  file list is comma-separated, so one command moves a whole album.
- `--delete-gallery-album <album title>` removes an album, its photos and their files in the store.
- `--list-gallery-store` lists every file in the gallery folder of the store.
- `--sweep-gallery-store` lists the files no album lists; add `--apply` to delete them.

## A gallery photo with no file

Five Family Weekend photos exist nowhere: the 6 December backup stopped in the middle, and the retired host
no longer answers. Their names are `fdc28cadeb5645d6a5595b48fe21217f.jpg`,
`e6d900f3a61a43b29e7e80d3ad63cbf1.jpg`, `e819227df18a4a59829442ec5fdcd419.jpg`,
`e97880e9fb1d41a7afd9abdd4f448301.jpg` and `f77bc7caf3b74180a3fb8ed20eb080dc.jpg`. Nothing can bring them
back; ask the media team for the same pictures from a phone and upload them to the Family Weekend album.
- `--add-service`, `--set-theme`, `--export-content`, `--import-content`.

## Scheduled jobs and CRON_SECRET

Two jobs run on a timer, not inside the site: the Facebook and Instagram photo import (03:30) and the replay
link check (04:00). The times are in `vercel.json`, and Vercel calls these endpoints:

- `/api/cron/social-import`
- `/api/cron/replay-check`

Vercel protects them with `CRON_SECRET`. It sends the value as `Authorization: Bearer <value>`. The app
compares it with the `CRON_SECRET` variable and answers `401` when the two differ. With no `CRON_SECRET` set,
the app refuses every call, so a stranger who opens the address gets nothing. It is not an admin password and
it opens no page: keep it random, and never put it in the repository, a document or chat.

**Which environments need it.** All three: **Production**, **Preview** and **Development**. Vercel sends the
variable to a cron request only when the deployment has it, so a test deployment without it answers `401`.
Each environment must hold the **same** value, because one Vercel project shares one cron secret.

**How to replace it.** Use a fresh random value of 64 characters, for example from a password manager. Set
it in every environment, then deploy again. A running deployment keeps the old value until it is replaced.

```bash
# Save the new value in a shell variable first, and do not echo it.
read -rs CRON_VALUE
printf '%s' "$CRON_VALUE" | vercel env add CRON_SECRET --environment production --type secret
printf '%s' "$CRON_VALUE" | vercel env add CRON_SECRET --environment preview --git-branch "" --type config
printf '%s' "$CRON_VALUE" | vercel env add CRON_SECRET --environment development --type config
unset CRON_VALUE
```

`vercel env add` fails when the name already exists. Remove the old one first with
`vercel env rm CRON_SECRET --environment <name> --yes`, or edit it in the Vercel dashboard under
**Settings → Environment Variables**. The value cannot be read back, so write it down somewhere safe, such
as the password manager, before you close the terminal. Then redeploy production:

```bash
vercel ls --environment production        # copy the newest production address
vercel redeploy <that address>
```

**When a job answers 401.** The secret in the deployment and the secret in the request differ, or the
variable is missing. Check that all three environments hold the same value, then redeploy. Test with the
value from the password manager:

```bash
curl -s -o /dev/null -w '%{http_code}\n' -H "Authorization: Bearer $CRON_VALUE" \
  https://jesuscovenant.vercel.app/api/cron/replay-check
```

`200` means the secret matches and the job ran. `401` means it did not. The replay check only emails when a
link newly stops playing, so a `200` with no email is normal. The social import also needs
`SocialImport__Enabled=true` and the Meta page id and token; see its admin page for the exact names.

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
- `scripts/backup-scheduled.ps1` — the same backup, reading the sign-in itself, for Task Scheduler.
- `scripts/schedule-tasks.ps1` — creates the weekly backup and 15-minute health check tasks.
- `upload-media.ps1` — sends local media files to the Blob store.
- `scripts/uptime-check.ps1` — checks `/health` and writes one line to a log.
- `Start-JCStream.ps1`, `start-local.ps1` — run the site on this machine.
