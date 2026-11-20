# Public web app and audio setup

Status: deployed on SmarterASP at https://rccgjc-001-site1.htempurl.com/. Video and the separate audio channel have played successfully, but audio interruptions still need a fresh live test. The mobile web-app manifest and offline fallback are installed; real-device installation testing is pending. See HOSTED-MAINTENANCE.md for current deployment, domain, backup and transcription instructions.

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
SmarterASP's Windows trial hosts the application and SQL Server database. The hosted schema has been migrated successfully. Existing laptop services still require transfer. rccgjc.org has been added to the hosting panel but has not been purchased from a registrar.

Deployment requirements:
- .NET 10 runtime or self-contained publication matched to the host OS.
- ASPNETCORE_ENVIRONMENT=Production.
- ConnectionStrings__MediaDatabase set privately to the hosted SQL database connection, with encryption and certificate validation enabled. LocalDB is for the desktop only.
- Admin__Username=media-admin and Admin__Password set privately to a strong persistent password. Never include the password in a deployment archive.
- Set AllowedHosts to the assigned host name and any verified custom domain.
- Enable HTTPS-only, preserve ASP.NET Data Protection keys across restarts, and configure database backups.
- For future schema changes, use the private Setup-HostedDatabase.ps1 tool. The SQL Studio portal rejected migration-script statements; do not paste deployment.sql there. Transfer real service entries with Transfer-HostedContent.ps1; do not seed sample content.
- Publish with dotnet publish -c Release. Deploy the publish output, not the desktop launcher.
- Verify public Home, Watch, Listen, archive, authenticated admin creation/editing, and blocked anonymous admin access. Verify secure cookies and HTTPS redirects on the actual host.

## Installation on phones
The manifest offers standalone display and a JC Stream icon. The service worker caches only a generic offline page, never admin responses, service entries or media. Public hosting must use HTTPS. Android installation availability depends on browser requirements; use its Install/Add to home screen menu. On iPhone use Safari Share > Add to Home Screen. Installation and background audio must be tested on real devices; playback with a locked screen is not guaranteed by the website.

## Official references
https://www.mux.com/docs/guides/start-live-streaming
https://www.mux.com/docs/guides/stream-live-to-3rd-party-platforms
https://www.mux.com/docs/guides/enable-static-mp4-renditions
https://learn.microsoft.com/en-us/azure/app-service/tutorial-dotnetcore-sqldb-app
