# Mobile, install and live-player update

This update adds an Install app action and suitable manifest icon sizes, improves the Watch/Listen phone layout, shows the video fallback only after audio playback fails, and explains Mux HTTP 412 as an inactive stream. The offline app screen now confirms the app is still installed and retries when internet returns. No database migration is included or needed.

## Upload the update

1. In SmarterASP File Manager, open `/site1` and upload `JC-Stream-Mobile-PWA-Fix.zip`.
2. Extract it into `/site1`, replacing matching website files. Keep `appsettings.Production.json` and `web.config` unchanged.
3. Recycle the `rccgjc-001` application pool.
4. Open the website. In its menu, tap **Install app**. On iPhone/iPad, use Safari's **Share > Add to Home Screen** instead.

Your WebPush keys are already configured. Do not generate another pair or edit them for this update. On Watch live, tap **Notify me when live** and choose Allow when the browser asks. Browsers only show the permission prompt after a visitor taps.

## If the installed app says it cannot reach the website

The app is still installed; that page appears when its network request fails. Check internet, tap **Try again**, and wait for the site to load. If the normal browser can open the site but the app still cannot after this update, close and reopen the app. As a last step, remove the old home-screen app and install it again from the refreshed website.

## OBS and HTTP 412

Mux returns HTTP 412 when the live stream has not yet become active. In OBS, click **Start Streaming**, then check that Mux shows the stream as active before retrying. Changing audio bitrate cannot activate an inactive Mux stream.

For audio stability, check OBS **Settings > Output > Streaming** and use a 2-second keyframe interval; around 160 kbps is the default stereo audio bitrate in OBS. In **Settings > Audio**, keep a consistent 48 kHz sample rate. Watch OBS Stats for dropped frames and verify the separate audio feed is reaching its Mux input. Test the audio and video feeds during an unlisted or planned service before relying on them publicly.
