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

        // CocoaPods trunk is read-only, so newer OneSignalXCFramework versions ship only via SPM.
        internal const string Version = "5.8.1";

        private static readonly string _dependenciesPath = Path.Combine(
            "Assets",
            "OneSignal",
            "Editor",
            "OneSignaliOSDependencies.xml"
        );

        private static string DefaultDependencies =>
            $@"<dependencies>
  <iosPods>
    <iosPod name=""OneSignalXCFramework"" version=""{Version}"" addToAllTargets=""true"" />
  </iosPods>
</dependencies>
";

        private static string DisabledLocationDependencies =>
            $@"<dependencies>
  <iosPods>
    <iosPod name=""OneSignalXCFramework/OneSignal"" version=""{Version}"" addToAllTargets=""true"" />
    <iosPod name=""OneSignalXCFramework/OneSignalInAppMessages"" version=""{Version}"" addToAllTargets=""true"" />
  </iosPods>
</dependencies>
";
    }
}
