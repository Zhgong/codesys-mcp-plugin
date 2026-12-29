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
    public class OnlineTests
    {
        private readonly McpServer _server = new McpServer();
        private readonly JavaScriptSerializer _json = new JavaScriptSerializer();

        private Dictionary<string, object> Call(string requestJson)
        {
            object res = _server.ProcessJsonRpc(requestJson);
            if (res == null) return null;
            string serialized = _json.Serialize(res);
            return _json.Deserialize<Dictionary<string, object>>(serialized);
        }

        [TestMethod]
        public void TestGetOnlineStatusWhenOffline()
        {
            CodesysOnlineHelper.ClearSession();
            var res = Call("{\"jsonrpc\": \"2.0\", \"id\": 1, \"method\": \"tools/call\", \"params\": {\"name\": \"get_online_status\", \"arguments\": {}}}");
            Assert.IsNotNull(res);

            var result = res["result"] as Dictionary<string, object>;
            Assert.IsNotNull(result);
            Assert.IsFalse(Convert.ToBoolean(result["isError"]));

            var content = result["content"] as ArrayList;
            var firstItem = content[0] as Dictionary<string, object>;
            var status = _json.Deserialize<Dictionary<string, object>>(firstItem["text"]?.ToString());

            Assert.IsFalse(Convert.ToBoolean(status["isLoggedIn"]));
            Assert.AreEqual("Offline", status["applicationState"]?.ToString());
        }

        [TestMethod]
        public void TestPlcControlWithoutActionFails()
        {
            var res = Call("{\"jsonrpc\": \"2.0\", \"id\": 2, \"method\": \"tools/call\", \"params\": {\"name\": \"plc_control\", \"arguments\": {}}}");
            Assert.IsNotNull(res);

            var result = res["result"] as Dictionary<string, object>;
            Assert.IsNotNull(result);
            Assert.IsTrue(Convert.ToBoolean(result["isError"]));
        }

        [TestMethod]
        public void TestWriteVariableWithoutNameFails()
        {
            var res = Call("{\"jsonrpc\": \"2.0\", \"id\": 3, \"method\": \"tools/call\", \"params\": {\"name\": \"write_variable\", \"arguments\": {\"value\": \"123\"}}}");
            Assert.IsNotNull(res);

            var result = res["result"] as Dictionary<string, object>;
            Assert.IsNotNull(result);
            Assert.IsTrue(Convert.ToBoolean(result["isError"]));
        }

        [TestMethod]
        public void TestReadVariablesEmptyReturnsZero()
        {
            var res = Call("{\"jsonrpc\": \"2.0\", \"id\": 4, \"method\": \"tools/call\", \"params\": {\"name\": \"read_variables\", \"arguments\": {\"expressions\": []}}}");
            Assert.IsNotNull(res);

            var result = res["result"] as Dictionary<string, object>;
            Assert.IsNotNull(result);
            Assert.IsFalse(Convert.ToBoolean(result["isError"]));

            var content = result["content"] as ArrayList;
            var firstItem = content[0] as Dictionary<string, object>;
            var readRes = _json.Deserialize<Dictionary<string, object>>(firstItem["text"]?.ToString());
            Assert.IsTrue(Convert.ToBoolean(readRes["success"]));
        }

        [TestMethod]
        public void TestPlcLogoutWhenAlreadyOfflineSucceeds()
        {
            var res = Call("{\"jsonrpc\": \"2.0\", \"id\": 5, \"method\": \"tools/call\", \"params\": {\"name\": \"plc_logout\", \"arguments\": {}}}");
            Assert.IsNotNull(res);

            var result = res["result"] as Dictionary<string, object>;
            Assert.IsNotNull(result);
            Assert.IsFalse(Convert.ToBoolean(result["isError"]));
        }

        [TestMethod]
        public void TestPlcLoginWithParametersAndCredentialsWhenOfflineFailsGracefully()
        {
            var res = Call("{\"jsonrpc\": \"2.0\", \"id\": 6, \"method\": \"tools/call\", \"params\": {\"name\": \"plc_login\", \"arguments\": {\"mode\": \"try_online_change\", \"delete_foreign_apps\": true, \"username\": \"admin\", \"password\": \"<PASSWORD>\"}}}");
            Assert.IsNotNull(res);

            var result = res["result"] as Dictionary<string, object>;
            Assert.IsNotNull(result);
            Assert.IsTrue(Convert.ToBoolean(result["isError"]), "isError should be true when calling plc_login without active project");
            var content = result["content"] as ArrayList;
            var firstItem = content[0] as Dictionary<string, object>;
            Assert.IsTrue(firstItem["text"]?.ToString().Length > 0);
        }

        [TestMethod]
        public void TestEnsureExecutionStackWhenOnlineIsNull()
        {
            string msg = CodesysOnlineHelper.EnsureExecutionStack();
            Assert.IsNotNull(msg);
            Assert.IsTrue(msg.Contains("null") || msg.Contains("Count"));
        }

        [TestMethod]
        public void TestNormalizeIecValueHandlesVariousPrefixes()
        {
            Assert.AreEqual("5250", CodesysOnlineHelper.NormalizeIecValue("REAL#5250"));
            Assert.AreEqual("123.456", CodesysOnlineHelper.NormalizeIecValue("LREAL#123.456"));
            Assert.AreEqual("42", CodesysOnlineHelper.NormalizeIecValue("INT#42"));
            Assert.AreEqual("TRUE", CodesysOnlineHelper.NormalizeIecValue("BOOL#TRUE"));
            Assert.AreEqual("-999", CodesysOnlineHelper.NormalizeIecValue("DINT#-999"));
            Assert.AreEqual("100", CodesysOnlineHelper.NormalizeIecValue("100"));
            Assert.AreEqual("", CodesysOnlineHelper.NormalizeIecValue(""));
            Assert.AreEqual("", CodesysOnlineHelper.NormalizeIecValue(null));
        }

        [TestMethod]
        public void TestValuesMatchSupportsTypeEquivalenceAndTolerance()
        {
            // Numeric and IEC type prefix matching
            Assert.IsTrue(CodesysOnlineHelper.ValuesMatch("REAL#5250", "5250.0"));
            Assert.IsTrue(CodesysOnlineHelper.ValuesMatch("5250", "REAL#5250.0"));
            Assert.IsTrue(CodesysOnlineHelper.ValuesMatch("INT#10", "10"));
            Assert.IsTrue(CodesysOnlineHelper.ValuesMatch("12.345", "12.3454")); // delta < 0.001
            Assert.IsFalse(CodesysOnlineHelper.ValuesMatch("12.345", "12.355"));

            // Boolean matching
            Assert.IsTrue(CodesysOnlineHelper.ValuesMatch("BOOL#TRUE", "true"));
            Assert.IsTrue(CodesysOnlineHelper.ValuesMatch("BOOL#FALSE", "False"));
            Assert.IsFalse(CodesysOnlineHelper.ValuesMatch("BOOL#TRUE", "false"));

            // String matching
            Assert.IsTrue(CodesysOnlineHelper.ValuesMatch("'hello'", "'hello'"));
            Assert.IsFalse(CodesysOnlineHelper.ValuesMatch("'hello'", "'world'"));
        }

        [TestMethod]
        public void TestAddTraceVariableWhenNoProjectOpenFailsGracefully()
        {
            var res = Call("{\"jsonrpc\": \"2.0\", \"id\": 7, \"method\": \"tools/call\", \"params\": {\"name\": \"add_trace_variable\", \"arguments\": {\"variable_name\": \"MOTION_PRG.rDispPos\"}}}");
            Assert.IsNotNull(res);

            var result = res["result"] as Dictionary<string, object>;
            Assert.IsNotNull(result);
            Assert.IsTrue(Convert.ToBoolean(result["isError"]));
            var content = result["content"] as ArrayList;
            var firstItem = content[0] as Dictionary<string, object>;
            Assert.IsTrue(firstItem["text"]?.ToString().Length > 0);
        }

        [TestMethod]
        public void TestGetTraceInfoWhenNoProjectOpenFailsGracefully()
        {
            var res = Call("{\"jsonrpc\": \"2.0\", \"id\": 8, \"method\": \"tools/call\", \"params\": {\"name\": \"get_trace_info\", \"arguments\": {}}}");
            Assert.IsNotNull(res);

            var result = res["result"] as Dictionary<string, object>;
            Assert.IsNotNull(result);
            Assert.IsTrue(Convert.ToBoolean(result["isError"]));
            var content = result["content"] as ArrayList;
            var firstItem = content[0] as Dictionary<string, object>;
            Assert.IsTrue(firstItem["text"]?.ToString().Length > 0);
        }

        [TestMethod]
        public void TestCodesysScriptDriverOnlineContractIfInstalled()
        {
            string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            if (string.IsNullOrEmpty(programFiles) || !Directory.Exists(programFiles)) return;

            string codesysRoot = Directory.GetDirectories(programFiles, "CODESYS*")
                .Select(d => Path.Combine(d, "CODESYS"))
                .FirstOrDefault(Directory.Exists);
            if (codesysRoot == null) return;

            string onlinePlugin = Directory.GetFiles(codesysRoot, "ScriptDriverOnline.plugin.dll", SearchOption.AllDirectories)
                .FirstOrDefault();
            if (onlinePlugin == null) return;

            string commonDir = Path.Combine(codesysRoot, "Common");
            string pluginsDir = Path.Combine(codesysRoot, "PlugIns");
            string additionalDir = Path.Combine(codesysRoot, "AdditionalFolders");
            string lacDir = Path.Combine(codesysRoot, "LacBinaries");
            var resolvedCache = new Dictionary<string, Assembly>(StringComparer.OrdinalIgnoreCase);
            var resolving = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            ResolveEventHandler resolver = (sender, args) =>
            {
                try
                {
                    if (resolvedCache.TryGetValue(args.Name, out var cached)) return cached;
                    var reqName = new AssemblyName(args.Name);
                    if (reqName.Name.EndsWith(".resources", StringComparison.OrdinalIgnoreCase)) return null;
                    if (resolving.Contains(reqName.Name)) return null;
                    resolving.Add(reqName.Name);
                    try
                    {
                        string fileName = reqName.Name + ".dll";
                        var candidates = new List<string>();
                        string inCommon = Path.Combine(commonDir, fileName);
                        if (File.Exists(inCommon)) candidates.Add(inCommon);
                        if (Directory.Exists(lacDir)) candidates.AddRange(Directory.GetFiles(lacDir, fileName, SearchOption.AllDirectories));
                        if (Directory.Exists(pluginsDir)) candidates.AddRange(Directory.GetFiles(pluginsDir, fileName, SearchOption.AllDirectories));
                        if (Directory.Exists(additionalDir)) candidates.AddRange(Directory.GetFiles(additionalDir, fileName, SearchOption.AllDirectories));

                        string best = null;
                        if (reqName.Version != null)
                        {
                            best = candidates.FirstOrDefault(path =>
                            {
                                try { return AssemblyName.GetAssemblyName(path).Version == reqName.Version; }
                                catch { return false; }
                            });
                        }
                        best = best ?? candidates.FirstOrDefault();
                        if (best != null)
                        {
                            Assembly loaded = Assembly.LoadFrom(best);
                            resolvedCache[args.Name] = loaded;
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
                var asm = Assembly.LoadFrom(onlinePlugin);
                Type onlineAppType = asm.GetType("_3S.CoDeSys.ScriptDriverOnline.OnlineApplication", false);
                Assert.IsNotNull(onlineAppType, "OnlineApplication must exist in ScriptDriverOnline.plugin.dll");
                Assert.IsNotNull(onlineAppType.GetMethod("read_value", new[] { typeof(string) }));
                Assert.IsNotNull(onlineAppType.GetMethod("read_values", new[] { typeof(string[]) }), "OnlineApplication.read_values(string[]) must exist");
                Assert.IsNotNull(onlineAppType.GetMethod("set_prepared_value", new[] { typeof(string), typeof(string) }));
                Assert.IsNotNull(onlineAppType.GetMethod("write_prepared_values"));
                Assert.IsNotNull(onlineAppType.GetMethod("force_prepared_values"));
                Assert.IsNotNull(onlineAppType.GetMethod("login"));
                Assert.IsNotNull(onlineAppType.GetMethod("logout"));
                Assert.IsNotNull(
                    onlineAppType.GetField("_onlineVarRefs", BindingFlags.Instance | BindingFlags.NonPublic),
                    "OnlineApplication._onlineVarRefs must exist for stale handle eviction");

                Type scriptOnlineType = asm.GetType("_3S.CoDeSys.ScriptDriverOnline.ScriptOnline", false);
                Assert.IsNotNull(scriptOnlineType, "ScriptOnline must exist in ScriptDriverOnline.plugin.dll");
                Assert.IsNotNull(scriptOnlineType.GetMethod("create_online_device"), "ScriptOnline.create_online_device must exist");

                Type scriptOnlineDevType = asm.GetType("_3S.CoDeSys.ScriptDriverOnline.ScriptOnlineDevice", false);
                Assert.IsNotNull(scriptOnlineDevType, "ScriptOnlineDevice must exist in ScriptDriverOnline.plugin.dll");
                Assert.IsNotNull(
                    scriptOnlineDevType.GetField("OnlineDevice", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public),
                    "ScriptOnlineDevice.OnlineDevice field must exist");
            }
            finally
            {
                AppDomain.CurrentDomain.AssemblyResolve -= resolver;
            }
        }

        private class FakeVarRef
        {
            public int ReleaseCalls;
            public void Release() { ReleaseCalls++; }
        }

        private class FakeOnlineAppWithStaleRefs
        {
            private readonly Dictionary<string, object> _onlineVarRefs = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);

            public bool is_logged_in => true;
            public string application_state => "run";
            public string operation_state => "1";

            public void SeedVarRef(string expr, FakeVarRef r) => _onlineVarRefs[expr] = r;
            public bool ContainsVarRef(string expr) => _onlineVarRefs.ContainsKey(expr);

            public IList<string> read_values(string[] expressions)
            {
                var list = new List<string>(expressions.Length);
                foreach (var e in expressions)
                {
                    list.Add(_onlineVarRefs.ContainsKey(e)
                        ? "<Error: 内部错误:无效的变量引用>"
                        : "REAL#4500");
                }
                return list;
            }

            public string read_value(string expr)
            {
                return _onlineVarRefs.ContainsKey(expr)
                    ? "<Error: 内部错误:无效的变量引用>"
                    : "REAL#4500";
            }

            public void set_prepared_value(string expr, string val) { }
            public void write_prepared_values() { }
        }

        [TestMethod]
        public void TestStaleOnlineVarRefsAutoEvictedAndRetriedOnReadAndWrite()
        {
            var fakeApp = new FakeOnlineAppWithStaleRefs();
            var r1 = new FakeVarRef();
            var r2 = new FakeVarRef();
            var r3 = new FakeVarRef();

            CodesysOnlineHelper.SetCachedOnlineAppForTesting(fakeApp);
            try
            {
                fakeApp.SeedVarRef("MOTION_PRG.rDispPos", r1);
                fakeApp.SeedVarRef("MOTION_PRG.rDispForce", r2);

                var readRes = CodesysOnlineHelper.ReadVariables(new List<string> { "MOTION_PRG.rDispPos", "MOTION_PRG.rDispForce" });
                Assert.IsTrue(readRes.success);
                Assert.AreEqual("REAL#4500", readRes.values["MOTION_PRG.rDispPos"]);
                Assert.AreEqual("REAL#4500", readRes.values["MOTION_PRG.rDispForce"]);
                Assert.AreEqual(1, r1.ReleaseCalls, "Stale handle r1 must be released");
                Assert.AreEqual(1, r2.ReleaseCalls, "Stale handle r2 must be released");
                Assert.IsFalse(fakeApp.ContainsVarRef("MOTION_PRG.rDispPos"));
                Assert.IsFalse(fakeApp.ContainsVarRef("MOTION_PRG.rDispForce"));

                fakeApp.SeedVarRef("MOTION_PRG.PressRecipe.rTargetForce", r3);
                var batchRes = CodesysOnlineHelper.BatchWriteVariables(
                    new Dictionary<string, string> { { "MOTION_PRG.PressRecipe.rTargetForce", "4500.0" } },
                    verify: true);
                Assert.IsTrue(batchRes.allVerified, "Batch write verification should retry after evicting stale var ref");
                Assert.AreEqual(1, r3.ReleaseCalls, "Stale handle r3 must be released on batch verify");
                Assert.IsFalse(fakeApp.ContainsVarRef("MOTION_PRG.PressRecipe.rTargetForce"));
            }
            finally
            {
                CodesysOnlineHelper.SetCachedOnlineAppForTesting(null);
            }
        }

        private class FakeBootOnlineAppDisconnected
        {
            public bool is_logged_in => false;
            public string application_state => "stop";
        }

        private class FakeBootOnlineAppNoProgram
        {
            public bool is_logged_in => true;
            public string application_state => "none";
        }

        private class FakeBootOnlineAppScript
        {
            public bool is_logged_in => true;
            public string application_state => "run";
            public int BootCalls;
            public void create_boot_application() { BootCalls++; }
        }

        private class FakeNativeBootApp
        {
            public int NativeBootCalls;
            public void CreateBootProject() { NativeBootCalls++; }
        }

        private class FakeBootOnlineAppNativeFallback
        {
            public bool is_logged_in => true;
            public string application_state => "run";
            public readonly FakeNativeBootApp Native = new FakeNativeBootApp();
            private FakeNativeBootApp get_Application() => Native;
        }

        private class FakeBootOnlineAppThrowing
        {
            public bool is_logged_in => true;
            public string application_state => "run";
            public void create_boot_application() { throw new InvalidOperationException("Device busy"); }
        }

        private class FakeNamedByGetName
        {
            private readonly string _n;
            public FakeNamedByGetName(string n) { _n = n; }
            public string get_name() => _n;
        }

        private class FakeExtendedWrapper
        {
            public FakeNamedByGetName BaseObject { get; set; }
        }

        private class FakeNamedByProp
        {
            public string Name { get; set; }
        }

        [TestMethod]
        public void TestTryExtractScriptObjectName()
        {
            Assert.IsNull(CodesysOnlineHelper.TryExtractScriptObjectName(null));
            Assert.AreEqual("AppGetName", CodesysOnlineHelper.TryExtractScriptObjectName(new FakeNamedByGetName("AppGetName")));
            Assert.AreEqual("AppWrapped", CodesysOnlineHelper.TryExtractScriptObjectName(new FakeExtendedWrapper { BaseObject = new FakeNamedByGetName("AppWrapped") }));
            Assert.AreEqual("AppProp", CodesysOnlineHelper.TryExtractScriptObjectName(new FakeNamedByProp { Name = "AppProp" }));
        }

        [TestMethod]
        public void TestNormalizeBootApplicationMode()
        {
            Assert.AreEqual("online", CodesysOnlineHelper.NormalizeBootApplicationMode(null, null));
            Assert.AreEqual("online", CodesysOnlineHelper.NormalizeBootApplicationMode("", "   "));
            Assert.AreEqual("offline", CodesysOnlineHelper.NormalizeBootApplicationMode("", @"C:\tmp\app.app"));
            Assert.AreEqual("offline", CodesysOnlineHelper.NormalizeBootApplicationMode("offline", null));
            Assert.AreEqual("online", CodesysOnlineHelper.NormalizeBootApplicationMode("ONLINE", null));

            bool threwInvalid = false;
            try { CodesysOnlineHelper.NormalizeBootApplicationMode("invalid", null); }
            catch (ArgumentException) { threwInvalid = true; }
            Assert.IsTrue(threwInvalid, "Invalid mode must throw ArgumentException.");

            bool threwConflict = false;
            try { CodesysOnlineHelper.NormalizeBootApplicationMode("online", @"C:\tmp\app.app"); }
            catch (ArgumentException) { threwConflict = true; }
            Assert.IsTrue(threwConflict, "mode='online' with output_path must throw ArgumentException.");
        }

        [TestMethod]
        public void TestInvokeOnlineCreateBootApplication_DisconnectedAndPaths()
        {
            // null onlineApp
            var nullRes = CodesysOnlineHelper.InvokeOnlineCreateBootApplication(null, "Application");
            Assert.IsFalse(nullRes.success);
            Assert.IsFalse(nullRes.isLoggedIn);
            Assert.AreEqual("Offline", nullRes.applicationState);
            Assert.IsTrue(nullRes.hints.Count > 0);
            Assert.IsTrue(nullRes.hints.Any(h => h.Contains("plc_login")));

            // disconnected fake app
            var discRes = CodesysOnlineHelper.InvokeOnlineCreateBootApplication(new FakeBootOnlineAppDisconnected(), "Application");
            Assert.IsFalse(discRes.success);
            Assert.IsFalse(discRes.isLoggedIn);
            Assert.IsTrue(discRes.hints.Any(h => h.Contains("plc_login")));
            Assert.IsTrue(discRes.hints.Any(h => h.Contains("offline")));

            // logged in but no program downloaded
            var noProgRes = CodesysOnlineHelper.InvokeOnlineCreateBootApplication(new FakeBootOnlineAppNoProgram(), "Application");
            Assert.IsFalse(noProgRes.success);
            Assert.IsTrue(noProgRes.hints.Any(h => h.Contains("download")));

            // primary script method succeeds
            var scriptApp = new FakeBootOnlineAppScript();
            int guardCalls = 0;
            var scriptRes = CodesysOnlineHelper.InvokeOnlineCreateBootApplication(
                scriptApp,
                "Application",
                action => { guardCalls++; action(); });
            Assert.IsTrue(scriptRes.success, scriptRes.message);
            Assert.AreEqual("IScriptOnlineApplication.create_boot_application", scriptRes.invocationPath);
            Assert.AreEqual(1, scriptApp.BootCalls);
            Assert.AreEqual(1, guardCalls);

            // fallback to non-public get_Application().CreateBootProject()
            var nativeApp = new FakeBootOnlineAppNativeFallback();
            var nativeRes = CodesysOnlineHelper.InvokeOnlineCreateBootApplication(nativeApp, "Application");
            Assert.IsTrue(nativeRes.success, nativeRes.message);
            Assert.AreEqual("IOnlineApplication3.CreateBootProject", nativeRes.invocationPath);
            Assert.AreEqual(1, nativeApp.Native.NativeBootCalls);

            // script method throws with no fallback
            var throwRes = CodesysOnlineHelper.InvokeOnlineCreateBootApplication(new FakeBootOnlineAppThrowing(), "Application");
            Assert.IsFalse(throwRes.success);
            Assert.Contains("Device busy", throwRes.message);
            Assert.IsTrue(throwRes.hints.Count > 0);
        }

        [TestMethod]
        public void TestCreateBootApplicationToolValidationOfflineAndReadOnly()
        {
            CodesysOnlineHelper.ClearSession();

            // Offline call returns structured JSON with hints (isError=false, success=false)
            var offlineRaw = Call("{\"jsonrpc\":\"2.0\",\"id\":471,\"method\":\"tools/call\",\"params\":{\"name\":\"create_boot_application\",\"arguments\":{}}}");
            var offlineResult = offlineRaw["result"] as Dictionary<string, object>;
            Assert.IsFalse(Convert.ToBoolean(offlineResult["isError"]));
            var offlineContent = (offlineResult["content"] as ArrayList)[0] as Dictionary<string, object>;
            var offlinePayload = _json.Deserialize<Dictionary<string, object>>(offlineContent["text"].ToString());
            Assert.IsFalse(Convert.ToBoolean(offlinePayload["success"]));
            Assert.AreEqual("online", offlinePayload["mode"]?.ToString());
            var hints = offlinePayload["hints"] as ArrayList;
            Assert.IsNotNull(hints);
            Assert.IsTrue(hints.Count > 0);

            // Invalid mode returns isError=true
            var badMode = Call("{\"jsonrpc\":\"2.0\",\"id\":472,\"method\":\"tools/call\",\"params\":{\"name\":\"create_boot_application\",\"arguments\":{\"mode\":\"bogus\"}}}");
            Assert.IsTrue(Convert.ToBoolean((badMode["result"] as Dictionary<string, object>)["isError"]));

            // Conflicting mode='online' + output_path returns isError=true
            var conflict = Call("{\"jsonrpc\":\"2.0\",\"id\":473,\"method\":\"tools/call\",\"params\":{\"name\":\"create_boot_application\",\"arguments\":{\"mode\":\"online\",\"output_path\":\"C:\\\\temp\\\\a.app\"}}}");
            Assert.IsTrue(Convert.ToBoolean((conflict["result"] as Dictionary<string, object>)["isError"]));

            // Tool alias hint check
            string aliasHint = McpFeedbackHelper.SuggestClosestTool("create_boot_project", McpServer.GetRegisteredToolNames());
            Assert.Contains("create_boot_application", aliasHint);

            // Read-only mode blocks create_boot_application
            string prevRo = Environment.GetEnvironmentVariable("CODESYS_MCP_READONLY");
            try
            {
                Environment.SetEnvironmentVariable("CODESYS_MCP_READONLY", "1");
                string blockReason;
                List<string> blockHints;
                bool allowed = McpServer.IsToolAllowedInReadOnlyMode("create_boot_application", new Dictionary<string, object>(), out blockReason, out blockHints);
                Assert.IsFalse(allowed, "create_boot_application must be blocked in read-only mode.");
                Assert.IsFalse(string.IsNullOrEmpty(blockReason));
            }
            finally
            {
                Environment.SetEnvironmentVariable("CODESYS_MCP_READONLY", prevRo);
            }
        }

        [TestMethod]
        [STAThread]
        public void TestBootApplicationRealDllContractIfInstalled()
        {
            string[] candidateRoots =
            {
                @"C:\Program Files (x86)\CODESYS 3.5.20.50\CODESYS",
                @"C:\Program Files\CODESYS 3.5.22.20\CODESYS"
            };

            string[] skipLocaleTokens =
            {
                "\\de\\", "\\en\\", "\\es\\", "\\fr\\", "\\it\\", "\\ja\\", "\\pt-BR\\", "\\ru\\", "\\tr\\", "\\zh-CHS\\"
            };

            int checkedCount = 0;
            foreach (var root in candidateRoots)
            {
                if (!Directory.Exists(root)) continue;

                string se3Path = Path.Combine(root, "Common", "ScriptEngine3.dll");
                string onlPath = Path.Combine(root, "Common", "Online.dll");
                string sdoPath = Directory.GetFiles(root, "ScriptDriverOnline.plugin.dll", SearchOption.AllDirectories).FirstOrDefault();
                string omPath = Directory.GetFiles(root, "OnlineManager.plugin.dll", SearchOption.AllDirectories).FirstOrDefault();
                if (!File.Exists(se3Path) || !File.Exists(onlPath) || sdoPath == null || omPath == null) continue;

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
                    var se3Asm = Assembly.LoadFrom(se3Path);
                    var scriptOnlineIface = se3Asm.GetType("_3S.CoDeSys.ScriptEngine.BasicFunctionality.IScriptOnlineApplication", true);
                    Assert.IsNotNull(scriptOnlineIface.GetMethod("create_boot_application", Type.EmptyTypes), $"IScriptOnlineApplication.create_boot_application() missing in {root}");
                    Assert.IsNotNull(scriptOnlineIface.GetMethod("get_is_logged_in", Type.EmptyTypes), $"IScriptOnlineApplication.get_is_logged_in() missing in {root}");
                    Assert.IsNotNull(scriptOnlineIface.GetMethod("get_application_state", Type.EmptyTypes), $"IScriptOnlineApplication.get_application_state() missing in {root}");

                    var scriptAppIface = se3Asm.GetType("_3S.CoDeSys.ScriptEngine.BasicFunctionality.IScriptApplication", true);
                    Assert.IsNotNull(scriptAppIface.GetMethod("create_boot_application", new[] { typeof(string) }), $"IScriptApplication.create_boot_application(string) missing in {root}");

                    var scriptApp2Iface = se3Asm.GetType("_3S.CoDeSys.ScriptEngine.BasicFunctionality.IScriptApplication2", true);
                    Assert.IsNotNull(scriptApp2Iface.GetMethod("create_boot_application", new[] { typeof(string), typeof(bool), typeof(bool) }), $"IScriptApplication2.create_boot_application(string,bool,bool) missing in {root}");

                    var sdoAsm = Assembly.LoadFrom(sdoPath);
                    var sdoAppType = sdoAsm.GetType("_3S.CoDeSys.ScriptDriverOnline.OnlineApplication", true);
                    Assert.IsTrue(
                        sdoAppType.GetInterfaces().Any(i => i.Name == "IScriptOnlineApplication"),
                        $"ScriptDriverOnline.OnlineApplication must implement IScriptOnlineApplication in {root}");
                    Assert.IsNotNull(sdoAppType.GetMethod("create_boot_application", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null), $"ScriptDriverOnline.OnlineApplication.create_boot_application() missing in {root}");
                    Assert.IsNotNull(sdoAppType.GetMethod("get_is_logged_in", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null), $"ScriptDriverOnline.OnlineApplication.get_is_logged_in() missing in {root}");
                    Assert.IsNotNull(sdoAppType.GetMethod("get_application_state", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null), $"ScriptDriverOnline.OnlineApplication.get_application_state() missing in {root}");
                    Assert.IsNotNull(sdoAppType.GetMethod("get_Application", BindingFlags.NonPublic | BindingFlags.Instance, null, Type.EmptyTypes, null), $"ScriptDriverOnline.OnlineApplication.get_Application() missing in {root}");

                    var onlAsm = Assembly.LoadFrom(onlPath);
                    var onlApp3Iface = onlAsm.GetType("_3S.CoDeSys.Core.Online.IOnlineApplication3", true);
                    Assert.IsNotNull(onlApp3Iface.GetMethod("CreateBootProject", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null), $"IOnlineApplication3.CreateBootProject() missing in {root}");

                    var omAsm = Assembly.LoadFrom(omPath);
                    var omAppType = omAsm.GetType("_3S.CoDeSys.OnlineManager.OnlineApplication", true);
                    Assert.IsNotNull(omAppType.GetMethod("CreateBootProject", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null), $"OnlineManager.OnlineApplication.CreateBootProject() missing in {root}");
                    Assert.IsNotNull(omAppType.GetMethod("get_IsLoggedIn", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null), $"OnlineManager.OnlineApplication.get_IsLoggedIn() missing in {root}");
                    Assert.IsNotNull(omAppType.GetMethod("get_ApplicationState", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null), $"OnlineManager.OnlineApplication.get_ApplicationState() missing in {root}");

                    checkedCount++;
                }
                finally
                {
                    AppDomain.CurrentDomain.AssemblyResolve -= resolver;
                }
            }

            Console.WriteLine($"    (Verified BootApplication real-DLL contract across {checkedCount} CODESYS installation(s))");
        }

        [TestMethod]
        public void TestIsAuthenticationFailureMessageAndFallbackDecision()
        {
            // English
            Assert.IsTrue(CodesysOnlineHelper.IsAuthenticationFailureMessage("Invalid user authentication on the target"));
            Assert.IsTrue(CodesysOnlineHelper.IsAuthenticationFailureMessage("Invalid password for the specified user"));
            Assert.IsTrue(CodesysOnlineHelper.IsAuthenticationFailureMessage("Password expired"));
            Assert.IsTrue(CodesysOnlineHelper.IsAuthenticationFailureMessage("A user management is enforced for the device"));
            // Chinese
            Assert.IsTrue(CodesysOnlineHelper.IsAuthenticationFailureMessage("目标设备无效用户验证"));
            Assert.IsTrue(CodesysOnlineHelper.IsAuthenticationFailureMessage("指定用户的密码无效"));
            Assert.IsTrue(CodesysOnlineHelper.IsAuthenticationFailureMessage("密码失效"));
            Assert.IsTrue(CodesysOnlineHelper.IsAuthenticationFailureMessage("对设备执行强制用户管理"));
            // German
            Assert.IsTrue(CodesysOnlineHelper.IsAuthenticationFailureMessage("Ungültige Benutzerauthentifizierung auf dem Gerät"));
            Assert.IsTrue(CodesysOnlineHelper.IsAuthenticationFailureMessage("Ungültiges Passwort für den angegebenen Benutzer"));
            Assert.IsTrue(CodesysOnlineHelper.IsAuthenticationFailureMessage("Passwort abgelaufen"));
            Assert.IsTrue(CodesysOnlineHelper.IsAuthenticationFailureMessage("Eine Benutzerverwaltung für das Gerät wird erzwungen"));
            // Non-auth errors
            Assert.IsFalse(CodesysOnlineHelper.IsAuthenticationFailureMessage("Login failed: Invalid SessionID"));
            Assert.IsFalse(CodesysOnlineHelper.IsAuthenticationFailureMessage("No connection to the device."));
            Assert.IsFalse(CodesysOnlineHelper.IsAuthenticationFailureMessage(""));
            Assert.IsFalse(CodesysOnlineHelper.IsAuthenticationFailureMessage(null));

            // Fallback decision
            Assert.IsFalse(CodesysOnlineHelper.ShouldAttemptSessionRebuildFallback(0, "Login failed:\nInvalid user authentication on the target"));
            Assert.IsTrue(CodesysOnlineHelper.ShouldAttemptSessionRebuildFallback(1, "Login failed: Invalid SessionID"));
            Assert.IsFalse(CodesysOnlineHelper.ShouldAttemptSessionRebuildFallback(3, "Login failed: Invalid SessionID"));
        }

        [TestMethod]
        public void TestInvokePlcLoginWithFallback_SkipsRawLoginOnAuthFailure()
        {
            // Case A: primary auth failure -> fast-fail, skip rebuild and rawApp.Login
            int rebuildCallsA = 0;
            int rawLoginCallsA = 0;
            Exception errA;
            bool okA = CodesysOnlineHelper.InvokePlcLoginWithFallback(
                0,
                () => { throw new TargetInvocationException(new InvalidOperationException("Login failed:\nInvalid user authentication on the target")); },
                () => { rebuildCallsA++; },
                () => { rawLoginCallsA++; },
                () => false,
                out errA);
            Assert.IsFalse(okA);
            Assert.AreEqual(0, rebuildCallsA, "Primary auth failure must skip session rebuild.");
            Assert.AreEqual(0, rawLoginCallsA, "Primary auth failure must skip UI-native rawApp.Login.");
            Assert.IsNotNull(errA);
            Assert.Contains("Invalid user authentication", errA.Message);

            // Case B: primary stale-session 'Login failed', rebuild retry hits auth failure -> skip rawApp.Login
            int rebuildCallsB = 0;
            int rawLoginCallsB = 0;
            Exception errB;
            bool okB = CodesysOnlineHelper.InvokePlcLoginWithFallback(
                1,
                () => { throw new InvalidOperationException("Login failed: Invalid SessionID"); },
                () =>
                {
                    rebuildCallsB++;
                    throw new TargetInvocationException(new InvalidOperationException("Invalid user authentication on the target"));
                },
                () => { rawLoginCallsB++; },
                () => false,
                out errB);
            Assert.IsFalse(okB);
            Assert.AreEqual(1, rebuildCallsB);
            Assert.AreEqual(0, rawLoginCallsB, "Retry auth failure must skip UI-native rawApp.Login.");
            Assert.IsNotNull(errB);
            Assert.Contains("Invalid user authentication", errB.Message);

            // Case C: primary stale-session 'Login failed', retry non-auth failure -> rawApp.Login fallback runs
            int rebuildCallsC = 0;
            int rawLoginCallsC = 0;
            bool loggedInC = false;
            Exception errC;
            bool okC = CodesysOnlineHelper.InvokePlcLoginWithFallback(
                1,
                () => { throw new InvalidOperationException("Login failed: Invalid SessionID"); },
                () =>
                {
                    rebuildCallsC++;
                    throw new InvalidOperationException("Login failed: session reset required");
                },
                () =>
                {
                    rawLoginCallsC++;
                    loggedInC = true;
                },
                () => loggedInC,
                out errC);
            Assert.IsTrue(okC);
            Assert.AreEqual(1, rebuildCallsC);
            Assert.AreEqual(1, rawLoginCallsC, "Non-auth Login failed should still invoke rawApp.Login fallback.");
            Assert.IsNull(errC);
        }

        [TestMethod]
        public void TestBuildPlcLoginErrorMessage_IncludesAuthHintModalDialogsAndNeverLeaksPassword()
        {
            const string dummySecret = "SuperSecretPwd_DoNotLeak_999";
            var creds = new DeviceCredentials
            {
                Username = "admin",
                Password = dummySecret,
                Source = "Explicit"
            };
            var dialogs = new[]
            {
                "Dialog(class='#32770', title='CODESYS', text='Invalid user authentication on the target', buttons=[OK])"
            };

            string msg = CodesysOnlineHelper.BuildPlcLoginErrorMessage(
                "Login failed:\nInvalid user authentication on the target",
                creds,
                dialogs);

            Assert.Contains("[AuthHint]", msg);
            Assert.Contains("CODESYS_DEVICE_USER", msg);
            Assert.Contains("CODESYS_DEVICE_PASSWORD", msg);
            Assert.Contains("passwordSet=true", msg);
            Assert.Contains("[ModalDialogs]", msg);
            Assert.Contains("Invalid user authentication on the target", msg);
            Assert.IsFalse(msg.Contains(dummySecret), "Error message must NEVER leak the device password.");
        }

        [TestMethod]
        [STAThread]
        public void TestOnlineManagerAuthResourceStringsContractIfInstalled()
        {
            string[] candidateRoots =
            {
                @"C:\Program Files (x86)\CODESYS 3.5.20.50\CODESYS",
                @"C:\Program Files\CODESYS 3.5.22.20\CODESYS"
            };
            string[] keys =
            {
                "InvalidUserAuthentication",
                "OnlineUser_WrongPassword",
                "ErrPasswordExpired",
                "Err_EnforcedUsermanagementNotActivated"
            };
            string[] locales = { "zh-CHS", "de" };

            int checkedAssemblies = 0;
            int verifiedStrings = 0;

            foreach (var root in candidateRoots)
            {
                if (!Directory.Exists(root)) continue;
                string omPath = Directory.GetFiles(root, "OnlineManager.plugin.dll", SearchOption.AllDirectories).FirstOrDefault();
                if (omPath == null || !File.Exists(omPath)) continue;

                var pathsToCheck = new List<string> { omPath };
                string omDir = Path.GetDirectoryName(omPath);
                if (!string.IsNullOrEmpty(omDir))
                {
                    foreach (var loc in locales)
                    {
                        string sat = Path.Combine(omDir, loc, "OnlineManager.plugin.resources.dll");
                        if (File.Exists(sat)) pathsToCheck.Add(sat);
                    }
                }

                foreach (var dllPath in pathsToCheck)
                {
                    var asm = Assembly.LoadFrom(dllPath);
                    checkedAssemblies++;
                    foreach (var resName in asm.GetManifestResourceNames())
                    {
                        if (!resName.EndsWith(".resources", StringComparison.OrdinalIgnoreCase)) continue;
                        if (resName.IndexOf("Strings", StringComparison.OrdinalIgnoreCase) < 0) continue;

                        using (var stream = asm.GetManifestResourceStream(resName))
                        {
                            if (stream == null) continue;
                            using (var reader = new System.Resources.ResourceReader(stream))
                            {
                                var enumerator = reader.GetEnumerator();
                                while (enumerator.MoveNext())
                                {
                                    string key = enumerator.Key as string;
                                    if (key == null || !keys.Contains(key)) continue;
                                    string val = enumerator.Value as string;
                                    Assert.IsTrue(
                                        CodesysOnlineHelper.IsAuthenticationFailureMessage(val),
                                        $"IsAuthenticationFailureMessage failed to recognize {key}='{val}' from {dllPath}");
                                    verifiedStrings++;
                                }
                            }
                        }
                    }
                }
            }

            Console.WriteLine($"    (Verified {verifiedStrings} OnlineManager auth resource string(s) across {checkedAssemblies} assembly/locale DLL(s))");
        }

        private sealed class FakeDisposableSubscription : IDisposable
        {
            public bool Disposed { get; private set; }
            public void Dispose() { Disposed = true; }
        }

        private sealed class MockScriptOnlineWithSubscription
        {
            public bool Cleared { get; private set; }
            private IDisposable _onlineManagerSubscription;

            public MockScriptOnlineWithSubscription(IDisposable subscription)
            {
                _onlineManagerSubscription = subscription;
            }

            public void clear_all_credentials()
            {
                Cleared = true;
            }

            public IDisposable GetSubscriptionForTest() => _onlineManagerSubscription;
        }

        [TestMethod]
        public void TestShouldApplyScriptDefaultCredentials()
        {
            Assert.IsTrue(CodesysOnlineHelper.ShouldApplyScriptDefaultCredentials(new DeviceCredentials { Username = "admin", Password = "pw", Source = "Explicit" }));
            Assert.IsTrue(CodesysOnlineHelper.ShouldApplyScriptDefaultCredentials(new DeviceCredentials { Username = "op", Password = "", Source = "Environment" }));
            Assert.IsFalse(CodesysOnlineHelper.ShouldApplyScriptDefaultCredentials(new DeviceCredentials { Username = "admin", Password = "", Source = "Default" }));
            Assert.IsFalse(CodesysOnlineHelper.ShouldApplyScriptDefaultCredentials(new DeviceCredentials { Username = "", Password = "pw", Source = "Explicit" }));
            Assert.IsFalse(CodesysOnlineHelper.ShouldApplyScriptDefaultCredentials(null));
        }

        [TestMethod]
        public void TestClearScriptOnlineCredentials_ClearsCredsAndDisposesSubscription()
        {
            Assert.IsFalse(CodesysOnlineHelper.ClearScriptOnlineCredentials(null));

            var sub = new FakeDisposableSubscription();
            var mock = new MockScriptOnlineWithSubscription(sub);

            bool cleaned = CodesysOnlineHelper.ClearScriptOnlineCredentials(mock);

            Assert.IsTrue(cleaned);
            Assert.IsTrue(mock.Cleared, "clear_all_credentials() should have been invoked.");
            Assert.IsTrue(sub.Disposed, "_onlineManagerSubscription should have been disposed.");
            Assert.IsNull(mock.GetSubscriptionForTest(), "_onlineManagerSubscription field should be set to null.");
        }

        private sealed class ScriptOnlineCredContractVerifier : MarshalByRefObject
        {
            public string Verify(string root)
            {
                string[] skipLocaleTokens =
                {
                    "\\de\\", "\\en\\", "\\es\\", "\\fr\\", "\\it\\", "\\ja\\", "\\pt-BR\\", "\\ru\\", "\\tr\\", "\\zh-CHS\\"
                };

                string sdoPath = Directory.GetFiles(root, "ScriptDriverOnline.plugin.dll", SearchOption.AllDirectories).FirstOrDefault();
                if (sdoPath == null || !File.Exists(sdoPath))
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
                    var sdoAsm = Assembly.LoadFrom(sdoPath);
                    var scriptOnlineType = sdoAsm.GetType("_3S.CoDeSys.ScriptDriverOnline.ScriptOnline", true);
                    var flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

                    var setDef = scriptOnlineType.GetMethod("set_default_credentials", flags, null, new[] { typeof(string), typeof(string) }, null);
                    var clearAll = scriptOnlineType.GetMethod("clear_all_credentials", flags, null, Type.EmptyTypes, null);
                    var subField = scriptOnlineType.GetField("_onlineManagerSubscription", flags);
                    var defField = scriptOnlineType.GetField("_defaultCredentials", flags);
                    var specField = scriptOnlineType.GetField("_specificCredentials", flags);

                    if (setDef == null) return $"FAIL: set_default_credentials(string, string) missing in {root}";
                    if (clearAll == null) return $"FAIL: clear_all_credentials() missing in {root}";
                    if (subField == null) return $"FAIL: _onlineManagerSubscription missing in {root}";
                    if (defField == null) return $"FAIL: _defaultCredentials missing in {root}";
                    if (specField == null) return $"FAIL: _specificCredentials missing in {root}";
                    if (!typeof(IDisposable).IsAssignableFrom(subField.FieldType))
                        return $"FAIL: _onlineManagerSubscription is not IDisposable ({subField.FieldType.FullName}) in {root}";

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
        public void TestScriptOnlineCredentialsContractIfInstalled()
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
                var domain = AppDomain.CreateDomain("ScriptOnlineCredContract_" + checkedCount, null, setup);
                try
                {
                    var verifier = (ScriptOnlineCredContractVerifier)domain.CreateInstanceAndUnwrap(
                        typeof(ScriptOnlineCredContractVerifier).Assembly.FullName,
                        typeof(ScriptOnlineCredContractVerifier).FullName);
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

            Console.WriteLine($"    (Verified ScriptOnline credential contract across {checkedCount} installed CODESYS version(s))");
        }

        [TestMethod]
        public void TestResolveGatewayBindTargetAndValidation()
        {
            var def = CodesysOnlineHelper.ResolveGatewayBindTarget(null, null, null, null);
            Assert.AreEqual("ip", def.Mode);
            Assert.AreEqual("127.0.0.1", def.Value);
            Assert.IsNull(def.Port);

            var ipPort = CodesysOnlineHelper.ResolveGatewayBindTarget(" 192.168.1.50 ", 11740, null, null);
            Assert.AreEqual("ip", ipPort.Mode);
            Assert.AreEqual("192.168.1.50", ipPort.Value);
            Assert.AreEqual((ushort)11740, ipPort.Port);

            var addr = CodesysOnlineHelper.ResolveGatewayBindTarget(null, null, " 000F ", null);
            Assert.AreEqual("address", addr.Mode);
            Assert.AreEqual("000F", addr.Value);
            Assert.IsNull(addr.Port);

            var dev = CodesysOnlineHelper.ResolveGatewayBindTarget(null, null, null, " WIN11 ");
            Assert.AreEqual("device_name", dev.Mode);
            Assert.AreEqual("WIN11", dev.Value);

            bool threwExclusive = false;
            try { CodesysOnlineHelper.ResolveGatewayBindTarget("127.0.0.1", null, "000F", null); }
            catch (ArgumentException) { threwExclusive = true; }
            Assert.IsTrue(threwExclusive, "Expected ArgumentException for mutually exclusive targets.");

            bool threwPortWithAddr = false;
            try { CodesysOnlineHelper.ResolveGatewayBindTarget(null, 11740, "000F", null); }
            catch (ArgumentException) { threwPortWithAddr = true; }
            Assert.IsTrue(threwPortWithAddr, "Expected ArgumentException for port with address.");

            bool threwBadPort = false;
            try { CodesysOnlineHelper.ResolveGatewayBindTarget("127.0.0.1", 70000, null, null); }
            catch (ArgumentException) { threwBadPort = true; }
            Assert.IsTrue(threwBadPort, "Expected ArgumentException for out-of-range port.");
        }

        [TestMethod]
        public void TestSelectGatewayEntryAndConfiguredCheck()
        {
            var gws = new List<GatewayInfo>
            {
                new GatewayInfo { name = "Remote-GW", guid = "11111111-1111-1111-1111-111111111111" },
                new GatewayInfo { name = "Gateway-1", guid = "d594fc6d-932b-44e5-9afc-f86529ff6278" }
            };

            Assert.AreEqual("Gateway-1", CodesysOnlineHelper.SelectGatewayEntry(gws, null).name);
            Assert.AreEqual("Remote-GW", CodesysOnlineHelper.SelectGatewayEntry(gws, "remote-gw").name);
            Assert.AreEqual("Remote-GW", CodesysOnlineHelper.SelectGatewayEntry(gws, "{11111111-1111-1111-1111-111111111111}").name);
            Assert.IsNull(CodesysOnlineHelper.SelectGatewayEntry(gws, "Missing-GW"));
            Assert.AreEqual("Remote-GW", CodesysOnlineHelper.SelectGatewayEntry(new List<GatewayInfo> { gws[0] }, null).name);

            Assert.IsFalse(CodesysOnlineHelper.IsCommunicationPathConfigured(null));
            Assert.IsFalse(CodesysOnlineHelper.IsCommunicationPathConfigured(new DeviceCommunicationPathInfo { gatewayGuid = Guid.Empty.ToString(), deviceAddress = "000F" }));
            Assert.IsFalse(CodesysOnlineHelper.IsCommunicationPathConfigured(new DeviceCommunicationPathInfo { gatewayGuid = "d594fc6d-932b-44e5-9afc-f86529ff6278" }));
            Assert.IsTrue(CodesysOnlineHelper.IsCommunicationPathConfigured(new DeviceCommunicationPathInfo { gatewayGuid = "d594fc6d-932b-44e5-9afc-f86529ff6278", deviceAddress = "000F" }));
            Assert.IsTrue(CodesysOnlineHelper.IsCommunicationPathConfigured(new DeviceCommunicationPathInfo { gatewayGuid = "d594fc6d-932b-44e5-9afc-f86529ff6278", deviceName = "WIN11" }));
            // Stale gateway GUID from Standard.project template must report false when known gateways list is supplied
            Assert.IsFalse(CodesysOnlineHelper.IsCommunicationPathConfigured(new DeviceCommunicationPathInfo { gatewayGuid = "e907bbcd-d9b3-4089-94d6-e03d6fa2f2b4", deviceAddress = "0268" }, gws));
            Assert.IsTrue(CodesysOnlineHelper.IsCommunicationPathConfigured(new DeviceCommunicationPathInfo { gatewayGuid = "d594fc6d-932b-44e5-9afc-f86529ff6278", deviceAddress = "0268" }, gws));
        }

        [TestMethod]
        public void TestPlcLoginGatewayNotConfiguredFastFailAndHint()
        {
            const string err = "Login failed:\nUnable to connect to the device for item 'Device.Application' due to the following reason:\nGateway not configured properly";
            Assert.IsTrue(CodesysOnlineHelper.IsGatewayNotConfiguredMessage(err));
            Assert.IsTrue(CodesysOnlineHelper.IsGatewayNotConfiguredMessage("网关未正确配置"));
            Assert.IsTrue(CodesysOnlineHelper.IsGatewayNotConfiguredMessage("Gateway ist nicht richtig konfiguriert"));
            Assert.IsFalse(CodesysOnlineHelper.IsGatewayNotConfiguredMessage("No connection to the device"));

            Assert.IsFalse(CodesysOnlineHelper.ShouldAttemptSessionRebuildFallback(0, err));
            Assert.IsFalse(CodesysOnlineHelper.ShouldAttemptSessionRebuildFallback(1, err));

            var creds = new DeviceCredentials { Username = "admin", Password = "", Source = "Default" };
            string formatted = CodesysOnlineHelper.BuildPlcLoginErrorMessage(err, creds);
            Assert.IsTrue(formatted.Contains("[GatewayHint]"), "Expected [GatewayHint] in formatted error.");
            Assert.IsTrue(formatted.Contains("set_device_gateway"), "Expected set_device_gateway suggestion.");
            Assert.IsTrue(formatted.Contains("get_device_gateway"), "Expected get_device_gateway suggestion.");
        }

        private sealed class GatewayContractVerifier : MarshalByRefObject
        {
            public string Verify(string root)
            {
                string[] skipLocaleTokens =
                {
                    "\\de\\", "\\en\\", "\\es\\", "\\fr\\", "\\it\\", "\\ja\\", "\\pt-BR\\", "\\ru\\", "\\tr\\", "\\zh-CHS\\"
                };

                string sdoPath = Directory.GetFiles(root, "ScriptDriverOnline.plugin.dll", SearchOption.AllDirectories).FirstOrDefault();
                string devPath = Directory.GetFiles(root, "ScriptDriverDeviceObject.plugin.dll", SearchOption.AllDirectories).FirstOrDefault();
                if (sdoPath == null || devPath == null || !File.Exists(sdoPath) || !File.Exists(devPath))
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

                    // ScriptDriverDeviceObject contract
                    var devAsm = Assembly.LoadFrom(devPath);
                    var devObjType = devAsm.GetType("_3S.CoDeSys.ScriptDriverDeviceObject.ScriptDeviceObject", true);
                    if (devObjType.GetMethod("get_gateway", flags, null, Type.EmptyTypes, null) == null)
                        return $"FAIL: ScriptDeviceObject.get_gateway() missing in {root}";
                    if (devObjType.GetMethod("get_address", flags, null, Type.EmptyTypes, null) == null)
                        return $"FAIL: ScriptDeviceObject.get_address() missing in {root}";
                    if (devObjType.GetMethod("get_device_communication_settings", flags, null, Type.EmptyTypes, null) == null)
                        return $"FAIL: ScriptDeviceObject.get_device_communication_settings() missing in {root}";
                    if (devObjType.GetMethod("set_gateway_and_ip_address", flags, null, new[] { typeof(Guid), typeof(string) }, null) == null)
                        return $"FAIL: ScriptDeviceObject.set_gateway_and_ip_address(Guid, string) missing in {root}";
                    if (devObjType.GetMethod("set_gateway_and_ip_address", flags, null, new[] { typeof(Guid), typeof(string), typeof(ushort) }, null) == null)
                        return $"FAIL: ScriptDeviceObject.set_gateway_and_ip_address(Guid, string, ushort) missing in {root}";
                    if (devObjType.GetMethod("set_gateway_and_address", flags, null, new[] { typeof(Guid), typeof(string) }, null) == null)
                        return $"FAIL: ScriptDeviceObject.set_gateway_and_address(Guid, string) missing in {root}";
                    if (devObjType.GetMethod("set_gateway_and_device_name", flags, null, new[] { typeof(Guid), typeof(string) }, null) == null)
                        return $"FAIL: ScriptDeviceObject.set_gateway_and_device_name(Guid, string) missing in {root}";

                    var commType = devAsm.GetType("_3S.CoDeSys.ScriptDriverDeviceObject.ScriptCommunicationSettings", true);
                    foreach (string propName in new[] { "gateway_guid", "device_address", "device_name", "scanned_device_name", "scanned_ip_address_and_port" })
                    {
                        if (commType.GetProperty(propName, flags) == null)
                            return $"FAIL: ScriptCommunicationSettings.{propName} missing in {root}";
                    }

                    // ScriptDriverOnline contract
                    var sdoAsm = Assembly.LoadFrom(sdoPath);
                    var scriptOnlineType = sdoAsm.GetType("_3S.CoDeSys.ScriptDriverOnline.ScriptOnline", true);
                    if (scriptOnlineType.GetProperty("gateways", flags) == null)
                        return $"FAIL: ScriptOnline.gateways missing in {root}";
                    if (scriptOnlineType.GetProperty("gateway_drivers", flags) == null)
                        return $"FAIL: ScriptOnline.gateway_drivers missing in {root}";

                    var gatewaysType = sdoAsm.GetType("_3S.CoDeSys.ScriptDriverOnline.ScriptGateways", true);
                    if (!gatewaysType.GetMethods(flags).Any(m => m.Name == "add_new_gateway" && m.GetParameters().Length == 4))
                        return $"FAIL: ScriptGateways.add_new_gateway(4-arg) missing in {root}";

                    var gatewayType = sdoAsm.GetType("_3S.CoDeSys.ScriptDriverOnline.ScriptGateway", true);
                    foreach (string propName in new[] { "name", "guid", "config_params", "gateway_driver" })
                    {
                        if (gatewayType.GetProperty(propName, flags) == null)
                            return $"FAIL: ScriptGateway.{propName} missing in {root}";
                    }
                    if (gatewayType.GetMethod("perform_network_scan", flags, null, Type.EmptyTypes, null) == null)
                        return $"FAIL: ScriptGateway.perform_network_scan() missing in {root}";
                    if (gatewayType.GetMethod("get_cached_network_scan_result", flags, null, Type.EmptyTypes, null) == null)
                        return $"FAIL: ScriptGateway.get_cached_network_scan_result() missing in {root}";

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
        public void TestCodesysGatewayAndDeviceCommContractIfInstalled()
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
                var domain = AppDomain.CreateDomain("GatewayContract_" + checkedCount, null, setup);
                try
                {
                    var verifier = (GatewayContractVerifier)domain.CreateInstanceAndUnwrap(
                        typeof(GatewayContractVerifier).Assembly.FullName,
                        typeof(GatewayContractVerifier).FullName);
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

            Console.WriteLine($"    (Verified Gateway & DeviceComm contract across {checkedCount} installed CODESYS version(s))");
        }
    }
}
