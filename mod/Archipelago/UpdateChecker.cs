using System;
using System.IO;
using System.Net;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using TheLongingDecrypted.UI;

namespace TheLongingDecrypted.Archipelago
{
    /// <summary>Non-blocking GitHub Releases check against Decryptu/thelonging-decrypted.</summary>
    internal static class UpdateChecker
    {
        private const string ReleasesApiUrl = "https://api.github.com/repos/Decryptu/thelonging-decrypted/releases/latest";

        private static volatile bool _started;
        private static volatile bool _hasUpdate;
        private static volatile bool _noticePending;
        private static volatile string _latestVersion;
        private static volatile string _releaseUrl;

        public static bool HasUpdate => _hasUpdate;
        public static string LatestVersion => _latestVersion;
        public static string ReleaseUrl => _releaseUrl;

        public static void StartIfEnabled()
        {
            if (_started || !Plugin.CheckForUpdatesConfig.Value)
            {
                return;
            }
            _started = true;
            Task.Run(CheckAsync);
        }

        public static void PollNotice()
        {
            if (!_noticePending || !GameManagerScript.IsGameRunning())
            {
                return;
            }
            _noticePending = false;
            FrameHud.Say(
                "Update available",
                $"v{_latestVersion} is out (you have v{Plugin.PluginVersion}).",
                "icons/ink_worlds.png",
                NoticeKind.Plain
            );
        }

        private static void CheckAsync()
        {
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                var req = (HttpWebRequest)WebRequest.Create(ReleasesApiUrl);
                req.Method = "GET";
                req.UserAgent = $"TheLongingDecrypted/{Plugin.PluginVersion}";
                req.Accept = "application/vnd.github+json";
                req.Timeout = 8000;
                req.ReadWriteTimeout = 8000;

                using (var resp = (HttpWebResponse)req.GetResponse())
                using (var stream = resp.GetResponseStream())
                using (var reader = new StreamReader(stream))
                {
                    var json = JObject.Parse(reader.ReadToEnd());
                    if ((bool?)json["draft"] == true || (bool?)json["prerelease"] == true)
                    {
                        return;
                    }
                    string tag = ((string)json["tag_name"] ?? string.Empty).Trim().TrimStart('v', 'V');
                    string url = (string)json["html_url"] ?? string.Empty;
                    if (IsNewer(tag, Plugin.PluginVersion))
                    {
                        _latestVersion = tag;
                        _releaseUrl = url;
                        _hasUpdate = true;
                        _noticePending = true;
                        Plugin.Log.LogInfo($"Update available: v{tag} (current v{Plugin.PluginVersion}) — {url}");
                    }
                }
            }
            catch (Exception ex)
            {
                Plugin.Log.LogDebug($"Update check skipped: {ex.Message}");
            }
        }

        internal static bool IsNewer(string candidate, string current)
        {
            if (!TryParseSemver(candidate, out int cMaj, out int cMin, out int cPat)
                || !TryParseSemver(current, out int curMaj, out int curMin, out int curPat))
            {
                return false;
            }
            if (cMaj != curMaj) return cMaj > curMaj;
            if (cMin != curMin) return cMin > curMin;
            return cPat > curPat;
        }

        private static bool TryParseSemver(string raw, out int major, out int minor, out int patch)
        {
            major = minor = patch = 0;
            if (string.IsNullOrWhiteSpace(raw)) return false;
            string core = raw.Trim().TrimStart('v', 'V').Split('-', '+')[0];
            string[] parts = core.Split('.');
            if (parts.Length < 2) return false;
            if (!int.TryParse(parts[0], out major) || !int.TryParse(parts[1], out minor)) return false;
            if (parts.Length >= 3 && !int.TryParse(parts[2], out patch)) return false;
            return true;
        }
    }
}
