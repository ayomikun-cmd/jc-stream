# Public web app and audio setup

Status: deployed on Vercel at https://jesuscovenant.vercel.app/, with Neon Postgres and a Vercel Blob store for uploaded files. The earlier SmarterASP account (rccgjc-001-site1.htempurl.com) is retired and its FTP scripts are removed. Video and the separate audio channel have played successfully, but audio interruptions still need a fresh live test. The mobile web-app manifest and offline fallback are installed; real-device installation testing is pending. See HOSTED-MAINTENANCE.md for deployment, backup and transcription instructions.

> **Mux is retired as of November 2026.** Live video is now YouTube and/or Facebook: paste each public
> live link into the service's **Facebook live URL** and **YouTube live URL** fields in Admin. The Watch
> Live page embeds both players with a switch between them, and a service with neither link shows no
> player rather than any old stream. The Mux material below is kept only as a record of the earlier
> setup; it no longer describes how the site is run.

## Genuine live audio
In Mux's Create live stream request editor, use scripts/mux-audio-channel.json. This creates a separate audio-only channel with public playback and an M4A recording rendition. Do not change the existing video channel to audio_only: that would remove its video output.

Creating the channel alone does not feed it. The audio channel needs an encoder feed. A proposed approach is an RTMPS simulcast target on the original video channel, pointing to rtmps://global-live.mux.com:443/app with the NEW audio channel's private stream key. Confirm Mux accepts this destination and check for audio-only playback in a real test. Add targets only while the original stream is idle. Simulcast and secondary-channel processing can add usage charges. If Mux rejects a same-provider target, configure a separate encoder output instead; do not claim this path is connected until tested.

Put the NEW channel's public HLS playback URL into the service's Live audio URL. Do not paste stream keys into this app. Verify that the resulting HLS manifest contains only audio codecs and that Listen Live plays on phone and desktop. After stopping OBS, verify the recorded asset and audio.m4a availability. Recording links still need manual entry in Admin; automatic archive importing is not implemented.

## Current hosting
Vercel runs the application container, Neon holds the Postgres database and a Vercel Blob store holds the uploaded audio, gallery photos and replay posters. The schema is current. `rccgjc.org` is not registered yet.

How the hosted copy is set up:
- ASPNETCORE_ENVIRONMENT=Production, set by the Vercel project.
- `DATABASE_URL` holds the Neon connection string. It is set in the Vercel project's environment variables, never in a file in the repository.
- `BLOB_READ_WRITE_TOKEN`, `BLOB_STORE_ID` and `BLOB_PUBLIC_BASE_URL` connect the Blob store. Vercel can also supply the platform token; `/health` reports which one is in use, never the value.
- `Admin__Username` and `Admin__Password` are set privately in the Vercel project. Never put the password in a file in the repository.
- `OpenAI__ApiKey` is set privately in the Vercel project when message drafts are used.
- Deploy by pushing to `main`; Vercel builds and releases the container. There is no FTP step and no manual upload.
- Verify public Home, Watch, Listen, Gallery, the archive and admin editing, and that `/health` answers `200`.

## Installation on phones
The manifest offers standalone display and a JC Stream icon. The service worker caches only a generic offline page, never admin responses, service entries or media. Public hosting must use HTTPS. Android installation availability depends on browser requirements; use its Install/Add to home screen menu. On iPhone use Safari Share > Add to Home Screen. Installation and background audio must be tested on real devices; playback with a locked screen is not guaranteed by the website.

## Official references
https://www.mux.com/docs/guides/start-live-streaming
https://www.mux.com/docs/guides/stream-live-to-3rd-party-platforms
https://www.mux.com/docs/guides/enable-static-mp4-renditions
https://learn.microsoft.com/en-us/azure/app-service/tutorial-dotnetcore-sqldb-app
