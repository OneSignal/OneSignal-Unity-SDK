/*
 * Modified MIT License
 *
 * Copyright 2023 OneSignal
 *
 * Permission is hereby granted, free of charge, to any person obtaining a copy
 * of this software and associated documentation files (the "Software"), to deal
 * in the Software without restriction, including without limitation the rights
 * to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
 * copies of the Software, and to permit persons to whom the Software is
 * furnished to do so, subject to the following conditions:
 *
 * 1. The above copyright notice and this permission notice shall be included in
 * all copies or substantial portions of the Software.
 *
 * 2. All copies of substantial portions of the Software may only be used in connection
 * with services provided by OneSignal.
 *
 * THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
 * IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
 * FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
 * AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
 * LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
 * OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN
 * THE SOFTWARE.
 */

using System;
using System.IO;
using UnityEditor;
using UnityDebug = UnityEngine.Debug;

namespace OneSignalSDK.iOS
{
    [InitializeOnLoad]
    internal static class OneSignaliOSDependencies
    {
        static OneSignaliOSDependencies()
        {
            if (AssetDatabase.IsAssetImportWorkerProcess())
                return;

            OneSignalSDK.OneSignalSDKSettings.Changed += WriteDependencies;
            WriteDependencies();
        }

        internal static void WriteDependencies()
        {
            var contents = OneSignalSDK.OneSignalSDKSettings.EffectiveDisableLocation
                ? DisabledLocationDependencies
                : DefaultDependencies;

            try
            {
                if (
                    File.Exists(_dependenciesPath)
                    && File.ReadAllText(_dependenciesPath) == contents
                )
                    return;

                Directory.CreateDirectory(Path.GetDirectoryName(_dependenciesPath));
                File.WriteAllText(_dependenciesPath, contents);
                AssetDatabase.ImportAsset(_dependenciesPath);
            }
            catch (Exception exception)
            {
                UnityDebug.LogWarning(
                    $"Could not update OneSignal iOS dependencies at {_dependenciesPath}: {exception.Message}"
                );
            }
        }

        internal const string Version = "5.8.1";

        // CocoaPods trunk is read-only, so the pod can't move past its last published version.
        // It's only used when External Dependency Manager can't add Swift packages.
        internal const string PodVersion = "5.8.1";

        internal const string ServiceExtensionTargetName = "OneSignalNotificationServiceExtension";

        internal const string RepositoryUrl = "https://github.com/OneSignal/OneSignal-XCFramework";

        private static readonly string _dependenciesPath = Path.Combine(
            "Assets",
            "OneSignal",
            "Editor",
            "OneSignaliOSDependencies.xml"
        );

        // Unity Cloud Build projects don't get the service extension target.
        private static string ExtensionPackage =>
#if UNITY_CLOUD_BUILD
            "";
#else
            $@"    <swiftPackage name=""OneSignalExtension"" target=""{ServiceExtensionTargetName}"" />
";
#endif

        private static string DefaultDependencies =>
            $@"<dependencies>
  <remoteSwiftPackage url=""{RepositoryUrl}"" version=""{Version}"">
    <swiftPackage name=""OneSignalFramework"" target=""All"" replacesPod=""OneSignalXCFramework"" />
    <swiftPackage name=""OneSignalInAppMessages"" target=""All"" />
    <swiftPackage name=""OneSignalLocation"" target=""All"" />
{ExtensionPackage}  </remoteSwiftPackage>
  <iosPods>
    <iosPod name=""OneSignalXCFramework"" version=""{PodVersion}"" addToAllTargets=""true"" />
  </iosPods>
</dependencies>
";

        private static string DisabledLocationDependencies =>
            $@"<dependencies>
  <remoteSwiftPackage url=""{RepositoryUrl}"" version=""{Version}"">
    <swiftPackage name=""OneSignalFramework"" target=""All"" replacesPod=""OneSignalXCFramework/OneSignal,OneSignalXCFramework/OneSignalInAppMessages"" />
    <swiftPackage name=""OneSignalInAppMessages"" target=""All"" />
{ExtensionPackage}  </remoteSwiftPackage>
  <iosPods>
    <iosPod name=""OneSignalXCFramework/OneSignal"" version=""{PodVersion}"" addToAllTargets=""true"" />
    <iosPod name=""OneSignalXCFramework/OneSignalInAppMessages"" version=""{PodVersion}"" addToAllTargets=""true"" />
  </iosPods>
</dependencies>
";
    }
}
