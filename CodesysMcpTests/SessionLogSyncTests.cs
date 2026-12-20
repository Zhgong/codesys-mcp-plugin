using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using CodesysMcp;

namespace CodesysMcpTests
{
    public class SessionLogSyncTests
    {
        [TestMethod]
        public void TestLogToIdeWritesToSessionLog()
        {
            string tempLog = Path.Combine(Path.GetTempPath(), "codesys_mcp_test_" + Guid.NewGuid().ToString("N") + ".log");
            Environment.SetEnvironmentVariable("CODESYS_MCP_LOG_FILE", tempLog);

            try
            {
                string testMsg = "[REQUEST] MCP Tool 'get_online_status' invoked";
                CodesysContext.LogToIde(testMsg);

                Assert.IsTrue(File.Exists(tempLog), "Log file should be created by LogToIde");
                string content = File.ReadAllText(tempLog);
                Assert.IsTrue(content.Contains("[CodesysMcp] " + testMsg), "Log content should contain prefixed test message");
                Assert.IsTrue(content.Contains(DateTime.Now.ToString("yyyy-MM-dd")), "Log entry should contain today's date timestamp");
            }
            finally
            {
                Environment.SetEnvironmentVariable("CODESYS_MCP_LOG_FILE", null);
                if (File.Exists(tempLog))
                {
                    try { File.Delete(tempLog); } catch { }
                }
            }
        }

        [TestMethod]
        public void TestLogToIdeMultiThreadedConcurrency()
        {
            string tempLog = Path.Combine(Path.GetTempPath(), "codesys_mcp_concurrent_" + Guid.NewGuid().ToString("N") + ".log");
            Environment.SetEnvironmentVariable("CODESYS_MCP_LOG_FILE", tempLog);

            try
            {
                int threadCount = 10;
                int messagesPerThread = 20;
                var threads = new List<Thread>();
                var exceptions = new List<Exception>();

                for (int t = 0; t < threadCount; t++)
                {
                    int threadId = t;
                    var th = new Thread(() =>
                    {
                        try
                        {
                            for (int m = 0; m < messagesPerThread; m++)
                            {
                                CodesysContext.LogToIde($"[CONCURRENT] Thread {threadId} message {m}");
                            }
                        }
                        catch (Exception ex)
                        {
                            lock (exceptions) { exceptions.Add(ex); }
                        }
                    });
                    threads.Add(th);
                }

                foreach (var th in threads) th.Start();
                foreach (var th in threads) th.Join();

                Assert.AreEqual(0, exceptions.Count, "No exceptions should occur during concurrent logging");
                Assert.IsTrue(File.Exists(tempLog), "Concurrent log file should exist");

                string[] lines = File.ReadAllLines(tempLog);
                Assert.AreEqual(threadCount * messagesPerThread, lines.Length, $"Log file must have exact line count {threadCount * messagesPerThread}");
            }
            finally
            {
                Environment.SetEnvironmentVariable("CODESYS_MCP_LOG_FILE", null);
                if (File.Exists(tempLog))
                {
                    try { File.Delete(tempLog); } catch { }
                }
            }
        }

        [TestMethod]
        public void TestLogToIdeHandlesUnwritablePathGracefully()
        {
            // Invalid path with illegal characters
            Environment.SetEnvironmentVariable("CODESYS_MCP_LOG_FILE", ":::INVALID:::path*?.log");

            try
            {
                // Must not throw any exception
                CodesysContext.LogToIde("[TEST] Should not throw despite invalid log path");
            }
            finally
            {
                Environment.SetEnvironmentVariable("CODESYS_MCP_LOG_FILE", null);
            }
        }

        [TestMethod]
        public void TestLogFileRollOverAtSizeLimit()
        {
            string tempLog = Path.Combine(Path.GetTempPath(), "codesys_mcp_rollover_" + Guid.NewGuid().ToString("N") + ".log");
            string archive1 = tempLog + ".1";
            Environment.SetEnvironmentVariable("CODESYS_MCP_LOG_FILE", tempLog);

            try
            {
                // Create a pre-existing log file slightly exceeding 10MB limit
                using (var fs = new FileStream(tempLog, FileMode.Create, FileAccess.Write))
                {
                    fs.SetLength(10 * 1024 * 1024 + 100); // 10MB + 100 bytes
                }

                CodesysContext.LogToIde("[NEW_SESSION] Message after rollover");

                Assert.IsTrue(File.Exists(archive1), "Rollover should create .1 archived file");
                Assert.IsTrue(File.Exists(tempLog), "Active log file should still exist");

                var oldInfo = new FileInfo(archive1);
                Assert.IsTrue(oldInfo.Length >= 10 * 1024 * 1024, "Archive .1 should retain archived data");

                var newInfo = new FileInfo(tempLog);
                Assert.IsTrue(newInfo.Length < 1024 * 100, "New active log should be small and reset");

                string newContent = File.ReadAllText(tempLog);
                Assert.IsTrue(newContent.Contains("[NEW_SESSION] Message after rollover"), "New log should contain the new message");
            }
            finally
            {
                Environment.SetEnvironmentVariable("CODESYS_MCP_LOG_FILE", null);
                if (File.Exists(tempLog)) { try { File.Delete(tempLog); } catch { } }
                if (File.Exists(archive1)) { try { File.Delete(archive1); } catch { } }
            }
        }

        [TestMethod]
        public void TestLogRotationConfigEnvVarsAndClamping()
        {
            string origMb = Environment.GetEnvironmentVariable("CODESYS_MCP_LOG_MAX_MB");
            string origFiles = Environment.GetEnvironmentVariable("CODESYS_MCP_LOG_MAX_FILES");
            long? origOverride = CodesysContext.MaxLogSizeBytesOverride;
            CodesysContext.MaxLogSizeBytesOverride = null;

            try
            {
                Environment.SetEnvironmentVariable("CODESYS_MCP_LOG_MAX_MB", null);
                Environment.SetEnvironmentVariable("CODESYS_MCP_LOG_MAX_FILES", null);
                Assert.AreEqual(10L * 1024L * 1024L, CodesysContext.ResolveMaxLogSizeBytes());
                Assert.AreEqual(3, CodesysContext.ResolveMaxLogFiles());

                Environment.SetEnvironmentVariable("CODESYS_MCP_LOG_MAX_MB", "5");
                Environment.SetEnvironmentVariable("CODESYS_MCP_LOG_MAX_FILES", "7");
                Assert.AreEqual(5L * 1024L * 1024L, CodesysContext.ResolveMaxLogSizeBytes());
                Assert.AreEqual(7, CodesysContext.ResolveMaxLogFiles());

                Environment.SetEnvironmentVariable("CODESYS_MCP_LOG_MAX_MB", "0");
                Environment.SetEnvironmentVariable("CODESYS_MCP_LOG_MAX_FILES", "0");
                Assert.AreEqual(1L * 1024L * 1024L, CodesysContext.ResolveMaxLogSizeBytes());
                Assert.AreEqual(1, CodesysContext.ResolveMaxLogFiles());

                Environment.SetEnvironmentVariable("CODESYS_MCP_LOG_MAX_MB", "-5");
                Environment.SetEnvironmentVariable("CODESYS_MCP_LOG_MAX_FILES", "99");
                Assert.AreEqual(1L * 1024L * 1024L, CodesysContext.ResolveMaxLogSizeBytes());
                Assert.AreEqual(20, CodesysContext.ResolveMaxLogFiles());

                Environment.SetEnvironmentVariable("CODESYS_MCP_LOG_MAX_MB", "500");
                Environment.SetEnvironmentVariable("CODESYS_MCP_LOG_MAX_FILES", "abc");
                Assert.AreEqual(100L * 1024L * 1024L, CodesysContext.ResolveMaxLogSizeBytes());
                Assert.AreEqual(3, CodesysContext.ResolveMaxLogFiles());

                Environment.SetEnvironmentVariable("CODESYS_MCP_LOG_MAX_MB", "abc");
                Assert.AreEqual(10L * 1024L * 1024L, CodesysContext.ResolveMaxLogSizeBytes());
            }
            finally
            {
                CodesysContext.MaxLogSizeBytesOverride = origOverride;
                Environment.SetEnvironmentVariable("CODESYS_MCP_LOG_MAX_MB", origMb);
                Environment.SetEnvironmentVariable("CODESYS_MCP_LOG_MAX_FILES", origFiles);
            }
        }

        [TestMethod]
        public void TestMultiGenerationLogRotationAndPruning()
        {
            string tempLog = Path.Combine(Path.GetTempPath(), "codesys_mcp_multirot_" + Guid.NewGuid().ToString("N") + ".log");
            string origLog = Environment.GetEnvironmentVariable("CODESYS_MCP_LOG_FILE");
            string origFiles = Environment.GetEnvironmentVariable("CODESYS_MCP_LOG_MAX_FILES");
            long? origOverride = CodesysContext.MaxLogSizeBytesOverride;

            try
            {
                Environment.SetEnvironmentVariable("CODESYS_MCP_LOG_FILE", tempLog);
                Environment.SetEnvironmentVariable("CODESYS_MCP_LOG_MAX_FILES", "3");
                CodesysContext.MaxLogSizeBytesOverride = 200;

                string payload = new string('X', 220);
                for (int i = 0; i < 6; i++)
                {
                    CodesysContext.LogToIde($"[ROT_{i}] {payload}");
                }

                Assert.IsTrue(File.Exists(tempLog), "Active log should exist");
                Assert.IsTrue(File.Exists(tempLog + ".1"), "Archive .1 should exist");
                Assert.IsTrue(File.Exists(tempLog + ".2"), "Archive .2 should exist");
                Assert.IsTrue(File.Exists(tempLog + ".3"), "Archive .3 should exist");
                Assert.IsFalse(File.Exists(tempLog + ".4"), "Archive .4 must NOT exist when MAX_FILES=3");

                Environment.SetEnvironmentVariable("CODESYS_MCP_LOG_MAX_FILES", "1");
                CodesysContext.LogToIde($"[ROT_PRUNE] {payload}");

                Assert.IsTrue(File.Exists(tempLog + ".1"), "Archive .1 should remain after pruning to 1");
                Assert.IsFalse(File.Exists(tempLog + ".2"), "Archive .2 should be pruned when MAX_FILES=1");
                Assert.IsFalse(File.Exists(tempLog + ".3"), "Archive .3 should be pruned when MAX_FILES=1");
            }
            finally
            {
                CodesysContext.MaxLogSizeBytesOverride = origOverride;
                Environment.SetEnvironmentVariable("CODESYS_MCP_LOG_FILE", origLog);
                Environment.SetEnvironmentVariable("CODESYS_MCP_LOG_MAX_FILES", origFiles);
                if (File.Exists(tempLog)) { try { File.Delete(tempLog); } catch { } }
                for (int i = 1; i <= 5; i++)
                {
                    string f = tempLog + "." + i;
                    if (File.Exists(f)) { try { File.Delete(f); } catch { } }
                }
            }
        }

        [TestMethod]
        public void TestLegacyOldFileCleanedUpOnRollover()
        {
            string tempLog = Path.Combine(Path.GetTempPath(), "codesys_mcp_legacy_" + Guid.NewGuid().ToString("N") + ".log");
            string legacyOld = tempLog + ".old";
            string archive1 = tempLog + ".1";
            string origLog = Environment.GetEnvironmentVariable("CODESYS_MCP_LOG_FILE");
            long? origOverride = CodesysContext.MaxLogSizeBytesOverride;

            try
            {
                Environment.SetEnvironmentVariable("CODESYS_MCP_LOG_FILE", tempLog);
                CodesysContext.MaxLogSizeBytesOverride = 128;

                File.WriteAllText(tempLog, new string('A', 200));
                File.WriteAllText(legacyOld, "legacy archive");

                CodesysContext.LogToIde("[LEGACY_CLEAN] Trigger rollover");

                Assert.IsTrue(File.Exists(archive1), "Archive .1 should be created");
                Assert.IsFalse(File.Exists(legacyOld), "Legacy .old archive should be deleted on rollover");
            }
            finally
            {
                CodesysContext.MaxLogSizeBytesOverride = origOverride;
                Environment.SetEnvironmentVariable("CODESYS_MCP_LOG_FILE", origLog);
                foreach (var f in new[] { tempLog, legacyOld, archive1 })
                {
                    if (File.Exists(f)) { try { File.Delete(f); } catch { } }
                }
            }
        }
    }
}
