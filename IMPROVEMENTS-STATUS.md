# Service improvements — implementation status

Last checked: 10 December 2026, against the live site, Neon and the media store.

## Where the site runs

The site is live at https://jesuscovenant.vercel.app/. It runs as a .NET 10 container on Vercel, its
database is Neon Postgres, and its uploaded files (gallery photos, sermon audio, replay posters) are in a
Vercel Blob store. Pushing to `main` on GitHub builds the container and deploys it. There is no hosting
control panel to log in to.

The old address `jc-stream.vercel.app` is gone the same way: it is no longer attached to the project and
answers `404`. Do not add it back.

The SmarterASP account (`rccgjc-001-site1.htempurl.com`) is retired. Nothing in this project uses it, its
control panel, FTP, or SQL Server. The hosting prices and zip packages named in earlier versions of this
file are cancelled with it and are not a plan.

`/health` answers `200` only when the app runs, Neon answers, the schema is current and the media store is
writable. It answered `200` on 10 December 2026.

## Done and live

- Public pages: home, about, messages, series, speakers, gallery, events, giving, ministries, testimonies,
  prayer and care requests, live and listen.
- Live: Watch shows the next service and a countdown while the stream is off. HLS playback is bundled
  locally. An audio-only service sends Watch to Listen.
- Listen: the audio player has a larger buffer and a video-feed fallback at `/Live/Listen?source=video`,
  which hides the picture and plays the same feed.
- Admin: accounts, messages and services, series, speakers, gallery albums and photos, replays, short
  messages, monthly theme, events, ministries, giving, testimonies, visitors, insights and backup. Admin
  pages are `noindex,nofollow`.
- Gallery: 8 albums and 124 photos in the store, all served from the Blob store, never from the container.
  Album addresses are stable, and a retired album address redirects to its replacement.
- Sermon audio, photos and posters are uploaded to the store. `upload-media.ps1` and the admin pages both
  write there.
- Backups: the full backup zip holds `content.json` plus every stored file. The Sunday 06:00 task and the
  15-minute health check are created and running on the PC (`JC Stream backup`, `JC Stream uptime`).
- Private English and Yoruba drafts: a service can carry a private transcript and a generated draft. These
  fields never appear on a public page, and nothing is published without a person pressing save and publish.
- One-time content repair is complete: the starter gallery captions, the November 2026 services and series,
  the malformed Facebook links, and the duplicate Family Weekend service.

## Built but idle

These parts work only after their setting or value is added. None of them costs money while idle.

- **Private message drafts.** Needs `OpenAI__ApiKey` in the Vercel project. No paid provider request has
  been made, and no representative English/Yoruba sample has been through it yet. Add the key, then test one
  real recording and read the Yoruba wording, names and Bible references before you use the output.
- **Facebook and Instagram photo import.** Switched off: `SocialImport__Enabled` is `false` in production,
  so the timer reads nothing and `/Admin/SocialImport` says so. Set it to `true` only together with the Meta
  page id and token; otherwise the page promises a check that cannot run. When it does run, the photos it
  collects wait for approval, and only an approved photo reaches the gallery.

## Not connected

- **Mux live events and recordings.** `scripts/Connect-MuxAudio.ps1` exists, but the site reads no Mux
  webhook and maps no Mux asset to a service. Live state is set by hand in Admin, and a recording link is
  typed in or filled by the replay check. When this is added, it needs an exact service-to-asset mapping,
  verified signed events, stored event ids against duplicates, and delayed events handled, so a reused
  channel cannot overwrite an older service.
- **Automatic end-of-service transcription.** There is no job queue, no retry, and no cost cap. Until that
  exists, a person uploads a recording or saves a transcript and presses the button.
- **A phone test of live playback.** The larger buffer and the video fallback are in place, but no fresh
  live broadcast has been tested on a real phone over Wi-Fi and mobile data. Do this at the next service.

## Content still missing

Five Family Weekend photos have no file anywhere: `fdc28cadeb5645d6a5595b48fe21217f.jpg`,
`e6d900f3a61a43b29e7e80d3ad63cbf1.jpg`, `e819227df18a4a59829442ec5fdcd419.jpg`,
`e97880e9fb1d41a7afd9abdd4f448301.jpg` and `f77bc7caf3b74180a3fb8ed20eb080dc.jpg`. Their rows were
removed, so the album shows its 44 photos with no gap. Ask the media team for the same pictures from a phone
and add them to the Family Weekend album.

## Where to read more

- `HOSTED-MAINTENANCE.md` — deploy, content commands, the cron jobs, the gallery.
- `BACKUP-AND-RESTORE.md` — the backup, the Neon restore, the file restore, uptime.
- `NEW-FEATURES.md` — the design notes for the gallery, the Facebook archive and the private drafts.
- `CONTENT-SOURCES.md` — where the church text and the starting images came from.
