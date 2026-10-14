# Connect OBS to JC Stream

The website is a player and media library. A streaming provider must receive OBS and convert the feed for browsers. There is no connected provider or ingest server in this project yet.

Camera + sound desk → OBS → RTMPS streaming provider → HTTPS HLS playback → JC Stream.
Use a provider's simulcast output to send the same feed to Facebook when that provider supports it.

1. Create a live input/channel with an RTMPS ingest URL, private stream key and HLS playback URL. Confirm it supports recording and genuine audio-only output if required.
2. In OBS, open **Settings → Stream**, select **Custom**, paste the provider's server URL and stream key, then Apply.
3. Use the provider's recommended encoder settings. A common initial setup is H.264/AAC, 720p30 and a 2-second keyframe interval. Choose bitrate based on the provider's guidance and reliable upload capacity.
4. Open the website's **Media team → New service**. Fill in service information. Paste the public HTTPS .m3u8 URL into **Live video URL**. The .m3u8 URL is different from the ingest URL and secret stream key.
5. Supply a separate audio-only URL under **Live audio URL**. Hiding the video element would still download video; a separate audio rendition is required for data savings.
6. Click **Start Streaming** in OBS and verify the provider preview. Publish the website service and mark it **Live now**. Test video and audio on another device/network. The website's live indicator is manually controlled; it does not yet detect OBS automatically.
7. Enable provider recording and optionally an OBS local backup. MKV protects the local recording against interrupted sessions; use **File → Remux Recordings** for MP4 where needed.
8. End streaming, uncheck **Live now**, and paste completed recording URLs into the website's video/audio recording fields. Provider webhooks and automatic audio extraction are still future work.

## Browser playback

The app now includes HLS.js 1.7.3 for browsers with Media Source Extensions, with native HLS preferred where supported. The stream host must support HTTPS and allow your website origin via CORS. MP4/MP3 playback remains supported.

Never place stream keys in public playback fields. A Facebook page/share URL is not an HLS playback URL. Direct Facebook embedding would not provide the independent audio feed and recording pipeline requested.

## Official references

- OBS stream settings: https://obsproject.com/kb/obs-studio-overview
- Provider walkthrough: https://developers.cloudflare.com/stream/examples/obs-from-scratch/
- Local recording: https://obsproject.com/kb/standard-recording-output-guide
- HLS.js: https://github.com/video-dev/hls.js

## What is still needed for a real broadcast

A chosen streaming provider/account, its live input and playback URLs, and access to Facebook Live Producer for simulcasting. No live broadcast or paid service has been created by this project.
