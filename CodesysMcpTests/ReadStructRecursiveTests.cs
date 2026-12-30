using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using CodesysMcp;

namespace CodesysMcpTests
{
    public class ReadStructRecursiveTests
    {
        private class MockOnlineAppForStruct
        {
            public Dictionary<string, string> Values { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            public int BatchReadCallCount { get; private set; }
            public int SingleReadCallCount { get; private set; }
            public bool is_logged_in => true;

            public string read_value(string name)
            {
                SingleReadCallCount++;
                return Values.TryGetValue(name, out string v) ? v : "ERROR: not found";
            }

            public IList<string> read_values(string[] expressions)
            {
                BatchReadCallCount++;
                var list = new List<string>(expressions.Length);
                foreach (var e in expressions)
                {
                    list.Add(Values.TryGetValue(e, out string v) ? v : "ERROR: not found");
                }
                return list;
            }
        }

        private static Dictionary<string, string> BuildSampleUnitTestDeclarations()
        {
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["PRG_UnitTestRunner"] = @"
PROGRAM PRG_UnitTestRunner
VAR_OUTPUT
    stSummary : PlcUnit.ST_UnitTestSummary;
    aScores : ARRAY[0..2] OF INT;
    aMatrix : ARRAY[0..1, 0..1] OF INT;
    stDerived : ST_Derived;
END_VAR",
                ["ST_UnitTestSummary"] = @"
TYPE ST_UnitTestSummary :
STRUCT
    iTotal : INT;
    iPassed : INT;
    iFailed : INT;
    aSuites : ARRAY[1..4] OF ST_SuiteSummary;
END_STRUCT
END_TYPE",
                ["ST_SuiteSummary"] = @"
TYPE ST_SuiteSummary :
STRUCT
    sName : STRING(64);
    iTotal : INT;
    iPassed : INT;
    iFailed : INT;
    sFirstFail : STRING(80);
END_STRUCT
END_TYPE",
                ["ST_Base"] = @"
TYPE ST_Base :
STRUCT
    iId : INT;
    xValid : BOOL;
END_STRUCT
END_TYPE",
                ["ST_Derived"] = @"
TYPE ST_Derived EXTENDS ST_Base :
STRUCT
    rValue : REAL;
END_STRUCT
END_TYPE"
            };
        }

        [TestMethod]
        public void TestReadStructRecursive_NestedStructAndArrayOfStructs()
        {
            var decls = BuildSampleUnitTestDeclarations();
            var mockApp = new MockOnlineAppForStruct();
            mockApp.Values["PRG_UnitTestRunner.stSummary.iTotal"] = "INT#40";
            mockApp.Values["PRG_UnitTestRunner.stSummary.iPassed"] = "INT#39";
            mockApp.Values["PRG_UnitTestRunner.stSummary.iFailed"] = "INT#1";
            for (int i = 1; i <= 4; i++)
            {
                mockApp.Values[$"PRG_UnitTestRunner.stSummary.aSuites[{i}].sName"] = $"'Suite {i}'";
                mockApp.Values[$"PRG_UnitTestRunner.stSummary.aSuites[{i}].iTotal"] = "INT#10";
                mockApp.Values[$"PRG_UnitTestRunner.stSummary.aSuites[{i}].iPassed"] = i == 2 ? "INT#9" : "INT#10";
                mockApp.Values[$"PRG_UnitTestRunner.stSummary.aSuites[{i}].iFailed"] = i == 2 ? "INT#1" : "INT#0";
                mockApp.Values[$"PRG_UnitTestRunner.stSummary.aSuites[{i}].sFirstFail"] = i == 2 ? "'Assert failed'" : "''";
            }

            try
            {
                CodesysOnlineHelper.SetCachedOnlineAppForTesting(mockApp);
                CodesysOnlineHelper.DeclarationLookupOverrideForTesting = name => decls.TryGetValue(name, out string d) ? d : null;

                var res = CodesysOnlineHelper.ReadStruct("PRG_UnitTestRunner.stSummary");
                Assert.IsTrue(res.success, res.message);
                Assert.AreEqual("dut_ast", res.schemaSource);
                Assert.AreEqual("PlcUnit.ST_UnitTestSummary", res.typeName);
                Assert.IsFalse(res.truncated, "Expected untruncated snapshot");
                Assert.AreEqual(23, res.leafCount);
                Assert.AreEqual(1, mockApp.BatchReadCallCount, "All 23 leaves should be read in ONE single read_values batch");
                Assert.AreEqual("40", res.values["iTotal"]?.ToString());
                Assert.AreEqual("39", res.values["iPassed"]?.ToString());
                Assert.AreEqual("1", res.values["iFailed"]?.ToString());

                var suites = res.values["aSuites"] as List<object>;
                Assert.IsNotNull(suites, "aSuites should materialize as List<object>");
                Assert.AreEqual(4, suites.Count);

                var suite2 = suites[1] as Dictionary<string, object>;
                Assert.IsNotNull(suite2);
                Assert.AreEqual("'Suite 2'", suite2["sName"]?.ToString());
                Assert.AreEqual("9", suite2["iPassed"]?.ToString());
                Assert.AreEqual("1", suite2["iFailed"]?.ToString());
                Assert.AreEqual("'Assert failed'", suite2["sFirstFail"]?.ToString());
            }
            finally
            {
                CodesysOnlineHelper.DeclarationLookupOverrideForTesting = null;
                CodesysOnlineHelper.SetCachedOnlineAppForTesting(null);
            }
        }

        [TestMethod]
        public void TestReadStructRecursive_RootArrayAndExtendsAndMultiDim()
        {
            var decls = BuildSampleUnitTestDeclarations();
            var mockApp = new MockOnlineAppForStruct();
            mockApp.Values["PRG_UnitTestRunner.aScores[0]"] = "10";
            mockApp.Values["PRG_UnitTestRunner.aScores[1]"] = "20";
            mockApp.Values["PRG_UnitTestRunner.aScores[2]"] = "30";
            mockApp.Values["PRG_UnitTestRunner.aMatrix[0, 0]"] = "1";
            mockApp.Values["PRG_UnitTestRunner.aMatrix[0, 1]"] = "2";
            mockApp.Values["PRG_UnitTestRunner.aMatrix[1, 0]"] = "3";
            mockApp.Values["PRG_UnitTestRunner.aMatrix[1, 1]"] = "4";
            mockApp.Values["PRG_UnitTestRunner.stDerived.iId"] = "7";
            mockApp.Values["PRG_UnitTestRunner.stDerived.xValid"] = "TRUE";
            mockApp.Values["PRG_UnitTestRunner.stDerived.rValue"] = "REAL#3.5";

            try
            {
                CodesysOnlineHelper.SetCachedOnlineAppForTesting(mockApp);
                CodesysOnlineHelper.DeclarationLookupOverrideForTesting = name => decls.TryGetValue(name, out string d) ? d : null;

                // Root 1D array
                var arrRes = CodesysOnlineHelper.ReadStruct("PRG_UnitTestRunner.aScores");
                Assert.IsTrue(arrRes.success, arrRes.message);
                var arrList = arrRes.value as List<object>;
                Assert.IsNotNull(arrList);
                Assert.AreEqual(3, arrList.Count);
                Assert.AreEqual("20", arrList[1]?.ToString());

                // Root 2D array
                var matRes = CodesysOnlineHelper.ReadStruct("PRG_UnitTestRunner.aMatrix");
                Assert.IsTrue(matRes.success, matRes.message);
                var rows = matRes.value as List<object>;
                Assert.IsNotNull(rows);
                Assert.AreEqual(2, rows.Count);
                var row1 = rows[1] as List<object>;
                Assert.IsNotNull(row1);
                Assert.AreEqual("3", row1[0]?.ToString());
                Assert.AreEqual("4", row1[1]?.ToString());

                // STRUCT EXTENDS
                var derRes = CodesysOnlineHelper.ReadStruct("PRG_UnitTestRunner.stDerived");
                Assert.IsTrue(derRes.success, derRes.message);
                Assert.AreEqual("7", derRes.values["iId"]?.ToString());
                Assert.AreEqual("TRUE", derRes.values["xValid"]?.ToString());
                Assert.AreEqual("3.5", derRes.values["rValue"]?.ToString());
            }
            finally
            {
                CodesysOnlineHelper.DeclarationLookupOverrideForTesting = null;
                CodesysOnlineHelper.SetCachedOnlineAppForTesting(null);
            }
        }

        [TestMethod]
        public void TestReadStructRecursive_TruncationCapsMaxDepthMaxElementsMaxArrayLength()
        {
            var decls = BuildSampleUnitTestDeclarations();
            var mockApp = new MockOnlineAppForStruct();
            mockApp.Values["PRG_UnitTestRunner.stSummary.iTotal"] = "40";
            mockApp.Values["PRG_UnitTestRunner.stSummary.iPassed"] = "40";
            mockApp.Values["PRG_UnitTestRunner.stSummary.iFailed"] = "0";
            for (int i = 1; i <= 4; i++)
            {
                mockApp.Values[$"PRG_UnitTestRunner.stSummary.aSuites[{i}].sName"] = $"'S{i}'";
                mockApp.Values[$"PRG_UnitTestRunner.stSummary.aSuites[{i}].iTotal"] = "10";
                mockApp.Values[$"PRG_UnitTestRunner.stSummary.aSuites[{i}].iPassed"] = "10";
                mockApp.Values[$"PRG_UnitTestRunner.stSummary.aSuites[{i}].iFailed"] = "0";
                mockApp.Values[$"PRG_UnitTestRunner.stSummary.aSuites[{i}].sFirstFail"] = "''";
            }

            try
            {
                CodesysOnlineHelper.SetCachedOnlineAppForTesting(mockApp);
                CodesysOnlineHelper.DeclarationLookupOverrideForTesting = name => decls.TryGetValue(name, out string d) ? d : null;

                // max_depth=1
                var depthRes = CodesysOnlineHelper.ReadStruct("PRG_UnitTestRunner.stSummary", null, recursive: true, maxDepth: 1);
                Assert.IsTrue(depthRes.success);
                Assert.IsTrue(depthRes.truncated);
                Assert.IsTrue(depthRes.truncationReasons.Contains("max_depth"));
                Assert.IsTrue(depthRes.truncatedPaths.Contains("PRG_UnitTestRunner.stSummary.aSuites"));
                Assert.Contains("truncated", depthRes.values["aSuites"]?.ToString());

                // max_elements=5
                var elemRes = CodesysOnlineHelper.ReadStruct("PRG_UnitTestRunner.stSummary", null, recursive: true, maxDepth: 6, maxElements: 5);
                Assert.IsTrue(elemRes.success);
                Assert.IsTrue(elemRes.truncated);
                Assert.IsTrue(elemRes.truncationReasons.Contains("max_elements"));
                Assert.IsTrue(elemRes.leafCount <= 5, $"Expected leafCount <= 5, got {elemRes.leafCount}");

                // max_array_length=2
                var arrCapRes = CodesysOnlineHelper.ReadStruct("PRG_UnitTestRunner.stSummary", null, recursive: true, maxDepth: 6, maxElements: 500, maxArrayLength: 2);
                Assert.IsTrue(arrCapRes.success);
                Assert.IsTrue(arrCapRes.truncated);
                Assert.IsTrue(arrCapRes.truncationReasons.Contains("max_array_length"));
                Assert.IsTrue(arrCapRes.truncatedPaths.Contains("PRG_UnitTestRunner.stSummary.aSuites[3..4]"));
                var capSuites = arrCapRes.values["aSuites"] as List<object>;
                Assert.IsNotNull(capSuites);
                Assert.AreEqual(2, capSuites.Count);
            }
            finally
            {
                CodesysOnlineHelper.DeclarationLookupOverrideForTesting = null;
                CodesysOnlineHelper.SetCachedOnlineAppForTesting(null);
            }
        }

        [TestMethod]
        public void TestReadStructRecursive_ShallowModeAndExplicitMembersFilter()
        {
            var decls = BuildSampleUnitTestDeclarations();
            var mockApp = new MockOnlineAppForStruct();
            mockApp.Values["PRG_UnitTestRunner.stSummary.iTotal"] = "40";
            mockApp.Values["PRG_UnitTestRunner.stSummary.iPassed"] = "38";
            mockApp.Values["PRG_UnitTestRunner.stSummary.iFailed"] = "2";

            try
            {
                CodesysOnlineHelper.SetCachedOnlineAppForTesting(mockApp);
                CodesysOnlineHelper.DeclarationLookupOverrideForTesting = name => decls.TryGetValue(name, out string d) ? d : null;

                // recursive=false
                var shallowRes = CodesysOnlineHelper.ReadStruct("PRG_UnitTestRunner.stSummary", null, recursive: false);
                Assert.IsTrue(shallowRes.success);
                Assert.IsTrue(shallowRes.truncated);
                Assert.IsTrue(shallowRes.truncationReasons.Contains("non_recursive"));
                Assert.AreEqual("40", shallowRes.values["iTotal"]?.ToString());
                Assert.Contains("truncated", shallowRes.values["aSuites"]?.ToString());

                // members filter
                var filtRes = CodesysOnlineHelper.ReadStruct("PRG_UnitTestRunner.stSummary", new List<string> { "iTotal", "iPassed" }, recursive: true);
                Assert.IsTrue(filtRes.success);
                Assert.IsFalse(filtRes.truncated);
                Assert.AreEqual(2, filtRes.values.Count);
                Assert.AreEqual(2, filtRes.leafCount);
                Assert.AreEqual("40", filtRes.values["iTotal"]?.ToString());
                Assert.AreEqual("38", filtRes.values["iPassed"]?.ToString());
            }
            finally
            {
                CodesysOnlineHelper.DeclarationLookupOverrideForTesting = null;
                CodesysOnlineHelper.SetCachedOnlineAppForTesting(null);
            }
        }

        private interface IExplicitPropContract
        {
            string ExplicitName { get; }
        }

        private class ExplicitPropImpl : IExplicitPropContract
        {
            string IExplicitPropContract.ExplicitName => "ResolvedViaInterface";
        }

        [TestMethod]
        public void TestGetPropertyValueSafe_ResolvesExplicitInterfaceImplementation()
        {
            var impl = new ExplicitPropImpl();
            var val = CodesysOnlineHelper.GetPropertyValueSafe(impl, "ExplicitName");
            Assert.AreEqual("ResolvedViaInterface", val?.ToString());
        }

        private class LanguageModelContractProbe : MarshalByRefObject
        {
            public void VerifyRoot(string root)
            {
                var dllMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var dir in new[]
                {
                    Path.Combine(root, "Common"),
                    Path.Combine(root, "PlugIns"),
                    Path.Combine(root, "AdditionalFolders", "Default", "PlugIns")
                })
                {
                    if (!Directory.Exists(dir)) continue;
                    foreach (var f in Directory.GetFiles(dir, "*.dll", SearchOption.AllDirectories))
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

                const BindingFlags AllInst = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

                var sdoAsm = Assembly.LoadFrom(dllMap["ScriptDriverOnline.plugin"]);
                var onlineAppType = sdoAsm.GetType("_3S.CoDeSys.ScriptDriverOnline.OnlineApplication", true);
                var getVarRef = onlineAppType.GetMethod("GetOnlineVarRef", AllInst, null, new[] { typeof(string) }, null);
                if (getVarRef == null)
                    throw new InvalidOperationException($"Missing OnlineApplication.GetOnlineVarRef(string) in {root}");

                var varRefType = getVarRef.ReturnType;
                var exprProp = varRefType.GetProperty("Expression");
                if (exprProp == null)
                    throw new InvalidOperationException($"Missing IOnlineVarRef.Expression in {root}");

                var exprType = exprProp.PropertyType;
                if (exprType.GetProperty("Type") == null)
                    throw new InvalidOperationException($"Missing IExpression.Type in {root}");

                var compilerAsm = exprType.Assembly;
                var compiledType = compilerAsm.GetType("_3S.CoDeSys.Core.LanguageModel.ICompiledType", true);
                if (compiledType.GetProperty("BaseType") == null)
                    throw new InvalidOperationException($"Missing ICompiledType.BaseType in {root}");

                var iType = compilerAsm.GetType("_3S.CoDeSys.Core.LanguageModel.IType", true);
                if (iType.GetProperty("Class") == null)
                    throw new InvalidOperationException($"Missing IType.Class in {root}");

                var arrayDim = compilerAsm.GetType("_3S.CoDeSys.Core.LanguageModel.IArrayDimension", true);
                if (arrayDim.GetMethod("LowerBorderInt") == null || arrayDim.GetMethod("UpperBorderInt") == null)
                    throw new InvalidOperationException($"Missing IArrayDimension border methods in {root}");

                var compileCtx = compilerAsm.GetType("_3S.CoDeSys.Core.LanguageModel.ICompileContext", true);
                if (compileCtx.GetMethod("GetSignatureById") == null || compileCtx.GetMethod("CreateGlobalIScope") == null)
                    throw new InvalidOperationException($"Missing ICompileContext methods in {root}");

                var sigType = compilerAsm.GetType("_3S.CoDeSys.Core.LanguageModel.ISignature", true);
                foreach (var p in new[] { "POUType", "BaseSignatureId", "Locals", "All", "Name" })
                {
                    if (sigType.GetProperty(p) == null)
                        throw new InvalidOperationException($"Missing ISignature.{p} in {root}");
                }

                var varType = compilerAsm.GetType("_3S.CoDeSys.Core.LanguageModel.IVariable", true);
                foreach (var p in new[] { "Name", "CompiledType", "Type" })
                {
                    if (varType.GetProperty(p) == null)
                        throw new InvalidOperationException($"Missing IVariable.{p} in {root}");
                }

                var coreAsm = Assembly.LoadFrom(dllMap["Core"]);
                var siType = coreAsm.GetType("_3S.CoDeSys.Core.SystemInstances", true);
                if (siType.GetProperty("LanguageModelMgrOrNull", BindingFlags.Public | BindingFlags.Static) == null)
                    throw new InvalidOperationException($"Missing SystemInstances.LanguageModelMgrOrNull in {root}");
            }
        }

        [TestMethod]
        public void TestReadStructLanguageModelRealDllContractIfInstalled()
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
                var dom = AppDomain.CreateDomain("ReadStructLmContract_" + Guid.NewGuid().ToString("N"), null, setup);
                try
                {
                    var probe = (LanguageModelContractProbe)dom.CreateInstanceAndUnwrap(
                        typeof(LanguageModelContractProbe).Assembly.FullName,
                        typeof(LanguageModelContractProbe).FullName);
                    probe.VerifyRoot(root);
                    checkedCount++;
                }
                finally
                {
                    AppDomain.Unload(dom);
                }
            }

            Console.WriteLine($"    (Verified ReadStruct LanguageModel real-DLL contract across {checkedCount} installed CODESYS version(s))");
        }
    }
}
