using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using CodesysMcp;

namespace CodesysMcpTests
{
    public class ProjectChangesTests
    {
        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);

        [TestMethod]
        public void TestDeterministicJsonSerializationKeyOrdering()
        {
            var dictA = new Dictionary<string, object>
            {
                { "zebra", 1 },
                { "alpha", new Dictionary<string, object> { { "b", true }, { "a", "hello\nworld" } } },
                { "list", new List<object> { 3, 1, 2 } }
            };
            var dictB = new Dictionary<string, object>
            {
                { "list", new List<object> { 3, 1, 2 } },
                { "alpha", new Dictionary<string, object> { { "a", "hello\nworld" }, { "b", true } } },
                { "zebra", 1 }
            };

            string jsonA = ProjectMetadataHelper.SerializeDeterministicJson(dictA);
            string jsonB = ProjectMetadataHelper.SerializeDeterministicJson(dictB);

            Assert.AreEqual(jsonA, jsonB, "Different insertion orders must produce byte-identical JSON.");
            Assert.IsFalse(jsonA.Contains("\r"), "Deterministic JSON must use LF line endings only.");
            Assert.IsTrue(jsonA.EndsWith("\n"), "Deterministic JSON must end with a trailing LF.");
            Assert.IsTrue(jsonA.IndexOf("\"alpha\"", StringComparison.Ordinal) < jsonA.IndexOf("\"zebra\"", StringComparison.Ordinal));
        }

        [TestMethod]
        public void TestSyncMetadataFilesIncrementalAndPrune()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "cds_mcp_meta_test_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            try
            {
                // Pre-create an .st file to verify metadata pruning never touches .st files
                string stFile = Path.Combine(tempDir, "PLC_PRG.st");
                File.WriteAllText(stFile, "PROGRAM PLC_PRG\nEND_PROGRAM\n", Utf8NoBom);

                var files1 = new Dictionary<string, string>
                {
                    { "_meta/tasks.json", "{\n  \"tasks\": []\n}\n" },
                    { "_meta/visu/ScreenA.json", "{\n  \"name\": \"ScreenA\"\n}\n" },
                    { "_meta/visu/ScreenB.json", "{\n  \"name\": \"ScreenB\"\n}\n" }
                };

                var r1 = ProjectMetadataHelper.SyncMetadataFiles(tempDir, files1);
                Assert.AreEqual(3, r1.created);
                Assert.AreEqual(0, r1.updated);
                Assert.AreEqual(0, r1.deleted);

                // Re-sync identical -> unchanged
                var r2 = ProjectMetadataHelper.SyncMetadataFiles(tempDir, files1);
                Assert.AreEqual(0, r2.created);
                Assert.AreEqual(0, r2.updated);
                Assert.AreEqual(0, r2.deleted);
                Assert.AreEqual(3, r2.unchanged);

                // Update tasks.json and remove ScreenB.json
                var files3 = new Dictionary<string, string>
                {
                    { "_meta/tasks.json", "{\n  \"tasks\": [\"MainTask\"]\n}\n" },
                    { "_meta/visu/ScreenA.json", "{\n  \"name\": \"ScreenA\"\n}\n" }
                };
                var r3 = ProjectMetadataHelper.SyncMetadataFiles(tempDir, files3);
                Assert.AreEqual(0, r3.created);
                Assert.AreEqual(1, r3.updated);
                Assert.AreEqual(1, r3.deleted);
                Assert.AreEqual(1, r3.unchanged);

                Assert.IsTrue(File.Exists(stFile), "Metadata sync must never delete .st source files.");
                Assert.IsFalse(File.Exists(Path.Combine(tempDir, "_meta", "visu", "ScreenB.json")));
            }
            finally
            {
                try { Directory.Delete(tempDir, true); } catch { }
            }
        }

        [TestMethod]
        public void TestClassifyMirrorPathAndScopeNormalization()
        {
            string cat, name;
            ProjectMetadataHelper.ClassifyMirrorPath("_meta/tasks.json", out cat, out name);
            Assert.AreEqual("task", cat);
            Assert.AreEqual("TaskConfiguration", name);

            ProjectMetadataHelper.ClassifyMirrorPath("_meta\\libraries.json", out cat, out name);
            Assert.AreEqual("library", cat);
            Assert.AreEqual("LibraryManager", name);

            ProjectMetadataHelper.ClassifyMirrorPath("_meta/devices.json", out cat, out name);
            Assert.AreEqual("device", cat);
            Assert.AreEqual("DeviceTree", name);

            ProjectMetadataHelper.ClassifyMirrorPath("_meta/visu/Visu_Main.json", out cat, out name);
            Assert.AreEqual("visu", cat);
            Assert.AreEqual("Visu_Main", name);

            ProjectMetadataHelper.ClassifyMirrorPath("Device/Plc Logic/Application/PLC_PRG.st", out cat, out name);
            Assert.AreEqual("pou", cat);
            Assert.AreEqual("PLC_PRG", name);

            Assert.AreEqual("working_tree", ProjectMetadataHelper.NormalizeChangesScope(null));
            Assert.AreEqual("since_last_save", ProjectMetadataHelper.NormalizeChangesScope(" since_last_save "));
            Assert.AreEqual("commit", ProjectMetadataHelper.NormalizeChangesScope("COMMIT"));

            bool threw = false;
            try { ProjectMetadataHelper.NormalizeChangesScope("bogus"); }
            catch (ArgumentException) { threw = true; }
            Assert.IsTrue(threw, "Invalid scope must throw ArgumentException.");
        }

        [TestMethod]
        public void TestComputeWorkingTreeChangesAndTruncation()
        {
            var baseFiles = new Dictionary<string, string>
            {
                { "App/PLC_PRG.st", "PROGRAM PLC_PRG\nVAR\nEND_VAR\na := 1;\n" },
                { "App/OLD_FB.st", "FUNCTION_BLOCK OLD_FB\nEND_FUNCTION_BLOCK\n" },
                { "_meta/tasks.json", "{\n  \"tasks\": [\"T1\"]\n}\n" }
            };
            var liveFiles = new Dictionary<string, string>
            {
                { "App/PLC_PRG.st", "PROGRAM PLC_PRG\nVAR\nEND_VAR\na := 2;\n" },
                { "App/NEW_FB.st", string.Join("\n", Enumerable.Range(1, 30).Select(i => $"x{i} := {i};")) },
                { "_meta/tasks.json", "{\n  \"tasks\": [\"T1\", \"T2\"]\n}\n" }
            };
            var liveBuffers = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "App/PLC_PRG.st" };

            var res = ProjectMetadataHelper.ComputeWorkingTreeChanges(
                baseFiles,
                liveFiles,
                liveBuffers,
                includeDiff: true,
                maxDiffLines: 20);

            Assert.IsTrue(res.hasChanges);
            Assert.AreEqual(4, res.totalChanged);
            Assert.AreEqual(3, res.summaryByCategory["pou"]);
            Assert.AreEqual(1, res.summaryByCategory["task"]);
            Assert.IsTrue(res.truncated, "Expected unified diffs to be truncated under maxDiffLines=20.");

            var plcPrg = res.changes.First(c => c.name == "PLC_PRG");
            Assert.AreEqual("modified", plcPrg.status);
            Assert.AreEqual("live_buffer", plcPrg.source);
            Assert.AreEqual(1, plcPrg.addedLines);
            Assert.AreEqual(1, plcPrg.removedLines);

            var oldFb = res.changes.First(c => c.name == "OLD_FB");
            Assert.AreEqual("deleted", oldFb.status);

            var newFb = res.changes.First(c => c.name == "NEW_FB");
            Assert.AreEqual("added", newFb.status);
        }

        [TestMethod]
        public void TestRealGitRepoWorkingTreeAndCommitRangeChanges()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "cds_mcp_git_test_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            try
            {
                if (!RunGit(tempDir, "init -q"))
                {
                    Console.WriteLine("    (skipped: git CLI not available)");
                    return;
                }
                RunGit(tempDir, "config user.name \"Test\"");
                RunGit(tempDir, "config user.email \"test@example.com\"");

                Directory.CreateDirectory(Path.Combine(tempDir, "_meta"));
                File.WriteAllText(Path.Combine(tempDir, "PLC_PRG.st"), "a := 1;\n", Utf8NoBom);
                File.WriteAllText(Path.Combine(tempDir, "_meta", "tasks.json"), "{\n  \"interval\": 10\n}\n", Utf8NoBom);
                Assert.IsTrue(RunGit(tempDir, "add -A"));
                Assert.IsTrue(RunGit(tempDir, "commit -q -m \"c1\""));

                File.WriteAllText(Path.Combine(tempDir, "PLC_PRG.st"), "a := 2;\n", Utf8NoBom);
                File.WriteAllText(Path.Combine(tempDir, "_meta", "tasks.json"), "{\n  \"interval\": 20\n}\n", Utf8NoBom);
                Assert.IsTrue(RunGit(tempDir, "add -A"));
                Assert.IsTrue(RunGit(tempDir, "commit -q -m \"c2\""));

                // Commit range diff HEAD~1..HEAD
                var rangeRes = ProjectMetadataHelper.ComputeCommitRangeChanges(tempDir, "HEAD~1", "HEAD", true, 400);
                Assert.IsTrue(rangeRes.success);
                Assert.AreEqual("commit", rangeRes.scope);
                Assert.AreEqual(2, rangeRes.totalChanged);
                Assert.AreEqual(1, rangeRes.summaryByCategory["pou"]);
                Assert.AreEqual(1, rangeRes.summaryByCategory["task"]);
                Assert.Contains("-a := 1;", rangeRes.changes.First(c => c.category == "pou").unifiedDiff);
                Assert.Contains("+a := 2;", rangeRes.changes.First(c => c.category == "pou").unifiedDiff);

                // Read HEAD snapshot & compare with simulated live buffer
                Dictionary<string, string> snap;
                string err;
                Assert.IsTrue(ProjectMetadataHelper.TryReadGitTreeSnapshot(tempDir, "HEAD", out snap, out err), err);
                Assert.AreEqual(2, snap.Count);
                Assert.AreEqual("a := 2;\n", snap["PLC_PRG.st"]);
            }
            finally
            {
                try { Directory.Delete(tempDir, true); } catch { }
            }
        }

        [TestMethod]
        public void TestGetProjectChangesRegistrationAndReadOnlyAllowed()
        {
            var server = new McpServer("test_pipe_changes");
            var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            string raw = serializer.Serialize(server.ProcessJsonRpc("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"tools/list\",\"params\":{}}"));
            var res = serializer.Deserialize<Dictionary<string, object>>(raw);
            var result = res["result"] as Dictionary<string, object>;
            var tools = result["tools"] as ArrayList;

            bool found = false;
            foreach (Dictionary<string, object> tool in tools)
            {
                if (string.Equals(tool["name"]?.ToString(), "get_project_changes", StringComparison.OrdinalIgnoreCase))
                {
                    found = true;
                    break;
                }
            }
            Assert.IsTrue(found, "tools/list must include 'get_project_changes'.");

            string reason;
            List<string> hints;
            Assert.IsTrue(McpServer.IsToolAllowedInReadOnlyMode("get_project_changes", new Dictionary<string, object>(), out reason, out hints));
        }

        private static bool RunGit(string workingDir, string args)
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "git",
                    Arguments = args,
                    WorkingDirectory = workingDir,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                using (var p = Process.Start(psi))
                {
                    if (p == null) return false;
                    p.WaitForExit(10000);
                    return p.ExitCode == 0;
                }
            }
            catch
            {
                return false;
            }
        }
    }
}
