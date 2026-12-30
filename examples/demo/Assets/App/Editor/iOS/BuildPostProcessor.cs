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
#if UNITY_IOS

using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEditor.iOS.Xcode;
using UnityEditor.iOS.Xcode.Extensions;
using OneSignalSDK.iOS;
using System.IO;
using System.Linq;

namespace App.Editor.iOS
{
    /// <summary>
    /// Adds the OneSignalWidgetExtension to the iOS project and enables the main target
    /// for Live Activities.
    /// </summary>
    public class BuildPostProcessor : IPostprocessBuildWithReport
    {
        private static readonly string WidgetExtensionTargetRelativePath = "OneSignalWidget";
        private static readonly string WidgetExtensionTargetName = "OneSignalWidgetExtension";
        private static readonly string WidgetExtensionPath = Path.Combine("iOS", "OneSignalWidget");
        private static readonly string[] WidgetExtensionFiles = new string[]
        {
            "Assets.xcassets",
            "OneSignalWidgetBundle.swift",
            "OneSignalWidgetLiveActivity.swift",
        };

        private static readonly string SoundsSourceDir = Path.Combine("iOS", "Sounds");
        private static readonly string[] CustomSoundFiles = new string[] { "vine_boom.wav" };
        private static readonly string NotificationIconsSourceDir = Path.Combine(
            "iOS",
            "NotificationIcons"
        );
        private static readonly string[] NotificationIconFiles = new string[]
        {
            "template-bookmark-icon.png",
            "template-share-icon.png",
        };
        private const string NotificationServiceExtensionTargetName =
            "OneSignalNotificationServiceExtension";

        public int callbackOrder => 46;

        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.iOS)
                return;

            Debug.Log(
                "BuildPostProcessor.OnPostprocessBuild for target "
                    + report.summary.platform
                    + " at path "
                    + report.summary.outputPath
                    + " with CWD "
                    + Directory.GetCurrentDirectory()
            );

            EnableAppForLiveActivities(report.summary.outputPath);
            CreateWidgetExtension(report.summary.outputPath);
            AddCustomSoundsToMainTarget(report.summary.outputPath);
            AddNotificationIconsToTargets(report.summary.outputPath);

            Debug.Log("BuildPostProcessor.OnPostprocessBuild complete");
        }

        static void EnableAppForLiveActivities(string outputPath)
        {
            var plistPath = Path.Combine(outputPath, "Info.plist");

            if (!File.Exists(plistPath))
            {
                Debug.LogError($"Could not find PList {plistPath}!");
                return;
            }

            var mainPlist = new PlistDocument();
            mainPlist.ReadFromFile(plistPath);
            mainPlist.root.SetBoolean("NSSupportsLiveActivities", true);
            mainPlist.WriteToFile(plistPath);
        }

        static void CreateWidgetExtension(string outputPath)
        {
            AddWidgetExtensionToProject(outputPath);
        }

        /// <summary>
        /// Copies bundled .wav files into the Xcode project and registers them on the main
        /// target's Resources build phase so `ios_sound` payload values resolve to a real
        /// `UNNotificationSound` resource in the .app bundle.
        /// </summary>
        static void AddCustomSoundsToMainTarget(string outputPath)
        {
            var project = new PBXProject();
            var projectPath = PBXProject.GetPBXProjectPath(outputPath);
            project.ReadFromString(File.ReadAllText(projectPath));

            var mainTargetGuid = project.GetUnityMainTargetGuid();

            foreach (var fileName in CustomSoundFiles)
            {
                var sourcePath = Path.Combine(SoundsSourceDir, fileName);
                if (!File.Exists(sourcePath))
                {
                    Debug.LogWarning(
                        $"Custom sound asset missing at {sourcePath}; skipping iOS bundling."
                    );
                    continue;
                }

                var destAbsolutePath = Path.Combine(outputPath, fileName);
                File.Copy(sourcePath, destAbsolutePath, true);

                if (!string.IsNullOrEmpty(project.FindFileGuidByProjectPath(fileName)))
                    continue;

                var fileGuid = project.AddFile(fileName, fileName);
                project.AddFileToBuild(mainTargetGuid, fileGuid);
            }

            project.WriteToFile(projectPath);
        }

        static void AddNotificationIconsToTargets(string outputPath)
        {
            var project = new PBXProject();
            var projectPath = PBXProject.GetPBXProjectPath(outputPath);
            project.ReadFromString(File.ReadAllText(projectPath));

            var mainTargetGuid = project.GetUnityMainTargetGuid();
            var extensionTargetGuid = project.TargetGuidByName(
                NotificationServiceExtensionTargetName
            );

            if (string.IsNullOrEmpty(extensionTargetGuid))
            {
                Debug.LogWarning(
                    $"{NotificationServiceExtensionTargetName} target is missing; notification icons will only be bundled with the main app."
                );
            }

            foreach (var fileName in NotificationIconFiles)
            {
                var sourcePath = Path.Combine(NotificationIconsSourceDir, fileName);
                if (!File.Exists(sourcePath))
                {
                    Debug.LogWarning(
                        $"Notification action icon missing at {sourcePath}; skipping iOS bundling."
                    );
                    continue;
                }

                var destAbsolutePath = Path.Combine(outputPath, fileName);
                File.Copy(sourcePath, destAbsolutePath, true);

                var fileGuid = project.FindFileGuidByProjectPath(fileName);
                if (string.IsNullOrEmpty(fileGuid))
                    fileGuid = project.AddFile(fileName, fileName);

                project.AddFileToBuild(mainTargetGuid, fileGuid);

                if (!string.IsNullOrEmpty(extensionTargetGuid))
                    project.AddFileToBuild(extensionTargetGuid, fileGuid);
            }

            project.WriteToFile(projectPath);
        }

        static void AddWidgetExtensionToProject(string outputPath)
        {
            var project = new PBXProject();
            var projectPath = PBXProject.GetPBXProjectPath(outputPath);
            project.ReadFromString(File.ReadAllText(projectPath));

            CreateWidgetPlist(outputPath);

            var extensionGuid = project.TargetGuidByName(WidgetExtensionTargetName);

            // Projects exported before the Swift package was added already have the target.
            if (!string.IsNullOrEmpty(extensionGuid))
            {
                OneSignalSwiftPackage.AddProduct(project, extensionGuid, "OneSignalFramework");
                project.WriteToFile(projectPath);
                return;
            }

            extensionGuid = project.AddAppExtension(
                project.GetUnityMainTargetGuid(),
                WidgetExtensionTargetName,
                $"{PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.iOS)}.{WidgetExtensionTargetName}",
                $"{WidgetExtensionTargetRelativePath}/Info.plist"
            );

            var buildPhaseID = project.AddSourcesBuildPhase(extensionGuid);

            foreach (var file in WidgetExtensionFiles)
            {
                var destPathRelative = Path.Combine(WidgetExtensionTargetRelativePath, file);
                var sourceFileGuid = project.AddFile(destPathRelative, destPathRelative);
                project.AddFileToBuildSection(extensionGuid, buildPhaseID, sourceFileGuid);
                CopyFileOrDirectory(
                    Path.Combine(WidgetExtensionPath, file),
                    Path.Combine(outputPath, destPathRelative)
                );
            }

            project.SetBuildProperty(extensionGuid, "TARGETED_DEVICE_FAMILY", "1,2");
            project.SetBuildProperty(extensionGuid, "IPHONEOS_DEPLOYMENT_TARGET", "17.0");
            project.SetBuildProperty(extensionGuid, "SWIFT_VERSION", "5.0");

            OneSignalSwiftPackage.AddProduct(project, extensionGuid, "OneSignalFramework");

            project.WriteToFile(projectPath);
        }

        // iOS expects an app extension's version to match its app's.
        static void CreateWidgetPlist(string outputPath)
        {
            var widgetDestPath = Path.Combine(outputPath, WidgetExtensionTargetRelativePath);
            Directory.CreateDirectory(widgetDestPath);

            var plist = new PlistDocument();
            plist.ReadFromFile(Path.Combine(WidgetExtensionPath, "Info.plist"));
            plist.root.SetString("CFBundleShortVersionString", PlayerSettings.bundleVersion);
            plist.root.SetString("CFBundleVersion", PlayerSettings.iOS.buildNumber);
            plist.WriteToFile(Path.Combine(widgetDestPath, "Info.plist"));
        }

        static void CopyFileOrDirectory(string sourcePath, string destinationPath)
        {
            var file = new FileInfo(sourcePath);
            var dir = new DirectoryInfo(sourcePath);

            if (!file.Exists && !dir.Exists)
            {
                return;
            }

            if (file.Exists)
            {
                file.CopyTo(destinationPath, true);
            }
            else
            {
                Directory.CreateDirectory(destinationPath);

                foreach (
                    FileInfo childFile in dir.EnumerateFiles().Where(f => !f.Name.EndsWith(".meta"))
                )
                {
                    CopyFileOrDirectory(
                        childFile.FullName,
                        Path.Combine(destinationPath, childFile.Name)
                    );
                }

                foreach (DirectoryInfo subDir in dir.GetDirectories())
                {
                    CopyFileOrDirectory(
                        subDir.FullName,
                        Path.Combine(destinationPath, subDir.Name)
                    );
                }
            }
        }
    }
}
#endif
