using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    /// <summary>
    /// Looks for a newer release on GitHub, downloads it, checks it and swaps the program file.
    /// Nothing is downloaded or changed before the user agrees.
    /// </summary>
    internal static class Updater
    {
        private const int MaxProgramSize = 50 * 1024 * 1024, MaxTextSize = 2 * 1024 * 1024;

        /// <summary>True after a swap: the program must close and open again.</summary>
        public static bool RestartRequested { get; private set; }

        /// <summary>
        /// Returns the newest release if it is newer than this program; null if there is none.
        /// Without internet it throws an error accepted by <see cref="IsExpected"/>.
        /// </summary>
        public static ReleaseInfo Check(int timeoutMs)
        {
            if (!AppInfo.HasRepository)
                return null;
            string json;
            try
            {
                json = Encoding.UTF8.GetString(Download("https://api.github.com/repos/" + AppInfo.Repository + "/releases/latest",
                    timeoutMs, MaxTextSize, null));
            }
            catch (WebException e)
            {
                var answer = e.Response as HttpWebResponse;
                if (answer != null && answer.StatusCode == HttpStatusCode.NotFound)
                    return null; // No release published yet.
                throw;
            }

            var release = ReleaseInfo.Parse(json);
            return release != null && release.Version > AppInfo.Version ? release : null;
        }

        /// <summary>True for what can go wrong with the network, the disk or the server; anything else is a bug.</summary>
        public static bool IsExpected(Exception e)
            => e is WebException || e is IOException || e is UnauthorizedAccessException || e is InvalidDataException || e is FormatException;

        /// <summary>
        /// Downloads the release, checks its SHA-256 and puts it in the place of this program.
        /// </summary>
        public static void Install(ReleaseInfo release, string programPath, Action<int> progress)
        {
            string expected = release.Sha256
                ?? ReleaseInfo.ParseHash(Encoding.UTF8.GetString(Download(release.ChecksumUrl, 15000, MaxTextSize, null)));
            byte[] program = Download(release.DownloadUrl, 60000, MaxProgramSize, progress);
            if (expected == null || Hash(program) != expected)
                throw new InvalidDataException(T("The downloaded file does not match its checksum. Nothing was changed."));
            string fresh = programPath + ".new";
            File.WriteAllBytes(fresh, program);
            var info = FileVersionInfo.GetVersionInfo(fresh);
            if (info.ProductName != AppInfo.Name)
            {
                File.Delete(fresh);
                throw new InvalidDataException(T("The downloaded file is not NumaDeck. Nothing was changed."));
            }

            Swap(fresh, programPath);
            Installation.SetVersion(programPath, release.Version);
            RestartRequested = true;
        }

        /// <summary>Windows lets a running program be renamed, but not overwritten.</summary>
        internal static void Swap(string fresh, string programPath)
        {
            string old = programPath + ".old";
            if (File.Exists(old))
                File.Delete(old);
            File.Move(programPath, old);
            try
            {
                File.Move(fresh, programPath);
            }
            catch
            {
                File.Move(old, programPath);
                throw;
            }
        }

        /// <summary>Removes what a previous update left behind.</summary>
        public static void CleanUp(string programPath)
        {
            foreach (var file in new[] { programPath + ".old", programPath + ".new" })
            {
                try
                {
                    File.Delete(file);
                }
                catch (IOException)
                {
                    // The previous version is still closing. The next start removes it.
                }
                catch (UnauthorizedAccessException)
                {
                }
            }
        }

        internal static string Hash(byte[] data)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "").ToLowerInvariant();
        }

        internal static bool IsTrusted(Uri u)
            => u.Scheme == "https"
                && (u.Host == "api.github.com" || u.Host == "github.com" || u.Host.EndsWith(".githubusercontent.com", StringComparison.Ordinal));

        internal static byte[] Download(string url, int timeoutMs, int maxSize, Action<int> progress)
        {
            var address = new Uri(url);
            if (!IsTrusted(address))
                throw new InvalidDataException(T("unexpected address"));
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var request = (HttpWebRequest)WebRequest.Create(address);
            request.UserAgent = AppInfo.Name + "/" + AppInfo.VersionText;
            request.Timeout = request.ReadWriteTimeout = timeoutMs;
            using (var response = request.GetResponse())
            using (var input = response.GetResponseStream())
            using (var output = new MemoryStream())
            {
                if (!IsTrusted(response.ResponseUri))
                    throw new InvalidDataException(T("unexpected address"));
                var buffer = new byte[65536];
                int read;
                while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                {
                    output.Write(buffer, 0, read);
                    if (output.Length > maxSize)
                        throw new InvalidDataException(T("file too large"));
                    if (progress != null && response.ContentLength > 0)
                        progress((int)(output.Length * 100 / response.ContentLength));
                }

                return output.ToArray();
            }
        }
    }
}
