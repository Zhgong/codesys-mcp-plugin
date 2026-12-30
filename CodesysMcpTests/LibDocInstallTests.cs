using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Web.Script.Serialization;
using CodesysMcp;

namespace CodesysMcpTests
{
    public class LibDocInstallTests
    {
        private readonly McpServer _server = new McpServer();
        private readonly JavaScriptSerializer _json = new JavaScriptSerializer();

        private Dictionary<string, object> Call(string requestJson)
        {
            object res = _server.ProcessJsonRpc(requestJson);
            if (res == null) return null;
            return _json.Deserialize<Dictionary<string, object>>(_json.Serialize(res));
        }

        private bool IsToolError(Dictionary<string, object> res)
        {
            var result = res["result"] as Dictionary<string, object>;
            return result != null && result.ContainsKey("isError") && Convert.ToBoolean(result["isError"]);
        }

        private Dictionary<string, object> ParseToolPayload(Dictionary<string, object> res)
        {
            var result = res["result"] as Dictionary<string, object>;
            var content = result["content"] as ArrayList;
            var first = content[0] as Dictionary<string, object>;
            return _json.Deserialize<Dictionary<string, object>>(first["text"].ToString());
        }

        private string CreateTempDir(string tag)
        {
            string dir = Path.Combine(Path.GetTempPath(), $"cds_libdoc_test_{tag}_{Guid.NewGuid():N}");
            Directory.CreateDirectory(dir);
            return dir;
        }

        private static void SafeDelete(string path)
        {
            try
            {
                if (Directory.Exists(path)) Directory.Delete(path, true);
                else if (File.Exists(path)) File.Delete(path);
            }
            catch { }
        }

        [TestMethod]
        public void TestInstallLibDoc_SingleCultureFolder()
        {
            string root = CreateTempDir("single_folder");
            string src = CreateTempDir("src_single");
            try
            {
                File.WriteAllText(Path.Combine(src, "manifest.json"), "{\"header\":{\"name\":\"manifest.json\"}}");
                File.WriteAllText(Path.Combine(src, "index.html"), "<html><body>Hello</body></html>");
                Directory.CreateDirectory(Path.Combine(src, "_static"));
                File.WriteAllText(Path.Combine(src, "_static", "style.css"), "body{}");

                var res = CodesysOperations.InstallLibDocArtifact(src, "Acme", "MyLib", "1.2.3.4", true, root);

                Assert.IsTrue(res.installed);
                Assert.IsFalse(res.skipped);
                Assert.AreEqual("folder", res.sourceMode);
                Assert.AreEqual("default_culture", res.layoutMode);
                Assert.AreEqual(3, res.fileCount);

                string expectedTarget = Path.Combine(root, "Acme", "MyLib", "1.2.3.4", "Default");
                Assert.AreEqual(expectedTarget, res.targetPath);
                Assert.IsTrue(File.Exists(Path.Combine(expectedTarget, "manifest.json")));
                Assert.IsTrue(File.Exists(Path.Combine(expectedTarget, "index.html")));
                Assert.IsTrue(File.Exists(Path.Combine(expectedTarget, "_static", "style.css")));
            }
            finally
            {
                SafeDelete(root);
                SafeDelete(src);
            }
        }

        [TestMethod]
        public void TestInstallLibDoc_MultiCultureFolder()
        {
            string root = CreateTempDir("multi_folder");
            string src = CreateTempDir("src_multi");
            try
            {
                Directory.CreateDirectory(Path.Combine(src, "Default"));
                Directory.CreateDirectory(Path.Combine(src, "en"));
                File.WriteAllText(Path.Combine(src, "Default", "manifest.json"), "{}");
                File.WriteAllText(Path.Combine(src, "Default", "index.html"), "<html>default</html>");
                File.WriteAllText(Path.Combine(src, "en", "manifest.json"), "{}");

                var res = CodesysOperations.InstallLibDocArtifact(src, "Acme", "MyLib", "2.0.0.0", true, root);

                Assert.IsTrue(res.installed);
                Assert.AreEqual("folder", res.sourceMode);
                Assert.AreEqual("multi_culture", res.layoutMode);
                Assert.AreEqual(3, res.fileCount);

                string expectedTarget = Path.Combine(root, "Acme", "MyLib", "2.0.0.0");
                Assert.AreEqual(expectedTarget, res.targetPath);
                Assert.IsTrue(File.Exists(Path.Combine(expectedTarget, "Default", "manifest.json")));
                Assert.IsTrue(File.Exists(Path.Combine(expectedTarget, "en", "manifest.json")));
            }
            finally
            {
                SafeDelete(root);
                SafeDelete(src);
            }
        }

        [TestMethod]
        public void TestInstallLibDoc_SingleCultureArchive()
        {
            string root = CreateTempDir("single_lmd");
            string tmp = CreateTempDir("lmd_src");
            string lmd = Path.Combine(tmp, "doc.lmd");
            try
            {
                using (var zip = ZipFile.Open(lmd, ZipArchiveMode.Create))
                {
                    var e1 = zip.CreateEntry("manifest.json");
                    using (var sw = new StreamWriter(e1.Open())) sw.Write("{}");
                    var e2 = zip.CreateEntry("index.html");
                    using (var sw = new StreamWriter(e2.Open())) sw.Write("<html>lmd</html>");
                }

                var res = CodesysOperations.InstallLibDocArtifact(lmd, "Acme", "ArchiveLib", "1.0.0.0", true, root);

                Assert.IsTrue(res.installed);
                Assert.AreEqual("archive", res.sourceMode);
                Assert.AreEqual("default_culture", res.layoutMode);
                Assert.AreEqual(2, res.fileCount);

                string expectedTarget = Path.Combine(root, "Acme", "ArchiveLib", "1.0.0.0", "Default");
                Assert.IsTrue(File.Exists(Path.Combine(expectedTarget, "manifest.json")));
                Assert.IsTrue(File.Exists(Path.Combine(expectedTarget, "index.html")));
            }
            finally
            {
                SafeDelete(root);
                SafeDelete(tmp);
            }
        }

        [TestMethod]
        public void TestInstallLibDoc_MultiCultureArchive()
        {
            string root = CreateTempDir("multi_lmd");
            string tmp = CreateTempDir("lmd_multi");
            string lmd = Path.Combine(tmp, "doc.lmd");
            try
            {
                using (var zip = ZipFile.Open(lmd, ZipArchiveMode.Create))
                {
                    var e1 = zip.CreateEntry("Default/manifest.json");
                    using (var sw = new StreamWriter(e1.Open())) sw.Write("{\"d\":1}");
                    var e2 = zip.CreateEntry("en/manifest.json");
                    using (var sw = new StreamWriter(e2.Open())) sw.Write("{\"e\":1}");
                }

                var res = CodesysOperations.InstallLibDocArtifact(lmd, "Acme", "MultiLmd", "3.0.0.0", true, root);

                Assert.IsTrue(res.installed);
                Assert.AreEqual("archive", res.sourceMode);
                Assert.AreEqual("multi_culture", res.layoutMode);
                Assert.AreEqual(2, res.fileCount);

                string expectedTarget = Path.Combine(root, "Acme", "MultiLmd", "3.0.0.0");
                Assert.IsTrue(File.Exists(Path.Combine(expectedTarget, "Default", "manifest.json")));
                Assert.IsTrue(File.Exists(Path.Combine(expectedTarget, "en", "manifest.json")));
            }
            finally
            {
                SafeDelete(root);
                SafeDelete(tmp);
            }
        }

        [TestMethod]
        public void TestInstallLibDoc_OverwriteSemantics()
        {
            string root = CreateTempDir("overwrite");
            string src1 = CreateTempDir("ow_src1");
            string src2 = CreateTempDir("ow_src2");
            try
            {
                File.WriteAllText(Path.Combine(src1, "manifest.json"), "{\"v\":1}");
                File.WriteAllText(Path.Combine(src1, "stale.html"), "old");

                File.WriteAllText(Path.Combine(src2, "manifest.json"), "{\"v\":2}");

                var first = CodesysOperations.InstallLibDocArtifact(src1, "Acme", "OwLib", "1.0.0.0", true, root);
                Assert.IsTrue(first.installed);
                string target = first.targetPath;
                Assert.IsTrue(File.Exists(Path.Combine(target, "stale.html")));

                // overwrite=false skips cleanly and keeps original content
                var skipped = CodesysOperations.InstallLibDocArtifact(src2, "Acme", "OwLib", "1.0.0.0", false, root);
                Assert.IsFalse(skipped.installed);
                Assert.IsTrue(skipped.skipped);
                Assert.AreEqual("{\"v\":1}", File.ReadAllText(Path.Combine(target, "manifest.json")));
                Assert.IsTrue(File.Exists(Path.Combine(target, "stale.html")));

                // overwrite=true replaces cleanly and removes stale files
                var replaced = CodesysOperations.InstallLibDocArtifact(src2, "Acme", "OwLib", "1.0.0.0", true, root);
                Assert.IsTrue(replaced.installed);
                Assert.IsFalse(replaced.skipped);
                Assert.AreEqual("{\"v\":2}", File.ReadAllText(Path.Combine(target, "manifest.json")));
                Assert.IsFalse(File.Exists(Path.Combine(target, "stale.html")));
            }
            finally
            {
                SafeDelete(root);
                SafeDelete(src1);
                SafeDelete(src2);
            }
        }

        [TestMethod]
        public void TestInstallLibDoc_ZipSlipRejected()
        {
            string root = CreateTempDir("zipslip");
            string tmp = CreateTempDir("zipslip_src");
            string badLmd = Path.Combine(tmp, "evil.lmd");
            try
            {
                using (var zip = ZipFile.Open(badLmd, ZipArchiveMode.Create))
                {
                    var e1 = zip.CreateEntry("manifest.json");
                    using (var sw = new StreamWriter(e1.Open())) sw.Write("{}");
                    var e2 = zip.CreateEntry("../evil.txt");
                    using (var sw = new StreamWriter(e2.Open())) sw.Write("pwned");
                }

                bool threw = false;
                try
                {
                    CodesysOperations.InstallLibDocArtifact(badLmd, "Acme", "BadLib", "1.0.0.0", true, root);
                }
                catch (InvalidOperationException)
                {
                    threw = true;
                }

                Assert.IsTrue(threw, "Expected Zip Slip archive entry to throw InvalidOperationException.");
                Assert.IsFalse(File.Exists(Path.Combine(root, "evil.txt")));
                Assert.IsFalse(Directory.Exists(Path.Combine(root, "Acme")));
            }
            finally
            {
                SafeDelete(root);
                SafeDelete(tmp);
            }
        }

        [TestMethod]
        public void TestInstallLibrary_LibDocSchemaAndOfflineValidation()
        {
            // 1. Schema exposes optional libdoc_path
            var listRes = Call("{\"jsonrpc\":\"2.0\",\"id\":7101,\"method\":\"tools/list\",\"params\":{}}");
            var tools = ((Dictionary<string, object>)listRes["result"])["tools"] as ArrayList;
            Dictionary<string, object> installTool = null;
            foreach (Dictionary<string, object> t in tools)
            {
                if (string.Equals(t["name"]?.ToString(), "install_library", StringComparison.Ordinal))
                {
                    installTool = t;
                    break;
                }
            }
            Assert.IsNotNull(installTool, "install_library tool must be registered.");
            var schema = installTool["inputSchema"] as Dictionary<string, object>;
            var props = schema["properties"] as Dictionary<string, object>;
            Assert.IsTrue(props.ContainsKey("libdoc_path"), "install_library schema must include optional libdoc_path.");
            if (schema.ContainsKey("required") && schema["required"] is ArrayList req)
            {
                Assert.IsFalse(req.Contains("libdoc_path"), "libdoc_path must be optional.");
            }

            // 2. Omitting libdoc_path preserves null libDoc on InstallLibraryResult
            var noLibDoc = ParseToolPayload(Call("{\"jsonrpc\":\"2.0\",\"id\":7102,\"method\":\"tools/call\",\"params\":{\"name\":\"install_library\",\"arguments\":{}}}"));
            Assert.IsFalse(Convert.ToBoolean(noLibDoc["success"]));
            Assert.IsTrue(!noLibDoc.ContainsKey("libDoc") || noLibDoc["libDoc"] == null);

            // 3. Missing libdoc_path fails fast
            Assert.IsTrue(IsToolError(Call("{\"jsonrpc\":\"2.0\",\"id\":7103,\"method\":\"tools/call\",\"params\":{\"name\":\"install_library\",\"arguments\":{\"libdoc_path\":\"C:\\\\nonexistent\\\\doc.lmd\"}}}")));

            // 4. Invalid extension fails fast & empty folder fails fast
            string tmp = CreateTempDir("validate_fail");
            string badExt = Path.Combine(tmp, "readme.txt");
            string emptyDir = Path.Combine(tmp, "empty");
            try
            {
                File.WriteAllText(badExt, "not an archive");
                Directory.CreateDirectory(emptyDir);
                string escBad = _json.Serialize(badExt);
                string escEmpty = _json.Serialize(emptyDir);

                Assert.IsTrue(IsToolError(Call($"{{\"jsonrpc\":\"2.0\",\"id\":7104,\"method\":\"tools/call\",\"params\":{{\"name\":\"install_library\",\"arguments\":{{\"libdoc_path\":{escBad}}}}}}}")));
                Assert.IsTrue(IsToolError(Call($"{{\"jsonrpc\":\"2.0\",\"id\":7105,\"method\":\"tools/call\",\"params\":{{\"name\":\"install_library\",\"arguments\":{{\"libdoc_path\":{escEmpty}}}}}}}")));
            }
            finally
            {
                SafeDelete(tmp);
            }
        }

        private sealed class LibDocContractProbe : MarshalByRefObject
        {
            public string Verify(string codesysRoot)
            {
                var dllMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var sub in new[] { "Common", "PlugIns", @"LacBinaries\GAC_MSIL" })
                {
                    string d = Path.Combine(codesysRoot, sub);
                    if (!Directory.Exists(d)) continue;
                    foreach (var f in Directory.GetFiles(d, "*.dll", SearchOption.AllDirectories))
                    {
                        string key = Path.GetFileNameWithoutExtension(f);
                        if (!dllMap.ContainsKey(key)) dllMap[key] = f;
                    }
                }

                if (!dllMap.TryGetValue("LibManObject.plugin", out string lmoPath))
                    return "SKIP";

                var resolving = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                ResolveEventHandler resolver = (s, e) =>
                {
                    string n = new AssemblyName(e.Name).Name;
                    if (n.EndsWith(".resources", StringComparison.OrdinalIgnoreCase)) return null;
                    if (resolving.Contains(n)) return null;
                    if (dllMap.TryGetValue(n, out string p))
                    {
                        resolving.Add(n);
                        try { return Assembly.LoadFrom(p); }
                        catch { return null; }
                        finally { resolving.Remove(n); }
                    }
                    return null;
                };

                AppDomain.CurrentDomain.AssemblyResolve += resolver;
                try
                {
                    var asm = Assembly.LoadFrom(lmoPath);
                    var dp = asm.GetType("_3S.CoDeSys.LibManObject.DocumentationProvider", true);

                    var defCulture = dp.GetField("DEFAULT_CULTURE", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null) as string;
                    if (defCulture != "Default")
                        return $"FAIL: DEFAULT_CULTURE='{defCulture}'";

                    var manifestName = dp.GetField("MANIFEST_FILENAME", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null) as string;
                    if (manifestName != "manifest.json")
                        return $"FAIL: MANIFEST_FILENAME='{manifestName}'";

                    var repoProp = dp.GetProperty("RepositoryLocation", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                    if (repoProp == null)
                        return "FAIL: RepositoryLocation property missing";

                    var glf = dp.GetMethod("GetLibFolder", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static, null, new[] { typeof(string), typeof(string), typeof(Version) }, null);
                    if (glf == null)
                        return "FAIL: GetLibFolder(string,string,Version) missing";

                    var sample = glf.Invoke(null, new object[] { "Acme", "MyLib", new Version(1, 2, 3, 4) }) as string;
                    if (sample != @"Acme\MyLib\1.2.3.4")
                        return $"FAIL: GetLibFolder returned '{sample}'";

                    return "OK";
                }
                finally
                {
                    AppDomain.CurrentDomain.AssemblyResolve -= resolver;
                }
            }
        }

        [TestMethod]
        public void TestCodesysLibDocContractIfInstalled()
        {
            var roots = new[]
            {
                @"C:\Program Files (x86)\CODESYS 3.5.20.50\CODESYS",
                @"C:\Program Files\CODESYS 3.5.20.50\CODESYS",
                @"C:\Program Files\CODESYS 3.5.22.20\CODESYS"
            }.Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

            int checkedCount = 0;
            foreach (var root in roots)
            {
                var setup = new AppDomainSetup
                {
                    ApplicationBase = AppDomain.CurrentDomain.BaseDirectory
                };
                var domain = AppDomain.CreateDomain($"LibDocContract_{Guid.NewGuid():N}", null, setup);
                try
                {
                    var probe = (LibDocContractProbe)domain.CreateInstanceAndUnwrap(
                        typeof(LibDocContractProbe).Assembly.FullName,
                        typeof(LibDocContractProbe).FullName);
                    string verdict = probe.Verify(root);
                    if (verdict == "SKIP") continue;
                    Assert.AreEqual("OK", verdict, $"LibDoc real-DLL contract failed for {root}: {verdict}");
                    checkedCount++;
                }
                finally
                {
                    AppDomain.Unload(domain);
                }
            }

            Console.WriteLine($"    (Verified LibDoc real-DLL contract across {checkedCount} CODESYS installation(s))");
        }
    }
}
