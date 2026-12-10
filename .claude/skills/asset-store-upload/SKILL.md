---
name: asset-store-upload
description: Upload a OneSignal Unity SDK release (com.onesignal.unitysdk.core, .android, .ios) to the Unity Asset Store with the Asset Store Publishing Tools in the demo project. Use when asked to "upload to the Asset Store", "publish the UPM packages", "open the Asset Store uploader", or to run the Asset Store part of a release.
---

# Asset Store upload

Uploads the three `com.onesignal.unitysdk.*` packages into the draft on the
Asset Store listing (https://assetstore.unity.com/packages/sdk/onesignal-unity-sdk-1938177)
with `com.unity.upm-publishing-tools`, which the demo project already includes.

`examples/demo/asset-store-upload.sh` runs steps 1 to 3 for a person at a
terminal. Keep this skill and that script in step-for-step sync: when a step
changes here, change the script too, and the reverse.

## Before you start

- The release PR (`chore: Release X.Y.Z`) is merged, and the checkout that Unity
  opens is on that commit. Check that all three `package.json` files have the
  release version.
- Unity Hub is signed in to an account in the **OneSignal AS Publisher**
  organization.

## 1. Create the draft in the Publisher Portal

The Uploader only uploads into drafts and can't create one. Use the browser
tools (the T3 preview browser, or Claude in Chrome):

1. Open `https://cloud.unity.com/assetstore/publisher/products`.
2. Check the session. If the page lands on `login.unity.com`, ask the user to
   sign in in that tab and wait for the **Products** table to load. The account
   menu at the top right should read **OneSignal AS Publisher**.
3. If the **Draft** tab count is above 0, the draft already exists. Skip to
   step 2.
4. Click the **OneSignal Unity SDK** row (product page
   `.../assetstore/publisher/products/1938177`).
5. Click **Create Draft to Edit**. Don't click **Deprecate Product**.
6. Confirm the badge under the title reads **Draft** and the header shows
   **Delete Draft**, **Preview** and **Submit**.
7. Read each package's version under **Upload and fill out your package
   metadata**. Package versions uploaded earlier stay attached to new drafts,
   even after a draft is deleted. If all three already show the release version,
   skip the upload in step 3 and go to step 4.

## 2. Open the Uploader, log in, refresh and expand the draft

Run from the repo root of the checkout Unity should open. Step 1 is already
done, so skip the script's draft step:

```sh
examples/demo/asset-store-upload.sh --draft-ready
```

It opens Unity Hub, opens `examples/demo` in the editor version from
`ProjectSettings/ProjectVersion.txt`, then runs
`App.Editor.AssetStore.AssetStoreUploaderAutomation.OpenUploaderAndLogIn`. That
opens **Tools > Asset Store > Uploader**, clicks **Login as <user>**, clicks
**Refresh**, then expands the **OneSignal Unity SDK** draft. Login shows cached
listings, so a new draft only appears after the refresh.

If the project is already open, the script doesn't relaunch it. Ask the user to
run **OneSignal > Asset Store > Open Uploader and Log In** in that editor.

Confirm the result in the editor log:

```sh
grep '\[AssetStoreUploader\]' ~/Library/Logs/Unity/Editor.log | tail -5
```

- `Expanded 'OneSignal Unity SDK'.`: continue.
- `No 'OneSignal Unity SDK' draft.`: the draft is missing. Go back to step 1,
  then rerun the menu item.
- `Timed out ...`: usually Unity Hub isn't signed in ("Cloud login unavailable").
  Ask the user to sign in to Hub, then rerun the menu item.
- `... not found`: the publishing tools version changed. Read the tool's
  `Editor/Uploader/Scripts/UI/Views/LoginView.cs` under
  `examples/demo/Library/PackageCache/com.unity.upm-publishing-tools@*` and
  update `AssetStoreUploaderAutomation.cs`.

## 3. Upload All Packages

Skip this if step 1 found all three packages already at the release version.

Uploading signs the packages and replaces the files in the draft. Nothing is
public until **Submit** in step 4, but ask the user before uploading. Then run:

```sh
examples/demo/asset-store-upload.sh --draft-ready --upload-all
```

This repeats step 2, then clicks **Upload All Packages** only if every package
shows **Package found**, passes the tool's manifest checks (author, display name,
description, Unity version) and all share one version. Check that version is the
release version. If Unity already has the project open, ask the user to run
**OneSignal > Asset Store > Open Uploader, Log In and Upload All** instead.

Read the result from the editor log:

```sh
grep -A4 '\[AssetStoreUploader\]' ~/Library/Logs/Unity/Editor.log | tail -12
```

- `Upload finished:` with each package `uploaded`: continue.
- `Upload failed:`: the tool's own errors are in the log above that line.
- `Not uploading; ...`: a package is missing, fails a manifest check or has a
  different version. Fix it, then rerun.

**Validate** in the Uploader runs the full guideline checks. It's optional.

The Uploader keeps each signed package in
`examples/demo/Temp/com-onesignal-unitysdk-<pkg>-<timestamp>.tar.gz` until Unity
quits. Copy them out before the user closes Unity if you need to check them.

## 4. Submit

Ask the user to refresh the draft in the Publisher Portal, check each package
shows the release version, add the release notes and submit.
