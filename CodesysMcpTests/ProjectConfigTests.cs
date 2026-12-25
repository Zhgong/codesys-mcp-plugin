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
    public class ProjectConfigTests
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

        private enum FakeKindOfTask
        {
            Cyclic,
            Freewheeling,
            Event,
            ExternalEvent,
            Status,
            ParentSynchron
        }

        private class FakeWatchdog
        {
            public bool enabled { get; set; } = true;
            public string time { get; set; } = "100";
            public string time_unit { get; set; } = "ms";
            public string sensitivity { get; set; } = "1";
        }

        private class FakePouCollection : IEnumerable<string>
        {
            private readonly List<Tuple<string, string>> _items = new List<Tuple<string, string>>();

            public int __len__() => _items.Count;

            public IList<object> get_Item(int index)
            {
                var item = _items[index];
                return new List<object> { item.Item1, item.Item2 };
            }

            public void add(string pou_name, string comment)
            {
                _items.Add(Tuple.Create(pou_name, comment ?? string.Empty));
            }

            public void remove(int index)
            {
                if (index >= 0 && index < _items.Count) _items.RemoveAt(index);
            }

            public void remove(string pou_name)
            {
                int idx = _items.FindIndex(t => string.Equals(t.Item1, pou_name, StringComparison.OrdinalIgnoreCase));
                if (idx >= 0) _items.RemoveAt(idx);
            }

            public IEnumerator<string> GetEnumerator() => _items.Select(t => t.Item1).GetEnumerator();
            IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        }

        private class FakeTaskObject
        {
            public string name { get; set; } = "MainTask";
            public FakeKindOfTask kind_of_task { get; set; } = FakeKindOfTask.Cyclic;
            public string priority { get; set; } = "1";
            public string interval { get; set; } = "20";
            public string interval_unit { get; set; } = "ms";
            public FakeWatchdog watchdog { get; set; } = new FakeWatchdog();
            public string @event { get; set; } = string.Empty;
            public string external_event { get; set; } = string.Empty;
            public int core_binding { get; set; } = -1;
            public string parent_synchron_task { get; set; } = string.Empty;
            public FakePouCollection pous { get; set; } = new FakePouCollection();
        }

        private class FakeManagedLib
        {
            public string displayname { get; set; }
            public string title { get; set; }
            public string company { get; set; }
            public Version version { get; set; }
            public string default_namespace { get; set; }
        }

        private class FakeLibraryRef
        {
            public long id { get; set; }
            public bool is_placeholder { get; set; }
            public bool is_managed { get; set; }
            public string name { get; set; }
            public string @namespace { get; set; }
            public bool system_library { get; set; }
            public bool qualified_only { get; set; }
            public bool optional { get; set; }
            public string placeholder_name { get; set; }
            public string default_resolution { get; set; }
            public string effective_resolution { get; set; }
            public bool is_redirected { get; set; }
            public string resolution_info { get; set; }
            public FakeManagedLib managed_library { get; set; }
        }

        [TestMethod]
        public void TestParseTaskIntervalPriorityAndKindValidation()
        {
            Assert.IsTrue(CodesysOperations.TryParseTaskIntervalSpec("20ms", null, out string v1, out string u1, out _));
            Assert.AreEqual("20", v1);
            Assert.AreEqual("ms", u1);

            Assert.IsTrue(CodesysOperations.TryParseTaskIntervalSpec("t#50ms", null, out string v2, out string u2, out _));
            Assert.AreEqual("50", v2);
            Assert.AreEqual("ms", u2);

            Assert.IsTrue(CodesysOperations.TryParseTaskIntervalSpec("T#500us", null, out string v3, out string u3, out _));
            Assert.AreEqual("500", v3);
            Assert.AreEqual("us", u3);

            Assert.IsTrue(CodesysOperations.TryParseTaskIntervalSpec("2s", "s", out string v4, out string u4, out _));
            Assert.AreEqual("2", v4);
            Assert.AreEqual("s", u4);

            Assert.IsTrue(CodesysOperations.TryParseTaskIntervalSpec("100", "ms", out string v5, out string u5, out _));
            Assert.AreEqual("100", v5);
            Assert.AreEqual("ms", u5);

            Assert.IsFalse(CodesysOperations.TryParseTaskIntervalSpec("0ms", null, out _, out _, out _));
            Assert.IsFalse(CodesysOperations.TryParseTaskIntervalSpec("-5ms", null, out _, out _, out _));
            Assert.IsFalse(CodesysOperations.TryParseTaskIntervalSpec("20ms", "s", out _, out _, out _));
            Assert.IsFalse(CodesysOperations.TryParseTaskIntervalSpec("20h", null, out _, out _, out _));

            Assert.AreEqual("0", CodesysOperations.NormalizeTaskPriority("0"));
            Assert.AreEqual("31", CodesysOperations.NormalizeTaskPriority(" 31 "));
            bool badPrio = false;
            try { CodesysOperations.NormalizeTaskPriority("32"); } catch (ArgumentException) { badPrio = true; }
            Assert.IsTrue(badPrio);

            Assert.AreEqual("Cyclic", CodesysOperations.NormalizeTaskKind("cyclic"));
            Assert.AreEqual("Freewheeling", CodesysOperations.NormalizeTaskKind("FREEWHEELING"));
            bool badKind = false;
            try { CodesysOperations.NormalizeTaskKind("Bogus"); } catch (ArgumentException) { badKind = true; }
            Assert.IsTrue(badKind);

            Assert.IsTrue(CodesysOperations.IsValidTaskPouCallName("PLC_PRG"));
            Assert.IsTrue(CodesysOperations.IsValidTaskPouCallName("VisuElems.Visu_Prg"));
            Assert.IsFalse(CodesysOperations.IsValidTaskPouCallName(""));
            Assert.IsFalse(CodesysOperations.IsValidTaskPouCallName("123Bad"));
            Assert.IsFalse(CodesysOperations.IsValidTaskPouCallName("A..B"));
        }

        [TestMethod]
        public void TestReadAndApplyTaskConfigurationOnMockObject()
        {
            var task = new FakeTaskObject();
            task.pous.add("PLC_PRG", "main loop");

            var initial = CodesysOperations.ReadTaskInfoFromObject(task);
            Assert.AreEqual("MainTask", initial.name);
            Assert.AreEqual("Cyclic", initial.kind);
            Assert.AreEqual("20 ms", initial.formattedInterval);
            Assert.IsNotNull(initial.watchdog);
            Assert.IsTrue(initial.watchdog.enabled);
            Assert.AreEqual(1, initial.pous.Count);
            Assert.AreEqual("PLC_PRG", initial.pous[0].name);
            Assert.AreEqual("main loop", initial.pous[0].comment);

            var changes = new List<string>();
            bool ok = CodesysOperations.ApplyTaskConfigurationToObject(
                task, "50ms", null, "5", "Freewheeling", "VisuElems.Visu_Prg", "visu call", null, changes, out string err);
            Assert.IsTrue(ok, err);
            Assert.AreEqual("50", task.interval);
            Assert.AreEqual("ms", task.interval_unit);
            Assert.AreEqual("5", task.priority);
            Assert.AreEqual(FakeKindOfTask.Freewheeling, task.kind_of_task);
            Assert.AreEqual(2, task.pous.__len__());

            // Idempotent duplicate add_pou
            var dupChanges = new List<string>();
            Assert.IsTrue(CodesysOperations.ApplyTaskConfigurationToObject(
                task, null, null, null, null, "visuelems.visu_prg", null, null, dupChanges, out err), err);
            Assert.AreEqual(2, task.pous.__len__(), "Duplicate add_pou must be idempotent.");

            // Remove attached POU
            var remChanges = new List<string>();
            Assert.IsTrue(CodesysOperations.ApplyTaskConfigurationToObject(
                task, null, null, null, null, null, null, "VisuElems.Visu_Prg", remChanges, out err), err);
            Assert.AreEqual(1, task.pous.__len__());

            // Removing missing POU fails clearly
            var badRem = CodesysOperations.ApplyTaskConfigurationToObject(
                task, null, null, null, null, null, null, "DoesNotExist", new List<string>(), out string remErr);
            Assert.IsFalse(badRem);
            Assert.Contains("DoesNotExist", remErr);
        }

        [TestMethod]
        public void TestReadAndFilterLibraryReferencesOnMockObjects()
        {
            var refs = new object[]
            {
                new FakeLibraryRef
                {
                    id = 1,
                    is_placeholder = true,
                    name = "#IoStandard",
                    @namespace = "IoStandard",
                    placeholder_name = "IoStandard",
                    default_resolution = "IoStandard, 3.5.17.0 (System)",
                    effective_resolution = "IoStandard, 3.5.17.0 (System)",
                    system_library = true
                },
                new FakeLibraryRef
                {
                    id = 2,
                    is_managed = true,
                    name = "VisuElems",
                    @namespace = "VisuElems",
                    system_library = false,
                    managed_library = new FakeManagedLib
                    {
                        displayname = "VisuElems",
                        title = "Visualization Elements",
                        company = "3S",
                        version = new Version(4, 9, 1, 0),
                        default_namespace = "VisuElems"
                    }
                }
            };

            var parsed = refs.Select(CodesysOperations.ReadLibraryReferenceInfo).ToList();
            Assert.AreEqual(2, parsed.Count);
            Assert.AreEqual("placeholder", parsed[0].kind);
            Assert.AreEqual("IoStandard", parsed[0].placeholderName);
            Assert.AreEqual("managed", parsed[1].kind);
            Assert.AreEqual("4.9.1.0", parsed[1].version);

            var noSys = CodesysOperations.FilterLibraryReferences(parsed, includeSystem: false, filter: null);
            Assert.AreEqual(1, noSys.Count);
            Assert.AreEqual("VisuElems", noSys[0].name);

            var byFilter = CodesysOperations.FilterLibraryReferences(parsed, includeSystem: true, filter: "visu");
            Assert.AreEqual(1, byFilter.Count);
            Assert.AreEqual("VisuElems", byFilter[0].name);

            // String fallback from get_libraries(bool)
            var strInfo = CodesysOperations.ReadLibraryReferenceInfo("Standard, 3.5.19.0 (System)");
            Assert.AreEqual("Standard, 3.5.19.0 (System)", strInfo.name);
            Assert.AreEqual("reference", strInfo.kind);
        }

        [TestMethod]
        public void TestProjectConfigToolsOfflineValidationAliasesAndReadOnlyMode()
        {
            var tcOffline = Call("{\"jsonrpc\":\"2.0\",\"id\":481,\"method\":\"tools/call\",\"params\":{\"name\":\"get_task_configuration\",\"arguments\":{}}}");
            Assert.IsFalse(IsToolError(tcOffline));
            var tcPayload = ParseToolPayload(tcOffline);
            Assert.IsFalse(Convert.ToBoolean(tcPayload["success"]));
            Assert.IsTrue((tcPayload["hints"] as ArrayList).Count > 0);

            var libOffline = Call("{\"jsonrpc\":\"2.0\",\"id\":482,\"method\":\"tools/call\",\"params\":{\"name\":\"list_libraries\",\"arguments\":{}}}");
            Assert.IsFalse(IsToolError(libOffline));
            var libPayload = ParseToolPayload(libOffline);
            Assert.IsFalse(Convert.ToBoolean(libPayload["success"]));
            Assert.IsTrue((libPayload["hints"] as ArrayList).Count > 0);

            var cfgMissingName = Call("{\"jsonrpc\":\"2.0\",\"id\":483,\"method\":\"tools/call\",\"params\":{\"name\":\"configure_task\",\"arguments\":{\"interval\":\"20ms\"}}}");
            Assert.IsTrue(IsToolError(cfgMissingName));

            var cfgNoChanges = Call("{\"jsonrpc\":\"2.0\",\"id\":484,\"method\":\"tools/call\",\"params\":{\"name\":\"configure_task\",\"arguments\":{\"task_name\":\"MainTask\"}}}");
            Assert.IsTrue(IsToolError(cfgNoChanges));

            var cfgBadInterval = Call("{\"jsonrpc\":\"2.0\",\"id\":485,\"method\":\"tools/call\",\"params\":{\"name\":\"configure_task\",\"arguments\":{\"task_name\":\"MainTask\",\"interval\":\"-10ms\"}}}");
            Assert.IsTrue(IsToolError(cfgBadInterval));

            var cfgOfflineValid = Call("{\"jsonrpc\":\"2.0\",\"id\":486,\"method\":\"tools/call\",\"params\":{\"name\":\"configure_task\",\"arguments\":{\"task_name\":\"MainTask\",\"interval\":\"50ms\"}}}");
            Assert.IsFalse(IsToolError(cfgOfflineValid));
            var cfgPayload = ParseToolPayload(cfgOfflineValid);
            Assert.IsFalse(Convert.ToBoolean(cfgPayload["success"]));
            Assert.IsTrue((cfgPayload["hints"] as ArrayList).Count > 0);

            var reg = McpServer.GetRegisteredToolNames();
            Assert.Contains("get_task_configuration", McpFeedbackHelper.SuggestClosestTool("get_tasks", reg));
            Assert.Contains("configure_task", McpFeedbackHelper.SuggestClosestTool("add_pou_to_task", reg));
            Assert.Contains("list_libraries", McpFeedbackHelper.SuggestClosestTool("get_libraries", reg));

            string prevRo = Environment.GetEnvironmentVariable("CODESYS_MCP_READONLY");
            try
            {
                Environment.SetEnvironmentVariable("CODESYS_MCP_READONLY", "1");
                Assert.IsTrue(McpServer.IsToolAllowedInReadOnlyMode("get_task_configuration", new Dictionary<string, object>(), out _, out _));
                Assert.IsTrue(McpServer.IsToolAllowedInReadOnlyMode("list_libraries", new Dictionary<string, object>(), out _, out _));
                Assert.IsFalse(McpServer.IsToolAllowedInReadOnlyMode("configure_task", new Dictionary<string, object>(), out _, out _));
            }
            finally
            {
                Environment.SetEnvironmentVariable("CODESYS_MCP_READONLY", prevRo);
            }
        }

        private class FakeRefEqualPouItem
        {
            public string Name { get; set; }
        }

        private class FakeRefEqualPouList : CollectionBase
        {
            public FakeRefEqualPouItem this[int index] => (FakeRefEqualPouItem)List[index];
            public void Add(FakeRefEqualPouItem item) => List.Add(item);
            public void Remove(FakeRefEqualPouItem item) => List.Remove(item);
        }

        [TestMethod]
        public void TestRemovePouFromWriteableListMatchesReferenceEquality()
        {
            var list = new FakeRefEqualPouList();
            list.Add(new FakeRefEqualPouItem { Name = "PLC_PRG" });
            list.Add(new FakeRefEqualPouItem { Name = "POU_TaskTest" });

            Assert.IsFalse(CodesysOperations.RemovePouFromWriteableList(list, "MissingPou", out _));
            Assert.AreEqual(2, list.Count);

            // Passing a distinct instance would fail CollectionBase.List.Remove; helper must remove the exact item in list.
            Assert.IsTrue(CodesysOperations.RemovePouFromWriteableList(list, "pou_tasktest", out string removed));
            Assert.AreEqual("POU_TaskTest", removed);
            Assert.AreEqual(1, list.Count);
            Assert.AreEqual("PLC_PRG", ((FakeRefEqualPouItem)list[0]).Name);
        }

        [TestMethod]
        [STAThread]
        public void TestTaskConfigAndLibManRealDllContractIfInstalled()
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
                string tcPath = Path.Combine(root, "Common", "TaskConfig.dll");
                string sdpPath = Directory.GetFiles(root, "ScriptDriverProjects.plugin.dll", SearchOption.AllDirectories).FirstOrDefault();
                string slmPath = Directory.GetFiles(root, "ScriptDriverLibManObject.plugin.dll", SearchOption.AllDirectories).FirstOrDefault();
                string tcoPath = Directory.GetFiles(root, "TaskConfigObject.plugin.dll", SearchOption.AllDirectories).FirstOrDefault();
                string toPath = Directory.GetFiles(root, "TaskObject.plugin.dll", SearchOption.AllDirectories).FirstOrDefault();
                string lmoPath = Directory.GetFiles(root, "LibManObject.plugin.dll", SearchOption.AllDirectories).FirstOrDefault();
                if (!File.Exists(se3Path) || !File.Exists(tcPath) || sdpPath == null || slmPath == null || tcoPath == null || toPath == null || lmoPath == null)
                    continue;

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
                        finally { resolving.Remove(reqName.Name); }
                    }
                    catch { }
                    return null;
                };

                AppDomain.CurrentDomain.AssemblyResolve += resolver;
                try
                {
                    var se3 = Assembly.LoadFrom(se3Path);
                    var tcCfgIface = se3.GetType("_3S.CoDeSys.ScriptEngine.BasicFunctionality.IScriptTaskConfigObject", true);
                    Assert.IsNotNull(tcCfgIface.GetMethod("create_task", new[] { typeof(string) }));

                    var taskIface = se3.GetType("_3S.CoDeSys.ScriptEngine.BasicFunctionality.IScriptTaskObject", true);
                    foreach (string p in new[] { "name", "kind_of_task", "priority", "interval", "interval_unit", "watchdog", "pous" })
                    {
                        Assert.IsNotNull(taskIface.GetProperty(p), $"IScriptTaskObject.{p} missing in {root}");
                    }

                    var pouColl = se3.GetType("_3S.CoDeSys.ScriptEngine.BasicFunctionality.IScriptPouObjectCollection", true);
                    Assert.IsNotNull(pouColl.GetMethod("add", new[] { typeof(string), typeof(string) }));
                    Assert.IsNotNull(pouColl.GetMethod("remove", new[] { typeof(int) }));
                    Assert.IsNotNull(pouColl.GetMethod("remove", new[] { typeof(string) }));
                    Assert.IsNotNull(pouColl.GetMethod("__len__", Type.EmptyTypes));
                    Assert.IsNotNull(pouColl.GetMethod("get_Item", new[] { typeof(int) }));

                    var wdIface = se3.GetType("_3S.CoDeSys.ScriptEngine.BasicFunctionality.IScriptWatchdog", true);
                    Assert.IsNotNull(wdIface.GetProperty("enabled"));
                    Assert.IsNotNull(wdIface.GetProperty("time"));
                    Assert.IsNotNull(wdIface.GetProperty("time_unit"));

                    var libManIface = se3.GetType("_3S.CoDeSys.ScriptEngine.BasicFunctionality.IScriptLibManObject", true);
                    var getLibsM = libManIface.GetMethod("get_libraries", new[] { typeof(bool) });
                    Assert.IsNotNull(getLibsM);
                    Assert.AreEqual("IList`1", getLibsM.ReturnType.Name, $"get_libraries should return IList<string> in {root}");
                    Assert.AreEqual(typeof(string), getLibsM.ReturnType.GetGenericArguments()[0], $"get_libraries element type should be string in {root}");
                    Assert.IsNotNull(se3.GetType("_3S.CoDeSys.ScriptEngine.BasicFunctionality.IScriptLibManObject2", true).GetProperty("references"));
                    var libRefIface = se3.GetType("_3S.CoDeSys.ScriptEngine.BasicFunctionality.IScriptLibraryReference", true);
                    Assert.IsNotNull(libRefIface.GetMethod("get_dependencies", Type.EmptyTypes));
                    Assert.IsNotNull(se3.GetType("_3S.CoDeSys.ScriptEngine.BasicFunctionality.IScriptLibManObjectContainer", true).GetMethod("get_library_manager"));
                    Assert.IsNotNull(se3.GetType("_3S.CoDeSys.ScriptEngine.BasicFunctionality.IScriptPlaceholderReference", true).GetProperty("effective_resolution"));
                    Assert.IsNotNull(se3.GetType("_3S.CoDeSys.ScriptEngine.BasicFunctionality.IScriptManagedLibraryReference", true).GetProperty("managed_library"));

                    var tcAsm = Assembly.LoadFrom(tcPath);
                    var kindEnum = tcAsm.GetType("_3S.CoDeSys.TaskConfig.KindOfTask", true);
                    Assert.AreEqual(6, Enum.GetNames(kindEnum).Length, $"Expected 6 KindOfTask values in {root}");

                    var sdpAsm = Assembly.LoadFrom(sdpPath);
                    Assert.IsNotNull(sdpAsm.GetType("_3S.CoDeSys.ScriptDriverProjects.ScriptTaskConfigObject", true));
                    Assert.IsNotNull(sdpAsm.GetType("_3S.CoDeSys.ScriptDriverProjects.ScriptTaskObject", true));

                    var slmAsm = Assembly.LoadFrom(slmPath);
                    Assert.IsNotNull(slmAsm.GetType("_3S.CoDeSys.ScriptDriverLibManObject.ScriptLibManObject", true));
                    Assert.IsNotNull(slmAsm.GetType("_3S.CoDeSys.ScriptDriverLibManObject.ScriptPlaceholderReference", true));
                    Assert.IsNotNull(slmAsm.GetType("_3S.CoDeSys.ScriptDriverLibManObject.ScriptManagedLibraryReference", true));

                    AssertTypeGuid(Assembly.LoadFrom(tcoPath).GetType("_3S.CoDeSys.TaskConfigObject.TaskConfigObject", true), CodesysOperations.TaskConfigTypeGuid, root);
                    var toAsm = Assembly.LoadFrom(toPath);
                    var taskObjType = toAsm.GetType("_3S.CoDeSys.TaskObject.TaskObject", true);
                    AssertTypeGuid(taskObjType, CodesysOperations.TaskObjectTypeGuid, root);
                    Assert.IsNotNull(taskObjType.GetProperty("POUs"), $"TaskObject.POUs missing in {root}");
                    var pouListType = toAsm.GetType("_3S.CoDeSys.TaskObject.PouObjectList", true);
                    Assert.IsNotNull(pouListType.GetMethod("Remove", BindingFlags.Public | BindingFlags.Instance), $"PouObjectList.Remove missing in {root}");
                    AssertTypeGuid(Assembly.LoadFrom(lmoPath).GetType("_3S.CoDeSys.LibManObject.LibManObject", true), CodesysOperations.LibManTypeGuid, root);

                    checkedCount++;
                }
                finally
                {
                    AppDomain.CurrentDomain.AssemblyResolve -= resolver;
                }
            }

            Console.WriteLine($"    (Verified TaskConfig/LibMan real-DLL contract across {checkedCount} CODESYS installation(s))");
        }

        private static void AssertTypeGuid(Type type, Guid expected, string root)
        {
            Guid found = Guid.Empty;
            foreach (var attr in type.GetCustomAttributesData())
            {
                if (attr.AttributeType.Name == "TypeGuidAttribute" && attr.ConstructorArguments.Count > 0)
                {
                    Guid.TryParse(attr.ConstructorArguments[0].Value?.ToString(), out found);
                }
            }
            Assert.AreEqual(expected, found, $"TypeGuid mismatch for {type.FullName} in {root}");
        }
    }
}
