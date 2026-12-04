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

using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace OneSignalSDK.iOS
{
    internal static class SwiftPackageReferences
    {
        private static readonly Regex ObjectRegex = new Regex(
            @"^\t\t(?<guid>[0-9A-F]{24}) /\*[^\n]*?\*/ = \{(?:[^\n]*\};|\n.*?\n\t\t\};)\n",
            RegexOptions.Multiline | RegexOptions.Singleline
        );

        /// <summary>
        /// Removes a remote Swift package from pbxproj contents, along with its product
        /// dependencies and the build files that link them.
        /// </summary>
        public static string Remove(string contents, string repositoryUrl)
        {
            var url = Regex.Escape(repositoryUrl);
            var objects = ObjectRegex.Matches(contents).Cast<Match>().ToList();

            var packages = Guids(
                objects,
                body =>
                    Regex.IsMatch(
                        body,
                        $@"isa = XCRemoteSwiftPackageReference;\s*repositoryURL = ""?{url}(?:\.git)?""?;"
                    )
            );

            if (packages.Count == 0)
                return contents;

            var products = Guids(
                objects,
                body =>
                    body.Contains("isa = XCSwiftPackageProductDependency;")
                    && packages.Any(guid => body.Contains($"package = {guid} "))
            );

            var buildFiles = Guids(
                objects,
                body =>
                    body.Contains("isa = PBXBuildFile;")
                    && products.Any(guid => body.Contains($"productRef = {guid} "))
            );

            var removed = new HashSet<string>(packages.Concat(products).Concat(buildFiles));

            foreach (var match in objects.Where(m => removed.Contains(m.Groups["guid"].Value)).Reverse())
                contents = contents.Remove(match.Index, match.Length);

            var listEntry = new Regex(
                $@"^\t+(?:{string.Join("|", removed)}) /\*[^\n]*?\*/,\n",
                RegexOptions.Multiline
            );

            return listEntry.Replace(contents, "");
        }

        private static List<string> Guids(List<Match> objects, System.Func<string, bool> matches) =>
            objects.Where(m => matches(m.Value)).Select(m => m.Groups["guid"].Value).ToList();
    }
}
