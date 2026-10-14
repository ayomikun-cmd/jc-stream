# YouTube live playback update

This update adds public YouTube watch/live URL playback to Watch Live. Existing Mux/HLS `.m3u8` playback remains supported. No database migration or production settings change is needed.

## Deploy

1. Keep a backup copy of the current `CovenantMedia.dll` and `wwwroot/css/site.css` from `/site1`.
2. Upload `JC-Stream-YouTube-Live-Update.zip` to `/site1` in SmarterASP File Manager and extract it, allowing `CovenantMedia.dll` and `wwwroot/css/site.css` to be overwritten.
3. Recycle the `rccgjc-001` app pool, then sign in to Media team.

## Test the YouTube player with France 24

1. In Admin, create a temporary service titled `YouTube player test – France 24`.
2. Set its start date/time to the current Nigeria time (WAT). Set **Live video URL** to `https://www.youtube.com/watch?v=Ap-UM1O9RBU`. Leave **Live audio URL** blank.
3. Check **Published** and **Live now**, save, and open **Watch live**. The YouTube player should appear.
4. When done, edit the temporary service and turn off **Live now**, or delete the test entry. Only one service can be live at once, so end any other live entry first.

This third-party channel is for playback testing only. Do not send it through OBS or label it as a church service.

For the church's own YouTube broadcast, OBS sends the church camera and audio directly to the church YouTube Live Control Room. Paste that broadcast's public watch link into **Live video URL**. Mux is not required for this YouTube setup. Keep the church's YouTube stream key private.
