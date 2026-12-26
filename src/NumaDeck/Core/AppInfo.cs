using System;
using System.Reflection;

namespace NumaDeck
{
    /// <summary>
    /// Name, version and home of the program.
    /// </summary>
    internal static class AppInfo
    {
        public const string Name = "NumaDeck";

        public static readonly Version Version = Normalize(Assembly.GetExecutingAssembly().GetName().Version);

        public static string VersionText => Version.ToString();

        /// <summary>
        /// "owner/name" on GitHub. Filled in by the build (see Directory.Build.props), so a fork checks its own releases.
        /// Empty in builds made without a repository; updates and issue links are then turned off.
        /// </summary>
        public static readonly string Repository = ReadRepository();

        public static bool HasRepository => Repository.Length > 0;

        public static string ProjectUrl => "https://github.com/" + Repository;

        /// <summary>Drops the trailing zeros .NET adds, so 5.0.0.0 and the tag v5.0.0 compare as equal.</summary>
        internal static Version Normalize(Version v) => new Version(v.Major, v.Minor, Math.Max(0, v.Build));

        private static string ReadRepository()
        {
            foreach (AssemblyMetadataAttribute a in Assembly.GetExecutingAssembly()
                .GetCustomAttributes(typeof(AssemblyMetadataAttribute), false))
            {
                if (a.Key == "Repository" && a.Value != null && a.Value.Split('/').Length == 2)
                    return a.Value;
            }

            return "";
        }
    }
}
