---
name: asset-store-upload
description: Upload a OneSignal Unity SDK release (com.onesignal.unitysdk.core, .android, .ios) to the Unity Asset Store with the Asset Store Publishing Tools in the demo project. Use when asked to "upload to the Asset Store", "publish the UPM packages", "open the Asset Store uploader", or to run the Asset Store part of a release.
---

# Asset Store upload

Gets the three `com.onesignal.unitysdk.*` packages into a draft of the Asset
Store product (https://assetstore.unity.com/packages/sdk/onesignal-unity-sdk-1938177).
`examples/demo/asset-store-upload.sh` does the Unity part; its header lists its
steps and flags. Keep this skill and the script in sync.

## Before you start

- The release PR (`chore: Release X.Y.Z`) is merged and the checkout Unity will
  open is on that commit. All three `package.json` files have the release version.
- Unity Hub is signed in to an account in **OneSignal AS Publisher**.

## 1. Create the draft

The script only opens the portal for this step, so do it with the browser tools
(T3 preview browser or Claude in Chrome):

1. Open `https://cloud.unity.com/assetstore/publisher/products`. If it lands on
   `login.unity.com`, ask the user to sign in in that tab. The account menu
   should read **OneSignal AS Publisher**.
2. If **Draft** is 0, open **OneSignal Unity SDK** and click **Create Draft to
   Edit** (never **Deprecate Product**). The badge should then read **Draft**.
3. Read each package's version on the draft. Uploaded versions stay attached
   to new drafts, so if all three already show the release version, no upload
   is needed.

## 2. Run the script

From the repo root, pass `--draft-ready` because step 1 is done:

| Upload needed? | Command |
|---|---|
| No | `examples/demo/asset-store-upload.sh --draft-ready` |
| Yes | Ask the user first: uploading replaces the draft's package files. Then `examples/demo/asset-store-upload.sh --draft-ready --upload-all` |

It reuses an editor that already has the project open, then waits for the
result in the Unity editor log (up to 600s, or 1500s with `--upload-all`; set
`WAIT_TIMEOUT` to change) and prints the `[AssetStoreUploader]` messages. Run it
with a Bash timeout above that wait, or in the background for `--upload-all`.

## 3. Check the result

Exit code: `0` done, `1` failed, `2` no result in time (ask the user what Unity
shows). The last message tells you why:

| Last message | Meaning |
|---|---|
| `Expanded 'OneSignal Unity SDK'.` | Logged in, draft shown. Done (no upload). |
| `Upload finished:`, each package `uploaded` | Done. Check the version matches the release. |
| `Upload failed:` | The Uploader's errors are just above. |
| `Not uploading; ...` | A package is missing, fails a manifest check or has a different version. Fix and rerun. |
| `No 'OneSignal Unity SDK' draft.` | Redo step 1, then rerun. |
| `Timed out at stage LoggingIn.` | Unity Hub isn't signed in. Ask the user to sign in, then rerun. |
| `... not found; the publishing tools version may have changed.` | Update `examples/demo/Assets/App/Editor/AssetStore/AssetStoreUploaderAutomation.cs` against the tool's source in `examples/demo/Library/PackageCache/com.unity.upm-publishing-tools@*`. |

After an upload, the signed packages are in
`examples/demo/Temp/com-onesignal-unitysdk-*.tar.gz` until Unity quits.

## 4. Fill out package metadata

After the upload, back in the draft's **Package** tab, click **Refresh** next to
"Upload and fill out your package metadata". Fetch the release notes once and
reuse them for every package:

```sh
examples/demo/asset-store-upload.sh --release-notes > "$TMPDIR/release-notes.md"
```

Then for each of `core`, `android` and `ios`:

1. Click **Fill out package metadata** (or **Edit your package metadata**).
2. **Compatibility** (a new version starts with the previous version's
   settings, so check every box rather than assuming):
   - Render pipeline required: off.
   - Supported Unity Version: check every 6000 minor (6000.0 and up) so
     **6000.x** shows a full check, not `–`. Its "Select all" box is disabled
     while the "(uploaded from)" minor is locked, so expand it and tick each
     minor. Uncheck **2023.x**, **2022.x** and **2021.x**.
   - Build targets:

     | Package | Targeting specific builds | Checked |
     |---|---|---|
     | `core` | off | none |
     | `android` | on | only **Android™** |
     | `ios` | on | only **iOS** |

     Android™ is below the first six targets; click **Show all target builds**
     if it isn't listed. Leave Android TV™, tvOS and visionOS unchecked.
3. **Release notes**: paste `$TMPDIR/release-notes.md`.
   With browser tools, set the textarea's value and then type and delete a
   character so the form registers the change.
4. Close the panel. The draft saves on its own ("Saved ..." under the title),
   and the button turns into **Edit your package metadata ✓**.

## 5. Submit

Ask the user to check the draft, then click **Submit**.
