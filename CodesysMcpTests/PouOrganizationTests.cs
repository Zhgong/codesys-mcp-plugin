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
    public class PouOrganizationTests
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

        private bool IsToolError(Dictionary<string, object> res)
        {
            var result = res["result"] as Dictionary<string, object>;
            return result != null && result.ContainsKey("isError") && Convert.ToBoolean(result["isError"]);
        }

        [TestMethod]
        public void TestIsValidIecIdentifier()
        {
            Assert.IsTrue(CodesysOperations.IsValidIecIdentifier("PRG_Main"));
            Assert.IsTrue(CodesysOperations.IsValidIecIdentifier("_Helper123"));
            Assert.IsTrue(CodesysOperations.IsValidIecIdentifier("FB_ServoAxis"));
            Assert.IsFalse(CodesysOperations.IsValidIecIdentifier(""));
            Assert.IsFalse(CodesysOperations.IsValidIecIdentifier("   "));
            Assert.IsFalse(CodesysOperations.IsValidIecIdentifier(null));
            Assert.IsFalse(CodesysOperations.IsValidIecIdentifier("123Invalid"));
            Assert.IsFalse(CodesysOperations.IsValidIecIdentifier("Bad Name"));
            Assert.IsFalse(CodesysOperations.IsValidIecIdentifier("Bad-Name"));
            Assert.IsFalse(CodesysOperations.IsValidIecIdentifier("A.B"));
        }

        [TestMethod]
        public void TestIsPouPoolRootPath()
        {
            Assert.IsTrue(CodesysOperations.IsPouPoolRootPath("POUs", out string sub));
            Assert.AreEqual(string.Empty, sub);
            Assert.IsTrue(CodesysOperations.IsPouPoolRootPath("pous", out sub));
            Assert.AreEqual(string.Empty, sub);
            Assert.IsTrue(CodesysOperations.IsPouPoolRootPath("POUs/", out sub));
            Assert.AreEqual(string.Empty, sub);
            Assert.IsTrue(CodesysOperations.IsPouPoolRootPath("POUs\\", out sub));
            Assert.AreEqual(string.Empty, sub);
            Assert.IsTrue(CodesysOperations.IsPouPoolRootPath("POUs/01_Types", out sub));
            Assert.AreEqual("01_Types", sub);
            Assert.IsTrue(CodesysOperations.IsPouPoolRootPath("pous\\01_Types\\Sub", out sub));
            Assert.AreEqual("01_Types/Sub", sub);
            Assert.IsTrue(CodesysOperations.IsPouPoolRootPath("POUs.01_Types", out sub));
            Assert.AreEqual("01_Types", sub);
            Assert.IsTrue(CodesysOperations.IsPouPoolRootPath("POUs/01_Types/", out sub));
            Assert.AreEqual("01_Types", sub);

            Assert.IsFalse(CodesysOperations.IsPouPoolRootPath(null, out sub));
            Assert.IsFalse(CodesysOperations.IsPouPoolRootPath("", out sub));
            Assert.IsFalse(CodesysOperations.IsPouPoolRootPath("   ", out sub));
            Assert.IsFalse(CodesysOperations.IsPouPoolRootPath("Application", out sub));
            Assert.IsFalse(CodesysOperations.IsPouPoolRootPath("Application/POUs", out sub));
            Assert.IsFalse(CodesysOperations.IsPouPoolRootPath("POUsExtra", out sub));
            Assert.IsFalse(CodesysOperations.IsPouPoolRootPath("MyPOUs/01_Types", out sub));
        }

        [TestMethod]
        public void TestNormalizeApplicationSubPath()
        {
            Assert.AreEqual(string.Empty, CodesysOperations.NormalizeApplicationSubPath("Application", "Application"));
            Assert.AreEqual("Programs", CodesysOperations.NormalizeApplicationSubPath("Application/Programs", "Application"));
            Assert.AreEqual("Visualizations/Pages", CodesysOperations.NormalizeApplicationSubPath("Application\\Visualizations\\Pages", "Application"));
            Assert.AreEqual("Programs", CodesysOperations.NormalizeApplicationSubPath("Programs", "Application"));
            Assert.AreEqual("ApplicationExtra/Sub", CodesysOperations.NormalizeApplicationSubPath("ApplicationExtra/Sub", "Application"));
            Assert.AreEqual("Drivers", CodesysOperations.NormalizeApplicationSubPath("MyApp/Drivers", "MyApp"));
        }

        [TestMethod]
        public void TestIsProtectedRootObjectName()
        {
            Assert.IsTrue(CodesysOperations.IsProtectedRootObjectName("Device"));
            Assert.IsTrue(CodesysOperations.IsProtectedRootObjectName("application"));
            Assert.IsTrue(CodesysOperations.IsProtectedRootObjectName("Plc Logic"));
            Assert.IsTrue(CodesysOperations.IsProtectedRootObjectName("POUs"));
            Assert.IsTrue(CodesysOperations.IsProtectedRootObjectName("pous"));
            Assert.IsTrue(CodesysOperations.IsProtectedRootObjectName("Taskkonfiguration"));
            Assert.IsTrue(CodesysOperations.IsProtectedRootObjectName("Visualization Manager"));
            Assert.IsTrue(CodesysOperations.IsProtectedRootObjectName("Project Settings"));
            Assert.IsFalse(CodesysOperations.IsProtectedRootObjectName("PRG_Main"));
            Assert.IsFalse(CodesysOperations.IsProtectedRootObjectName("FB_Motor"));
            Assert.IsFalse(CodesysOperations.IsProtectedRootObjectName("_MatrixFolder"));
        }

        [TestMethod]
        public void TestIsCyclicMovePath()
        {
            Assert.IsTrue(CodesysOperations.IsCyclicMovePath("FolderA", "FolderA"));
            Assert.IsTrue(CodesysOperations.IsCyclicMovePath("FolderA", "FolderA/Sub"));
            Assert.IsTrue(CodesysOperations.IsCyclicMovePath("folderA", "FolderA\\Sub\\Deep"));
            Assert.IsTrue(CodesysOperations.IsCyclicMovePath("01_Types", "01_Types/Sub"));
            Assert.IsFalse(CodesysOperations.IsCyclicMovePath("01_Types/Sub", "POUs"));
            Assert.IsFalse(CodesysOperations.IsCyclicMovePath("FolderA", "FolderB"));
            Assert.IsFalse(CodesysOperations.IsCyclicMovePath("FolderA", "FolderAB"));
            Assert.IsFalse(CodesysOperations.IsCyclicMovePath("FolderA/PRG_Test", "FolderB"));
        }

        [TestMethod]
        public void TestMovePouAndRenamePouValidation()
        {
            // Missing target_folder
            Assert.IsTrue(IsToolError(Call("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"tools/call\",\"params\":{\"name\":\"move_pou\",\"arguments\":{\"name\":\"PRG_A\"}}}")));
            // Missing name/names
            Assert.IsTrue(IsToolError(Call("{\"jsonrpc\":\"2.0\",\"id\":2,\"method\":\"tools/call\",\"params\":{\"name\":\"move_pou\",\"arguments\":{\"target_folder\":\"Motion\"}}}")));
            // Protected root move
            Assert.IsTrue(IsToolError(Call("{\"jsonrpc\":\"2.0\",\"id\":3,\"method\":\"tools/call\",\"params\":{\"name\":\"move_pou\",\"arguments\":{\"name\":\"Application\",\"target_folder\":\"Motion\"}}}")));
            Assert.IsTrue(IsToolError(Call("{\"jsonrpc\":\"2.0\",\"id\":7,\"method\":\"tools/call\",\"params\":{\"name\":\"move_pou\",\"arguments\":{\"name\":\"POUs\",\"target_folder\":\"Motion\"}}}")));
            Assert.IsTrue(IsToolError(Call("{\"jsonrpc\":\"2.0\",\"id\":8,\"method\":\"tools/call\",\"params\":{\"name\":\"move_pou\",\"arguments\":{\"name\":\"Taskkonfiguration\",\"target_folder\":\"POUs\"}}}")));
            Assert.IsTrue(IsToolError(Call("{\"jsonrpc\":\"2.0\",\"id\":9,\"method\":\"tools/call\",\"params\":{\"name\":\"move_pou\",\"arguments\":{\"name\":\"Visualization Manager\",\"target_folder\":\"POUs\"}}}")));
            Assert.IsTrue(IsToolError(Call("{\"jsonrpc\":\"2.0\",\"id\":10,\"method\":\"tools/call\",\"params\":{\"name\":\"move_pou\",\"arguments\":{\"name\":\"Project Settings\",\"target_folder\":\"POUs\"}}}")));
            // Missing new_name
            Assert.IsTrue(IsToolError(Call("{\"jsonrpc\":\"2.0\",\"id\":4,\"method\":\"tools/call\",\"params\":{\"name\":\"rename_pou\",\"arguments\":{\"name\":\"PRG_A\"}}}")));
            // Invalid IEC identifier
            Assert.IsTrue(IsToolError(Call("{\"jsonrpc\":\"2.0\",\"id\":5,\"method\":\"tools/call\",\"params\":{\"name\":\"rename_pou\",\"arguments\":{\"name\":\"PRG_A\",\"new_name\":\"123 Bad\"}}}")));
            // Protected root rename
            Assert.IsTrue(IsToolError(Call("{\"jsonrpc\":\"2.0\",\"id\":6,\"method\":\"tools/call\",\"params\":{\"name\":\"rename_pou\",\"arguments\":{\"name\":\"Device\",\"new_name\":\"MyDevice\"}}}")));
        }

        private static string FindLibScriptEngine3()
        {
            string dir = AppDomain.CurrentDomain.BaseDirectory;
            for (int i = 0; i < 6 && !string.IsNullOrEmpty(dir); i++)
            {
                string candidate = Path.Combine(dir, "lib", "ScriptEngine3.dll");
                if (File.Exists(candidate)) return candidate;
                var parent = Directory.GetParent(dir);
                dir = parent != null ? parent.FullName : null;
            }
            return null;
        }

        private static void AssertScriptEngine3Contract(Assembly seAsm, string label)
        {
            Type proj6 = seAsm.GetType("_3S.CoDeSys.ScriptEngine.BasicFunctionality.IScriptProject6", false);
            Assert.IsNotNull(proj6, $"[{label}] IScriptProject6 must exist in ScriptEngine3.dll");
            Assert.IsNotNull(proj6.GetMethod("create_folder", new[] { typeof(string) }), $"[{label}] IScriptProject6.create_folder(string) missing");
            Assert.IsNotNull(proj6.GetMethod("create_folder", new[] { typeof(string), typeof(Guid) }), $"[{label}] IScriptProject6.create_folder(string, Guid) missing");

            Type objType = seAsm.GetType("_3S.CoDeSys.ScriptEngine.BasicFunctionality.IScriptObject", false);
            Type projType = seAsm.GetType("_3S.CoDeSys.ScriptEngine.BasicFunctionality.IScriptProject", false);
            Type extGeneric = seAsm.GetType("_3S.CoDeSys.ScriptEngine.IExtendedObject`1", false);
            Assert.IsNotNull(objType, $"[{label}] IScriptObject missing");
            Assert.IsNotNull(projType, $"[{label}] IScriptProject missing");
            Assert.IsNotNull(extGeneric, $"[{label}] IExtendedObject<T> missing");

            Type extObjParam = extGeneric.MakeGenericType(objType);
            Type extProjParam = extGeneric.MakeGenericType(projType);
            Assert.IsNotNull(objType.GetMethod("move", new[] { extObjParam, typeof(int) }), $"[{label}] IScriptObject.move(IExtendedObject<IScriptObject>, int) missing");
            Assert.IsNotNull(objType.GetMethod("move", new[] { extProjParam, typeof(int) }), $"[{label}] IScriptObject.move(IExtendedObject<IScriptProject>, int) missing");

            Type obj3Type = seAsm.GetType("_3S.CoDeSys.ScriptEngine.BasicFunctionality.IScriptObject3", false);
            Assert.IsNotNull(obj3Type, $"[{label}] IScriptObject3 missing");
            Assert.IsNotNull(obj3Type.GetMethod("create_folder", new[] { typeof(string) }), $"[{label}] IScriptObject3.create_folder(string) missing");

            Type iecCont = seAsm.GetType("_3S.CoDeSys.ScriptEngine.BasicFunctionality.IScriptIecLanguageObjectContainer", false);
            Assert.IsNotNull(iecCont, $"[{label}] IScriptIecLanguageObjectContainer missing");
            Assert.IsNotNull(iecCont.GetMethod("create_pou"), $"[{label}] create_pou missing");
            Assert.IsNotNull(iecCont.GetMethod("create_dut"), $"[{label}] create_dut missing");
            Assert.IsNotNull(iecCont.GetMethod("create_gvl"), $"[{label}] create_gvl missing");
            Assert.IsNotNull(iecCont.GetMethod("create_interface"), $"[{label}] create_interface missing");
        }

        [TestMethod]
        [STAThread]
        public void TestPouPoolScriptProjectContractIfInstalled()
        {
            int checkedCount = 0;

            string libSe = FindLibScriptEngine3();
            if (libSe != null)
            {
                AssertScriptEngine3Contract(Assembly.LoadFrom(libSe), "lib/ScriptEngine3.dll");
                checkedCount++;
            }

            var roots = new[] { @"C:\Program Files", @"C:\Program Files (x86)" };
            foreach (var root in roots)
            {
                if (!Directory.Exists(root)) continue;
                foreach (var dir in Directory.GetDirectories(root, "CODESYS*"))
                {
                    string commonDir = Path.Combine(dir, "CODESYS", "Common");
                    string sePath = Path.Combine(commonDir, "ScriptEngine3.dll");
                    if (!File.Exists(sePath)) continue;

                    string verLabel = Path.GetFileName(dir);
                    var resolving = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    ResolveEventHandler resolver = (s, e) =>
                    {
                        try
                        {
                            var req = new AssemblyName(e.Name);
                            if (!resolving.Add(req.Name)) return null;
                            try
                            {
                                string cand = Path.Combine(commonDir, req.Name + ".dll");
                                if (File.Exists(cand)) return Assembly.LoadFrom(cand);
                            }
                            finally
                            {
                                resolving.Remove(req.Name);
                            }
                        }
                        catch { }
                        return null;
                    };

                    AppDomain.CurrentDomain.AssemblyResolve += resolver;
                    try
                    {
                        Assembly seAsm = Assembly.LoadFrom(sePath);
                        AssertScriptEngine3Contract(seAsm, verLabel);
                        checkedCount++;

                        string pluginsDir = Path.Combine(dir, "CODESYS", "AdditionalFolders", "Default", "PlugIns");
                        if (!Directory.Exists(pluginsDir)) continue;
                        var driverFiles = Directory.GetFiles(pluginsDir, "ScriptDriverProjects.plugin.dll", SearchOption.AllDirectories);
                        if (driverFiles.Length == 0) continue;

                        Assembly drvAsm = Assembly.LoadFrom(driverFiles[0]);
                        Type sp = drvAsm.GetType("_3S.CoDeSys.ScriptDriverProjects.ScriptProject", false);
                        Assert.IsNotNull(sp, $"[{verLabel}] ScriptProject missing in ScriptDriverProjects.plugin.dll");
                        var spIfaces = sp.GetInterfaces();
                        Assert.IsTrue(spIfaces.Any(i => i.Name == "IScriptProject6"), $"[{verLabel}] ScriptProject must implement IScriptProject6");
                        Assert.IsTrue(spIfaces.Any(i => i.Name == "IScriptTreeObject"), $"[{verLabel}] ScriptProject must implement IScriptTreeObject");

                        Type rc = drvAsm.GetType("_3S.CoDeSys.ScriptDriverProjects.ScriptIecLanguageObjectContainerRoot", false);
                        Assert.IsNotNull(rc, $"[{verLabel}] ScriptIecLanguageObjectContainerRoot missing");
                        Assert.IsTrue(rc.GetInterfaces().Any(i => i.Name == "IScriptIecLanguageObjectContainer"), $"[{verLabel}] ScriptIecLanguageObjectContainerRoot must implement IScriptIecLanguageObjectContainer");

                        Type so = drvAsm.GetType("_3S.CoDeSys.ScriptDriverProjects.ScriptObject", false);
                        Assert.IsNotNull(so, $"[{verLabel}] ScriptObject missing");
                        var moveMethods = so.GetMethods().Where(m => m.Name == "move").ToList();
                        Assert.IsTrue(moveMethods.Count >= 2, $"[{verLabel}] ScriptObject must expose both move overloads");
                    }
                    finally
                    {
                        AppDomain.CurrentDomain.AssemblyResolve -= resolver;
                    }
                }
            }

            Assert.IsTrue(checkedCount > 0, "At least one ScriptEngine3.dll (lib or installed CODESYS) should have been verified.");
        }
    }
}
