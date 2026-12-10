/*
 * Modified MIT License
 *
 * Copyright 2026 OneSignal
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
using System.Text.RegularExpressions;
using UnityEditor.iOS.Xcode;

namespace OneSignalSDK.iOS
{
    /// <summary>
    /// Adds the OneSignal iOS SDK to an exported Xcode project as a Swift package.
    /// </summary>
    public static class OneSignalSwiftPackage
    {
        public const string RepositoryUrl = "https://github.com/OneSignal/OneSignal-XCFramework";
        public const string Version = "5.9.0";

        /// <summary>
        /// Links a OneSignal package product, such as <c>OneSignalFramework</c> or
        /// <c>OneSignalExtension</c>, to a target. Safe to call again on appended builds.
        /// </summary>
        public static void AddProduct(PBXProject project, string targetGuid, string product)
        {
            var packageGuid = GetOrAddReference(project);

            if (TargetHasProduct(project.WriteToString(), targetGuid, product))
                return;

            project.AddRemotePackageFrameworkToProject(targetGuid, product, packageGuid, false);
        }

        private static string GetOrAddReference(PBXProject project)
        {
            var contents = project.WriteToString();
            var match = ReferenceRegex.Match(contents);

            if (!match.Success)
                return project.AddRemotePackageReferenceAtVersion(RepositoryUrl, Version);

            var requirement = match.Groups["requirement"];
            var pinned =
                $"requirement = {{\n\t\t\t\tkind = exactVersion;\n\t\t\t\tversion = {Version};\n\t\t\t}};";

            if (requirement.Value != pinned)
                project.ReadFromString(
                    contents
                        .Remove(requirement.Index, requirement.Length)
                        .Insert(requirement.Index, pinned)
                );

            return match.Groups["guid"].Value;
        }

        private static bool TargetHasProduct(string contents, string targetGuid, string product)
        {
            var target = new Regex(
                $@"\t\t{targetGuid} /\* .+? \*/ = {{\s*isa = PBXNativeTarget;.*?\n\t\t}};",
                RegexOptions.Singleline
            ).Match(contents);

            return target.Success
                && Regex.IsMatch(
                    target.Value,
                    $@"packageProductDependencies = \([^)]*/\* {Regex.Escape(product)} \*/"
                );
        }

        private static readonly Regex ReferenceRegex = new Regex(
            @"(?<guid>[0-9A-F]{24}) /\* XCRemoteSwiftPackageReference ""[^""]*"" \*/ = {\s*isa = XCRemoteSwiftPackageReference;\s*repositoryURL = ""?"
                + Regex.Escape(RepositoryUrl)
                + @"(?:\.git)?""?;\s*(?<requirement>requirement = {[^}]*};)"
        );
    }
}
#endif
