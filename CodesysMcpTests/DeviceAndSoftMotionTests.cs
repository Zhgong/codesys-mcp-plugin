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
    public class DeviceContractVerifier : MarshalByRefObject
    {
        public string VerifyInstallation(string root)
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
                if (dllMap.TryGetValue("ScriptEngine3", out string sePath))
                {
                    var seAsm = Assembly.LoadFrom(sePath);
                    var devObj = seAsm.GetType("_3S.CoDeSys.ScriptEngine.BasicFunctionality.IScriptDeviceObject", true);
                    if (devObj.GetMethod("add", new[] { typeof(string), typeof(int), typeof(string), typeof(string), typeof(string) }) == null)
                        throw new Exception($"IScriptDeviceObject.add missing in {sePath}");
                    if (devObj.GetMethod("unplug", Type.EmptyTypes) == null)
                        throw new Exception($"IScriptDeviceObject.unplug missing in {sePath}");
                    if (devObj.GetMethod("get_device_identification", Type.EmptyTypes) == null)
                        throw new Exception($"IScriptDeviceObject.get_device_identification missing in {sePath}");

                    var devObj3 = seAsm.GetType("_3S.CoDeSys.ScriptEngine.BasicFunctionality.IScriptDeviceObject3", true);
                    if (devObj3.GetProperty("device_parameters") == null)
                        throw new Exception($"IScriptDeviceObject3.device_parameters missing in {sePath}");
                    if (devObj3.GetProperty("connectors") == null)
                        throw new Exception($"IScriptDeviceObject3.connectors missing in {sePath}");

                    var connIface = seAsm.GetType("_3S.CoDeSys.ScriptEngine.BasicFunctionality.IScriptConnector", true);
                    if (connIface.GetProperty("host_parameters") == null)
                        throw new Exception($"IScriptConnector.host_parameters missing in {sePath}");

                    if (seAsm.GetType("_3S.CoDeSys.ScriptEngine.BasicFunctionality.IScriptDeviceParameterSet", false) == null)
                        throw new Exception($"IScriptDeviceParameterSet missing in {sePath}");
                    if (seAsm.GetType("_3S.CoDeSys.ScriptEngine.BasicFunctionality.IScriptDeviceParameter", false) == null)
                        throw new Exception($"IScriptDeviceParameter missing in {sePath}");
                    if (seAsm.GetType("_3S.CoDeSys.ScriptEngine.BasicFunctionality.IScriptCompoundDataElement", false) == null)
                        throw new Exception($"IScriptCompoundDataElement missing in {sePath}");
                    var valData = seAsm.GetType("_3S.CoDeSys.ScriptEngine.BasicFunctionality.IScriptValueDataElement", true);
                    if (valData.GetProperty("value") == null)
                        throw new Exception($"IScriptValueDataElement.value missing in {sePath}");
                    if (seAsm.GetType("_3S.CoDeSys.ScriptEngine.BasicFunctionality.IScriptRangeDataElement", false) == null)
                        throw new Exception($"IScriptRangeDataElement missing in {sePath}");
                    if (seAsm.GetType("_3S.CoDeSys.ScriptEngine.BasicFunctionality.IScriptEnumerationDataElement", false) == null)
                        throw new Exception($"IScriptEnumerationDataElement missing in {sePath}");
                    if (seAsm.GetType("_3S.CoDeSys.ScriptEngine.BasicFunctionality.IScriptDeviceRepository", false) == null)
                        throw new Exception($"IScriptDeviceRepository missing in {sePath}");
                }

                if (!dllMap.TryGetValue("ScriptDriverDeviceObject.plugin", out string devDrvPath))
                    return $"SKIP: ScriptDriverDeviceObject.plugin.dll not found under {root}";

                var devAsm = Assembly.LoadFrom(devDrvPath);
                var repoType = devAsm.GetType("_3S.CoDeSys.ScriptDriverDeviceObject.ScriptDeviceRepository", true);
                bool hasRepoCtor = repoType.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                    .Any(c =>
                    {
                        var ps = c.GetParameters();
                        return ps.Length == 1 && ps[0].ParameterType.Name == "IScriptExecutor";
                    });
                if (!hasRepoCtor) throw new Exception($"ScriptDeviceRepository(IScriptExecutor) missing in {devDrvPath}");

                var baseObjType = devAsm.GetType("_3S.CoDeSys.ScriptDriverDeviceObject.ScriptCommonBaseObject", true);
                if (baseObjType.GetMethod("add", new[] { typeof(string), typeof(int), typeof(string), typeof(string), typeof(string) }) == null)
                    throw new Exception($"ScriptCommonBaseObject.add(string,int,string,string,string) missing in {devDrvPath}");
                if (baseObjType.GetMethod("unplug", Type.EmptyTypes) == null)
                    throw new Exception($"ScriptCommonBaseObject.unplug() missing in {devDrvPath}");

                var valParamType = devAsm.GetType("_3S.CoDeSys.ScriptDriverDeviceObject.ScriptValueDeviceParameter", true);
                if (!valParamType.GetInterfaces().Any(i => i.Name == "IScriptValueDataElement"))
                    throw new Exception($"ScriptValueDeviceParameter does not implement IScriptValueDataElement in {devDrvPath}");

                var cmpParamType = devAsm.GetType("_3S.CoDeSys.ScriptDriverDeviceObject.ScriptCompoundDeviceParameter", true);
                if (!cmpParamType.GetInterfaces().Any(i => i.Name == "IScriptCompoundDataElement"))
                    throw new Exception($"ScriptCompoundDeviceParameter does not implement IScriptCompoundDataElement in {devDrvPath}");

                string smVer = "none";
                if (dllMap.TryGetValue("ScriptDriverSoftMotion.plugin", out string smDrvPath))
                {
                    var smDrvAsm = Assembly.LoadFrom(smDrvPath);
                    smVer = smDrvAsm.GetName().Version.ToString();
                    var metricsType = smDrvAsm.GetType("_3S.CoDeSys.ScriptDriverSoftMotion.ScriptSoftMotionMetricsProvider", true);
                    bool hasMetricsCtor = metricsType.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                        .Any(c =>
                        {
                            var ps = c.GetParameters();
                            return ps.Length == 1 && ps[0].ParameterType.Name == "IScriptExecutor";
                        });
                    if (!hasMetricsCtor) throw new Exception($"ScriptSoftMotionMetricsProvider(IScriptExecutor) missing in {smDrvPath}");

                    if (smDrvAsm.GetName().Version >= new Version(4, 20, 0, 0))
                    {
                        var settingsType = smDrvAsm.GetType("_3S.CoDeSys.ScriptDriverSoftMotion.ScriptSoftMotionPLCSettingsProvider", true);
                        if (settingsType.GetConstructor(Type.EmptyTypes) == null)
                            throw new Exception($"ScriptSoftMotionPLCSettingsProvider() missing in {smDrvPath}");
                        foreach (var mName in new[] { "is_softmotion_enabled", "can_enable_softmotion", "can_disable_softmotion", "enable_softmotion", "disable_softmotion" })
                        {
                            if (settingsType.GetMethod(mName) == null)
                                throw new Exception($"ScriptSoftMotionPLCSettingsProvider.{mName} missing in {smDrvPath}");
                        }
                    }
                }

                if (dllMap.TryGetValue("SoftMotion.plugin", out string smPluginPath))
                {
                    var smPluginAsm = Assembly.LoadFrom(smPluginPath);
                    var plcSettingsType = smPluginAsm.GetType("_3S.CoDeSys.SoftMotion.SoftMotionPLCSettings", true);
                    var getStatus = plcSettingsType.GetMethod("GetStatus", BindingFlags.Static | BindingFlags.Public);
                    if (getStatus == null || getStatus.GetParameters().Length != 1)
                        throw new Exception($"SoftMotionPLCSettings.GetStatus(IDeviceObject5) missing in {smPluginPath}");

                    var chType = smPluginAsm.GetType("_3S.CoDeSys.SoftMotion.CH", true);
                    if (chType.GetMethod("EnableSoftMotion", BindingFlags.Static | BindingFlags.Public) == null)
                        throw new Exception($"CH.EnableSoftMotion missing in {smPluginPath}");
                    if (chType.GetMethod("DisableSoftMotion", BindingFlags.Static | BindingFlags.Public) == null)
                        throw new Exception($"CH.DisableSoftMotion missing in {smPluginPath}");
                }

                return $"OK (DeviceObjectDrv={devAsm.GetName().Version}, SoftMotionDrv={smVer})";
            }
            finally
            {
                AppDomain.CurrentDomain.AssemblyResolve -= resolver;
            }
        }
    }

    public class DeviceAndSoftMotionTests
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
        public void TestNormalizeSoftMotionActionAndVersionSorting()
        {
            Assert.AreEqual("status", CodesysOperations.NormalizeSoftMotionAction(null));
            Assert.AreEqual("status", CodesysOperations.NormalizeSoftMotionAction("  "));
            Assert.AreEqual("status", CodesysOperations.NormalizeSoftMotionAction("STATUS"));
            Assert.AreEqual("enable", CodesysOperations.NormalizeSoftMotionAction("Enable"));
            Assert.AreEqual("disable", CodesysOperations.NormalizeSoftMotionAction("disable"));

            bool threw = false;
            try { CodesysOperations.NormalizeSoftMotionAction("toggle"); }
            catch (ArgumentException) { threw = true; }
            Assert.IsTrue(threw, "Invalid SoftMotion action should throw ArgumentException");

            Assert.AreEqual("4.20.2.0", CodesysOperations.SelectLatestDeviceVersion(new[] { "4.17.0.0", "4.18.0.0", "4.20.2.0", "*" }));
            Assert.AreEqual("3.5.22.20", CodesysOperations.SelectLatestDeviceVersion(new[] { "3.5.19.0", "3.5.22.20", "3.5.20.50" }));
            Assert.IsNull(CodesysOperations.SelectLatestDeviceVersion(new[] { "", "*" }));
        }

        [TestMethod]
        public void TestParameterResolutionAndAmbiguity()
        {
            var entries = new[]
            {
                new { Path = "AXIS_REF", Name = "AXIS_REF", Ident = "AXIS_REF", Id = 1001L, Top = true },
                new { Path = "AXIS_REF.fSWLimitPositive", Name = "fSWLimitPositive", Ident = "fSWLimitPositive", Id = 1001L, Top = false },
                new { Path = "AXIS_REF.fSWLimitNegative", Name = "fSWLimitNegative", Ident = "fSWLimitNegative", Id = 1001L, Top = false },
                new { Path = "AXIS_REF.bEnable", Name = "bEnable", Ident = "bEnable", Id = 1001L, Top = false },
                new { Path = "EXTRA_CFG.bEnable", Name = "bEnable", Ident = "bEnable", Id = 2002L, Top = false },
                new { Path = "CycleTime", Name = "CycleTime", Ident = "CycleTime", Id = 3003L, Top = true }
            };

            Assert.IsTrue(CodesysOperations.ResolveDeviceParameterTarget(
                entries, e => e.Path, e => e.Name, e => e.Ident, e => e.Id, e => e.Top,
                "axis_ref.fswlimitpositive", out var m1, out _));
            Assert.AreEqual("AXIS_REF.fSWLimitPositive", m1.Path);

            Assert.IsTrue(CodesysOperations.ResolveDeviceParameterTarget(
                entries, e => e.Path, e => e.Name, e => e.Ident, e => e.Id, e => e.Top,
                "1001", out var m2, out _));
            Assert.AreEqual("AXIS_REF", m2.Path);

            Assert.IsTrue(CodesysOperations.ResolveDeviceParameterTarget(
                entries, e => e.Path, e => e.Name, e => e.Ident, e => e.Id, e => e.Top,
                "CycleTime", out var m3, out _));
            Assert.AreEqual("CycleTime", m3.Path);

            Assert.IsTrue(CodesysOperations.ResolveDeviceParameterTarget(
                entries, e => e.Path, e => e.Name, e => e.Ident, e => e.Id, e => e.Top,
                "fSWLimitNegative", out var m4, out _));
            Assert.AreEqual("AXIS_REF.fSWLimitNegative", m4.Path);

            Assert.IsFalse(CodesysOperations.ResolveDeviceParameterTarget(
                entries, e => e.Path, e => e.Name, e => e.Ident, e => e.Id, e => e.Top,
                "bEnable", out _, out var ambigErr));
            Assert.Contains("ambiguous", ambigErr);
            Assert.Contains("AXIS_REF.bEnable", ambigErr);
            Assert.Contains("EXTRA_CFG.bEnable", ambigErr);

            Assert.IsFalse(CodesysOperations.ResolveDeviceParameterTarget(
                entries, e => e.Path, e => e.Name, e => e.Ident, e => e.Id, e => e.Top,
                "NoSuchParam", out _, out var notFoundErr));
            Assert.Contains("not found", notFoundErr);

            // HostParameterSet section-prefix resolution (e.g. SM_Drive_Virtual AXIS_REF: Standard)
            var hostEntries = new[]
            {
                new { Path = "fSWLimitPositive", Name = "fSWLimitPositive", Ident = "fSWLimitPositive", Id = 1200L, Top = true, Section = "AXIS_REF: Standard" },
                new { Path = "bSWLimitEnable", Name = "bSWLimitEnable", Ident = "bSWLimitEnable", Id = 1205L, Top = true, Section = "AXIS_REF: Standard" }
            };
            Assert.IsTrue(CodesysOperations.ResolveDeviceParameterTarget(
                hostEntries, e => e.Path, e => e.Name, e => e.Ident, e => e.Id, e => e.Top,
                "AXIS_REF.fSWLimitPositive", out var hm1, out _, e => e.Section));
            Assert.AreEqual(1200L, hm1.Id);
            Assert.IsTrue(CodesysOperations.ResolveDeviceParameterTarget(
                hostEntries, e => e.Path, e => e.Name, e => e.Ident, e => e.Id, e => e.Top,
                "1200", out var hm2, out _, e => e.Section));
            Assert.AreEqual("fSWLimitPositive", hm2.Name);
            Assert.IsTrue(CodesysOperations.ResolveDeviceParameterTarget(
                hostEntries, e => e.Path, e => e.Name, e => e.Ident, e => e.Id, e => e.Top,
                "fSWLimitPositive", out var hm3, out _, e => e.Section));
            Assert.AreEqual(1200L, hm3.Id);
            Assert.IsFalse(CodesysOperations.ResolveDeviceParameterTarget(
                hostEntries, e => e.Path, e => e.Name, e => e.Ident, e => e.Id, e => e.Top,
                "OTHER.fSWLimitPositive", out _, out _, e => e.Section));

            // SoftMotion metrics sentinel validation
            Assert.IsFalse(CodesysOperations.IsValidSoftMotionMetricCount(int.MaxValue));
            Assert.IsFalse(CodesysOperations.IsValidSoftMotionMetricCount(-1));
            Assert.IsTrue(CodesysOperations.IsValidSoftMotionMetricCount(0));
            Assert.IsTrue(CodesysOperations.IsValidSoftMotionMetricCount(3));
        }

        [TestMethod]
        public void TestNormalizeParameterValueAndFiltering()
        {
            Assert.AreEqual("TRUE", CodesysOperations.NormalizeDeviceParameterValue(true));
            Assert.AreEqual("FALSE", CodesysOperations.NormalizeDeviceParameterValue(false));
            Assert.AreEqual("25.5", CodesysOperations.NormalizeDeviceParameterValue(25.5));
            Assert.AreEqual("1", CodesysOperations.NormalizeDeviceParameterValue(1));
            Assert.AreEqual("hello", CodesysOperations.NormalizeDeviceParameterValue("hello"));
            Assert.AreEqual("", CodesysOperations.NormalizeDeviceParameterValue(null));

            var sample = new DeviceParameterInfo
            {
                id = 4201,
                name = "fSWLimitPositive",
                identifier = "fSWLimitPositive",
                path = "AXIS_REF.fSWLimitPositive",
                visibleName = "Positive SW Limit",
                section = "SoftMotion"
            };
            Assert.IsTrue(CodesysOperations.MatchesDeviceParameterFilter(sample, null));
            Assert.IsTrue(CodesysOperations.MatchesDeviceParameterFilter(sample, "swlimit"));
            Assert.IsTrue(CodesysOperations.MatchesDeviceParameterFilter(sample, "softmotion"));
            Assert.IsTrue(CodesysOperations.MatchesDeviceParameterFilter(sample, "4201"));
            Assert.IsFalse(CodesysOperations.MatchesDeviceParameterFilter(sample, "velocity"));
        }

        [TestMethod]
        public void TestDeviceAndSoftMotionOfflineValidationAndReadOnly()
        {
            // Validation errors
            Assert.IsTrue(IsToolError(Call("{\"jsonrpc\":\"2.0\",\"id\":901,\"method\":\"tools/call\",\"params\":{\"name\":\"configure_softmotion\",\"arguments\":{\"action\":\"bad\"}}}")));
            Assert.IsTrue(IsToolError(Call("{\"jsonrpc\":\"2.0\",\"id\":902,\"method\":\"tools/call\",\"params\":{\"name\":\"add_device\",\"arguments\":{\"name\":\"A\",\"type\":1024,\"id\":\"FFFF 0001\"}}}")));
            Assert.IsTrue(IsToolError(Call("{\"jsonrpc\":\"2.0\",\"id\":903,\"method\":\"tools/call\",\"params\":{\"name\":\"add_device\",\"arguments\":{\"parent\":\"Pool\",\"type\":1024,\"id\":\"FFFF 0001\"}}}")));
            Assert.IsTrue(IsToolError(Call("{\"jsonrpc\":\"2.0\",\"id\":904,\"method\":\"tools/call\",\"params\":{\"name\":\"add_device\",\"arguments\":{\"parent\":\"Pool\",\"name\":\"A\",\"id\":\"FFFF 0001\"}}}")));
            Assert.IsTrue(IsToolError(Call("{\"jsonrpc\":\"2.0\",\"id\":905,\"method\":\"tools/call\",\"params\":{\"name\":\"add_device\",\"arguments\":{\"parent\":\"Pool\",\"name\":\"A\",\"type\":0,\"id\":\"FFFF 0001\"}}}")));
            Assert.IsTrue(IsToolError(Call("{\"jsonrpc\":\"2.0\",\"id\":906,\"method\":\"tools/call\",\"params\":{\"name\":\"add_device\",\"arguments\":{\"parent\":\"Pool\",\"name\":\"A\",\"type\":1024}}}")));
            Assert.IsTrue(IsToolError(Call("{\"jsonrpc\":\"2.0\",\"id\":907,\"method\":\"tools/call\",\"params\":{\"name\":\"remove_device\",\"arguments\":{}}}")));
            Assert.IsTrue(IsToolError(Call("{\"jsonrpc\":\"2.0\",\"id\":908,\"method\":\"tools/call\",\"params\":{\"name\":\"get_device_parameters\",\"arguments\":{}}}")));
            Assert.IsTrue(IsToolError(Call("{\"jsonrpc\":\"2.0\",\"id\":909,\"method\":\"tools/call\",\"params\":{\"name\":\"set_device_parameters\",\"arguments\":{\"device_name\":\"Axis_Pin1\"}}}")));
            Assert.IsTrue(IsToolError(Call("{\"jsonrpc\":\"2.0\",\"id\":910,\"method\":\"tools/call\",\"params\":{\"name\":\"set_device_parameters\",\"arguments\":{\"device_name\":\"Axis_Pin1\",\"parameters\":{}}}}")));

            // Graceful no-project responses
            Assert.IsFalse(Convert.ToBoolean(ParseToolPayload(Call("{\"jsonrpc\":\"2.0\",\"id\":911,\"method\":\"tools/call\",\"params\":{\"name\":\"configure_softmotion\",\"arguments\":{\"action\":\"status\"}}}"))["success"]));
            Assert.IsFalse(Convert.ToBoolean(ParseToolPayload(Call("{\"jsonrpc\":\"2.0\",\"id\":912,\"method\":\"tools/call\",\"params\":{\"name\":\"add_device\",\"arguments\":{\"parent\":\"SoftMotion General Axis Pool\",\"name\":\"Axis_Pin1\",\"type\":1024,\"id\":\"FFFF 0001\"}}}"))["success"]));
            Assert.IsFalse(Convert.ToBoolean(ParseToolPayload(Call("{\"jsonrpc\":\"2.0\",\"id\":913,\"method\":\"tools/call\",\"params\":{\"name\":\"remove_device\",\"arguments\":{\"name\":\"Axis_Pin1\"}}}"))["success"]));
            Assert.IsFalse(Convert.ToBoolean(ParseToolPayload(Call("{\"jsonrpc\":\"2.0\",\"id\":914,\"method\":\"tools/call\",\"params\":{\"name\":\"get_device_parameters\",\"arguments\":{\"device_name\":\"Device\"}}}"))["success"]));
            Assert.IsFalse(Convert.ToBoolean(ParseToolPayload(Call("{\"jsonrpc\":\"2.0\",\"id\":915,\"method\":\"tools/call\",\"params\":{\"name\":\"set_device_parameters\",\"arguments\":{\"device_name\":\"Axis_Pin1\",\"parameters\":{\"AXIS_REF.fSWLimitPositive\":\"25.0\"}}}}"))["success"]));

            // Aliases
            var reg = McpServer.GetRegisteredToolNames();
            Assert.Contains("configure_softmotion", McpFeedbackHelper.SuggestClosestTool("enable_softmotion", reg));
            Assert.Contains("add_device", McpFeedbackHelper.SuggestClosestTool("add_virtual_axis", reg));
            Assert.Contains("remove_device", McpFeedbackHelper.SuggestClosestTool("delete_device", reg));
            Assert.Contains("get_device_parameters", McpFeedbackHelper.SuggestClosestTool("read_device_parameters", reg));
            Assert.Contains("set_device_parameters", McpFeedbackHelper.SuggestClosestTool("write_device_parameters", reg));

            // Read-only mode rules
            Assert.IsTrue(McpServer.IsToolAllowedInReadOnlyMode("get_device_parameters", new Dictionary<string, object>(), out _, out _));
            Assert.IsTrue(McpServer.IsToolAllowedInReadOnlyMode("configure_softmotion", new Dictionary<string, object>(), out _, out _));
            Assert.IsTrue(McpServer.IsToolAllowedInReadOnlyMode("configure_softmotion", new Dictionary<string, object> { { "action", "status" } }, out _, out _));
            Assert.IsFalse(McpServer.IsToolAllowedInReadOnlyMode("configure_softmotion", new Dictionary<string, object> { { "action", "enable" } }, out _, out _));
            Assert.IsFalse(McpServer.IsToolAllowedInReadOnlyMode("configure_softmotion", new Dictionary<string, object> { { "action", "disable" } }, out _, out _));
            Assert.IsFalse(McpServer.IsToolAllowedInReadOnlyMode("add_device", new Dictionary<string, object>(), out _, out _));
            Assert.IsFalse(McpServer.IsToolAllowedInReadOnlyMode("remove_device", new Dictionary<string, object>(), out _, out _));
            Assert.IsFalse(McpServer.IsToolAllowedInReadOnlyMode("set_device_parameters", new Dictionary<string, object>(), out _, out _));
        }

        [TestMethod]
        public void TestDeviceAndSoftMotionRealDllContractIfInstalled()
        {
            // Isolated AppDomain per installed CODESYS root so SP20 and SP22 DLLs never collide,
            // and so CI runners without DeviceObject.dll skip cleanly.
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
                var setup = new AppDomainSetup { ApplicationBase = AppDomain.CurrentDomain.BaseDirectory };
                var childDomain = AppDomain.CreateDomain("DeviceContract_" + checkedCount, null, setup);
                try
                {
                    var verifier = (DeviceContractVerifier)childDomain.CreateInstanceAndUnwrap(
                        typeof(DeviceContractVerifier).Assembly.FullName,
                        typeof(DeviceContractVerifier).FullName);
                    string summary = verifier.VerifyInstallation(root);
                    Console.WriteLine($"    [{Path.GetFileName(Path.GetDirectoryName(root))}] {summary}");
                    Assert.IsTrue(summary.StartsWith("OK", StringComparison.Ordinal), $"Contract check failed for {root}: {summary}");
                    checkedCount++;
                }
                finally
                {
                    AppDomain.Unload(childDomain);
                }
            }

            Console.WriteLine($"    (Verified Device & SoftMotion real-DLL contract across {checkedCount} isolated AppDomain(s))");
        }
    }
}
