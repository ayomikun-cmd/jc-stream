# JC Stream — RCCG Jesus Covenant Media

ASP.NET Core MVC (.NET 10), Entity Framework Core 10 and SQL Server. A first working media library with a responsive public website and a protected admin area.

## Run locally (PowerShell)

Install the .NET 10 SDK and SQL Server 2022/2025 Express LocalDB (Windows), or use another SQL Server instance.
Open a terminal in this directory:

```powershell
dotnet restore
dotnet tool restore
# Default connection uses (localdb)\MSSQLLocalDB.
# If needed, override it for your server:
$env:ConnectionStrings__MediaDatabase = 'Server=(localdb)\MSSQLLocalDB;Database=CovenantMedia;Trusted_Connection=True;TrustServerCertificate=True'
# Choose your own strong password. It is deliberately not stored in the project.
$env:Admin__Password = Read-Host 'Admin password' -MaskInput
dotnet run -- --migrate --seed-demo
dotnet run --launch-profile http
```

Open http://localhost:5041. Admin: /Admin/Services; username: **media-admin**.
The password must be configured or all logins fail closed. Environment variables last only for the current terminal.
The seed flag adds three unpublished sample services when the database has no services; omit it for an empty church library. Sample services have no playable media.

On the creation machine, a dedicated LocalDB instance named **CovenantMediaDev** was used for testing because its default LocalDB instance failed to start. Use that instance name in the connection string to revisit the tested database. The app itself retains the portable MSSQLLocalDB default.

For HTTPS development: `dotnet dev-certs https --trust`, then `dotnet run --launch-profile https`.
Do not deploy with development settings. Set a real SQL Server connection string using secret configuration, HTTPS and the correct AllowedHosts value.

## What works

- Home, Watch Live, Listen Live, searchable/filterable/paginated Service Archive and service detail/replay pages.
- Explicit offline, waiting-for-stream, missing recording and media error states.
- Admin sign-in with a secret-configured password, expiring cookie, login rate limit and antiforgery protection.
- Create and edit services; drafts remain private; publish/unpublish and mark one service live.
- Add speakers and series, then assign them to services.
- Server validation of media URLs, foreign keys and publication state; row-version checks prevent overwriting concurrent changes.
- Native MP4/MP3 playback and HLS.js 1.7.3 live playback, with native HLS support where available.

## Folder structure

| Folder/file | Purpose |
| --- | --- |
| Controllers/ | Public page requests and queries |
| Models/Service.cs | Service, Speaker, Series and HTTPS URL validation |
| Data/ | EF database context and optional sample data |
| Migrations/ | Generated SQL Server schema migration and model snapshot |
| Views/ | Razor public pages, shared layout and message cards |
| Areas/Admin/ | Protected controllers and admin Razor views |
| wwwroot/ | Local CSS, media-player behaviour and static assets |
| Program.cs | Dependency injection, authentication, routing and explicit database setup |
| appsettings.json | Non-secret defaults and database connection |
| scripts/SmokeTest.ps1 | HTTP integration test against a running app |

## Database design

**Services**: Id, Title, Description, Scripture, StartsAtUtc, optional SpeakerId and SeriesId; IsPublished, IsLive; four independent HTTPS URLs for live video/audio and recorded video/audio; SQL Server RowVersion for concurrency.

**Speakers**: Id, Name, Biography. One speaker may have many services.

**Series**: Id, Title, Description. One series may contain many services.

Both relationships are optional and use SET NULL if a parent is deleted. There is no delete UI in this first version. An index supports published/date queries; a filtered unique index permits only one live service at a time. Services store media metadata and URLs, not video/audio bytes. UTC is stored consistently; admin fields are explicitly labelled UTC (WAT is UTC+1).

The demo seed is separate from schema migrations. Application startup never silently changes the database; run the explicit migrate command or EF tooling.

```powershell
dotnet ef migrations add DescribeYourChange
dotnet ef database update
dotnet ef migrations script --idempotent -o deployment.sql
```

Review migration SQL before applying it to production. The current compatibility setting is 120 to accommodate the existing SQL Server 2014 test instance; prefer a supported modern SQL Server version for deployment.
Reference: https://learn.microsoft.com/en-us/ef/core/managing-schemas/migrations/

## Media workflow and next steps

1. Create speakers/series in Admin; create a service as a draft.
2. Add direct media URLs when available, then publish and mark live.
3. When the service finishes, uncheck Live now and attach its video/audio recording URLs. It then appears in the archive.

Blank URLs are intentional placeholders. This app does not ingest RTMP, transcode, record or rebroadcast Facebook streams.
The planned path is **OBS → RTMP ingest/transcoder → HLS video + audio-only HLS → CDN → website**, with a parallel output to Facebook.
OBS stream keys belong only in the ingest service's secret configuration, never in this website's public URLs.

Build next, in this order:

1. Choose and connect an ingest/streaming provider. Configure CORS and test the bundled HLS player with your provider on iOS/Android/desktop. HLS.js 1.7.3 is bundled locally, with native HLS preferred where supported.
2. Add authenticated, idempotent provider webhooks and a background job queue for stream start/end, recording completion and retries.
3. Save video to object storage; extract a genuine separate audio file/stream with FFmpeg or the provider; save resulting URLs against each service. Muting video is not audio-only streaming.
4. Replace the single operator login with ASP.NET Core Identity, named staff accounts, roles, password recovery and audit records.
5. Add scheduled services, local-time display, thumbnails, uploads, speaker/series editing, and archive management.
6. Deploy with backups, health checks, monitoring, persistent/shared data-protection keys, secret management and a reviewed migration step.

## Verification

Run `dotnet build`, create the database, start the app with your configured password, then run:

```powershell
./scripts/SmokeTest.ps1 -BaseUrl http://localhost:5041 -Password $env:Admin__Password
```

The smoke test creates one draft test entry, verifies private visibility, publishes it, checks public visibility, and returns it to draft. It deliberately keeps the draft for inspection instead of deleting data.
See TEST-RESULTS.md for results and environment limitations from the initial build.

## Client design update

The blue-and-white site now includes the RCCG logo, the church Facebook cover, verified contact details, manually selected church community links, a redesigned broadcast page, mobile menu and persistent dark mode. The three unchanged demo sermons have been returned to drafts in the local database.

Start locally from this folder with:

```powershell
./Start-JCStream.ps1
```

The start script uses the existing CovenantMediaDev LocalDB on this machine, asks you to choose the session's admin password, applies migrations, and runs at http://localhost:5041. If another preview is already running, use ./Start-JCStream.ps1 -Port 5042. It requires .NET 10 and SQL Server and does not bundle the database files.

For another machine/server pass -ConnectionString with that server's connection string. Default appsettings.json still uses MSSQLLocalDB for conventional setup.

See OBS-SETUP.md for the complete broadcast walkthrough, and CONTENT-SOURCES.md for the source of every church detail/image. Media team → Connect OBS provides the same essential steps inside the app. Service schedules, street address and pastor names have not been invented.

No streaming provider, stream key, automatic recording importer or paid account is connected yet.

## Source repository

This repository includes the application source and setup instructions. Build output, local databases, credentials, uploaded runtime files, and deployment archives are excluded. Configure your own environment and create a development database before running the application.
