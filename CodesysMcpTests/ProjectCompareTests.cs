using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Web.Script.Serialization;
using CodesysMcp;

namespace CodesysMcpTests
{
    public class ProjectCompareTests
    {
        [Serializable]
        private sealed class ProjectCompareContractProbe : MarshalByRefObject
        {
            public string Verify(string rootDir, string scriptDriverVersion, string pluginVersion)
            {
                string commonDir = Path.Combine(rootDir, "Common");
                string lacDir = Path.Combine(rootDir, "LacBinaries");
                string gacDir = Path.Combine(lacDir, "GAC_MSIL");
                string sdpPath = Path.Combine(
                    rootDir,
                    "AdditionalFolders",
                    "Default",
                    "PlugIns",
                    "9fcfbd1c-b152-4bd8-8bc2-9773bb566084",
                    scriptDriverVersion,
                    "ScriptDriverProjects.plugin.dll");
                string pcDllPath = Path.Combine(commonDir, "ProjectCompare.dll");
                string pcPluginPath = Path.Combine(
                    rootDir,
                    "PlugIns",
                    "e0ad7f8e-f4cb-4c1e-bbff-7b972fe18551",
                    pluginVersion,
                    "ProjectCompare.plugin.dll");

                if (!File.Exists(sdpPath)) return "MISSING:" + sdpPath;
                if (!File.Exists(pcDllPath)) return "MISSING:" + pcDllPath;
                if (!File.Exists(pcPluginPath)) return "MISSING:" + pcPluginPath;

                AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
                {
                    string name = new AssemblyName(e.Name).Name + ".dll";
                    string[] dirs =
                    {
                        commonDir,
                        Path.GetDirectoryName(sdpPath),
                        Path.GetDirectoryName(pcPluginPath),
                        lacDir
                    };
                    foreach (var d in dirs)
                    {
                        if (string.IsNullOrEmpty(d) || !Directory.Exists(d)) continue;
                        string candidate = Path.Combine(d, name);
                        if (File.Exists(candidate)) return Assembly.LoadFrom(candidate);
                    }
                    if (Directory.Exists(gacDir))
                    {
                        string found = Directory.GetFiles(gacDir, name, SearchOption.AllDirectories).FirstOrDefault();
                        if (found != null) return Assembly.LoadFrom(found);
                    }
                    return null;
                };

                var se3 = Assembly.LoadFrom(Path.Combine(commonDir, "ScriptEngine3.dll"));
                var core = Assembly.LoadFrom(Path.Combine(commonDir, "Core.dll"));
                var sdp = Assembly.LoadFrom(sdpPath);
                var pcDll = Assembly.LoadFrom(pcDllPath);
                var pcPlugin = Assembly.LoadFrom(pcPluginPath);

                // 1. ScriptProject.compare_to contract
                var spType = sdp.GetType("_3S.CoDeSys.ScriptDriverProjects.ScriptProject", false);
                if (spType == null) return "MISSING_TYPE:ScriptProject";
                var cmpMethod = spType.GetMethod("compare_to");
                if (cmpMethod == null) return "MISSING_METHOD:ScriptProject.compare_to";
                var cmpParams = cmpMethod.GetParameters();
                if (cmpParams.Length != 2) return "BAD_PARAMS:ScriptProject.compare_to";

                // 2. IScriptComparisonResult contract
                var resType = se3.GetType("_3S.CoDeSys.ScriptEngine.BasicFunctionality.IScriptComparisonResult", false);
                if (resType == null) return "MISSING_TYPE:IScriptComparisonResult";
                if (resType.GetMethod("get_changed_objects") == null) return "MISSING_METHOD:get_changed_objects";
                if (resType.GetMethod("get_diff_state") == null) return "MISSING_METHOD:get_diff_state";

                // 3. IProjectDiffService contract
                var diffSvc = pcDll.GetType("_3S.CoDeSys.ProjectCompare.IProjectDiffService", false);
                if (diffSvc == null) return "MISSING_TYPE:IProjectDiffService";
                if (diffSvc.GetMethod("CreateDiffTree") == null) return "MISSING_METHOD:CreateDiffTree";

                // 4. ProjectCompareCommand contract
                var cmdType = pcPlugin.GetType("_3S.CoDeSys.ProjectCompare.ProjectCompareCommand", false);
                if (cmdType == null) return "MISSING_TYPE:ProjectCompareCommand";
                var execBatch = cmdType.GetMethod("ExecuteBatch", BindingFlags.Public | BindingFlags.Instance);
                if (execBatch == null) return "MISSING_METHOD:ExecuteBatch";
                var batchField = cmdType.GetField("BATCH_COMMAND", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                var batchTokens = batchField?.GetValue(null) as string[];
                if (batchTokens == null || batchTokens.Length != 2 || batchTokens[0] != "project" || batchTokens[1] != "compare")
                    return "BAD_BATCH_COMMAND";

                var guidAttr = cmdType.GetCustomAttributesData()
                    .FirstOrDefault(a => a.AttributeType.Name == "TypeGuidAttribute");
                if (guidAttr == null || guidAttr.ConstructorArguments.Count == 0)
                    return "MISSING_TYPEGUID";
                string guidStr = guidAttr.ConstructorArguments[0].Value?.ToString();
                if (!Guid.TryParse(guidStr, out Guid parsedGuid) || parsedGuid != CodesysOperations.ProjectCompareCommandGuid)
                    return "BAD_TYPEGUID:" + guidStr;

                // 5. ICommandManager contract
                var engineType = core.GetType("_3S.CoDeSys.Core.IEngine", false);
                var cmdMgrType = engineType?.GetProperty("CommandManager")?.PropertyType;
                if (cmdMgrType == null) return "MISSING_TYPE:ICommandManager";
                if (cmdMgrType.GetMethod("GetCommand") == null) return "MISSING_METHOD:GetCommand";
                if (cmdMgrType.GetMethod("GetBatchCommand") == null) return "MISSING_METHOD:GetBatchCommand";

                // 6. IFrame view closing contract
                var frameType = engineType?.GetProperty("Frame")?.PropertyType;
                if (frameType == null) return "MISSING_TYPE:IFrame";
                if (frameType.GetMethod("GetViews", Type.EmptyTypes) == null) return "MISSING_METHOD:GetViews";
                if (frameType.GetMethod("CloseView") == null) return "MISSING_METHOD:CloseView";

                return "OK";
            }
        }

        [TestMethod]
        public void TestNormalizeCompareAction()
        {
            Assert.AreEqual("open", CodesysOperations.NormalizeCompareAction(null));
            Assert.AreEqual("open", CodesysOperations.NormalizeCompareAction(""));
            Assert.AreEqual("open", CodesysOperations.NormalizeCompareAction("OPEN"));
            Assert.AreEqual("close", CodesysOperations.NormalizeCompareAction(" close "));

            bool threw = false;
            try
            {
                CodesysOperations.NormalizeCompareAction("invalid");
            }
            catch (ArgumentException)
            {
                threw = true;
            }
            Assert.IsTrue(threw, "Invalid action should throw ArgumentException.");
        }

        [TestMethod]
        public void TestBuildComparisonFlags()
        {
            var m = typeof(CodesysOperations).GetMethod("BuildComparisonFlags", BindingFlags.Public | BindingFlags.Static);
            Assert.IsNotNull(m, "BuildComparisonFlags method must exist.");

            Assert.AreEqual(0, Convert.ToInt32(m.Invoke(null, new object[] { false, false, false, false })));
            Assert.AreEqual(1, Convert.ToInt32(m.Invoke(null, new object[] { true, false, false, false })));
            Assert.AreEqual(1 | 2 | 4, Convert.ToInt32(m.Invoke(null, new object[] { true, true, true, false })));
            Assert.AreEqual(2 | 8, Convert.ToInt32(m.Invoke(null, new object[] { false, true, false, true })));
        }

        [TestMethod]
        public void TestDescribeObjectDifferences()
        {
            var m = typeof(CodesysOperations).GetMethod("DescribeObjectDifferences", BindingFlags.Public | BindingFlags.Static);
            Assert.IsNotNull(m, "DescribeObjectDifferences method must exist.");
            var enumType = m.GetParameters()[0].ParameterType;

            var none = (List<string>)m.Invoke(null, new[] { Enum.ToObject(enumType, 0) });
            Assert.AreEqual(0, none.Count);

            var combined = (List<string>)m.Invoke(null, new[] { Enum.ToObject(enumType, 4 | 32 | 64) });
            Assert.AreEqual(3, combined.Count);
            Assert.IsTrue(combined.Contains("content_changed"));
            Assert.IsTrue(combined.Contains("properties_changed"));
            Assert.IsTrue(combined.Contains("renamed"));

            var added = (List<string>)m.Invoke(null, new[] { Enum.ToObject(enumType, 1) });
            Assert.AreEqual(1, added.Count);
            Assert.AreEqual("added", added[0]);

            var deleted = (List<string>)m.Invoke(null, new[] { Enum.ToObject(enumType, 2) });
            Assert.AreEqual(1, deleted.Count);
            Assert.AreEqual("deleted", deleted[0]);
        }

        [TestMethod]
        public void TestBuildProjectCompareBatchArguments()
        {
            string tmp = Path.Combine(Path.GetTempPath(), "sample_baseline.project");
            var args = CodesysOperations.BuildProjectCompareBatchArguments(tmp, true, false, true);
            Assert.AreEqual(5, args.Length);
            Assert.AreEqual("FILE", args[0]);
            Assert.AreEqual(Path.GetFullPath(tmp), args[1]);
            Assert.AreEqual("true", args[2]);
            Assert.AreEqual("false", args[3]);
            Assert.AreEqual("true", args[4]);
        }

        [TestMethod]
        public void TestBaselineSnapshotCaptureAndResolution()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "cds_mcp_cmp_test_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            try
            {
                string projPath = Path.Combine(tempDir, "Demo.project");
                string expectedBaseline = CodesysOperations.GetBaselineSnapshotPath(projPath);
                Assert.Contains(Path.Combine(".cds_mcp", "snapshots", "baseline.project"), expectedBaseline);

                File.WriteAllText(projPath, "v1-content");

                // Auto-seed when snapshot is missing
                bool autoSeeded;
                string resolved1 = CodesysOperations.ResolveBaselineProjectPath(projPath, null, out autoSeeded);
                Assert.IsTrue(autoSeeded, "Expected baseline to be auto-seeded on first resolution.");
                Assert.AreEqual(expectedBaseline, resolved1);
                Assert.AreEqual("v1-content", File.ReadAllText(expectedBaseline));

                // Second call reuses existing snapshot without auto-seeding
                File.WriteAllText(projPath, "v2-unsaved-changes");
                string resolved2 = CodesysOperations.ResolveBaselineProjectPath(projPath, null, out autoSeeded);
                Assert.IsFalse(autoSeeded, "Expected existing baseline snapshot to be reused.");
                Assert.AreEqual("v1-content", File.ReadAllText(resolved2));

                // Explicit capture overwrites in place
                string snapPath;
                string snapErr;
                Assert.IsTrue(CodesysOperations.TryCaptureBaselineSnapshot(projPath, out snapPath, out snapErr), snapErr);
                Assert.AreEqual(expectedBaseline, snapPath);
                Assert.AreEqual("v2-unsaved-changes", File.ReadAllText(expectedBaseline));

                // Explicit baseline_path override
                string explicitPath = Path.Combine(tempDir, "Custom.project");
                File.WriteAllText(explicitPath, "custom-baseline");
                string resolved3 = CodesysOperations.ResolveBaselineProjectPath(projPath, explicitPath, out autoSeeded);
                Assert.IsFalse(autoSeeded);
                Assert.AreEqual(Path.GetFullPath(explicitPath), resolved3);

                // Missing explicit baseline throws FileNotFoundException
                bool threw = false;
                try
                {
                    CodesysOperations.ResolveBaselineProjectPath(projPath, Path.Combine(tempDir, "Missing.project"), out _);
                }
                catch (FileNotFoundException)
                {
                    threw = true;
                }
                Assert.IsTrue(threw, "Missing explicit baseline_path should throw FileNotFoundException.");
            }
            finally
            {
                try { Directory.Delete(tempDir, true); } catch { }
            }
        }

        [TestMethod]
        public void TestToolRegistrationAndReadOnlyPolicy()
        {
            var server = new McpServer("test_pipe_cmp");
            var serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            string raw = serializer.Serialize(server.ProcessJsonRpc("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"tools/list\",\"params\":{}}"));
            var res = serializer.Deserialize<Dictionary<string, object>>(raw);
            var result = res["result"] as Dictionary<string, object>;
            var tools = result["tools"] as ArrayList;

            bool foundSummary = false;
            bool foundInIde = false;
            foreach (Dictionary<string, object> tool in tools)
            {
                string name = tool["name"]?.ToString();
                if (string.Equals(name, "compare_project_summary", StringComparison.OrdinalIgnoreCase)) foundSummary = true;
                if (string.Equals(name, "compare_project_in_ide", StringComparison.OrdinalIgnoreCase)) foundInIde = true;
            }
            Assert.IsTrue(foundSummary, "tools/list must include 'compare_project_summary'.");
            Assert.IsTrue(foundInIde, "tools/list must include 'compare_project_in_ide'.");

            string reason;
            List<string> hints;
            Assert.IsTrue(McpServer.IsToolAllowedInReadOnlyMode("compare_project_summary", new Dictionary<string, object>(), out reason, out hints));
            Assert.IsFalse(McpServer.IsToolAllowedInReadOnlyMode("compare_project_in_ide", new Dictionary<string, object>(), out reason, out hints));
        }

        [TestMethod]
        public void TestProjectCompareRealDllContractIfInstalled()
        {
            var candidates = new[]
            {
                new { Label = "3.5.20.50", Root = @"C:\Program Files (x86)\CODESYS 3.5.20.50\CODESYS", ScriptVer = "4.1.0.0", PluginVer = "3.5.20.50" },
                new { Label = "3.5.22.20", Root = @"C:\Program Files\CODESYS 3.5.22.20\CODESYS", ScriptVer = "4.2.0.0", PluginVer = "3.5.22.20" }
            };

            int checkedCount = 0;
            foreach (var c in candidates)
            {
                if (!Directory.Exists(c.Root)) continue;
                var setup = new AppDomainSetup { ApplicationBase = AppDomain.CurrentDomain.BaseDirectory };
                var dom = AppDomain.CreateDomain("ProjectCompareContract_" + c.Label, null, setup);
                try
                {
                    var probe = (ProjectCompareContractProbe)dom.CreateInstanceAndUnwrap(
                        typeof(ProjectCompareContractProbe).Assembly.FullName,
                        typeof(ProjectCompareContractProbe).FullName);
                    string verdict = probe.Verify(c.Root, c.ScriptVer, c.PluginVer);
                    Assert.AreEqual("OK", verdict, $"Real-DLL ProjectCompare contract failed on {c.Label}: {verdict}");
                    checkedCount++;
                }
                finally
                {
                    AppDomain.Unload(dom);
                }
            }

            if (checkedCount == 0)
            {
                Console.WriteLine("    (skipped: no local CODESYS 3.5.20.50 / 3.5.22.20 installation found)");
            }
        }
    }
}
