# October 7 update

## Gallery
Visit /Admin/Gallery to create a service/event album and upload 1–10 JPEG/PNG photos (8 MB per photo). New albums are private. Use Publish album to make them visible at /Gallery. Choose an existing album when adding more photos. Its original title/date are retained.

Album and photo details (title, date, captions, order) are rows in the database. The photo files live in the media store, in its gallery folder: Vercel Blob on the hosted site, and App_Data/Gallery only when the site runs on one machine. The site serves each photo at /Gallery/Photo/{id} from the store, not from wwwroot. A new photo shows at once, and the site keeps working when the container restarts. No server folder holds the photos now, so the site no longer needs one application instance sharing the same disk. Admin → Backup puts the stored gallery files in the zip. An old App_Data/Gallery/albums.json is read only once, to copy albums into the database when it has no albums yet. Gallery:StoragePath no longer sets where photos are kept.

The starting collection uses church photos already provided/saved in the project. Facebook could not be fetched during this update; no additional Facebook photographs were downloaded.

## Facebook service archive
In Admin → Add message/service, enter the title, date, speaker/series and the individual Facebook recording link in Video recording URL or Facebook service link. Publish the service and leave Live now unchecked. The recording is listed in the archive and opens on Facebook. This is a curated archive, not an automatic Facebook import or an embedded player. Public recordings are best for visitors without Facebook access. Direct MP4/HLS recordings continue to play on this site.

## Private transcription and message drafts
Configure OpenAI__ApiKey (or OPENAI_API_KEY) in the server process environment; never put it in public JavaScript or committed settings. Optional OpenAI__TranscriptionModel and OpenAI__SummaryModel override the defaults gpt-4o-transcribe and gpt-4.1-mini.

Save a service first, then use Create a short message in its editor. Upload a recording under 25 MB (MP3/MP4/M4A/WAV/WEBM/MPEG/MPGA), or save an existing transcript and leave upload blank. Approve processing using the checkbox. The button makes paid provider requests and sends the recording/transcript to OpenAI. Files are streamed to the provider and not archived locally by this workflow. A successful transcript is saved before drafting. The original published description is never changed automatically.

Review mixed English/Yoruba wording with a representative sample, especially names, scripture references and translations. Copy the approved message into Message / description, publish and leave Live now off to list it on the homepage. Long services need compressed sermon excerpts or parts in this first version. Uploading a part replaces the private transcript; combine/correct parts manually before summarizing. Existing drafts must be reviewed or cleared before another generation. There is no automatic end-of-service job, chunk merging, durable job queue or multi-instance processing lock yet. No real provider request was made in this update because no API key/sample was configured.

## Audio playback
Dedicated audio uses a larger buffer, which may increase live delay. Listen through the video feed is an explicit fallback at /Live/Listen?source=video. It hides video while playing the same video feed; it can consume video bandwidth. Dedicated audio-only services retain their separate audio source. No stream keys or Mux forwarding configuration changed. A live test is still needed to verify whether the dedicated audio stops freezing.

## Welcome design
The main greeting is Welcome to Jesus Covenant. New visitor, prayer and archive cards adapt the navigation ideas from City of David, using our own copy/photos. WhatsApp messages open a prefilled conversation; users send the messages themselves.

## Domain
City of David uses cityofdavidng.org and its homepage identifies SnapPages as its platform. Jesus Covenant can register its own available .org domain and connect it to ASP.NET hosting; using .org does not require SnapPages. No domain or hosting purchase has been made.
