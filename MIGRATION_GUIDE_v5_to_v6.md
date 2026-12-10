# Unity v6 Migration Guide

Version 6 changes how the SDK is packaged and how it adds the native SDKs to your builds. The runtime C# API is unchanged.

- **6.0.0** publishes the packages as `com.onesignal.unitysdk.core`, `com.onesignal.unitysdk.android` and `com.onesignal.unitysdk.ios`, and resolves Android dependencies through [Unity's External Dependency Manager](https://docs.unity3d.com/Packages/com.unity.external-dependency-manager@2.0/manual/get-started-with-edm.html).
- **6.1.0** drops CocoaPods on iOS and requires Unity 6. The CocoaPods trunk is read-only from December 2, 2026, so new OneSignal iOS SDK versions can no longer be published there. The SDK now adds OneSignal to the exported Xcode project as a Swift package, [OneSignal-XCFramework](https://github.com/OneSignal/OneSignal-XCFramework).

Projects on Unity 2022.3 can stay on 6.0.x. Package Manager doesn't offer 6.1.0 to them.

## Upgrading from 5.x

1. Replace the OneSignal packages. Version 6 uses new package names, so Package Manager doesn't offer 6.x as an update to the v5 packages.
   - Remove `com.onesignal.unity.core`, `com.onesignal.unity.android` and `com.onesignal.unity.ios`.
   - Add `com.onesignal.unitysdk.core`, `com.onesignal.unitysdk.android` and `com.onesignal.unitysdk.ios` from the [Unity Asset Store](https://assetstore.unity.com/packages/sdk/onesignal-unity-sdk-1938177).
   - Remove the `com.onesignal` scope from the `https://registry.npmjs.org` scoped registry in `Packages/manifest.json`, or the whole registry if nothing else uses it. Version 6 isn't published to npm.

   Both sets define the same assemblies, so keeping them installed together causes compile errors.
2. If your project still contains Google's legacy EDM4U under `Assets/ExternalDependencyManager`, select **Use Unity's External Dependency Manager** when prompted.
3. On Unity 6, continue with [Upgrading to 6.1.0](#upgrading-to-610).

## Upgrading to 6.1.0

### Requirements

- Unity 6 (`6000.0.23f1`) or newer. The Swift package APIs the iOS package uses aren't available in Unity 2022.3.
- Xcode needs network access to GitHub to resolve the package, the same way CocoaPods needed access to its CDN.

### Steps

1. Update the `com.onesignal.unitysdk.*` packages to 6.1.0.
2. Open the project in Unity. The SDK deletes `Assets/OneSignal/Editor/OneSignaliOSDependencies.xml`, the External Dependency Manager file that installed the `OneSignalXCFramework` pod. Don't recreate it, or the pods will duplicate the Swift package.
3. Build iOS with **Replace**, not **Append**, the first time after upgrading, so the old Pods integration is removed from the Xcode project.
4. Open `Unity-iPhone.xcworkspace` if the build created one, otherwise `Unity-iPhone.xcodeproj`.

### Custom extension targets

If you added your own target that uses OneSignal, such as a Live Activities widget extension, remove its `OneSignalXCFramework` pod from your Podfile edits. Link the Swift package product from an `IPostprocessBuildWithReport` instead:

```csharp
using OneSignalSDK.iOS;
using UnityEditor.iOS.Xcode;

var projectPath = PBXProject.GetPBXProjectPath(report.summary.outputPath);
var project = new PBXProject();
project.ReadFromFile(projectPath);

var widgetGuid = project.TargetGuidByName("OneSignalWidgetExtension");
OneSignalSwiftPackage.AddProduct(project, widgetGuid, "OneSignalFramework");

project.WriteToFile(projectPath);
```

`AddProduct` adds the package reference when it's missing and pins it to the SDK's OneSignal iOS version, including re-pinning an older version. It doesn't add a second link if the target already links the product.

### Disabling location

The **Disable Location Module** setting and `ONESIGNAL_DISABLE_LOCATION` work as before. On iOS, the SDK now leaves the `OneSignalLocation` product out of the Xcode project. When you change the setting, build with **Replace** so a previously linked product isn't kept.

### Disabling in-app messages

6.1.0 adds a **Disable In-App Messages Module (iOS)** setting and an `ONESIGNAL_DISABLE_IN_APP_MESSAGES` environment variable. When either is set, the SDK leaves the `OneSignalInAppMessages` product, and the web view it contains, out of the Xcode project. See the [README](README.md#disable-in-app-messages-module-on-ios-optional) for details.
