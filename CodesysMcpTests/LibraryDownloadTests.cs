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
    public class LibraryDownloadTests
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

        [TestMethod]
        public void TestNormalizeLibraryDownloadServerUrl()
        {
            Assert.AreEqual(
                "https://justdong.net/PlcUnitLite/CODESYSLibs/",
                CodesysOperations.NormalizeLibraryDownloadServerUrl("  https://justdong.net/PlcUnitLite/CODESYSLibs/  "));
            Assert.AreEqual(
                "http://localhost:8080/libs",
                CodesysOperations.NormalizeLibraryDownloadServerUrl("http://localhost:8080/libs"));

            foreach (var bad in new[] { "", "   ", "ftp://example.com/libs", "not-a-url", "/relative/path" })
            {
                bool threw = false;
                try { CodesysOperations.NormalizeLibraryDownloadServerUrl(bad); }
                catch (ArgumentException) { threw = true; }
                Assert.IsTrue(threw, $"Expected ArgumentException for invalid URL '{bad}'");
            }
        }

        [TestMethod]
        public void TestComputeLibraryDownloadServerState_ListAddRemoveEnableDisable()
        {
            string defUrl = "https://store.codesys.com/CODESYSLibs/";
            string customUrl = "https://justdong.net/PlcUnitLite/CODESYSLibs/";

            // list
            CodesysOperations.ComputeLibraryDownloadServerState(
                "list", null, defUrl, new[] { customUrl }, new[] { customUrl },
                out var s0, out var d0, out var entries0, out bool changed0, out _);
            Assert.IsFalse(changed0);
            Assert.AreEqual(2, entries0.Count);
            Assert.IsTrue(entries0[0].isDefault && entries0[0].enabled);
            Assert.IsFalse(entries0[1].isDefault || entries0[1].enabled);

            // add (new URL)
            CodesysOperations.ComputeLibraryDownloadServerState(
                "add", customUrl, defUrl, new List<string>(), new List<string>(),
                out var s1, out var d1, out var entries1, out bool changed1, out _);
            Assert.IsTrue(changed1);
            Assert.AreEqual(1, s1.Count);
            Assert.IsTrue(entries1.Any(e => e.url == customUrl && e.enabled));

            // add (idempotent, trailing slash ignored)
            CodesysOperations.ComputeLibraryDownloadServerState(
                "add", customUrl.TrimEnd('/'), defUrl, s1, d1,
                out var s1b, out var d1b, out _, out bool changed1b, out _);
            Assert.IsFalse(changed1b);
            Assert.AreEqual(1, s1b.Count);

            // disable custom
            CodesysOperations.ComputeLibraryDownloadServerState(
                "disable", customUrl, defUrl, s1b, d1b,
                out var s2, out var d2, out var entries2, out bool changed2, out _);
            Assert.IsTrue(changed2);
            Assert.AreEqual(1, d2.Count);
            Assert.IsFalse(entries2.First(e => !e.isDefault).enabled);

            // enable custom
            CodesysOperations.ComputeLibraryDownloadServerState(
                "enable", customUrl, defUrl, s2, d2,
                out var s3, out var d3, out var entries3, out bool changed3, out _);
            Assert.IsTrue(changed3);
            Assert.AreEqual(0, d3.Count);
            Assert.IsTrue(entries3.First(e => !e.isDefault).enabled);

            // remove default throws
            bool threwDef = false;
            try
            {
                CodesysOperations.ComputeLibraryDownloadServerState(
                    "remove", defUrl, defUrl, s3, d3, out _, out _, out _, out _, out _);
            }
            catch (ArgumentException) { threwDef = true; }
            Assert.IsTrue(threwDef, "Removing the default server should throw ArgumentException.");

            // remove custom
            CodesysOperations.ComputeLibraryDownloadServerState(
                "remove", customUrl, defUrl, s3, d3,
                out var s4, out var d4, out var entries4, out bool changed4, out _);
            Assert.IsTrue(changed4);
            Assert.AreEqual(0, s4.Count);
            Assert.AreEqual(1, entries4.Count);
        }

        [TestMethod]
        public void TestLibraryDownloadToolsOfflineValidationAndReadOnly()
        {
            Assert.IsTrue(IsToolError(Call("{\"jsonrpc\":\"2.0\",\"id\":901,\"method\":\"tools/call\",\"params\":{\"name\":\"manage_library_download_servers\",\"arguments\":{\"action\":\"bogus\"}}}")));
            Assert.IsTrue(IsToolError(Call("{\"jsonrpc\":\"2.0\",\"id\":902,\"method\":\"tools/call\",\"params\":{\"name\":\"manage_library_download_servers\",\"arguments\":{\"action\":\"add\"}}}")));
            Assert.IsTrue(IsToolError(Call("{\"jsonrpc\":\"2.0\",\"id\":903,\"method\":\"tools/call\",\"params\":{\"name\":\"manage_library_download_servers\",\"arguments\":{\"action\":\"add\",\"url\":\"ftp://bad\"}}}")));
            Assert.IsTrue(IsToolError(Call("{\"jsonrpc\":\"2.0\",\"id\":904,\"method\":\"tools/call\",\"params\":{\"name\":\"download_missing_libraries\",\"arguments\":{\"scope\":\"bogus\"}}}")));

            var listOffline = ParseToolPayload(Call("{\"jsonrpc\":\"2.0\",\"id\":905,\"method\":\"tools/call\",\"params\":{\"name\":\"manage_library_download_servers\",\"arguments\":{\"action\":\"list\"}}}"));
            Assert.IsFalse(Convert.ToBoolean(listOffline["success"]));

            var dlOffline = ParseToolPayload(Call("{\"jsonrpc\":\"2.0\",\"id\":906,\"method\":\"tools/call\",\"params\":{\"name\":\"download_missing_libraries\",\"arguments\":{\"dry_run\":true}}}"));
            Assert.IsFalse(Convert.ToBoolean(dlOffline["success"]));

            string prev = Environment.GetEnvironmentVariable(McpServer.ReadOnlyEnvVar);
            try
            {
                Environment.SetEnvironmentVariable(McpServer.ReadOnlyEnvVar, "1");
                Assert.IsTrue(McpServer.IsToolAllowedInReadOnlyMode("manage_library_download_servers", new Dictionary<string, object>(), out _, out _));
                Assert.IsTrue(McpServer.IsToolAllowedInReadOnlyMode("manage_library_download_servers", new Dictionary<string, object> { { "action", "list" } }, out _, out _));
                Assert.IsFalse(McpServer.IsToolAllowedInReadOnlyMode("manage_library_download_servers", new Dictionary<string, object> { { "action", "add" }, { "url", "https://example.com" } }, out _, out _));
                Assert.IsTrue(McpServer.IsToolAllowedInReadOnlyMode("download_missing_libraries", new Dictionary<string, object> { { "dry_run", true } }, out _, out _));
                Assert.IsFalse(McpServer.IsToolAllowedInReadOnlyMode("download_missing_libraries", new Dictionary<string, object> { { "dry_run", false } }, out _, out _));
            }
            finally
            {
                Environment.SetEnvironmentVariable(McpServer.ReadOnlyEnvVar, prev);
            }
        }

        [Serializable]
        private sealed class ContractProbe : MarshalByRefObject
        {
            public void VerifyRoot(string root)
            {
                var dllMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var sub in new[] { "Common", "PlugIns", @"AdditionalFolders\Default\PlugIns", @"LacBinaries\GAC_MSIL" })
                {
                    string d = Path.Combine(root, sub);
                    if (!Directory.Exists(d)) continue;
                    foreach (var f in Directory.GetFiles(d, "*.dll", SearchOption.AllDirectories))
                    {
                        string key = Path.GetFileNameWithoutExtension(f);
                        if (!dllMap.ContainsKey(key)) dllMap[key] = f;
                    }
                }

                var resolving = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
                {
                    string n = new AssemblyName(e.Name).Name;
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

                var lmoAsm = Assembly.LoadFrom(dllMap["LibManObject.plugin"]);
                const BindingFlags AllStatic = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
                const BindingFlags AllInst = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

                var optType = lmoAsm.GetType("_3S.CoDeSys.LibManObject.LibraryDownloadOptionsHelper", true);
                foreach (var prop in new[] { "LibraryDownloadNotSupported", "LibraryDownloadDefaultServer", "LibraryDownloadServers", "LibraryDownloadDisabledServers" })
                {
                    if (optType.GetProperty(prop, AllStatic) == null)
                        throw new InvalidOperationException($"Missing LibraryDownloadOptionsHelper.{prop} in {root}");
                }

                var libManType = lmoAsm.GetType("_3S.CoDeSys.LibManObject.LibManObject", true);
                if (libManType.GetMethod("CollectUnavailableLibraries", AllInst, null, Type.EmptyTypes, null) == null)
                    throw new InvalidOperationException($"Missing LibManObject.CollectUnavailableLibraries() in {root}");

                var dlMgrType = lmoAsm.GetType("_3S.CoDeSys.LibManEditor.LibraryDownloadManager", true);
                var dlMethod = dlMgrType.GetMethod("Download", AllInst);
                if (dlMethod == null || dlMethod.GetParameters().Length != 2)
                    throw new InvalidOperationException($"Missing LibraryDownloadManager.Download(items, cb) in {root}");
                if (!dlMethod.GetParameters()[0].ParameterType.IsArray)
                    throw new InvalidOperationException($"LibraryDownloadManager.Download param0 must be array in {root}");

                var itemType = dlMethod.GetParameters()[0].ParameterType.GetElementType();
                foreach (var p in new[] { "Title", "Version", "Company", "DownloadInfo", "DownloadState", "Library", "Repository" })
                {
                    if (itemType.GetProperty(p) == null)
                        throw new InvalidOperationException($"Missing ILibraryDownloadItem.{p} in {root}");
                }

                var sdAsm = Assembly.LoadFrom(dllMap["ScriptDriverLibManObject.plugin"]);
                var scriptLibManType = sdAsm.GetType("_3S.CoDeSys.ScriptDriverLibManObject.ScriptLibManObject", true);
                if (scriptLibManType.GetMethod("GetReadable", AllInst, null, Type.EmptyTypes, null) == null)
                    throw new InvalidOperationException($"Missing ScriptLibManObject.GetReadable() in {root}");
            }
        }

        [TestMethod]
        public void TestLibraryDownloadRealDllContractIfInstalled()
        {
            var roots = new[]
            {
                @"C:\Program Files (x86)\CODESYS 3.5.20.50\CODESYS",
                @"C:\Program Files\CODESYS 3.5.20.50\CODESYS",
                @"C:\Program Files\CODESYS 3.5.22.20\CODESYS"
            }.Where(Directory.Exists).ToList();

            int checkedCount = 0;
            foreach (var root in roots)
            {
                var setup = new AppDomainSetup { ApplicationBase = AppDomain.CurrentDomain.BaseDirectory };
                var dom = AppDomain.CreateDomain("LibDlContract_" + Guid.NewGuid().ToString("N"), null, setup);
                try
                {
                    var probe = (ContractProbe)dom.CreateInstanceAndUnwrap(
                        typeof(ContractProbe).Assembly.FullName,
                        typeof(ContractProbe).FullName);
                    probe.VerifyRoot(root);
                    checkedCount++;
                }
                finally
                {
                    AppDomain.Unload(dom);
                }
            }

            Console.WriteLine($"    (Verified LibraryDownload real-DLL contract across {checkedCount} installed CODESYS version(s))");
        }
    }
}
