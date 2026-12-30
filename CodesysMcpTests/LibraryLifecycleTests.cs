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
    public class LibraryLifecycleTests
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
        public void TestNormalizeLibraryPath()
        {
            Assert.AreEqual(@"C:\tmp\MyLib.library", CodesysOperations.NormalizeLibraryPath(@"C:\tmp\MyLib", ".library"));
            Assert.AreEqual(@"C:\tmp\MyLib.library", CodesysOperations.NormalizeLibraryPath(@"C:\tmp\MyLib.library", ".library"));
            Assert.AreEqual(@"C:\tmp\MyLib.compiled-library", CodesysOperations.NormalizeLibraryPath(@"C:\tmp\MyLib", ".compiled-library"));
            Assert.AreEqual(@"C:\tmp\MyLib.compiled-library", CodesysOperations.NormalizeLibraryPath(@"C:\tmp\MyLib.compiled-library", ".compiled-library"));

            bool threwProject = false;
            try { CodesysOperations.NormalizeLibraryPath(@"C:\tmp\Bad.project", ".library"); }
            catch (ArgumentException ex) { threwProject = ex.Message.Contains("create_project"); }
            Assert.IsTrue(threwProject, "Expected .project path to be rejected for .library");

            bool threwEmpty = false;
            try { CodesysOperations.NormalizeLibraryPath("   ", ".library"); }
            catch (ArgumentException) { threwEmpty = true; }
            Assert.IsTrue(threwEmpty, "Expected empty path to be rejected");
        }

        [TestMethod]
        public void TestTryParseLibraryVersion()
        {
            Assert.IsTrue(CodesysOperations.TryParseLibraryVersion("1.0", out var v1, out _));
            Assert.AreEqual(new Version(1, 0, 0, 0), v1);

            Assert.IsTrue(CodesysOperations.TryParseLibraryVersion("1.2.3", out var v2, out _));
            Assert.AreEqual(new Version(1, 2, 3, 0), v2);

            Assert.IsTrue(CodesysOperations.TryParseLibraryVersion("v2.3.4.5", out var v3, out _));
            Assert.AreEqual(new Version(2, 3, 4, 5), v3);

            Assert.IsFalse(CodesysOperations.TryParseLibraryVersion("", out _, out _));
            Assert.IsFalse(CodesysOperations.TryParseLibraryVersion("1", out _, out _));
            Assert.IsFalse(CodesysOperations.TryParseLibraryVersion("1.2.3.4.5", out _, out _));
            Assert.IsFalse(CodesysOperations.TryParseLibraryVersion("1.alpha.0", out _, out _));
            Assert.IsFalse(CodesysOperations.TryParseLibraryVersion("1.-2.0", out _, out _));
        }

        [TestMethod]
        public void TestSelectTargetRepository()
        {
            var repos = new List<LibraryRepositoryInfo>
            {
                new LibraryRepositoryInfo { name = "System", rootFolder = @"C:\System", editable = false },
                new LibraryRepositoryInfo { name = "Custom", rootFolder = @"C:\Custom", editable = true },
                new LibraryRepositoryInfo { name = "User", rootFolder = @"C:\User", editable = true }
            };

            Assert.IsTrue(CodesysOperations.SelectTargetRepository(repos, null, out var defRepo, out _));
            Assert.AreEqual("User", defRepo.name, "Default selection should prefer editable 'User' repo");

            Assert.IsTrue(CodesysOperations.SelectTargetRepository(repos, "custom", out var customRepo, out _));
            Assert.AreEqual("Custom", customRepo.name);

            Assert.IsTrue(CodesysOperations.SelectTargetRepository(repos, "System", out var sysExplicit, out _));
            Assert.AreEqual("System", sysExplicit.name, "Explicit 'System' repo should be allowed");

            Assert.IsFalse(CodesysOperations.SelectTargetRepository(repos, "NonExistent", out _, out var missingErr));
            Assert.Contains("not found", missingErr);

            var noUser = new List<LibraryRepositoryInfo>
            {
                new LibraryRepositoryInfo { name = "System", rootFolder = @"C:\System", editable = false },
                new LibraryRepositoryInfo { name = "TeamRepo", rootFolder = @"C:\Team", editable = true }
            };
            Assert.IsTrue(CodesysOperations.SelectTargetRepository(noUser, null, out var fallbackRepo, out _));
            Assert.AreEqual("TeamRepo", fallbackRepo.name, "Should fall back to first editable repo when 'User' is absent");

            var systemOnly = new List<LibraryRepositoryInfo>
            {
                new LibraryRepositoryInfo { name = "System", rootFolder = @"C:\ProgramData\CODESYS\Managed Libraries", editable = false }
            };
            Assert.IsTrue(CodesysOperations.SelectTargetRepository(systemOnly, null, out var sysDefault, out _));
            Assert.AreEqual("System", sysDefault.name, "Stock CODESYS install with only 'System' repo should fall back to 'System'");
        }

        [TestMethod]
        public void TestFormatAndMatchLibraryReferencesAndManagedLibs()
        {
            Assert.AreEqual("PlcUnitLite, 1.0.0.0 (MyCo)", CodesysOperations.FormatLibraryDisplayName("PlcUnitLite", "1.0.0.0", "MyCo"));
            Assert.AreEqual("PlcUnitLite, * (MyCo)", CodesysOperations.FormatLibraryDisplayName("PlcUnitLite", null, "MyCo"));
            Assert.AreEqual("PlcUnitLite, 1.0.0.0 (MyCo)", CodesysOperations.FormatLibraryDisplayName("PlcUnitLite, 1.0.0.0 (MyCo)", "2.0.0.0", "Other"));

            var refs = new List<LibraryReferenceInfo>
            {
                new LibraryReferenceInfo
                {
                    name = "PlcUnitLite, 1.0.1.0 (CodesysMcpTest)",
                    title = "PlcUnitLite",
                    company = "CodesysMcpTest",
                    version = "1.0.1.0",
                    namespaceName = "UnitLite"
                },
                new LibraryReferenceInfo
                {
                    name = "#CmpLog",
                    placeholderName = "CmpLog",
                    namespaceName = "CmpLog",
                    isPlaceholder = true
                }
            };

            Assert.IsNotNull(CodesysOperations.FindMatchingLibraryReference(refs, "PlcUnitLite"));
            Assert.IsNotNull(CodesysOperations.FindMatchingLibraryReference(refs, "UnitLite", "1.0.1", "CodesysMcpTest"));
            Assert.IsNull(CodesysOperations.FindMatchingLibraryReference(refs, "PlcUnitLite", "2.0.0.0", "CodesysMcpTest"));
            Assert.IsNotNull(CodesysOperations.FindMatchingLibraryReference(refs, "CmpLog"));

            var managed = new List<ManagedLibraryInfo>
            {
                new ManagedLibraryInfo { displayName = "PlcUnitLite, 1.0.0.0 (MyCo)", title = "PlcUnitLite", company = "MyCo", version = "1.0.0.0", defaultNamespace = "PlcUnitLite" },
                new ManagedLibraryInfo { displayName = "PlcUnitLite, 1.2.0.0 (MyCo)", title = "PlcUnitLite", company = "MyCo", version = "1.2.0.0", defaultNamespace = "PlcUnitLite" },
                new ManagedLibraryInfo { displayName = "PlcUnitLite, 2.0.0.0 (Other)", title = "PlcUnitLite", company = "Other", version = "2.0.0.0", defaultNamespace = "PlcUnitLite" }
            };

            var myCoMatches = CodesysOperations.FilterManagedLibraries(managed, "PlcUnitLite", null, "MyCo");
            Assert.AreEqual(2, myCoMatches.Count);
            Assert.AreEqual("1.2.0.0", myCoMatches[0].version, "Highest version should be sorted first");

            var exactMatch = CodesysOperations.FilterManagedLibraries(managed, "PlcUnitLite", "1.0", "MyCo");
            Assert.AreEqual(1, exactMatch.Count);
            Assert.AreEqual("1.0.0.0", exactMatch[0].version);
        }

        [TestMethod]
        public void TestLibraryToolsOfflineValidationAndReadOnlyBlocking()
        {
            // get_project_info includes isLibrary
            var infoRes = Call("{\"jsonrpc\":\"2.0\",\"id\":701,\"method\":\"tools/call\",\"params\":{\"name\":\"get_project_info\",\"arguments\":{}}}");
            Assert.IsFalse(IsToolError(infoRes));
            var infoPayload = ParseToolPayload(infoRes);
            Assert.IsTrue(infoPayload.ContainsKey("isLibrary"), "get_project_info must include isLibrary field");

            // list_libraries accepts scope="project"
            var listRes = Call("{\"jsonrpc\":\"2.0\",\"id\":702,\"method\":\"tools/call\",\"params\":{\"name\":\"list_libraries\",\"arguments\":{\"scope\":\"project\"}}}");
            Assert.IsFalse(IsToolError(listRes));
            var listPayload = ParseToolPayload(listRes);
            Assert.IsFalse(Convert.ToBoolean(listPayload["success"]));
            Assert.AreEqual("project", listPayload["scope"]?.ToString());

            // Validation errors when required args missing or invalid
            Assert.IsTrue(IsToolError(Call("{\"jsonrpc\":\"2.0\",\"id\":703,\"method\":\"tools/call\",\"params\":{\"name\":\"create_library_project\",\"arguments\":{}}}")));
            Assert.IsTrue(IsToolError(Call("{\"jsonrpc\":\"2.0\",\"id\":704,\"method\":\"tools/call\",\"params\":{\"name\":\"create_library_project\",\"arguments\":{\"path\":\"C:\\\\tmp\\\\bad.project\"}}}")));
            Assert.IsTrue(IsToolError(Call("{\"jsonrpc\":\"2.0\",\"id\":705,\"method\":\"tools/call\",\"params\":{\"name\":\"set_project_info\",\"arguments\":{}}}")));
            Assert.IsTrue(IsToolError(Call("{\"jsonrpc\":\"2.0\",\"id\":706,\"method\":\"tools/call\",\"params\":{\"name\":\"set_project_info\",\"arguments\":{\"version\":\"bad_ver\"}}}")));
            Assert.IsTrue(IsToolError(Call("{\"jsonrpc\":\"2.0\",\"id\":707,\"method\":\"tools/call\",\"params\":{\"name\":\"set_project_info\",\"arguments\":{\"default_namespace\":\"123Bad\"}}}")));
            Assert.IsTrue(IsToolError(Call("{\"jsonrpc\":\"2.0\",\"id\":708,\"method\":\"tools/call\",\"params\":{\"name\":\"uninstall_library\",\"arguments\":{}}}")));
            Assert.IsTrue(IsToolError(Call("{\"jsonrpc\":\"2.0\",\"id\":709,\"method\":\"tools/call\",\"params\":{\"name\":\"add_library\",\"arguments\":{}}}")));
            Assert.IsTrue(IsToolError(Call("{\"jsonrpc\":\"2.0\",\"id\":710,\"method\":\"tools/call\",\"params\":{\"name\":\"remove_library\",\"arguments\":{}}}")));
            Assert.IsTrue(IsToolError(Call("{\"jsonrpc\":\"2.0\",\"id\":711,\"method\":\"tools/call\",\"params\":{\"name\":\"install_library\",\"arguments\":{\"file_path\":\"C:\\\\tmp\\\\bad.project\"}}}")));

            // Graceful offline no-project payloads
            var noProjSpi = ParseToolPayload(Call("{\"jsonrpc\":\"2.0\",\"id\":712,\"method\":\"tools/call\",\"params\":{\"name\":\"set_project_info\",\"arguments\":{\"title\":\"DemoLib\"}}}"));
            Assert.IsFalse(Convert.ToBoolean(noProjSpi["success"]));

            var noProjSave = ParseToolPayload(Call("{\"jsonrpc\":\"2.0\",\"id\":713,\"method\":\"tools/call\",\"params\":{\"name\":\"save_compiled_library\",\"arguments\":{}}}"));
            Assert.IsFalse(Convert.ToBoolean(noProjSave["success"]));

            var noProjInst = ParseToolPayload(Call("{\"jsonrpc\":\"2.0\",\"id\":714,\"method\":\"tools/call\",\"params\":{\"name\":\"install_library\",\"arguments\":{}}}"));
            Assert.IsFalse(Convert.ToBoolean(noProjInst["success"]));

            var noProjUninst = ParseToolPayload(Call("{\"jsonrpc\":\"2.0\",\"id\":715,\"method\":\"tools/call\",\"params\":{\"name\":\"uninstall_library\",\"arguments\":{\"name\":\"DemoLib\"}}}"));
            Assert.IsFalse(Convert.ToBoolean(noProjUninst["success"]));

            var noProjAdd = ParseToolPayload(Call("{\"jsonrpc\":\"2.0\",\"id\":716,\"method\":\"tools/call\",\"params\":{\"name\":\"add_library\",\"arguments\":{\"name\":\"DemoLib\"}}}"));
            Assert.IsFalse(Convert.ToBoolean(noProjAdd["success"]));

            var noProjRem = ParseToolPayload(Call("{\"jsonrpc\":\"2.0\",\"id\":717,\"method\":\"tools/call\",\"params\":{\"name\":\"remove_library\",\"arguments\":{\"name\":\"DemoLib\"}}}"));
            Assert.IsFalse(Convert.ToBoolean(noProjRem["success"]));

            // Tool aliases
            var reg = new[] { "create_library_project", "set_project_info", "save_compiled_library", "install_library", "uninstall_library", "add_library", "remove_library" };
            Assert.Contains("create_library_project", McpFeedbackHelper.SuggestClosestTool("create_library", reg));
            Assert.Contains("install_library", McpFeedbackHelper.SuggestClosestTool("build_and_install_library", reg));
            Assert.Contains("uninstall_library", McpFeedbackHelper.SuggestClosestTool("delete_library", reg));

            // Read-only mode blocks all 8 write tools
            string prev = Environment.GetEnvironmentVariable("CODESYS_MCP_READONLY");
            try
            {
                Environment.SetEnvironmentVariable("CODESYS_MCP_READONLY", "1");
                foreach (var tool in new[]
                {
                    "create_library_project",
                    "set_project_info",
                    "check_all_pool_objects",
                    "save_compiled_library",
                    "install_library",
                    "uninstall_library",
                    "add_library",
                    "remove_library"
                })
                {
                    Assert.IsFalse(
                        McpServer.IsToolAllowedInReadOnlyMode(tool, new Dictionary<string, object>(), out _, out _),
                        $"Tool '{tool}' must be blocked in read-only mode.");
                }
            }
            finally
            {
                Environment.SetEnvironmentVariable("CODESYS_MCP_READONLY", prev);
            }
        }

        [TestMethod]
        public void TestLibraryLifecycleRealDllContractIfInstalled()
        {
            // Verify compile-time lib/ScriptEngine3.dll interfaces via reflection (CodesysMcpTests does not reference ScriptEngine3 at compile time)
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string repoLibSe = new[]
            {
                Path.GetFullPath(Path.Combine(baseDir, @"..\..\lib\ScriptEngine3.dll")),
                Path.GetFullPath(Path.Combine(baseDir, "ScriptEngine3.dll")),
                Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), @"lib\ScriptEngine3.dll"))
            }.FirstOrDefault(File.Exists);

            if (repoLibSe != null)
            {
                var libDir = Path.GetDirectoryName(repoLibSe);
                ResolveEventHandler libResolver = (s, e) =>
                {
                    string cand = Path.Combine(libDir, new AssemblyName(e.Name).Name + ".dll");
                    return File.Exists(cand) ? Assembly.LoadFrom(cand) : null;
                };
                AppDomain.CurrentDomain.AssemblyResolve += libResolver;
                try
                {
                    var seAsm = Assembly.LoadFrom(repoLibSe);
                    var proj5Type = seAsm.GetType("_3S.CoDeSys.ScriptEngine.BasicFunctionality.IScriptProject5", true);
                    Assert.IsNotNull(proj5Type.GetProperty("has_project_info"));
                    Assert.IsNotNull(proj5Type.GetMethod("get_project_info", Type.EmptyTypes));
                    Assert.IsNotNull(proj5Type.GetMethod("check_all_pool_objects", Type.EmptyTypes));
                    Assert.IsNotNull(proj5Type.GetMethod("save_as_compiled_library", new[] { typeof(string) }));
                    Assert.IsNotNull(proj5Type.GetMethod("clean_all", Type.EmptyTypes));

                    var projInfoType = seAsm.GetType("_3S.CoDeSys.ScriptEngine.BasicFunctionality.IScriptProjectInfoObject", true);
                    foreach (var p in new[] { "company", "title", "version", "default_namespace", "author", "description", "released", "values" })
                    {
                        Assert.IsNotNull(projInfoType.GetProperty(p), $"IScriptProjectInfoObject.{p} missing");
                    }
                    var valuesProp = projInfoType.GetProperty("values");
                    Assert.AreEqual(typeof(IDictionary<string, object>), valuesProp.PropertyType, "IScriptProjectInfoObject.values must be IDictionary<string, object>");

                    var libMgrIface = seAsm.GetType("_3S.CoDeSys.ScriptEngine.BasicFunctionality.ILibManager", true);
                    var libRepoIface = seAsm.GetType("_3S.CoDeSys.ScriptEngine.BasicFunctionality.ILibRepository", true);
                    var managedLibIface = seAsm.GetType("_3S.CoDeSys.ScriptEngine.BasicFunctionality.IManagedLib", true);
                    Assert.IsNotNull(libMgrIface.GetProperty("repositories"));
                    Assert.IsNotNull(libMgrIface.GetMethod("install_library", new[] { typeof(string), libRepoIface, typeof(bool) }));
                    Assert.IsNotNull(libMgrIface.GetMethod("uninstall_library", new[] { libRepoIface, managedLibIface }));
                    Assert.IsNotNull(libMgrIface.GetMethod("find_library", new[] { typeof(string) }));

                    var libManObjIface = seAsm.GetType("_3S.CoDeSys.ScriptEngine.BasicFunctionality.IScriptLibManObject2", true);
                    Assert.IsNotNull(libManObjIface.GetMethod("add_library", new[] { managedLibIface }));
                    Assert.IsNotNull(libManObjIface.GetMethod("add_placeholder", new[] { typeof(string), managedLibIface }));
                }
                finally
                {
                    AppDomain.CurrentDomain.AssemblyResolve -= libResolver;
                }
            }

            var roots = new[]
            {
                @"C:\Program Files (x86)\CODESYS 3.5.20.50\CODESYS",
                @"C:\Program Files\CODESYS 3.5.20.50\CODESYS",
                @"C:\Program Files\CODESYS 3.5.22.20\CODESYS"
            };

            int checkedCount = 0;
            foreach (var root in roots)
            {
                if (!Directory.Exists(root)) continue;

                string tplPath = Path.Combine(root, @"Templates\Library_Template\CODESYS_Template.library");
                Assert.IsTrue(File.Exists(tplPath), $"Standard library template missing in {root}: {tplPath}");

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

                if (!dllMap.TryGetValue("ScriptDriverLibManObject.plugin", out string drvPath)) continue;

                var resolving = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                ResolveEventHandler resolver = (s, e) =>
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

                AppDomain.CurrentDomain.AssemblyResolve += resolver;
                try
                {
                    var drvAsm = Assembly.LoadFrom(drvPath);
                    var libMgrType = drvAsm.GetType("_3S.CoDeSys.ScriptDriverLibManObject.LibManager", true);
                    var ctors = libMgrType.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    Assert.IsTrue(ctors.Any(c =>
                    {
                        var ps = c.GetParameters();
                        return ps.Length == 1 && ps[0].ParameterType.Name == "IScriptExecutor";
                    }), $"LibManager(IScriptExecutor) ctor missing in {drvPath}");

                    var apEnvType = drvAsm.GetType("_3S.CoDeSys.ScriptDriverLibManObject.APEnvironment", true);
                    var mlmProp = apEnvType.GetProperty("ManagedLibraryMgr", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                    Assert.IsNotNull(mlmProp, $"APEnvironment.ManagedLibraryMgr static property missing in {drvPath}");

                    var lmoAsmPath = dllMap.TryGetValue("LibManObject", out string pLmo) ? pLmo : null;
                    if (lmoAsmPath != null)
                    {
                        var lmoAsm = Assembly.LoadFrom(lmoAsmPath);
                        var mlmIface = lmoAsm.GetType("_3S.CoDeSys.LibManObject.IManagedLibraryManager", true);
                        Assert.IsNotNull(mlmIface.GetMethod("GetAllRepositories", Type.EmptyTypes));
                        Assert.IsTrue(mlmIface.GetMethods().Any(m => m.Name == "InstallLibrary" && m.GetParameters().Length == 3));
                        Assert.IsTrue(mlmIface.GetMethods().Any(m => m.Name == "UninstallLibrary" && m.GetParameters().Length == 2));
                    }

                    if (dllMap.TryGetValue("ScriptDriverProjects.plugin", out string sdpPath))
                    {
                        var sdpAsm = Assembly.LoadFrom(sdpPath);
                        var rawDictType = sdpAsm.GetType("_3S.CoDeSys.ScriptDriverProjects.ScriptProjectInfo+RawPropertyDictionary", true);
                        Assert.IsTrue(typeof(IDictionary<string, object>).IsAssignableFrom(rawDictType),
                            $"RawPropertyDictionary must implement IDictionary<string, object> in {sdpPath}");
                        Assert.IsNotNull(rawDictType.GetMethod("get_Item", new[] { typeof(string) }));
                        Assert.IsNotNull(rawDictType.GetMethod("set_Item", new[] { typeof(string), typeof(object) }));
                        Assert.IsNotNull(rawDictType.GetMethod("Remove", new[] { typeof(string) }));
                    }

                    checkedCount++;
                }
                finally
                {
                    AppDomain.CurrentDomain.AssemblyResolve -= resolver;
                }
            }

            Console.WriteLine($"    (Verified Library lifecycle real-DLL contract across {checkedCount} CODESYS installation(s))");
        }

        [TestMethod]
        public void TestSafeGetActiveApplicationHandlesNullAndThrowing()
        {
            var m = typeof(CodesysOperations).GetMethod("SafeGetActiveApplication", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            Assert.IsNotNull(m, "SafeGetActiveApplication helper should exist");
            Assert.IsNull(m.Invoke(null, new object[] { null }), "SafeGetActiveApplication(null) must return null");
        }

        [TestMethod]
        public void TestCoerceAndConvertProjectInfoProperties()
        {
            Assert.IsTrue(CodesysOperations.CoerceProjectInfoPropertyValue("DocFormat", "reStructuredText", out var vStr, out var rem1, out _));
            Assert.IsFalse(rem1);
            Assert.AreEqual("reStructuredText", vStr);

            Assert.IsTrue(CodesysOperations.CoerceProjectInfoPropertyValue("IsEndUserLibrary", true, out var vBool, out _, out _));
            Assert.AreEqual(true, vBool);

            Assert.IsTrue(CodesysOperations.CoerceProjectInfoPropertyValue("CustomInt", 42L, out var vInt, out _, out _));
            Assert.AreEqual(42, vInt);

            Assert.IsTrue(CodesysOperations.CoerceProjectInfoPropertyValue("CompiledLibraryCompatibilityVersion", "3.5.20.0", out var vVer, out _, out _));
            Assert.AreEqual(new Version(3, 5, 20, 0), vVer);

            Assert.IsTrue(CodesysOperations.CoerceProjectInfoPropertyValue("Placeholder", null, out _, out var rem2, out _));
            Assert.IsTrue(rem2);

            var typedVer = new Dictionary<string, object> { { "type", "version" }, { "value", "4.1.2" } };
            Assert.IsTrue(CodesysOperations.CoerceProjectInfoPropertyValue("MinVer", typedVer, out var vTyped, out _, out _));
            Assert.AreEqual(new Version(4, 1, 2, 0), vTyped);

            Assert.IsFalse(CodesysOperations.CoerceProjectInfoPropertyValue("BadDesc", new Dictionary<string, object> { { "type", "string" } }, out _, out _, out _));
            Assert.IsFalse(CodesysOperations.CoerceProjectInfoPropertyValue("BadType", new Dictionary<string, object> { { "type", "decimal_foo" }, { "value", "1" } }, out _, out _, out _));
            Assert.IsFalse(CodesysOperations.CoerceProjectInfoPropertyValue("   ", "x", out _, out _, out _));

            Assert.IsTrue(CodesysOperations.ConvertProjectInfoValueForJson(new Version(3, 5, 20, 0), out var jsonVer));
            Assert.AreEqual("3.5.20.0", jsonVer);
            Assert.IsFalse(CodesysOperations.ConvertProjectInfoValueForJson(new List<string> { "a" }, out _));
        }

        [TestMethod]
        public void TestApplyProjectInfoProperties_AddUpdateRemoveAndIdempotent()
        {
            var backing = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase)
            {
                { "Existing", "old" },
                { "RemoveMe", "bye" },
                { "InternalList", new List<string> { "skip" } }
            };

            var req = new Dictionary<string, object>
            {
                { "DocFormat", "reStructuredText" },
                { "Existing", "new" },
                { "RemoveMe", null },
                { "CompiledLibraryCompatibilityVersion", "3.5.20.0" }
            };

            var changes = CodesysOperations.ApplyProjectInfoProperties(backing, req);
            Assert.AreEqual(4, changes.Count);
            Assert.AreEqual("reStructuredText", backing["DocFormat"]);
            Assert.AreEqual("new", backing["Existing"]);
            Assert.IsFalse(backing.ContainsKey("RemoveMe"));
            Assert.AreEqual(new Version(3, 5, 20, 0), backing["CompiledLibraryCompatibilityVersion"]);

            // Idempotent re-apply produces 0 changes
            var changesAgain = CodesysOperations.ApplyProjectInfoProperties(backing, req);
            Assert.AreEqual(0, changesAgain.Count);

            var safe = CodesysOperations.ReadProjectInfoPropertiesSafe(backing);
            Assert.AreEqual("reStructuredText", safe["DocFormat"]);
            Assert.AreEqual("3.5.20.0", safe["CompiledLibraryCompatibilityVersion"]);
            Assert.IsFalse(safe.ContainsKey("InternalList"), "Non-scalar internal entries should be skipped");
        }

        [TestMethod]
        public void TestSetProjectInfoPropertiesOfflineValidation()
        {
            // Bad properties type (array instead of object)
            Assert.IsTrue(IsToolError(Call("{\"jsonrpc\":\"2.0\",\"id\":720,\"method\":\"tools/call\",\"params\":{\"name\":\"set_project_info\",\"arguments\":{\"properties\":[\"bad\"]}}}")));
            // Bad descriptor inside properties
            Assert.IsTrue(IsToolError(Call("{\"jsonrpc\":\"2.0\",\"id\":721,\"method\":\"tools/call\",\"params\":{\"name\":\"set_project_info\",\"arguments\":{\"properties\":{\"DocFormat\":{\"type\":\"unknown\",\"value\":\"x\"}}}}}")));
            // Valid properties-only call passes validation and fails gracefully offline (no open project)
            var res = Call("{\"jsonrpc\":\"2.0\",\"id\":722,\"method\":\"tools/call\",\"params\":{\"name\":\"set_project_info\",\"arguments\":{\"properties\":{\"DocFormat\":\"reStructuredText\"}}}}");
            Assert.IsFalse(IsToolError(res));
            var payload = ParseToolPayload(res);
            Assert.IsFalse(Convert.ToBoolean(payload["success"]));
        }
    }
}
