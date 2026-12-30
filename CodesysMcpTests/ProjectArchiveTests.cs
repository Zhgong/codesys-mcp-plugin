using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Web.Script.Serialization;

namespace CodesysMcpTests
{
    public class ProjectArchiveTests
    {
        private readonly JavaScriptSerializer _ser = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };

        private Dictionary<string, object> Call(string json, bool readOnly = false)
        {
            string prev = Environment.GetEnvironmentVariable(CodesysMcp.McpServer.ReadOnlyEnvVar);
            try
            {
                Environment.SetEnvironmentVariable(CodesysMcp.McpServer.ReadOnlyEnvVar, readOnly ? "1" : null);
                var server = new CodesysMcp.McpServer();
                object resp = server.ProcessJsonRpc(json);
                if (resp == null) return null;
                return _ser.Deserialize<Dictionary<string, object>>(_ser.Serialize(resp));
            }
            finally
            {
                Environment.SetEnvironmentVariable(CodesysMcp.McpServer.ReadOnlyEnvVar, prev);
            }
        }

        [TestMethod]
        public void TestNormalizeArchiveOutputPath()
        {
            Assert.AreEqual(@"C:\tmp\App.projectarchive", CodesysMcp.CodesysOperations.NormalizeArchiveOutputPath(@" C:\tmp\App "));
            Assert.AreEqual(@"C:\tmp\App.projectarchive", CodesysMcp.CodesysOperations.NormalizeArchiveOutputPath(@"C:\tmp\App.projectarchive"));
            Assert.AreEqual(@"C:\tmp\App.PROJECTARCHIVE", CodesysMcp.CodesysOperations.NormalizeArchiveOutputPath(@"C:\tmp\App.PROJECTARCHIVE"));

            bool threw = false;
            try { CodesysMcp.CodesysOperations.NormalizeArchiveOutputPath("   "); }
            catch (ArgumentException) { threw = true; }
            Assert.IsTrue(threw, "Expected ArgumentException for empty output_path.");
        }

        [TestMethod]
        public void TestResolveArchiveCategorySelection_DefaultIncludeExcludeAndErrors()
        {
            var avail = new List<CodesysMcp.ArchiveCategoryInfo>
            {
                new CodesysMcp.ArchiveCategoryInfo { key = "libraries", name = "Referenced libraries", guid = "11111111-1111-1111-1111-111111111111", selectedByDefault = true },
                new CodesysMcp.ArchiveCategoryInfo { key = "devices", name = "Referenced devices", guid = "22222222-2222-2222-2222-222222222222", selectedByDefault = true },
                new CodesysMcp.ArchiveCategoryInfo { key = "compileinfo", name = "Compile information", guid = "33333333-3333-3333-3333-333333333333", selectedByDefault = false },
                new CodesysMcp.ArchiveCategoryInfo { key = "libraryprofile", name = "Library profile", guid = "44444444-4444-4444-4444-444444444444", selectedByDefault = true }
            };

            // Default selection
            var defSel = CodesysMcp.CodesysOperations.ResolveArchiveCategorySelection(avail, null, null);
            Assert.AreEqual(3, defSel.Count);
            Assert.IsFalse(defSel.Any(c => c.key == "compileinfo"));

            // Default minus exclude
            var exclSel = CodesysMcp.CodesysOperations.ResolveArchiveCategorySelection(avail, null, new[] { "libraryprofile" });
            Assert.AreEqual(2, exclSel.Count);
            Assert.IsFalse(exclSel.Any(c => c.key == "libraryprofile"));

            // Explicit include by key, name, and GUID
            var incSel = CodesysMcp.CodesysOperations.ResolveArchiveCategorySelection(
                avail,
                new[] { "libraries", "Compile information", "{22222222-2222-2222-2222-222222222222}" },
                null);
            Assert.AreEqual(3, incSel.Count);

            // Special keywords: all - devices
            var allSel = CodesysMcp.CodesysOperations.ResolveArchiveCategorySelection(avail, new[] { "all" }, new[] { "devices" });
            Assert.AreEqual(3, allSel.Count);
            Assert.IsFalse(allSel.Any(c => c.key == "devices"));

            // Special keyword: none
            var noneSel = CodesysMcp.CodesysOperations.ResolveArchiveCategorySelection(avail, new[] { "none" }, null);
            Assert.AreEqual(0, noneSel.Count);

            // Unknown category rejected
            bool threwInc = false;
            try { CodesysMcp.CodesysOperations.ResolveArchiveCategorySelection(avail, new[] { "bogus_cat" }, null); }
            catch (ArgumentException) { threwInc = true; }
            Assert.IsTrue(threwInc, "Expected ArgumentException for unknown include category.");

            bool threwExc = false;
            try { CodesysMcp.CodesysOperations.ResolveArchiveCategorySelection(avail, null, new[] { "bogus_cat" }); }
            catch (ArgumentException) { threwExc = true; }
            Assert.IsTrue(threwExc, "Expected ArgumentException for unknown exclude category.");
        }

        [TestMethod]
        public void TestProjectArchiveToolsOfflineValidationAndReadOnlyBlocking()
        {
            var reg = CodesysMcp.McpServer.GetRegisteredToolNames();
            Assert.IsTrue(reg.Contains("save_project_archive"));
            Assert.IsTrue(reg.Contains("extract_project_archive"));

            // Aliases
            Assert.Contains("save_project_archive", CodesysMcp.McpFeedbackHelper.SuggestClosestTool("export_project_archive", reg));
            Assert.Contains("extract_project_archive", CodesysMcp.McpFeedbackHelper.SuggestClosestTool("open_project_archive", reg));

            // Read-only mode blocks both tools
            var roSave = Call("{\"jsonrpc\":\"2.0\",\"id\":901,\"method\":\"tools/call\",\"params\":{\"name\":\"save_project_archive\",\"arguments\":{\"output_path\":\"C:/tmp/a.projectarchive\"}}}", readOnly: true);
            Assert.IsTrue(Convert.ToBoolean(((Dictionary<string, object>)roSave["result"])["isError"]));

            var roExtract = Call("{\"jsonrpc\":\"2.0\",\"id\":902,\"method\":\"tools/call\",\"params\":{\"name\":\"extract_project_archive\",\"arguments\":{\"archive_path\":\"C:/tmp/a.projectarchive\",\"target_dir\":\"C:/tmp/out\"}}}", readOnly: true);
            Assert.IsTrue(Convert.ToBoolean(((Dictionary<string, object>)roExtract["result"])["isError"]));

            // Missing required params
            var badSave = Call("{\"jsonrpc\":\"2.0\",\"id\":903,\"method\":\"tools/call\",\"params\":{\"name\":\"save_project_archive\",\"arguments\":{}}}");
            Assert.IsTrue(Convert.ToBoolean(((Dictionary<string, object>)badSave["result"])["isError"]));

            var badExtract = Call("{\"jsonrpc\":\"2.0\",\"id\":904,\"method\":\"tools/call\",\"params\":{\"name\":\"extract_project_archive\",\"arguments\":{\"archive_path\":\"C:/tmp/a.projectarchive\"}}}");
            Assert.IsTrue(Convert.ToBoolean(((Dictionary<string, object>)badExtract["result"])["isError"]));

            // Non-existent archive path
            var missingExtract = Call("{\"jsonrpc\":\"2.0\",\"id\":905,\"method\":\"tools/call\",\"params\":{\"name\":\"extract_project_archive\",\"arguments\":{\"archive_path\":\"C:/nonexistent_dir_xyz/missing.projectarchive\",\"target_dir\":\"C:/tmp/out\"}}}");
            Assert.IsTrue(Convert.ToBoolean(((Dictionary<string, object>)missingExtract["result"])["isError"]));
        }

        [TestMethod]
        public void TestExtractProjectFilesFromArchiveZip_ExtractsProjectAndSkipsRepoGuidEntries()
        {
            string tempRoot = Path.Combine(Path.GetTempPath(), "cds_arch_unit_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempRoot);
            try
            {
                string zipPath = Path.Combine(tempRoot, "Demo.projectarchive");
                using (var fs = new FileStream(zipPath, FileMode.Create))
                using (var archive = new ZipArchive(fs, ZipArchiveMode.Create))
                {
                    var eProj = archive.CreateEntry("Demo.project");
                    using (var w = new StreamWriter(eProj.Open())) { w.Write("PROJECT_DATA"); }

                    var eReadme = archive.CreateEntry("README.txt");
                    using (var w = new StreamWriter(eReadme.Open())) { w.Write("HELLO"); }

                    var eLib = archive.CreateEntry("{e179ebb1-79b1-40b1-8583-9f7105500317}/Std.compiled-library-v3");
                    using (var w = new StreamWriter(eLib.Open())) { w.Write("LIB_DATA"); }
                }

                string outDir = Path.Combine(tempRoot, "out");
                string projPath = CodesysMcp.CodesysOperations.ExtractProjectFilesFromArchiveZip(zipPath, outDir, true, out int count);
                Assert.AreEqual(2, count);
                Assert.AreEqual(Path.Combine(outDir, "Demo.project"), projPath);
                Assert.IsTrue(File.Exists(projPath));
                Assert.IsTrue(File.Exists(Path.Combine(outDir, "README.txt")));
                Assert.IsFalse(Directory.Exists(Path.Combine(outDir, "{e179ebb1-79b1-40b1-8583-9f7105500317}")));

                bool threwOverwrite = false;
                try { CodesysMcp.CodesysOperations.ExtractProjectFilesFromArchiveZip(zipPath, outDir, false, out _); }
                catch (IOException) { threwOverwrite = true; }
                Assert.IsTrue(threwOverwrite, "Expected IOException when overwrite=false and destination exists.");
            }
            finally
            {
                try { Directory.Delete(tempRoot, true); } catch { }
            }
        }

        private sealed class ProjectArchiveContractVerifier : MarshalByRefObject
        {
            public string Verify(string root)
            {
                string[] skipLocaleTokens =
                {
                    "\\de\\", "\\en\\", "\\es\\", "\\fr\\", "\\it\\", "\\ja\\", "\\pt-BR\\", "\\ru\\", "\\tr\\", "\\zh-CHS\\"
                };

                string sdpPath = Directory.GetFiles(root, "ScriptDriverProjects.plugin.dll", SearchOption.AllDirectories).FirstOrDefault();
                string paPath = Directory.GetFiles(root, "ProjectArchive.dll", SearchOption.AllDirectories).FirstOrDefault();
                if (sdpPath == null || paPath == null || !File.Exists(sdpPath) || !File.Exists(paPath))
                    return "SKIP";

                string[] searchDirs =
                {
                    Path.Combine(root, "Common"),
                    Path.Combine(root, "LacBinaries"),
                    Path.Combine(root, "PlugIns"),
                    Path.Combine(root, "AdditionalFolders")
                };

                var candidatesByName = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
                foreach (var dir in searchDirs)
                {
                    if (!Directory.Exists(dir)) continue;
                    foreach (var dll in Directory.GetFiles(dir, "*.dll", SearchOption.AllDirectories))
                    {
                        if (skipLocaleTokens.Any(tok => dll.IndexOf(tok, StringComparison.OrdinalIgnoreCase) >= 0)) continue;
                        string key = Path.GetFileNameWithoutExtension(dll);
                        if (!candidatesByName.TryGetValue(key, out var list))
                        {
                            list = new List<string>();
                            candidatesByName[key] = list;
                        }
                        list.Add(dll);
                    }
                }

                var resolvedCache = new Dictionary<string, Assembly>(StringComparer.OrdinalIgnoreCase);
                var resolving = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                ResolveEventHandler resolver = (s, e) =>
                {
                    try
                    {
                        if (resolvedCache.TryGetValue(e.Name, out var cached)) return cached;
                        var reqName = new AssemblyName(e.Name);
                        if (reqName.Name.EndsWith(".resources", StringComparison.OrdinalIgnoreCase)) return null;
                        if (resolving.Contains(reqName.Name)) return null;
                        resolving.Add(reqName.Name);
                        try
                        {
                            if (!candidatesByName.TryGetValue(reqName.Name, out var list) &&
                                !candidatesByName.TryGetValue(reqName.Name + ".plugin", out list))
                            {
                                return null;
                            }

                            string best = null;
                            if (reqName.Version != null)
                            {
                                best = list.FirstOrDefault(p =>
                                {
                                    try { return AssemblyName.GetAssemblyName(p).Version == reqName.Version; }
                                    catch { return false; }
                                });
                            }
                            best = best ?? list.FirstOrDefault();
                            if (best != null)
                            {
                                var loaded = Assembly.LoadFrom(best);
                                resolvedCache[e.Name] = loaded;
                                return loaded;
                            }
                        }
                        finally
                        {
                            resolving.Remove(reqName.Name);
                        }
                    }
                    catch { }
                    return null;
                };

                AppDomain.CurrentDomain.AssemblyResolve += resolver;
                try
                {
                    var flags = BindingFlags.Public | BindingFlags.Instance;

                    // 1. ScriptDriverProjects.plugin.dll contract
                    var sdpAsm = Assembly.LoadFrom(sdpPath);
                    var spType = sdpAsm.GetType("_3S.CoDeSys.ScriptDriverProjects.ScriptProject", true);
                    if (spType.GetMethod("save_archive", flags, null, new[] { typeof(string) }, null) == null)
                        return $"FAIL: ScriptProject.save_archive(string) missing in {root}";
                    if (!spType.GetMethods(flags).Any(m => m.Name == "save_archive" && m.GetParameters().Length == 4))
                        return $"FAIL: ScriptProject.save_archive(4-arg) missing in {root}";

                    var spsType = sdpAsm.GetType("_3S.CoDeSys.ScriptDriverProjects.ScriptProjects", true);
                    if (spsType.GetMethod("open_archive", flags, null, new[] { typeof(string), typeof(string), typeof(bool), typeof(string) }, null) == null)
                        return $"FAIL: ScriptProjects.open_archive(4-arg) missing in {root}";

                    var sdpDrvType = sdpAsm.GetType("_3S.CoDeSys.ScriptDriverProjects.ScriptDriverProjects", true);
                    if (sdpDrvType.GetProperty("ArchiveCategories", flags) == null)
                        return $"FAIL: ScriptDriverProjects.ArchiveCategories missing in {root}";

                    var catsType = sdpAsm.GetType("_3S.CoDeSys.ScriptDriverProjects.ScriptProjectArchiveCategories", true);
                    foreach (string prop in new[] { "all", "default", "none", "libraries", "devices", "compileinfo", "libraryprofile", "visualprofile", "visualstyles", "visuextensions" })
                    {
                        if (catsType.GetProperty(prop, flags) == null)
                            return $"FAIL: ScriptProjectArchiveCategories.{prop} missing in {root}";
                    }

                    // 2. ProjectArchive.dll contract
                    var paAsm = Assembly.LoadFrom(paPath);
                    var svcType = paAsm.GetType("_3S.CoDeSys.ProjectArchive.IProjectArchiveService", true);
                    foreach (string mname in new[] { "CreateArchiveFile", "ExtractArchiveFile", "LoadArchiveFile" })
                    {
                        if (!svcType.GetMethods(flags).Any(m => m.Name == mname))
                            return $"FAIL: IProjectArchiveService.{mname} missing in {root}";
                    }

                    var catType = paAsm.GetType("_3S.CoDeSys.ProjectArchive.IProjectArchiveCategory", true);
                    foreach (string pname in new[] { "Name", "Description", "SelectByDefault" })
                    {
                        if (catType.GetProperty(pname, flags) == null)
                            return $"FAIL: IProjectArchiveCategory.{pname} missing in {root}";
                    }

                    return "OK";
                }
                finally
                {
                    AppDomain.CurrentDomain.AssemblyResolve -= resolver;
                }
            }
        }

        [TestMethod]
        [STAThread]
        public void TestProjectArchiveRealDllContractIfInstalled()
        {
            string[] candidateRoots =
            {
                @"C:\Program Files (x86)\CODESYS 3.5.20.50\CODESYS",
                @"C:\Program Files\CODESYS 3.5.22.20\CODESYS"
            };

            int checkedCount = 0;
            foreach (var root in candidateRoots)
            {
                if (!Directory.Exists(root)) continue;

                var setup = new AppDomainSetup
                {
                    ApplicationBase = AppDomain.CurrentDomain.BaseDirectory
                };
                var domain = AppDomain.CreateDomain("ProjectArchiveContract_" + checkedCount, null, setup);
                try
                {
                    var verifier = (ProjectArchiveContractVerifier)domain.CreateInstanceAndUnwrap(
                        typeof(ProjectArchiveContractVerifier).Assembly.FullName,
                        typeof(ProjectArchiveContractVerifier).FullName);
                    string res = verifier.Verify(root);
                    if (res == "SKIP") continue;
                    Assert.AreEqual("OK", res, res);
                    checkedCount++;
                }
                finally
                {
                    AppDomain.Unload(domain);
                }
            }

            Console.WriteLine($"    (Verified ProjectArchive & ScriptDriverProjects contract across {checkedCount} installed CODESYS version(s))");
        }
    }
}
