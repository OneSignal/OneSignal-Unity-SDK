# OneSignal No-Location Demo

Minimal Unity project for apps that use OneSignal without the native location module.

This demo opts out of location two ways, so it stays no-location whether you build from the Editor or the command line:

- The `run-ios.sh` and `run-android.sh` scripts export `ONESIGNAL_DISABLE_LOCATION=true` before launching Unity. The environment variable takes precedence over the Editor toggle.
- The Editor toggle is checked in for interactive use (`ProjectSettings/OneSignalSettings.json`):

  ```json
  {
      "disableLocation": true
  }
  ```

If you open the project in the Editor without the environment variable, confirm **Project Settings > OneSignal > Disable Location Module** is checked before resolving Android dependencies or building iOS.

## Configure App ID

For scripted builds, `run-android.sh` and `run-ios.sh` read `ONESIGNAL_APP_ID` from the shell environment or from `.env` in this folder. The environment variable wins if both are set.

```sh
cp .env.example .env
```

Then edit `.env`:

```sh
ONESIGNAL_APP_ID=YOUR-ONESIGNAL-APP-ID
```

The build injects that value into the generated app without saving it into the tracked scene file.

For Play Mode in the Unity Editor:

1. Open `Assets/Scenes/Main.unity`.
2. Select the `OneSignal No Location Demo` GameObject.
3. Set `One Signal App Id` on the `NoLocationDemo` component.

The scene ships with the shared example app `1154c350-e715-4b71-a58b-1b84b6745baa`, so the app initializes OneSignal without any setup.

## Run On Android

Have an Android emulator running, then run:

```sh
./run-android.sh
```

Useful options:

```sh
./run-android.sh --no-install
./run-android.sh --install-only
```

Set `UNITY_PATH` if you want to use a specific Unity executable. Set `ADB` or `ANDROID_HOME` if the script cannot find `adb`.

## Run On iOS

Have an iOS simulator booted, then run:

```sh
./run-ios.sh
```

Useful options:

```sh
./run-ios.sh --no-install
./run-ios.sh --install-only
./run-ios.sh --open
```

Set `UNITY_PATH` if you want to use a specific Unity executable.

The iOS script builds the generated Xcode project. Xcode resolves the OneSignal Swift package during the build.

## Clean Generated State

Use `clean.sh` when you want to retest setup from the Unity Editor or clear build artifacts before switching between dependency configurations:

```sh
./clean.sh
```

The script removes Unity-generated folders such as `Build/`, `Library/`, `Temp/`, `Obj/`, `Logs/`, and `UserSettings/`. It also removes the generated OneSignal Android dependency manifest while preserving its `.meta` file so the Unity GUID remains stable:

```text
Assets/OneSignal/Editor/OneSignalAndroidDependencies.xml
```

After running it, reopen the project in Unity. The OneSignal Editor setup code should regenerate the manifest from `ProjectSettings/OneSignalSettings.json`, where `disableLocation` is checked in as `true`. Confirm the regenerated file contains the granular no-location dependencies listed below.

## Native Dependencies

The SDK picks the native dependencies from the location flag. On Android it generates the Unity EDM manifest at `Assets/OneSignal/Editor/OneSignalAndroidDependencies.xml`. On iOS it links the OneSignal Swift package in the exported Xcode project.

### Android

The resolver snapshot uses OneSignal native modules without the location artifact:

```xml
<package>com.onesignal:core:5.11.0</package>
<package>com.onesignal:notifications:5.11.0</package>
<package>com.onesignal:in-app-messages:5.11.0</package>
```

If you force-resolve again, keep the location module disabled.

### iOS

When location is disabled, the app and `UnityFramework` targets link the `OneSignalFramework` and `OneSignalInAppMessages` products of the [OneSignal-XCFramework](https://github.com/OneSignal/OneSignal-XCFramework) Swift package, without `OneSignalLocation`.

The notification service extension still links `OneSignalExtension`.

## App Code

`NoLocationDemo.cs` initializes OneSignal, requests push permission, sends a test push to the current subscription via the OneSignal REST API, and includes a test button for `OneSignal.Location.RequestPermission()`. With the native location module excluded, location calls no-op and `OneSignal.Location.IsShared` returns `false`.

The test push is sent with the app ID only (no REST API key), targeting the current `include_subscription_ids`, matching the other OneSignal no-location demos.

## Code Stripping (`link.xml`)

`Assets/OneSignal/link.xml` is required. Do not delete it.

The scripted builds use `ManagedStrippingLevel.High`, and the OneSignal platform implementations (`OneSignaliOS`, `OneSignalAndroid`) are resolved by reflection at runtime. Without this file, IL2CPP strips those types, so `OneSignal.Default` throws on first use and the SDK never initializes (the app shows `Not initialized` and no permission prompt appears).

In a normal SDK integration the OneSignal Setup window generates this file automatically; this demo is built headlessly via `BuildScript`, so the file is checked in instead.

## Generated Files

Unity build output is generated under `Build/`, `Library/`, `Logs/`, and `UserSettings/`. These folders are ignored.

Unity may also generate extra files under `ProjectSettings/`; this demo tracks only the minimal settings files needed to keep the project reproducible.
