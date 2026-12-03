using System;
using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace LuckyStrikeCleanUp
{
    public class UpdateCheckResult
    {
        public bool HasUpdate { get; set; }
        public string LatestVersion { get; set; }
        public string ReleaseUrl { get; set; }
        public string CurrentVersion { get; set; }
    }

    public static class UpdateChecker
    {
        private const string LatestReleaseApiUrl = "https://api.github.com/repos/kadirersoy/LuckyStrike-CoreCare/releases/latest";

        public static string GetCurrentVersionString()
        {
            try
            {
                Version v = Assembly.GetExecutingAssembly().GetName().Version;
                if (v != null)
                    return string.Format("{0}.{1}.{2}", v.Major, v.Minor, v.Build);
            }
            catch { }
            return "1.1.0";
        }

        public static async Task<UpdateCheckResult> CheckForUpdateAsync()
        {
            return await Task.Run(() =>
            {
                var result = new UpdateCheckResult
                {
                    HasUpdate = false,
                    CurrentVersion = GetCurrentVersionString()
                };

                try
                {
                    // .NET Framework 4.5 defaults to TLS 1.0; enable TLS 1.2 (3072) explicitly for GitHub API
                    ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;

                    var req = (HttpWebRequest)WebRequest.Create(LatestReleaseApiUrl);
                    req.Method = "GET";
                    req.UserAgent = "CoreCare-UpdateChecker";
                    req.Accept = "application/vnd.github+json";
                    req.Timeout = 5000;
                    req.ReadWriteTimeout = 5000;

                    using (var resp = (HttpWebResponse)req.GetResponse())
                    using (var stream = resp.GetResponseStream())
                    {
                        if (stream == null) return result;
                        using (var reader = new System.IO.StreamReader(stream))
                        {
                            string json = reader.ReadToEnd();
                            Match tagMatch = Regex.Match(json, "\"tag_name\"\\s*:\\s*\"([^\"]+)\"");
                            Match urlMatch = Regex.Match(json, "\"html_url\"\\s*:\\s*\"(https://github\\.com/[^\"]+/releases/tag/[^\"]+)\"");

                            if (!tagMatch.Success) return result;

                            string rawTag = tagMatch.Groups[1].Value.Trim();
                            string cleanVer = rawTag.TrimStart('v', 'V');
                            string releaseUrl = urlMatch.Success
                                ? urlMatch.Groups[1].Value
                                : "https://github.com/kadirersoy/LuckyStrike-CoreCare/releases/latest";

                            Version latest;
                            Version current;
                            if (TryParseVersion(cleanVer, out latest) && TryParseVersion(result.CurrentVersion, out current))
                            {
                                result.LatestVersion = "v" + cleanVer;
                                result.ReleaseUrl = releaseUrl;
                                result.HasUpdate = latest > current;
                            }
                        }
                    }
                }
                catch
                {
                    // Silent offline/network fallback - never interrupt user
                }

                return result;
            });
        }

        private static bool TryParseVersion(string text, out Version parsed)
        {
            parsed = null;
            if (string.IsNullOrWhiteSpace(text)) return false;
            string[] parts = text.Split('.');
            try
            {
                int major = parts.Length > 0 ? int.Parse(parts[0]) : 0;
                int minor = parts.Length > 1 ? int.Parse(parts[1]) : 0;
                int build = parts.Length > 2 ? int.Parse(parts[2]) : 0;
                int rev = parts.Length > 3 ? int.Parse(parts[3]) : 0;
                parsed = new Version(major, minor, build, rev);
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
