# Background live-service alerts

The site now supports opt-in browser push alerts. When the media team saves a service as **Live now**, the server sends an alert to subscribed devices. The service worker can display it while the site is closed, subject to the browser, device, and operating-system notification settings.

## Deploy and migrate

1. Stop the `rccgjc-001` app pool in the hosting dashboard.
2. Upload and extract `JC-Stream-Feature-Update.zip` into `/site1`, replacing the website files. Keep `appsettings.Production.json` and `web.config` on the host unchanged, then start the app pool.
3. In Windows PowerShell on the computer with the project files, run `Setup-HostedDatabase.ps1` once from the `outputs` folder and enter the SQL database password at its hidden prompt. This applies the new `PushSubscriptions` table. Do not paste this command into SQL Studio and do not run the content-transfer script again; the existing services have already been transferred.
4. Recycle the app pool after the migration completes.

## Set the signing keys privately

In PowerShell, run this from the `outputs` folder on the computer that has the project files:

```powershell
dotnet .\JC-Stream-Hosting\CovenantMedia.dll --generate-vapid-keys
```

The command prints a public key and a private key. Keep the private key secret. In the host's `appsettings.Production.json`, add a top-level `WebPush` section alongside the existing sections, using the generated values:

```json
"WebPush": {
  "PublicKey": "PASTE_THE_PUBLIC_KEY_HERE",
  "PrivateKey": "PASTE_THE_PRIVATE_KEY_HERE",
  "Subject": "mailto:rccgjesuscovenant@yahoo.com"
}
```

Merge this section into the existing JSON; do not replace the file or its current database/admin settings. Save it in the host's `/site1` folder, then recycle the app pool. Never put these keys in the zip, source control, or chat. Keep using the same keys; changing them invalidates existing browser subscriptions.

## Test

Open the live page on a phone or computer, choose **Turn on notifications**, and allow the browser prompt. Confirm the button changes to **Turn off notifications**. Then sign in to `/Admin`, edit a published service, check **Live now**, and save. The subscribed device should receive the alert and open `/Live/Watch` when tapped. Turn Live now off after the test.

Browser push is opt-in and depends on notification permission and network access to the browser's push service. Some mobile browsers require the website to be installed on the home screen. The old page-open polling alert has been replaced by this push flow.
