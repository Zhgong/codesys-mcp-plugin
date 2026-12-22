using System;
using System.IO;
using System.Web.Script.Serialization;
using CodesysMcp;

namespace CodesysMcpTests
{
    public class UpdateCheckTests
    {
        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer();

        [TestMethod]
        public void TestIsNewerVersionSemVerComparison()
        {
            Assert.IsTrue(UpdateCheckHelper.IsNewerVersion("1.10.0", "1.10.1"));
            Assert.IsTrue(UpdateCheckHelper.IsNewerVersion("v1.10.1", "v1.11.0"));
            Assert.IsTrue(UpdateCheckHelper.IsNewerVersion("1.10.1", "2.0.0"));
            Assert.IsFalse(UpdateCheckHelper.IsNewerVersion("1.10.1", "1.10.1"));
            Assert.IsFalse(UpdateCheckHelper.IsNewerVersion("1.11.0", "1.10.9"));
            Assert.IsFalse(UpdateCheckHelper.IsNewerVersion("1.10.1", "v1.10.1-beta.1"));
            Assert.IsFalse(UpdateCheckHelper.IsNewerVersion("1.10.1", ""));
            Assert.IsFalse(UpdateCheckHelper.IsNewerVersion("1.10.1", "not-a-version"));
        }

        [TestMethod]
        public void TestCheckForUpdateRespectsDisableEnvVar()
        {
            string tempCache = Path.Combine(Path.GetTempPath(), $"upd_disabled_{Guid.NewGuid():N}.json");
            bool httpCalled = false;
            try
            {
                var res = UpdateCheckHelper.CheckForUpdate(
                    "1.10.1",
                    cachePath: tempCache,
                    httpGet: _ => { httpCalled = true; return "{\"tag_name\":\"v9.9.9\",\"html_url\":\"https://example/rel\"}"; },
                    envGetter: key => key == UpdateCheckHelper.DisableEnvVar ? "1" : null);

                Assert.IsFalse(httpCalled, "HTTP should not be called when disabled.");
                Assert.IsFalse(res.updateAvailable);
                Assert.AreEqual("disabled", res.source);
            }
            finally
            {
                UpdateCheckHelper.ResetForTesting();
                if (File.Exists(tempCache)) File.Delete(tempCache);
            }
        }

        [TestMethod]
        public void TestCheckForUpdateCachesFor24HoursAndRefreshesAfterExpiry()
        {
            string tempCache = Path.Combine(Path.GetTempPath(), $"upd_cache_{Guid.NewGuid():N}.json");
            int calls = 0;
            DateTime t0 = new DateTime(2026, 12, 22, 12, 0, 0, DateTimeKind.Utc);
            try
            {
                var r1 = UpdateCheckHelper.CheckForUpdate(
                    "1.10.1",
                    cachePath: tempCache,
                    utcNow: t0,
                    httpGet: _ => { calls++; return "{\"tag_name\":\"v1.11.0\",\"html_url\":\"https://github.com/Zhgong/codesys-mcp-plugin/releases/tag/v1.11.0\"}"; },
                    envGetter: _ => null);

                Assert.AreEqual(1, calls);
                Assert.AreEqual("github", r1.source);
                Assert.IsTrue(r1.updateAvailable);
                Assert.AreEqual("1.11.0", r1.latestVersion);
                Assert.IsTrue(File.Exists(tempCache));

                // Within 24h -> must reuse cache without calling HTTP
                var r2 = UpdateCheckHelper.CheckForUpdate(
                    "1.10.1",
                    cachePath: tempCache,
                    utcNow: t0.AddHours(12),
                    httpGet: _ => { calls++; return "{\"tag_name\":\"v2.0.0\",\"html_url\":\"https://example/2\"}"; },
                    envGetter: _ => null);

                Assert.AreEqual(1, calls, "Cache should suppress HTTP calls within 24 hours.");
                Assert.AreEqual("cache", r2.source);
                Assert.AreEqual("1.11.0", r2.latestVersion);

                // After 24h -> must refresh from HTTP
                var r3 = UpdateCheckHelper.CheckForUpdate(
                    "1.10.1",
                    cachePath: tempCache,
                    utcNow: t0.AddHours(25),
                    httpGet: _ => { calls++; return "{\"tag_name\":\"v1.12.0\",\"html_url\":\"https://github.com/Zhgong/codesys-mcp-plugin/releases/tag/v1.12.0\"}"; },
                    envGetter: _ => null);

                Assert.AreEqual(2, calls, "Expired cache must trigger refresh.");
                Assert.AreEqual("github", r3.source);
                Assert.AreEqual("1.12.0", r3.latestVersion);
            }
            finally
            {
                UpdateCheckHelper.ResetForTesting();
                if (File.Exists(tempCache)) File.Delete(tempCache);
            }
        }

        [TestMethod]
        public void TestCheckForUpdateOfflineAndTimeoutFailSilent()
        {
            string tempCache = Path.Combine(Path.GetTempPath(), $"upd_offline_{Guid.NewGuid():N}.json");
            try
            {
                var res = UpdateCheckHelper.CheckForUpdate(
                    "1.10.1",
                    cachePath: tempCache,
                    httpGet: _ => throw new TimeoutException("Simulated air-gapped timeout"),
                    envGetter: _ => null);

                Assert.IsFalse(res.updateAvailable);
                Assert.AreEqual("none", res.source);
            }
            finally
            {
                UpdateCheckHelper.ResetForTesting();
                if (File.Exists(tempCache)) File.Delete(tempCache);
            }
        }

        [TestMethod]
        public void TestGetProjectInfoAndTooltipSurfaceCachedUpdate()
        {
            try
            {
                UpdateCheckHelper.SetCachedStatusForTesting(new UpdateCheckState
                {
                    checkedAtUtc = DateTime.UtcNow.ToString("o"),
                    currentVersion = CodesysIdeUiHelper.GetServerVersion(),
                    latestVersion = "9.9.9",
                    releaseUrl = "https://github.com/Zhgong/codesys-mcp-plugin/releases/tag/v9.9.9",
                    updateAvailable = true,
                    source = "cache"
                });

                string tooltip = CodesysIdeUiHelper.BuildTooltipText();
                Assert.Contains("Update available:", tooltip);
                Assert.Contains("v9.9.9", tooltip);

                string diag = CodesysIdeUiHelper.BuildDiagnosticsText();
                Assert.Contains("Update Available", diag);
                Assert.Contains("v9.9.9", diag);

                var info = CodesysOperations.GetProjectInfo();
                Assert.IsTrue(info.updateAvailable);
                Assert.AreEqual("9.9.9", info.latestVersion);
                Assert.Contains("v9.9.9", info.releaseUrl);
                Assert.IsTrue(info.hints != null && info.hints.Count >= 1);
                Assert.Contains("v9.9.9", info.hints[0]);
            }
            finally
            {
                UpdateCheckHelper.ResetForTesting();
            }
        }
    }
}
