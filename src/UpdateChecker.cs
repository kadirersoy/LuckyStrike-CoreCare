using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace LuckyStrikeCleanUp
{
    public class UpdateCheckResult
    {
        public bool Success { get; set; }
        public bool HasUpdate { get; set; }
        public string CurrentVersion { get; set; }
        public string LatestVersion { get; set; }
        public string ReleaseUrl { get; set; }
        public string ReleaseNotes { get; set; }
        public string MsiDownloadUrl { get; set; }
        public string MsiFileName { get; set; }
        public string PortableDownloadUrl { get; set; }
        public string PortableFileName { get; set; }
        public string ErrorMessage { get; set; }
    }

    public static class UpdateChecker
    {
        private const string LatestReleaseApiUrl = "https://api.github.com/repos/kadirersoy/LuckyStrike-CoreCare/releases/latest";
        private const string FallbackReleasesUrl = "https://github.com/kadirersoy/LuckyStrike-CoreCare/releases/latest";
        private const string RegistryKeyPath = @"Software\LuckyStrike\CoreCare";

        public static string GetCurrentVersionString()
        {
            try
            {
                Version v = Assembly.GetExecutingAssembly().GetName().Version;
                if (v != null)
                    return string.Format("{0}.{1}.{2}", v.Major, v.Minor, Math.Max(0, v.Build));
            }
            catch { }
            return "2.1.0";
        }

        public static bool IsMsiInstalled()
        {
            try
            {
                string exePath = "";
                try
                {
                    Process proc = Process.GetCurrentProcess();
                    if (proc != null && proc.MainModule != null)
                        exePath = proc.MainModule.FileName ?? "";
                }
                catch { }

                if (string.IsNullOrWhiteSpace(exePath))
                    exePath = Assembly.GetExecutingAssembly().Location ?? "";

                if (string.IsNullOrWhiteSpace(exePath))
                    return false;

                string progFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
                string progFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);

                bool inProgramFiles = (!string.IsNullOrWhiteSpace(progFiles) &&
                                       exePath.StartsWith(progFiles, StringComparison.OrdinalIgnoreCase)) ||
                                      (!string.IsNullOrWhiteSpace(progFilesX86) &&
                                       exePath.StartsWith(progFilesX86, StringComparison.OrdinalIgnoreCase));
                if (!inProgramFiles)
                    return false;

                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RegistryKeyPath, false))
                {
                    if (key != null)
                    {
                        object installedObj = key.GetValue("installed");
                        string installedVal = installedObj != null ? installedObj.ToString() : "";
                        object cleanupObj = key.GetValue("DesktopCleanup");
                        string cleanupVal = cleanupObj != null ? cleanupObj.ToString() : "";
                        if (string.Equals(installedVal, "1", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(cleanupVal, "1", StringComparison.OrdinalIgnoreCase))
                        {
                            return true;
                        }
                    }
                }

                string exeDir = (Path.GetDirectoryName(exePath) ?? "").TrimEnd('\\');
                string msiDir64 = !string.IsNullOrWhiteSpace(progFiles) ? Path.Combine(progFiles, "CoreCare").TrimEnd('\\') : "";
                string msiDir86 = !string.IsNullOrWhiteSpace(progFilesX86) ? Path.Combine(progFilesX86, "CoreCare").TrimEnd('\\') : "";

                return (!string.IsNullOrEmpty(msiDir64) && string.Equals(exeDir, msiDir64, StringComparison.OrdinalIgnoreCase)) ||
                       (!string.IsNullOrEmpty(msiDir86) && string.Equals(exeDir, msiDir86, StringComparison.OrdinalIgnoreCase));
            }
            catch
            {
                return false;
            }
        }

        public static Task<UpdateCheckResult> CheckForUpdateAsync()
        {
            return CheckForUpdateAsync(CancellationToken.None);
        }

        public static async Task<UpdateCheckResult> CheckForUpdateAsync(CancellationToken ct)
        {
            return await Task.Run(() =>
            {
                string currentVer = GetCurrentVersionString();
                var result = new UpdateCheckResult
                {
                    Success = false,
                    HasUpdate = false,
                    CurrentVersion = currentVer,
                    LatestVersion = currentVer,
                    ReleaseUrl = FallbackReleasesUrl,
                    ReleaseNotes = ""
                };

                try
                {
                    // .NET Framework 4.5 defaults to TLS 1.0; enable TLS 1.2 (3072) explicitly for GitHub API
                    ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;

                    var req = (HttpWebRequest)WebRequest.Create(LatestReleaseApiUrl);
                    req.Method = "GET";
                    req.UserAgent = "CoreCare-UpdateChecker/" + currentVer;
                    req.Accept = "application/vnd.github+json";
                    req.Timeout = 15000;
                    req.ReadWriteTimeout = 15000;

                    using (ct.Register(delegate { try { req.Abort(); } catch { } }))
                    using (var resp = (HttpWebResponse)req.GetResponse())
                    using (var stream = resp.GetResponseStream())
                    {
                        if (stream == null)
                        {
                            result.ErrorMessage = "Empty response stream.";
                            return result;
                        }

                        using (var reader = new StreamReader(stream, Encoding.UTF8))
                        {
                            string json = reader.ReadToEnd();
                            ct.ThrowIfCancellationRequested();

                            string rawTag = ExtractJsonStringValue(json, "tag_name");
                            string cleanVer = rawTag.Trim().TrimStart('v', 'V');
                            string releaseUrl = ExtractJsonStringValue(json, "html_url");
                            if (string.IsNullOrWhiteSpace(releaseUrl) ||
                                releaseUrl.IndexOf("/releases/tag/", StringComparison.OrdinalIgnoreCase) < 0)
                            {
                                Match urlMatch = Regex.Match(json, "\"html_url\"\\s*:\\s*\"(https://github\\.com/[^\"]+/releases/tag/[^\"]+)\"");
                                if (urlMatch.Success)
                                    releaseUrl = urlMatch.Groups[1].Value;
                                else
                                    releaseUrl = FallbackReleasesUrl;
                            }

                            string body = ExtractJsonStringValue(json, "body");
                            if (!string.IsNullOrEmpty(body))
                                body = body.Replace("\r\n", "\n").Trim();

                            ParseAssets(json, result);

                            Version latest;
                            Version current;
                            if (!string.IsNullOrEmpty(cleanVer) && TryParseVersion(cleanVer, out latest) && TryParseVersion(currentVer, out current))
                            {
                                string normLatest = string.Format("{0}.{1}.{2}", latest.Major, latest.Minor, Math.Max(0, latest.Build));
                                result.Success = true;
                                result.LatestVersion = normLatest;
                                result.ReleaseUrl = releaseUrl;
                                result.ReleaseNotes = body ?? "";
                                result.HasUpdate = latest > current;
                            }
                            else
                            {
                                result.ErrorMessage = "Invalid release tag format.";
                            }
                        }
                    }
                }
                catch (OperationCanceledException)
                {
                    result.ErrorMessage = "Cancelled.";
                }
                catch (Exception ex)
                {
                    result.ErrorMessage = ex.Message;
                }

                return result;
            }, ct);
        }

        public static async Task DownloadFileAsync(string url, string destinationPath, Action<double> progressCallback, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(url))
                throw new ArgumentException("Download URL is empty.");

            string dir = Path.GetDirectoryName(destinationPath);
            if (!string.IsNullOrWhiteSpace(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            string tempPath = destinationPath + ".downloading";
            try
            {
                await Task.Run(() =>
                {
                    ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;

                    var req = (HttpWebRequest)WebRequest.Create(url);
                    req.Method = "GET";
                    req.UserAgent = "CoreCare-Updater/" + GetCurrentVersionString();
                    req.AllowAutoRedirect = true;
                    req.Timeout = 30000;
                    req.ReadWriteTimeout = 30000;

                    using (ct.Register(delegate { try { req.Abort(); } catch { } }))
                    using (var resp = (HttpWebResponse)req.GetResponse())
                    using (var contentStream = resp.GetResponseStream())
                    {
                        if (contentStream == null)
                            throw new IOException("Download response stream is null.");

                        long totalBytes = resp.ContentLength;
                        using (var fileStream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920))
                        {
                            byte[] buffer = new byte[81920];
                            long totalRead = 0;
                            int bytesRead;
                            int lastReportedPct = -1;

                            while ((bytesRead = contentStream.Read(buffer, 0, buffer.Length)) > 0)
                            {
                                ct.ThrowIfCancellationRequested();
                                fileStream.Write(buffer, 0, bytesRead);
                                totalRead += bytesRead;

                                if (totalBytes > 0 && progressCallback != null)
                                {
                                    double pct = totalRead * 100.0 / totalBytes;
                                    if (pct < 0) pct = 0;
                                    if (pct > 100) pct = 100;
                                    int intPct = (int)Math.Round(pct);
                                    if (intPct != lastReportedPct)
                                    {
                                        lastReportedPct = intPct;
                                        progressCallback(pct);
                                    }
                                }
                            }
                        }
                    }

                    ct.ThrowIfCancellationRequested();
                    if (File.Exists(destinationPath))
                        File.Delete(destinationPath);
                    File.Move(tempPath, destinationPath);

                    if (progressCallback != null)
                        progressCallback(100.0);
                }, ct);
            }
            catch
            {
                try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
                throw;
            }
        }

        private static void ParseAssets(string json, UpdateCheckResult result)
        {
            if (string.IsNullOrEmpty(json) || result == null) return;

            int assetsIdx = json.IndexOf("\"assets\"", StringComparison.OrdinalIgnoreCase);
            if (assetsIdx < 0) return;

            int arrayStart = json.IndexOf('[', assetsIdx);
            if (arrayStart < 0) return;

            // Scan objects inside the assets array at bracket depth
            int depth = 0;
            bool inStr = false;
            bool escaped = false;
            int objStart = -1;

            for (int i = arrayStart; i < json.Length; i++)
            {
                char c = json[i];
                if (escaped)
                {
                    escaped = false;
                    continue;
                }
                if (c == '\\' && inStr)
                {
                    escaped = true;
                    continue;
                }
                if (c == '"')
                {
                    inStr = !inStr;
                    continue;
                }
                if (inStr) continue;

                if (c == '[' || c == '{')
                {
                    if (c == '{' && depth == 1)
                        objStart = i;
                    depth++;
                }
                else if (c == ']' || c == '}')
                {
                    depth--;
                    if (c == '}' && depth == 1 && objStart >= 0)
                    {
                        string objJson = json.Substring(objStart, i - objStart + 1);
                        string name = ExtractJsonStringValue(objJson, "name");
                        string dlUrl = ExtractJsonStringValue(objJson, "browser_download_url");
                        if (!string.IsNullOrWhiteSpace(name) && !string.IsNullOrWhiteSpace(dlUrl))
                        {
                            if (name.EndsWith(".msi", StringComparison.OrdinalIgnoreCase))
                            {
                                result.MsiFileName = name;
                                result.MsiDownloadUrl = dlUrl;
                            }
                            else if (name.IndexOf("Portable", StringComparison.OrdinalIgnoreCase) >= 0 &&
                                     (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ||
                                      name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)))
                            {
                                result.PortableFileName = name;
                                result.PortableDownloadUrl = dlUrl;
                            }
                        }
                        objStart = -1;
                    }
                    if (c == ']' && depth == 0)
                        break;
                }
            }
        }

        private static string ExtractJsonStringValue(string json, string key)
        {
            if (string.IsNullOrEmpty(json) || string.IsNullOrEmpty(key)) return "";
            string pattern = "\"" + Regex.Escape(key) + "\"\\s*:\\s*\"";
            Match m = Regex.Match(json, pattern);
            if (!m.Success) return "";

            int i = m.Index + m.Length;
            var sb = new StringBuilder();
            while (i < json.Length)
            {
                char c = json[i];
                if (c == '"')
                    break;

                if (c == '\\' && i + 1 < json.Length)
                {
                    char next = json[i + 1];
                    switch (next)
                    {
                        case '"': sb.Append('"'); i += 2; continue;
                        case '\\': sb.Append('\\'); i += 2; continue;
                        case '/': sb.Append('/'); i += 2; continue;
                        case 'b': sb.Append('\b'); i += 2; continue;
                        case 'f': sb.Append('\f'); i += 2; continue;
                        case 'n': sb.Append('\n'); i += 2; continue;
                        case 'r': sb.Append('\r'); i += 2; continue;
                        case 't': sb.Append('\t'); i += 2; continue;
                        case 'u':
                            if (i + 5 < json.Length)
                            {
                                string hex = json.Substring(i + 2, 4);
                                ushort code;
                                if (ushort.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code))
                                {
                                    sb.Append((char)code);
                                    i += 6;
                                    continue;
                                }
                            }
                            break;
                    }
                }
                sb.Append(c);
                i++;
            }
            return sb.ToString();
        }

        public static void CleanupOldDownloadedUpdates(string overrideUpdatesDir = null, string overrideCurrentVersion = null)
        {
            try
            {
                string updatesDir = !string.IsNullOrWhiteSpace(overrideUpdatesDir)
                    ? overrideUpdatesDir
                    : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CoreCare", "Updates");
                if (!Directory.Exists(updatesDir)) return;

                string curStr = !string.IsNullOrWhiteSpace(overrideCurrentVersion)
                    ? overrideCurrentVersion
                    : GetCurrentVersionString();
                Version curVer;
                TryParseVersion(curStr, out curVer);

                DateTime cutoffUtc = DateTime.UtcNow.AddHours(-24);
                foreach (string file in Directory.GetFiles(updatesDir))
                {
                    try
                    {
                        string name = Path.GetFileName(file) ?? "";
                        if (name.EndsWith(".downloading", StringComparison.OrdinalIgnoreCase))
                        {
                            File.Delete(file);
                            continue;
                        }

                        if (!name.EndsWith(".msi", StringComparison.OrdinalIgnoreCase))
                            continue;

                        bool shouldDelete = File.GetLastWriteTimeUtc(file) < cutoffUtc;
                        if (!shouldDelete && curVer != null)
                        {
                            Match vm = Regex.Match(name, @"CoreCare_v(\d+\.\d+\.\d+(?:\.\d+)?)_Setup\.msi", RegexOptions.IgnoreCase);
                            if (vm.Success)
                            {
                                Version fileVer;
                                if (TryParseVersion(vm.Groups[1].Value, out fileVer))
                                {
                                    var normFile = new Version(fileVer.Major, fileVer.Minor, Math.Max(0, fileVer.Build));
                                    var normCur = new Version(curVer.Major, curVer.Minor, Math.Max(0, curVer.Build));
                                    if (normFile <= normCur)
                                        shouldDelete = true;
                                }
                            }
                        }

                        if (shouldDelete)
                            File.Delete(file);
                    }
                    catch { }
                }
            }
            catch { }
        }

        public static string FormatReleaseNotesForDisplay(string markdown)
        {
            if (string.IsNullOrWhiteSpace(markdown)) return "";

            string normalized = markdown.Replace("\r\n", "\n").Replace("\r", "\n");
            string[] lines = normalized.Split('\n');
            var outLines = new List<string>();
            bool lastBlank = true;

            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (string.IsNullOrEmpty(line))
                {
                    if (!lastBlank)
                    {
                        outLines.Add("");
                        lastBlank = true;
                    }
                    continue;
                }

                if (Regex.IsMatch(line, @"^-{3,}$") || Regex.IsMatch(line, @"^={3,}$"))
                {
                    if (!lastBlank) outLines.Add("");
                    outLines.Add("────────────────────────────────────────");
                    lastBlank = false;
                    continue;
                }

                if (line.StartsWith("### ")) line = line.Substring(4).Trim();
                else if (line.StartsWith("## ")) line = line.Substring(3).Trim();
                else if (line.StartsWith("# ")) line = line.Substring(2).Trim();
                else if (line.StartsWith("> ")) line = line.Substring(2).Trim();
                else if (line == ">") continue;

                if (line.StartsWith("* ") || line.StartsWith("- "))
                    line = "• " + line.Substring(2).TrimStart();

                // Strip Markdown links [label](url) -> label, bold **x** -> x, inline code `x` -> x
                line = Regex.Replace(line, @"\[([^\]]+)\]\([^\)]+\)", "$1");
                line = line.Replace("**", "").Replace("`", "");

                if (string.IsNullOrWhiteSpace(line)) continue;
                outLines.Add(line);
                lastBlank = false;
            }

            while (outLines.Count > 0 && string.IsNullOrEmpty(outLines[outLines.Count - 1]))
                outLines.RemoveAt(outLines.Count - 1);

            return string.Join(Environment.NewLine, outLines.ToArray());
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
