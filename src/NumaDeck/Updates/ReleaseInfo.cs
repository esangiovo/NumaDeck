using System;
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace NumaDeck
{
    /// <summary>
    /// A release published on GitHub.
    /// </summary>
    internal class ReleaseInfo
    {
        public const string FileName = "NumaDeck.exe";

        public Version Version;
        public string Notes, PageUrl, DownloadUrl, ChecksumUrl;

        /// <summary>SHA-256 of the program in hexadecimal; null if only the checksum file has it.</summary>
        public string Sha256;

        public long Size;

        /// <summary>
        /// Reads the answer of GitHub's "latest release" call. Returns null if it has no program to download.
        /// </summary>
        public static ReleaseInfo Parse(string json)
        {
            int position = 0;
            var root = MiniJson.Parse(json, ref position);
            var version = ParseVersion(MiniJson.Get(root, "tag_name") as string);
            if (version == null)
                return null;
            var release = new ReleaseInfo
            {
                Version = version,
                Notes = MiniJson.Get(root, "body") as string ?? "",
                PageUrl = MiniJson.Get(root, "html_url") as string
            };
            foreach (var asset in MiniJson.Get(root, "assets") as IList ?? new List<object>())
            {
                string name = MiniJson.Get(asset, "name") as string, url = MiniJson.Get(asset, "browser_download_url") as string;
                if (name == FileName)
                {
                    release.DownloadUrl = url;
                    release.Size = (long)MiniJson.ToNumber(MiniJson.Get(asset, "size"));
                    release.Sha256 = ParseHash(MiniJson.Get(asset, "digest") as string);
                }
                else if (name == FileName + ".sha256")
                    release.ChecksumUrl = url;
            }

            bool canVerify = release.Sha256 != null || release.ChecksumUrl != null;
            return release.DownloadUrl != null && canVerify ? release : null;
        }

        /// <summary>Accepts "5.1", "v5.1" and "v5.1.2". Anything else, such as "v5.1-beta", is null.</summary>
        internal static Version ParseVersion(string tag)
        {
            var m = Regex.Match(tag ?? "", @"^v?(\d{1,5}\.\d{1,5}(\.\d{1,5})?)$");
            return m.Success ? AppInfo.Normalize(new Version(m.Groups[1].Value)) : null;
        }

        /// <summary>Finds a SHA-256 in "sha256:abc..." or in the "abc...  NumaDeck.exe" of a checksum file.</summary>
        internal static string ParseHash(string text)
        {
            var m = Regex.Match(text ?? "", @"\b[0-9a-fA-F]{64}\b");
            return m.Success ? m.Value.ToLowerInvariant() : null;
        }
    }
}
