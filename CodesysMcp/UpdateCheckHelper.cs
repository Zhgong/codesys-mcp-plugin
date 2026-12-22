using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace CodesysMcp
{
    public class UpdateCheckState
    {
        public string checkedAtUtc { get; set; }
        public string currentVersion { get; set; }
        public string latestVersion { get; set; }
        public string releaseUrl { get; set; }
        public bool updateAvailable { get; set; }
        public string source { get; set; } = "none";
    }

    /// <summary>
    /// Non-blocking, fail-silent GitHub Releases update checker with 24-hour local cache throttling.
    /// Zero external dependencies; never blocks startup or throws on offline/air-gapped networks.
    /// </summary>
    public static class UpdateCheckHelper
    {
        public const string LatestReleaseApiUrl = "https://api.github.com/repos/Zhgong/codesys-mcp-plugin/releases/latest";
        public const string DisableEnvVar = "CODESYS_MCP_DISABLE_UPDATE_CHECK";
        public static readonly TimeSpan CacheTtl = TimeSpan.FromHours(24);
        public const int HttpTimeoutMs = 3000;

        private static readonly object _sync = new object();
        private static readonly JavaScriptSerializer _json = new JavaScriptSerializer();
        private static UpdateCheckState _cachedState;
        private static bool _diskCacheLoaded;

        public static string GetDefaultCachePath()
        {
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrWhiteSpace(localAppData))
            {
                localAppData = Path.GetTempPath();
            }
            return Path.Combine(localAppData, "CodesysMcp", "update_check.json");
        }

        public static bool IsUpdateCheckDisabled(Func<string, string> envGetter = null)
        {
            try
            {
                string val = envGetter != null
                    ? envGetter(DisableEnvVar)
                    : Environment.GetEnvironmentVariable(DisableEnvVar);
                if (string.IsNullOrWhiteSpace(val)) return false;
                string norm = val.Trim().ToLowerInvariant();
                return norm == "1" || norm == "true" || norm == "yes" || norm == "on";
            }
            catch
            {
                return false;
            }
        }

        public static string NormalizeVersion(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            string s = raw.Trim();
            if (s.StartsWith("v", StringComparison.OrdinalIgnoreCase))
            {
                s = s.Substring(1);
            }
            int dashIdx = s.IndexOf('-');
            if (dashIdx >= 0) s = s.Substring(0, dashIdx);
            int plusIdx = s.IndexOf('+');
            if (plusIdx >= 0) s = s.Substring(0, plusIdx);
            s = s.Trim();
            return s.Length > 0 ? s : null;
        }

        public static bool IsNewerVersion(string currentVersion, string latestVersion)
        {
            string curNorm = NormalizeVersion(currentVersion);
            string latNorm = NormalizeVersion(latestVersion);
            if (string.IsNullOrEmpty(curNorm) || string.IsNullOrEmpty(latNorm))
                return false;

            if (!TryParseSemVer(curNorm, out Version cur) || !TryParseSemVer(latNorm, out Version lat))
                return false;

            return lat > cur;
        }

        private static bool TryParseSemVer(string normalized, out Version version)
        {
            version = null;
            if (!Version.TryParse(normalized, out Version parsed))
            {
                return false;
            }
            int build = parsed.Build >= 0 ? parsed.Build : 0;
            int rev = parsed.Revision >= 0 ? parsed.Revision : 0;
            version = new Version(parsed.Major, parsed.Minor, build, rev);
            return true;
        }

        public static UpdateCheckState TryLoadCache(string cachePath)
        {
            if (string.IsNullOrWhiteSpace(cachePath) || !File.Exists(cachePath))
                return null;

            try
            {
                string raw = File.ReadAllText(cachePath, Encoding.UTF8);
                if (string.IsNullOrWhiteSpace(raw)) return null;
                return _json.Deserialize<UpdateCheckState>(raw);
            }
            catch
            {
                return null;
            }
        }

        public static void TrySaveCache(string cachePath, UpdateCheckState state)
        {
            if (string.IsNullOrWhiteSpace(cachePath) || state == null)
                return;

            try
            {
                string dir = Path.GetDirectoryName(cachePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                string json = _json.Serialize(state);
                File.WriteAllText(cachePath, json, new UTF8Encoding(false));
            }
            catch
            {
                // Fail silently on read-only or restricted environments
            }
        }

        public static UpdateCheckState CheckForUpdate(
            string currentVersion,
            string cachePath = null,
            DateTime? utcNow = null,
            Func<string, string> httpGet = null,
            Func<string, string> envGetter = null)
        {
            string normCurrent = NormalizeVersion(currentVersion) ?? currentVersion ?? string.Empty;
            DateTime now = (utcNow ?? DateTime.UtcNow).ToUniversalTime();
            string effectiveCachePath = cachePath ?? GetDefaultCachePath();

            if (IsUpdateCheckDisabled(envGetter))
            {
                var disabled = new UpdateCheckState
                {
                    currentVersion = normCurrent,
                    updateAvailable = false,
                    source = "disabled"
                };
                SetInMemoryState(disabled, cachePath == null);
                return disabled;
            }

            UpdateCheckState cached = TryLoadCache(effectiveCachePath);
            if (cached != null &&
                !string.IsNullOrWhiteSpace(cached.checkedAtUtc) &&
                DateTime.TryParse(
                    cached.checkedAtUtc,
                    System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal,
                    out DateTime checkedAt))
            {
                if ((now - checkedAt) < CacheTtl && (now - checkedAt) >= TimeSpan.Zero)
                {
                    var fromCache = new UpdateCheckState
                    {
                        checkedAtUtc = cached.checkedAtUtc,
                        currentVersion = normCurrent,
                        latestVersion = cached.latestVersion,
                        releaseUrl = cached.releaseUrl,
                        updateAvailable = IsNewerVersion(normCurrent, cached.latestVersion),
                        source = "cache"
                    };
                    SetInMemoryState(fromCache, cachePath == null);
                    return fromCache;
                }
            }

            try
            {
                Func<string, string> getter = httpGet ?? (url => DefaultHttpGet(url, normCurrent));
                string body = getter(LatestReleaseApiUrl);
                if (!string.IsNullOrWhiteSpace(body))
                {
                    var dict = _json.Deserialize<Dictionary<string, object>>(body);
                    string tag = dict != null && dict.ContainsKey("tag_name") ? dict["tag_name"]?.ToString() : null;
                    string htmlUrl = dict != null && dict.ContainsKey("html_url") ? dict["html_url"]?.ToString() : null;
                    string normLatest = NormalizeVersion(tag);
                    if (!string.IsNullOrEmpty(normLatest))
                    {
                        var fresh = new UpdateCheckState
                        {
                            checkedAtUtc = now.ToString("o"),
                            currentVersion = normCurrent,
                            latestVersion = normLatest,
                            releaseUrl = htmlUrl,
                            updateAvailable = IsNewerVersion(normCurrent, normLatest),
                            source = "github"
                        };
                        TrySaveCache(effectiveCachePath, fresh);
                        SetInMemoryState(fresh, cachePath == null);
                        return fresh;
                    }
                }
            }
            catch
            {
                // Fail silently on offline/air-gapped networks, timeouts, proxies, or rate limits
            }

            if (cached != null && !string.IsNullOrEmpty(cached.latestVersion))
            {
                var stale = new UpdateCheckState
                {
                    checkedAtUtc = cached.checkedAtUtc,
                    currentVersion = normCurrent,
                    latestVersion = cached.latestVersion,
                    releaseUrl = cached.releaseUrl,
                    updateAvailable = IsNewerVersion(normCurrent, cached.latestVersion),
                    source = "cache"
                };
                SetInMemoryState(stale, cachePath == null);
                return stale;
            }

            var none = new UpdateCheckState
            {
                currentVersion = normCurrent,
                updateAvailable = false,
                source = "none"
            };
            SetInMemoryState(none, cachePath == null);
            return none;
        }

        public static void StartBackgroundCheckAsync(string currentVersion, Action<UpdateCheckState> onCompleted = null)
        {
            if (IsUpdateCheckDisabled()) return;

            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    var state = CheckForUpdate(currentVersion);
                    onCompleted?.Invoke(state);
                }
                catch
                {
                    // Never surface background update-check errors
                }
            });
        }

        public static UpdateCheckState GetCachedStatus(string currentVersion = null)
        {
            UpdateCheckState snapshot;
            lock (_sync)
            {
                if (!_diskCacheLoaded)
                {
                    _diskCacheLoaded = true;
                    if (_cachedState == null)
                    {
                        _cachedState = TryLoadCache(GetDefaultCachePath());
                    }
                }
                snapshot = _cachedState;
            }

            if (snapshot == null)
            {
                return new UpdateCheckState
                {
                    currentVersion = NormalizeVersion(currentVersion) ?? currentVersion ?? string.Empty,
                    updateAvailable = false,
                    source = "none"
                };
            }

            string effectiveCurrent = !string.IsNullOrWhiteSpace(currentVersion)
                ? (NormalizeVersion(currentVersion) ?? currentVersion)
                : snapshot.currentVersion;

            return new UpdateCheckState
            {
                checkedAtUtc = snapshot.checkedAtUtc,
                currentVersion = effectiveCurrent,
                latestVersion = snapshot.latestVersion,
                releaseUrl = snapshot.releaseUrl,
                updateAvailable = IsNewerVersion(effectiveCurrent, snapshot.latestVersion),
                source = snapshot.source ?? "cache"
            };
        }

        public static void SetCachedStatusForTesting(UpdateCheckState state)
        {
            lock (_sync)
            {
                _cachedState = state;
                _diskCacheLoaded = true;
            }
        }

        public static void ResetForTesting()
        {
            lock (_sync)
            {
                _cachedState = null;
                _diskCacheLoaded = false;
            }
        }

        private static void SetInMemoryState(UpdateCheckState state, bool isDefaultCache)
        {
            if (!isDefaultCache) return;
            lock (_sync)
            {
                _cachedState = state;
                _diskCacheLoaded = true;
            }
        }

        private static string DefaultHttpGet(string url, string currentVersion)
        {
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            }
            catch { }

            var req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "GET";
            req.Timeout = HttpTimeoutMs;
            req.ReadWriteTimeout = HttpTimeoutMs;
            req.UserAgent = $"codesys-mcp-plugin/{(string.IsNullOrEmpty(currentVersion) ? "0.0.0" : currentVersion)}";
            req.Accept = "application/vnd.github+json";

            using (var resp = (HttpWebResponse)req.GetResponse())
            using (var stream = resp.GetResponseStream())
            {
                if (stream == null) return null;
                using (var reader = new StreamReader(stream, Encoding.UTF8))
                {
                    return reader.ReadToEnd();
                }
            }
        }
    }
}
