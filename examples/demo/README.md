# OneSignal Unity SDK Demo

A Unity app showcasing OneSignal Unity SDK features including push notifications, in-app messaging, user management, tags, triggers, outcomes, live activities, and more. It references the in-repo UPM packages (`com.onesignal.unitysdk.core`, `.android`, `.ios`) through `file:` paths in `Packages/manifest.json`.

The demo uses the bundle ID `com.onesignal.example` on Android and iOS, with Apple team `99SW8E36CT`. E2E builds pass `-demoBundleId com.onesignal.sdkdemo -demoTeamId DL8TF3X4K3` to `BuildScript`, which applies them for that build only. It is for repository development and testing only.

## Prerequisites

- [Unity Hub](https://unity.com/download) with Unity `6000.4.11f1` (see `ProjectSettings/ProjectVersion.txt`). The OneSignal packages require Unity 6.
- Android Build Support and iOS Build Support modules
- For Android: an Android SDK with `adb` and a running emulator
- For iOS: macOS, Xcode, and Rosetta 2 on Apple Silicon (`softwareupdate --install-rosetta --agree-to-license`)

## Setup

In this directory:

```sh
cp .env.example .env
```

Set your OneSignal credentials in `.env`:

```sh
ONESIGNAL_APP_ID=
ONESIGNAL_API_KEY=your_rest_api_key
E2E_MODE=false
ONESIGNAL_ANDROID_CHANNEL_ID=
SHOW_JWT=false
```

- `ONESIGNAL_APP_ID`: optional. Without it (or without `.env`), the demo uses the shared example app `1154c350-e715-4b71-a58b-1b84b6745baa`.
- `ONESIGNAL_API_KEY`: REST API key, used to update and end live activities. Sending notifications from the demo doesn't need it.
- `E2E_MODE`: leave `false`. CI sets it for the Appium E2E tests.
- `ONESIGNAL_ANDROID_CHANNEL_ID`: optional Android notification channel for the sound test notification. Falls back to a built-in default channel.
- `SHOW_JWT`: `true` adds an optional JWT field to the Login dialog for testing identity verification.

Play mode in the Editor reads `.env` from this directory, and each build copies it into `Assets/StreamingAssets` (gitignored). Without `ONESIGNAL_API_KEY`, live activity update/end is disabled. Rebuild after changing `.env`.

The OneSignal app needs FCM (Android) and APNs (iOS) credentials for `com.onesignal.example`.

### Firebase Installation IDs (optional)

Firebase Installation IDs are off by default. To turn them on:

1. Add a Firebase Android app for `com.onesignal.example` and save its `google-services.json` in this directory. The file is gitignored.
2. Add `-define:FIREBASE_INSTALLATION_ID_ENABLED` to `Assets/csc.rsp`.

When `google-services.json` exists, the Android build applies the Google Services plugin. With the define set and no `google-services.json`, the Android build fails.

## Run from the command line

The scripts build without opening the Editor:

```sh
./run-android.sh
./run-ios.sh
```

- `run-android.sh` builds an ARM64 IL2CPP APK to `Build/Android/` and installs and launches it on a running emulator, prompting if several are running. Physical devices aren't supported.
- `run-ios.sh` generates a simulator Xcode project in `Build/iOS/`, builds it with `xcodebuild` (which resolves the OneSignal Swift package), and installs and launches it on a booted simulator. If none is booted, it boots the newest available iPhone.

Options:

- `--no-install`: build only
- `--install-only`: install the existing build without rebuilding
- `--open` (iOS only): open the existing `Build/iOS` workspace, or the Xcode project if there's no workspace, without building

The scripts use the newest Unity version installed under `/Applications/Unity/Hub/Editor`. Set `UNITY_PATH` to the Unity binary to use a different one, and `ADB` or `ANDROID_HOME` if `adb` isn't found. Build logs are written to `Build/build-android.log`, `Build/build-ios.log` (Unity) and `Build/xcodebuild.log` (Xcode).

## Run from the Unity Editor

Open this directory in Unity Hub.

### Android

In **Build Profiles**, select the Android platform, click **Build**, and choose a location for the APK.

![Android Example 1](docs/android-example-1.png)

Drag the APK onto a running emulator to install it.

![Android Example 2](docs/android-example-2.png)

### iOS

In **Build Profiles**, select the iOS platform. In **Player Settings**, set **Target SDK** to **Simulator SDK**.

![iOS Example 1](docs/ios-example-1.png)

Click **Build and Run** and choose a location for the Xcode project, or click **Build** and run it from Xcode.

![iOS Example 2](docs/ios-example-2.png)

### iOS action button icons

The generated Xcode project bundles shared action button icons in both the main app and `OneSignalNotificationServiceExtension` targets.

Create an image notification in the OneSignal dashboard with these action buttons:

- **Save Story** with icon `template-bookmark-icon`
- **Share** with icon `template-share-icon`

Enter the icon names without the `.png` extension. On an iOS 15 or newer physical device, expand the notification and verify that both icons render.

## Clean generated state

Use `clean.sh` to retest setup from the Editor or to clear build artifacts before switching dependency configurations:

```sh
./clean.sh
```

It removes Unity-generated folders such as `Build/`, `Library/`, `Temp/`, `Obj/`, `Logs/`, and `UserSettings/`. It also removes the generated OneSignal Android dependency manifest while keeping its `.meta` file so the Unity GUID stays stable:

```text
Assets/OneSignal/Editor/OneSignalAndroidDependencies.xml
```

Reopen the project in Unity afterwards. The OneSignal Editor setup regenerates the manifest for the default location-enabled dependency set.

## Unity versions

The demo requires Unity 6, because the OneSignal packages do. The iOS package adds OneSignal through Unity 6's Swift package APIs. The E2E workflow enables Unity's Accessibility module only for its automated builds.

## Publishing to the Asset Store

For maintainers. Install the [Asset Store Tools](https://assetstore.unity.com/packages/tools/utilities/asset-store-publishing-tools-115) from **Window > Package Manager** in the Editor.

The Asset Store package is a bootstrapper, not the full demo. Before publishing:

1. Select **OneSignal > Generate File Inventory**.
2. Select **OneSignal > Validate Distribution Layout** and commit the regenerated inventory.
3. Select **OneSignal > ExportUnityPackage**.
4. Inspect the exported `.unitypackage` before upload. It must contain only the bootstrap content under `Assets/OneSignal`; it must not contain `Example`, packager tooling, demo assets, generated dependency XML files, or `StreamingAssets/.env`.

## Other files

- [`demo-no-location`](../demo-no-location): minimal app without the native location module
- `generate-icons.sh`: regenerates the Android and iOS app icons from the OneSignal logo
- [../build.md](../build.md): the prompts and requirements used to build this app
