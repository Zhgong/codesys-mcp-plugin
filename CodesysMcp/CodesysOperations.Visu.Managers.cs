using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using _3S.CoDeSys.ScriptEngine;
using _3S.CoDeSys.ScriptEngine.BasicFunctionality;


namespace CodesysMcp
{
    public static partial class CodesysOperations
    {
        private static readonly Guid AlarmConfigurationTypeGuid = new Guid("C0A56CE5-14A3-4757-AC56-3EAB44C974B3");
        private static readonly Guid AlarmGroupTypeGuid = new Guid("21F4ED1D-EC95-4666-820E-4ABF64D93D6B");
        private static readonly Guid AlarmClassTypeGuid = new Guid("B8B46F61-C7C1-4259-87E4-26FE674798F9");
        private static readonly Guid TextListTypeGuid = new Guid("2bef0454-1bd3-412a-ac2c-af0f31dbc40f");
        private static readonly Guid TrendRecordingManagerTypeGuid = new Guid("49395B8D-29D2-40DB-A655-EAE6A5627611");
        private static readonly Guid TrendRecordingTypeGuid = new Guid("ABF325DA-EDEF-4010-9B49-0DE4EC1BB653");
        private static readonly Guid WebVisuTypeGuid = new Guid("0fdbf158-1ae0-47d9-9269-cd84be308e9d");
        private static readonly Guid TargetVisuTypeGuid = new Guid("bc63f5fa-d286-4786-994e-7b27e4f97bd5");

        private class PendingTrendConfig
        {
            public int ElementId { get; set; }
            public string PacketName { get; set; }
            public string TaskName { get; set; }
            public List<string> TraceVariables { get; set; }
            public string Label { get; set; }
        }

        private static object FindElementById(object elemListObj, int elemId)
        {
            if (elemListObj == null || elemId < 0) return null;
            var anyInstance = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var lenMethod = elemListObj.GetType().GetMethod("__len__", anyInstance);
            var getItemMethod = elemListObj.GetType().GetMethod("get_Item", new[] { typeof(int) });
            if (lenMethod == null || getItemMethod == null) return null;
            int len = Convert.ToInt32(lenMethod.Invoke(elemListObj, null));
            for (int i = 0; i < len; i++)
            {
                var e = getItemMethod.Invoke(elemListObj, new object[] { i });
                if (e == null) continue;
                var gid = e.GetType().GetMethod("get_id", Type.EmptyTypes);
                if (gid != null && Convert.ToInt32(gid.Invoke(e, null)) == elemId) return e;
            }
            return null;
        }

        private static readonly int[] DefaultTraceColors = new[]
        {
            unchecked((int)0xFF0066CC),
            unchecked((int)0xFF00994C),
            unchecked((int)0xFFCC3300),
            unchecked((int)0xFF9933CC),
            unchecked((int)0xFFCC9900),
            unchecked((int)0xFF009999)
        };

        public static string ResolveDefaultTaskName(IEnumerable<string> taskNames)
        {
            if (taskNames == null) return "MainTask";
            var list = taskNames
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Select(n => n.Trim())
                .ToList();
            if (list.Count == 0) return "MainTask";

            var main = list.FirstOrDefault(n => string.Equals(n, "MainTask", StringComparison.OrdinalIgnoreCase));
            if (main != null) return main;

            var nonVisu = list.FirstOrDefault(n => !string.Equals(n, "VISU_TASK", StringComparison.OrdinalIgnoreCase));
            if (nonVisu != null) return nonVisu;

            return list[0];
        }

        public static List<string> NormalizeTraceVariableList(IEnumerable<string> traceVariables, string variableShorthand)
        {
            var result = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (traceVariables != null)
            {
                foreach (var v in traceVariables)
                {
                    if (string.IsNullOrWhiteSpace(v)) continue;
                    string trimmed = v.Trim();
                    if (seen.Add(trimmed)) result.Add(trimmed);
                }
            }

            if (!string.IsNullOrWhiteSpace(variableShorthand))
            {
                string trimmed = variableShorthand.Trim();
                if (seen.Add(trimmed)) result.Add(trimmed);
            }

            return result;
        }

        private static object GetObjectMgr(out int projectHandle, out Guid appGuid)
        {
            projectHandle = -1;
            appGuid = Guid.Empty;

            var siType = typeof(_3S.CoDeSys.Core.SystemInstances);
            object objMgr = null;
            try
            {
                objMgr = siType.GetProperty("ObjectMgrOrNull", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)?.GetValue(null, null);
            }
            catch { }
            if (objMgr == null) return null;

            try
            {
                var primProj = CodesysContext.PrimaryProject;
                if (primProj != null)
                {
                    var app = primProj.active_application as IScriptObject;
                    if (app == null)
                    {
                        var appExt = primProj.active_application as IExtendedObject<IScriptObject>;
                        app = appExt?.BaseObject;
                    }
                    if (app != null) appGuid = app.guid;
                }
            }
            catch { }

            try
            {
                var eng = siType.GetProperty("EngineOrNull", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)?.GetValue(null, null);
                var projs = eng?.GetType().GetProperty("Projects")?.GetValue(eng, null);
                var coreProj = projs?.GetType().GetProperty("PrimaryProject")?.GetValue(projs, null);
                if (coreProj != null)
                {
                    var hVal = coreProj.GetType().GetProperty("Handle")?.GetValue(coreProj, null);
                    if (hVal != null) projectHandle = Convert.ToInt32(hVal);
                    if (appGuid == Guid.Empty)
                    {
                        var aVal = coreProj.GetType().GetProperty("ActiveApplication")?.GetValue(coreProj, null);
                        if (aVal is Guid ag) appGuid = ag;
                    }
                }
            }
            catch { }

            return projectHandle >= 0 ? objMgr : null;
        }

        private static List<Guid> FindProjectObjectsByTypeGuid(object objMgr, int projectHandle, Guid targetTypeGuid)
        {
            var matches = new List<Guid>();
            if (objMgr == null || projectHandle < 0) return matches;

            try
            {
                var getAll = objMgr.GetType().GetMethod("GetAllObjects", new[] { typeof(int) });
                var getStub = objMgr.GetType().GetMethod("GetMetaObjectStub", new[] { typeof(int), typeof(Guid) });
                if (getAll == null || getStub == null) return matches;

                var allGuids = getAll.Invoke(objMgr, new object[] { projectHandle }) as Guid[];
                if (allGuids == null) return matches;

                foreach (var g in allGuids)
                {
                    try
                    {
                        var stub = getStub.Invoke(objMgr, new object[] { projectHandle, g });
                        if (stub == null) continue;
                        var typeGuidProp = stub.GetType().GetProperty("ObjectTypeGuid") ?? stub.GetType().GetProperty("TypeGuid");
                        var objType = typeGuidProp?.GetValue(stub, null);
                        if (objType is Guid tg && tg == targetTypeGuid)
                        {
                            matches.Add(g);
                            continue;
                        }
                        var typeProp = stub.GetType().GetProperty("Type");
                        var clrType = typeProp?.GetValue(stub, null) as Type;
                        if (clrType != null)
                        {
                            foreach (var attr in clrType.GetCustomAttributesData())
                            {
                                if (attr.AttributeType.Name == "TypeGuidAttribute" && attr.ConstructorArguments.Count > 0)
                                {
                                    if (Guid.TryParse(attr.ConstructorArguments[0].Value?.ToString(), out Guid parsed) && parsed == targetTypeGuid)
                                    {
                                        matches.Add(g);
                                        break;
                                    }
                                }
                            }
                        }
                    }
                    catch { }
                }
            }
            catch { }

            return matches;
        }

        private static List<string> DiscoverProjectTaskNames()
        {
            var tasks = new List<string>();
            try
            {
                var primProj = CodesysContext.PrimaryProject;
                if (primProj == null) return tasks;

                var rootApp = primProj.active_application as IScriptTreeObject;
                if (rootApp == null) return tasks;

                var children = rootApp.get_children(false);
                if (children == null) return tasks;

                foreach (var child in children)
                {
                    var so = child as IScriptObject ?? (child as IExtendedObject<IScriptObject>)?.BaseObject;
                    if (so == null) continue;
                    string name = so.get_name(false) ?? string.Empty;
                    if (name.IndexOf("Task Configuration", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        var tcTree = child as IScriptTreeObject;
                        if (tcTree == null) continue;
                        var tcChildren = tcTree.get_children(false);
                        if (tcChildren == null) continue;
                        foreach (var tc in tcChildren)
                        {
                            var tso = tc as IScriptObject ?? (tc as IExtendedObject<IScriptObject>)?.BaseObject;
                            string tn = tso?.get_name(false);
                            if (!string.IsNullOrWhiteSpace(tn)) tasks.Add(tn.Trim());
                        }
                    }
                }
            }
            catch { }

            return tasks;
        }

        private static string ResolveProjectTaskName(string explicitTaskName)
        {
            if (!string.IsNullOrWhiteSpace(explicitTaskName)) return explicitTaskName.Trim();
            return ResolveDefaultTaskName(DiscoverProjectTaskNames());
        }

        private static Guid CreateProjectObjectWithFactory(
            object objMgr,
            int projectHandle,
            Guid parentGuid,
            string factoryTypeName,
            string defaultName,
            out object createdObj,
            List<string> warnings,
            string label)
        {
            createdObj = null;
            var factoryType = FindLoadedType(factoryTypeName);
            if (factoryType == null)
            {
                warnings?.Add($"{label}: factory type '{factoryTypeName}' is not loaded.");
                return Guid.Empty;
            }

            object factory = Activator.CreateInstance(factoryType, true);
            var createMethod = factoryType.GetMethod("Create", Type.EmptyTypes);
            if (createMethod == null)
            {
                warnings?.Add($"{label}: '{factoryTypeName}.Create()' not found.");
                return Guid.Empty;
            }

            createdObj = createMethod.Invoke(factory, null);
            if (createdObj == null)
            {
                warnings?.Add($"{label}: '{factoryTypeName}.Create()' returned null.");
                return Guid.Empty;
            }

            var addMethod = objMgr.GetType().GetMethods()
                .FirstOrDefault(m => m.Name == "AddObject" && m.GetParameters().Length == 6);
            if (addMethod == null)
            {
                warnings?.Add($"{label}: IObjectManager.AddObject(6 args) not found.");
                return Guid.Empty;
            }

            Guid targetObjectGuid = Guid.NewGuid();
            Guid newGuid = (Guid)addMethod.Invoke(objMgr, new object[] { projectHandle, parentGuid, targetObjectGuid, createdObj, defaultName, -1 });

            var createdCb = factoryType.GetMethod("ObjectCreated", new[] { typeof(int), typeof(Guid) });
            if (createdCb != null && newGuid != Guid.Empty)
            {
                bool alreadyInitialized = false;
                try
                {
                    var getRead = objMgr.GetType().GetMethod("GetObjectToRead", new[] { typeof(int), typeof(Guid) });
                    var meta = getRead?.Invoke(objMgr, new object[] { projectHandle, newGuid });
                    var subGuids = meta?.GetType().GetProperty("SubObjectGuids")?.GetValue(meta, null) as Guid[];
                    if (subGuids != null && subGuids.Length > 0) alreadyInitialized = true;
                }
                catch { }

                if (!alreadyInitialized)
                {
                    try { createdCb.Invoke(factory, new object[] { projectHandle, newGuid }); }
                    catch (Exception ex)
                    {
                        warnings?.Add($"{label}: ObjectCreated warning: {(ex.InnerException ?? ex).Message}");
                    }
                }
            }

            return newGuid;
        }

        private static object GetMetaObject(object objMgr, int projectHandle, Guid objectGuid, bool forModify)
        {
            if (objMgr == null || projectHandle < 0 || objectGuid == Guid.Empty) return null;
            string methodName = forModify ? "GetObjectToModify" : "GetObjectToRead";
            var m = objMgr.GetType().GetMethod(methodName, new[] { typeof(int), typeof(Guid) });
            if (m == null) return null;
            return m.Invoke(objMgr, new object[] { projectHandle, objectGuid });
        }

        private static void CommitMetaObject(object objMgr, object metaObject, bool commit)
        {
            if (objMgr == null || metaObject == null) return;
            try
            {
                var setObj = objMgr.GetType().GetMethods()
                    .FirstOrDefault(m => m.Name == "SetObject" && m.GetParameters().Length == 3);
                setObj?.Invoke(objMgr, new object[] { metaObject, commit, null });
            }
            catch { }
        }

        private static object GetObjectFromMeta(object objMgr, int projectHandle, Guid objectGuid, bool forModify)
        {
            var meta = GetMetaObject(objMgr, projectHandle, objectGuid, forModify);
            return meta?.GetType().GetProperty("Object")?.GetValue(meta, null);
        }

        private static bool EnsureAlarmConfiguration(string alarmExpr, string alarmMessage, List<string> warnings, string label)
        {
            try
            {
                var objMgr = GetObjectMgr(out int projectHandle, out Guid appGuid);
                if (objMgr == null || appGuid == Guid.Empty)
                {
                    warnings?.Add($"{label}: ObjectMgr or active Application Guid unavailable.");
                    return false;
                }

                // 1. Ensure AlarmConfigurationObject exists under Application
                var existingCfgs = FindProjectObjectsByTypeGuid(objMgr, projectHandle, AlarmConfigurationTypeGuid);
                Guid alarmCfgGuid = existingCfgs.Count > 0 ? existingCfgs[0] : Guid.Empty;
                if (alarmCfgGuid == Guid.Empty)
                {
                    alarmCfgGuid = CreateProjectObjectWithFactory(
                        objMgr,
                        projectHandle,
                        appGuid,
                        "_3S.CoDeSys.AlarmConfigurationObjects.AlarmConfigurationObjectFactory",
                        "Alarm Configuration",
                        out _,
                        warnings,
                        label);
                    if (alarmCfgGuid == Guid.Empty) return false;
                }

                // 2. Ensure at least one AlarmGroupObject exists under AlarmConfiguration
                var existingGroups = FindProjectObjectsByTypeGuid(objMgr, projectHandle, AlarmGroupTypeGuid);
                Guid alarmGroupGuid = existingGroups.Count > 0 ? existingGroups[0] : Guid.Empty;
                if (alarmGroupGuid == Guid.Empty)
                {
                    try
                    {
                        var cfgReadObj = GetObjectFromMeta(objMgr, projectHandle, alarmCfgGuid, false);
                        var getGrpGuids = cfgReadObj?.GetType().GetMethod("GetAlarmGroupObjectGuids", Type.EmptyTypes);
                        var grpGuids = getGrpGuids?.Invoke(cfgReadObj, null) as Guid[];
                        if (grpGuids != null)
                        {
                            foreach (var gg in grpGuids)
                            {
                                if (gg != Guid.Empty) { alarmGroupGuid = gg; break; }
                            }
                        }
                    }
                    catch { }
                }
                if (alarmGroupGuid == Guid.Empty)
                {
                    var cfgMeta = GetMetaObject(objMgr, projectHandle, alarmCfgGuid, true);
                    bool cfgCommitted = false;
                    try
                    {
                        var cfgObj = cfgMeta?.GetType().GetProperty("Object")?.GetValue(cfgMeta, null);
                        var addPredef = cfgObj?.GetType().GetMethod("AddPredefinedAlarmGroup", new[] { typeof(string) });
                        if (addPredef != null)
                        {
                            try
                            {
                                alarmGroupGuid = (Guid)addPredef.Invoke(cfgObj, new object[] { "AlarmGroup" });
                                cfgCommitted = true;
                            }
                            catch (Exception ex)
                            {
                                warnings?.Add($"{label}: AddPredefinedAlarmGroup warning: {(ex.InnerException ?? ex).Message}");
                            }
                        }
                    }
                    finally
                    {
                        CommitMetaObject(objMgr, cfgMeta, cfgCommitted);
                    }

                    if (alarmGroupGuid == Guid.Empty)
                    {
                        alarmGroupGuid = CreateProjectObjectWithFactory(
                            objMgr,
                            projectHandle,
                            alarmCfgGuid,
                            "_3S.CoDeSys.AlarmConfigurationObjects.AlarmGroupObjectFactory",
                            "AlarmGroup",
                            out _,
                            warnings,
                            label);
                    }
                }

                if (alarmGroupGuid == Guid.Empty)
                {
                    warnings?.Add($"{label}: failed to find or create AlarmGroupObject.");
                    return false;
                }

                // 3. Read-first check: avoid GetObjectToModify if matching alarm (or default alarm) already exists
                var grpReadObj = GetObjectFromMeta(objMgr, projectHandle, alarmGroupGuid, false);
                if (grpReadObj != null)
                {
                    var readAlarms = grpReadObj.GetType().GetProperty("Alarms")?.GetValue(grpReadObj, null) as Array;
                    int readCount = readAlarms?.Length ?? 0;
                    if (string.IsNullOrWhiteSpace(alarmExpr) && readCount > 0) return true;
                    string targetExpr = !string.IsNullOrWhiteSpace(alarmExpr) ? alarmExpr.Trim() : "TRUE";
                    if (readAlarms != null)
                    {
                        foreach (var existing in readAlarms)
                        {
                            var obs = existing?.GetType().GetProperty("ObservationType")?.GetValue(existing, null);
                            var obsExpr = obs?.GetType().GetProperty("Expression")?.GetValue(obs, null)?.ToString();
                            if (string.Equals(obsExpr?.Trim(), targetExpr, StringComparison.OrdinalIgnoreCase))
                            {
                                return true;
                            }
                        }
                    }
                }

                // 4. Open AlarmGroupObject for modification to add missing alarm entry (ALWAYS commit/release!)
                var grpMeta = GetMetaObject(objMgr, projectHandle, alarmGroupGuid, true);
                var grpObj = grpMeta?.GetType().GetProperty("Object")?.GetValue(grpMeta, null);
                if (grpMeta == null || grpObj == null)
                {
                    CommitMetaObject(objMgr, grpMeta, false);
                    warnings?.Add($"{label}: failed to open AlarmGroupObject for modification.");
                    return false;
                }

                bool grpCommitted = false;
                string pendingMsgId = null;
                string grpNameForTl = null;
                try
                {
                    grpNameForTl = grpMeta.GetType().GetProperty("Name")?.GetValue(grpMeta, null)?.ToString();
                    var alarmsProp = grpObj.GetType().GetProperty("Alarms");
                    var existingAlarms = alarmsProp?.GetValue(grpObj, null) as Array;
                    int alarmCount = existingAlarms?.Length ?? 0;

                    bool shouldAdd = !string.IsNullOrWhiteSpace(alarmExpr) || alarmCount == 0;
                    if (!shouldAdd) return true;

                    string expr = !string.IsNullOrWhiteSpace(alarmExpr) ? alarmExpr.Trim() : "TRUE";
                    if (existingAlarms != null)
                    {
                        foreach (var existing in existingAlarms)
                        {
                            var obs = existing?.GetType().GetProperty("ObservationType")?.GetValue(existing, null);
                            var obsExpr = obs?.GetType().GetProperty("Expression")?.GetValue(obs, null)?.ToString();
                            if (string.Equals(obsExpr?.Trim(), expr, StringComparison.OrdinalIgnoreCase))
                            {
                                return true;
                            }
                        }
                    }

                    var alarmType = FindLoadedType("_3S.CoDeSys.AlarmConfigurationObjects.Alarm");
                    var obsType = FindLoadedType("_3S.CoDeSys.AlarmConfigurationObjects.DigitalObservation");
                    if (alarmType == null || obsType == null)
                    {
                        warnings?.Add($"{label}: Alarm or DigitalObservation type is not loaded.");
                        return false;
                    }

                    var alarmObj = Activator.CreateInstance(alarmType, true);
                    var obsObj = Activator.CreateInstance(obsType, true);
                    SetObjPropIfExists(obsObj, "Expression", expr);
                    SetObjPropIfExists(obsObj, "ExpressionToCompare", "TRUE");
                    SetObjPropIfExists(alarmObj, "ObservationType", obsObj);
                    SetObjPropIfExists(alarmObj, "ID", $"ALM_{alarmCount + 1}");

                    // Assign AlarmClassObject via SetAlarmClass(IAlarmClassObject) — FullAlarmClassName is read-only
                    try
                    {
                        var classGuids = FindProjectObjectsByTypeGuid(objMgr, projectHandle, AlarmClassTypeGuid);
                        object chosenClassObj = null;
                        foreach (var cg in classGuids)
                        {
                            var metaRead = GetMetaObject(objMgr, projectHandle, cg, false);
                            var clsName = metaRead?.GetType().GetProperty("Name")?.GetValue(metaRead, null)?.ToString();
                            var clsObj = metaRead?.GetType().GetProperty("Object")?.GetValue(metaRead, null);
                            if (clsObj == null) continue;
                            if (chosenClassObj == null) chosenClassObj = clsObj;
                            if (string.Equals(clsName, "Error", StringComparison.OrdinalIgnoreCase))
                            {
                                chosenClassObj = clsObj;
                                break;
                            }
                        }
                        if (chosenClassObj != null)
                        {
                            var setClass = alarmObj.GetType().GetMethods()
                                .FirstOrDefault(m => m.Name == "SetAlarmClass" && m.GetParameters().Length == 1);
                            setClass?.Invoke(alarmObj, new[] { chosenClassObj });
                        }
                    }
                    catch (Exception ex)
                    {
                        warnings?.Add($"{label}: SetAlarmClass warning: {(ex.InnerException ?? ex).Message}");
                    }

                    var addAlarmMethod = grpObj.GetType().GetMethod("AddAlarm");
                    if (addAlarmMethod != null)
                    {
                        addAlarmMethod.Invoke(grpObj, new[] { alarmObj });
                        grpCommitted = true;
                    }

                    // Ensure alarm has a MessageID so we can commit the companion TextList (2bef0454-...) separately
                    if (!string.IsNullOrWhiteSpace(alarmMessage))
                    {
                        try
                        {
                            var getMsgId = alarmObj.GetType().GetMethod("GetMessageID", new[] { typeof(int) });
                            var setMsgId = alarmObj.GetType().GetMethod("SetMessageID", new[] { typeof(int), typeof(string) });
                            var addMsg = alarmObj.GetType().GetMethod("AddMessage", Type.EmptyTypes);
                            var cntMsgProp = alarmObj.GetType().GetProperty("CountMessages");

                            int msgCount = cntMsgProp != null ? Convert.ToInt32(cntMsgProp.GetValue(alarmObj, null)) : 0;
                            if (msgCount == 0 && addMsg != null)
                            {
                                addMsg.Invoke(alarmObj, null);
                                msgCount = cntMsgProp != null ? Convert.ToInt32(cntMsgProp.GetValue(alarmObj, null)) : 0;
                            }

                            if (getMsgId != null && msgCount > 0)
                            {
                                try { pendingMsgId = getMsgId.Invoke(alarmObj, new object[] { 0 })?.ToString(); } catch { }
                            }
                            if (string.IsNullOrWhiteSpace(pendingMsgId))
                            {
                                pendingMsgId = $"ALM_{alarmCount + 1}";
                                if (setMsgId != null && msgCount > 0)
                                {
                                    try { setMsgId.Invoke(alarmObj, new object[] { 0, pendingMsgId }); }
                                    catch
                                    {
                                        try { setMsgId.Invoke(alarmObj, new object[] { 1, pendingMsgId }); } catch { }
                                    }
                                }
                            }
                            grpCommitted = true;
                        }
                        catch (Exception ex)
                        {
                            warnings?.Add($"{label}: Alarm MessageID assignment warning: {(ex.InnerException ?? ex).Message}");
                        }
                    }
                }
                finally
                {
                    CommitMetaObject(objMgr, grpMeta, grpCommitted);
                }

                // 5. Commit companion AlarmGroup TextList (TypeGuid 2bef0454-...) as its own IMetaObject
                if (!string.IsNullOrWhiteSpace(alarmMessage) && !string.IsNullOrWhiteSpace(pendingMsgId))
                {
                    Guid alarmTextListGuid = Guid.Empty;
                    try
                    {
                        var cfgReadMeta = GetMetaObject(objMgr, projectHandle, alarmCfgGuid, false);
                        var subGuids = cfgReadMeta?.GetType().GetProperty("SubObjectGuids")?.GetValue(cfgReadMeta, null) as Guid[];
                        var allTls = FindProjectObjectsByTypeGuid(objMgr, projectHandle, TextListTypeGuid);
                        var tlCandidates = new List<Guid>();
                        if (subGuids != null)
                        {
                            foreach (var sg in subGuids)
                            {
                                if (allTls.Contains(sg)) tlCandidates.Add(sg);
                            }
                        }
                        if (tlCandidates.Count == 0) tlCandidates.AddRange(allTls);

                        foreach (var tg in tlCandidates)
                        {
                            var tMeta = GetMetaObject(objMgr, projectHandle, tg, false);
                            string tName = tMeta?.GetType().GetProperty("Name")?.GetValue(tMeta, null)?.ToString();
                            if (alarmTextListGuid == Guid.Empty) alarmTextListGuid = tg;
                            if (!string.IsNullOrWhiteSpace(grpNameForTl) &&
                                string.Equals(tName?.Trim(), grpNameForTl.Trim(), StringComparison.OrdinalIgnoreCase))
                            {
                                alarmTextListGuid = tg;
                                break;
                            }
                        }
                    }
                    catch { }

                    if (alarmTextListGuid != Guid.Empty)
                    {
                        var tlMeta = GetMetaObject(objMgr, projectHandle, alarmTextListGuid, true);
                        bool tlCommitted = false;
                        string actualMsgId = null;
                        try
                        {
                            var tlObj = tlMeta?.GetType().GetProperty("Object")?.GetValue(tlMeta, null);
                            if (tlObj != null)
                            {
                                var countProp = tlObj.GetType().GetProperty("Count");
                                var getRowAt = tlObj.GetType().GetMethod("GetTextListRowAt", new[] { typeof(int) });
                                bool updatedExisting = false;

                                if (countProp != null && getRowAt != null)
                                {
                                    int rowCount = Convert.ToInt32(countProp.GetValue(tlObj, null));
                                    for (int ri = 0; ri < rowCount; ri++)
                                    {
                                        var r = getRowAt.Invoke(tlObj, new object[] { ri });
                                        string ridVal = r?.GetType().GetProperty("ID")?.GetValue(r, null)?.ToString();
                                        if (string.Equals(ridVal?.Trim(), pendingMsgId.Trim(), StringComparison.OrdinalIgnoreCase))
                                        {
                                            SetObjPropIfExists(r, "Default", alarmMessage.Trim());
                                            updatedExisting = true;
                                            tlCommitted = true;
                                            break;
                                        }
                                    }
                                }

                                if (!updatedExisting)
                                {
                                    var addTextMethod = tlObj.GetType().GetMethods()
                                        .FirstOrDefault(m => m.Name == "AddText" && m.GetParameters().Length == 3);
                                    if (addTextMethod != null)
                                    {
                                        var callArgs = new object[] { alarmMessage.Trim(), pendingMsgId, false };
                                        var retId = addTextMethod.Invoke(tlObj, callArgs)?.ToString();
                                        if (!string.IsNullOrWhiteSpace(retId)) actualMsgId = retId;
                                        tlCommitted = true;
                                    }
                                    else if (countProp != null && getRowAt != null)
                                    {
                                        var addEmptyRow = tlObj.GetType().GetMethod("AddEmptyRow", Type.EmptyTypes);
                                        addEmptyRow?.Invoke(tlObj, null);
                                        int rowCount = Convert.ToInt32(countProp.GetValue(tlObj, null));
                                        if (rowCount > 0)
                                        {
                                            var rowObj = getRowAt.Invoke(tlObj, new object[] { rowCount - 1 });
                                            if (rowObj != null)
                                            {
                                                SetObjPropIfExists(rowObj, "ID", pendingMsgId);
                                                SetObjPropIfExists(rowObj, "Default", alarmMessage.Trim());
                                                tlCommitted = true;
                                            }
                                        }
                                    }
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            warnings?.Add($"{label}: Companion TextList commit warning: {(ex.InnerException ?? ex).Message}");
                        }
                        finally
                        {
                            CommitMetaObject(objMgr, tlMeta, tlCommitted);
                        }

                        // If AddText allocated a different ID, update the alarm's MessageID to match
                        if (!string.IsNullOrWhiteSpace(actualMsgId) &&
                            !string.Equals(actualMsgId.Trim(), pendingMsgId.Trim(), StringComparison.OrdinalIgnoreCase))
                        {
                            var grpMeta2 = GetMetaObject(objMgr, projectHandle, alarmGroupGuid, true);
                            bool grpCommitted2 = false;
                            try
                            {
                                var grpObj2 = grpMeta2?.GetType().GetProperty("Object")?.GetValue(grpMeta2, null);
                                var alarms2 = grpObj2?.GetType().GetProperty("Alarms")?.GetValue(grpObj2, null) as Array;
                                if (alarms2 != null && alarms2.Length > 0)
                                {
                                    var targetAlm = alarms2.GetValue(alarms2.Length - 1);
                                    var setMsgId2 = targetAlm?.GetType().GetMethod("SetMessageID", new[] { typeof(int), typeof(string) });
                                    setMsgId2?.Invoke(targetAlm, new object[] { 0, actualMsgId.Trim() });
                                    grpCommitted2 = true;
                                }
                            }
                            catch { }
                            finally
                            {
                                CommitMetaObject(objMgr, grpMeta2, grpCommitted2);
                            }
                        }
                    }
                }

                return true;
            }
            catch (Exception ex)
            {
                warnings?.Add($"{label}: AlarmConfiguration setup failed: {(ex.InnerException ?? ex).Message}");
                return false;
            }
        }

        private static bool PopulateTracePacket(object packet, string resolvedTaskName, List<string> traceVars, List<string> warnings, string label)
        {
            if (packet == null) return false;
            var anyInstance = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;

            if (!string.IsNullOrWhiteSpace(resolvedTaskName))
            {
                SetObjPropIfExists(packet, "TaskName", resolvedTaskName);
            }

            // Mark packet initialized (PacketFlags: Completet=1 | Autostart=2)
            try
            {
                var pfProp = packet.GetType().GetProperty("PacketFlags", anyInstance);
                if (pfProp != null && pfProp.CanWrite && pfProp.PropertyType.IsEnum)
                {
                    var flagsVal = Enum.ToObject(pfProp.PropertyType, 3);
                    pfProp.SetValue(packet, flagsVal, null);
                }
            }
            catch { }

            if (traceVars != null && traceVars.Count > 0)
            {
                var varType = FindLoadedType("_3S.CoDeSys.VisualElem.Trace.Objects.TraceMgrVariable");
                var addVarMethod = packet.GetType().GetMethod("AddVariable", anyInstance);
                var existingVarsProp = packet.GetType().GetProperty("Variables", anyInstance);
                var existingVars = existingVarsProp?.GetValue(packet, null) as System.Collections.IEnumerable;
                var existingNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                if (existingVars != null)
                {
                    foreach (var ev in existingVars)
                    {
                        string vn = ev?.GetType().GetProperty("VariableName", anyInstance)?.GetValue(ev, null)?.ToString();
                        if (!string.IsNullOrWhiteSpace(vn)) existingNames.Add(vn.Trim());
                    }
                }

                if (varType != null && addVarMethod != null)
                {
                    int colorIdx = existingNames.Count;
                    foreach (var vName in traceVars)
                    {
                        if (existingNames.Contains(vName)) continue;
                        var tv = Activator.CreateInstance(varType, true);
                        SetObjPropIfExists(tv, "VariableName", vName);
                        SetObjPropIfExists(tv, "GraphColor", DefaultTraceColors[colorIdx % DefaultTraceColors.Length]);
                        addVarMethod.Invoke(packet, new[] { tv });
                        existingNames.Add(vName);
                        colorIdx++;
                    }
                }
                else
                {
                    warnings?.Add($"{label}: TraceMgrVariable or AddVariable not available.");
                }
            }

            return true;
        }

        private static object FindElementPacketContainer(object rawElem, out object owningMember)
        {
            owningMember = null;
            if (rawElem == null) return null;
            var anyInstance = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var containerIface = FindLoadedType("_3S.CoDeSys.VisualElem.ITraceMgrPacketContainer");

            var membersProp = rawElem.GetType().GetProperty("VisualElemMemberList", anyInstance);
            var members = membersProp?.GetValue(rawElem, null) as System.Collections.IEnumerable;
            if (members == null) return null;

            foreach (var m in members)
            {
                if (m == null) continue;
                var val = m.GetType().GetProperty("Value", anyInstance)?.GetValue(m, null);
                if (val == null) continue;
                if ((containerIface != null && containerIface.IsInstanceOfType(val)) ||
                    val.GetType().Name.IndexOf("ElementPacketBundle", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    owningMember = m;
                    return val;
                }
            }
            return null;
        }

        private static bool EnsureTrendRecordingObject(
            string packetName,
            string taskName,
            List<string> traceVars,
            List<string> warnings,
            string label)
        {
            if (string.IsNullOrWhiteSpace(packetName))
            {
                warnings?.Add($"{label}: Trend PacketName is empty; skipping TrendRecordingObject creation.");
                return false;
            }

            try
            {
                var objMgr = GetObjectMgr(out int projectHandle, out Guid appGuid);
                if (objMgr == null || appGuid == Guid.Empty)
                {
                    warnings?.Add($"{label}: ObjectMgr or active Application Guid unavailable.");
                    return false;
                }

                // 1. Ensure TrendRecordingManagerObject exists under Application
                var existingMgrs = FindProjectObjectsByTypeGuid(objMgr, projectHandle, TrendRecordingManagerTypeGuid);
                Guid mgrGuid = existingMgrs.Count > 0 ? existingMgrs[0] : Guid.Empty;
                if (mgrGuid == Guid.Empty)
                {
                    mgrGuid = CreateProjectObjectWithFactory(
                        objMgr,
                        projectHandle,
                        appGuid,
                        "_3S.CoDeSys.TrendRecordingObjects.TrendRecordingManagerObjectFactory",
                        "Trend Recording Manager",
                        out _,
                        warnings,
                        label);
                    if (mgrGuid == Guid.Empty) return false;
                }

                // 2. Find or create TrendRecordingObject matching PacketName
                var allTrendRecs = FindProjectObjectsByTypeGuid(objMgr, projectHandle, TrendRecordingTypeGuid);
                Guid trendRecGuid = Guid.Empty;
                foreach (var g in allTrendRecs)
                {
                    var metaRead = GetMetaObject(objMgr, projectHandle, g, false);
                    var nm = metaRead?.GetType().GetProperty("Name")?.GetValue(metaRead, null)?.ToString();
                    if (string.Equals(nm?.Trim(), packetName.Trim(), StringComparison.OrdinalIgnoreCase))
                    {
                        trendRecGuid = g;
                        break;
                    }
                }

                if (trendRecGuid == Guid.Empty)
                {
                    trendRecGuid = CreateProjectObjectWithFactory(
                        objMgr,
                        projectHandle,
                        mgrGuid,
                        "_3S.CoDeSys.TrendRecordingObjects.TrendRecordingObjectFactory",
                        packetName.Trim(),
                        out _,
                        warnings,
                        label);
                }

                if (trendRecGuid == Guid.Empty)
                {
                    warnings?.Add($"{label}: failed to find or create TrendRecordingObject '{packetName}'.");
                    return false;
                }

                // 3. Configure TrendRecordingObject.Packet and ALWAYS commit/release
                var anyInstance = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                var trendMeta = GetMetaObject(objMgr, projectHandle, trendRecGuid, true);
                var trendObj = trendMeta?.GetType().GetProperty("Object")?.GetValue(trendMeta, null);
                if (trendMeta == null || trendObj == null)
                {
                    CommitMetaObject(objMgr, trendMeta, false);
                    warnings?.Add($"{label}: failed to open TrendRecordingObject '{packetName}' for modification.");
                    return false;
                }

                bool committed = false;
                try
                {
                    var packetProp = trendObj.GetType().GetProperty("Packet", anyInstance);
                    object packet = packetProp?.GetValue(trendObj, null);
                    if (packet == null)
                    {
                        var packetType = FindLoadedType("_3S.CoDeSys.VisualElem.Trace.Objects.TraceMgrPacket");
                        if (packetType == null)
                        {
                            warnings?.Add($"{label}: TraceMgrPacket type not loaded.");
                            return false;
                        }
                        packet = Activator.CreateInstance(packetType, true);
                    }

                    SetObjPropIfExists(packet, "PacketName", packetName.Trim());
                    string resolvedTask = ResolveProjectTaskName(taskName);
                    PopulateTracePacket(packet, resolvedTask, traceVars, warnings, label);
                    if (packetProp != null && packetProp.CanWrite)
                    {
                        packetProp.SetValue(trendObj, packet, null);
                    }
                    committed = true;
                    return true;
                }
                finally
                {
                    CommitMetaObject(objMgr, trendMeta, committed);
                }
            }
            catch (Exception ex)
            {
                warnings?.Add($"{label}: EnsureTrendRecordingObject failed: {(ex.InnerException ?? ex).Message}");
                return false;
            }
        }

        private static bool TryApplyRuntimeTraceConfig(
            object visuExt,
            object elem,
            string taskName,
            List<string> traceVars,
            List<string> warnings,
            string label,
            out string packetName)
        {
            packetName = null;
            if (elem == null) return false;
            try
            {
                var anyInstance = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                var getId = elem.GetType().GetMethod("get_id", Type.EmptyTypes);
                int elemId = getId != null ? Convert.ToInt32(getId.Invoke(elem, null)) : -1;
                var rawElem = visuExt != null && elemId >= 0 ? FindModifyableRawElement(visuExt, elemId) : null;
                if (rawElem == null)
                {
                    warnings?.Add($"{label}: could not find raw element (id={elemId}).");
                    return false;
                }

                var container = FindElementPacketContainer(rawElem, out object owningMember);
                if (container == null)
                {
                    warnings?.Add($"{label}: ITraceMgrPacketContainer (ElementPacketBundle) not found on RuntimeTrace element.");
                    return false;
                }

                var packetProp = container.GetType().GetProperty("Packet", anyInstance);
                object packet = packetProp?.GetValue(container, null);
                if (packet == null)
                {
                    var packetType = FindLoadedType("_3S.CoDeSys.VisualElem.Trace.Objects.TraceMgrPacket");
                    if (packetType == null)
                    {
                        warnings?.Add($"{label}: TraceMgrPacket type not loaded.");
                        return false;
                    }
                    packet = Activator.CreateInstance(packetType, true);
                }

                string resolvedTask = ResolveProjectTaskName(taskName);
                PopulateTracePacket(packet, resolvedTask, traceVars, warnings, label);
                try
                {
                    packetName = packet.GetType().GetProperty("PacketName", anyInstance)?.GetValue(packet, null)?.ToString();
                }
                catch { }

                if (packetProp != null && packetProp.CanWrite)
                {
                    packetProp.SetValue(container, packet, null);
                }
                if (owningMember != null)
                {
                    var valProp = owningMember.GetType().GetProperty("Value", anyInstance);
                    if (valProp != null && valProp.CanWrite)
                    {
                        try { valProp.SetValue(owningMember, container, null); } catch { }
                    }
                }
                return true;
            }
            catch (Exception ex)
            {
                warnings?.Add($"{label}: RuntimeTrace configuration failed: {(ex.InnerException ?? ex).Message}");
                return false;
            }
        }

        private static bool TryApplyTrendConfig(
            object visuExt,
            object elem,
            Guid owningVisuGuid,
            string taskName,
            List<string> traceVars,
            List<string> warnings,
            string label)
        {
            if (elem == null) return false;
            try
            {
                var objMgr = GetObjectMgr(out int projectHandle, out Guid appGuid);
                if (objMgr == null || appGuid == Guid.Empty)
                {
                    warnings?.Add($"{label}: ObjectMgr or active Application Guid unavailable.");
                    return false;
                }

                // 1. Ensure TrendRecordingManagerObject exists under Application
                var existingMgrs = FindProjectObjectsByTypeGuid(objMgr, projectHandle, TrendRecordingManagerTypeGuid);
                Guid mgrGuid = existingMgrs.Count > 0 ? existingMgrs[0] : Guid.Empty;
                if (mgrGuid == Guid.Empty)
                {
                    mgrGuid = CreateProjectObjectWithFactory(
                        objMgr,
                        projectHandle,
                        appGuid,
                        "_3S.CoDeSys.TrendRecordingObjects.TrendRecordingManagerObjectFactory",
                        "Trend Recording Manager",
                        out _,
                        warnings,
                        label);
                    if (mgrGuid == Guid.Empty) return false;
                }

                // 2. Locate or create the TrendRecordingObject referenced by this Trend element
                var anyInstance = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                var getId = elem.GetType().GetMethod("get_id", Type.EmptyTypes);
                int elemId = getId != null ? Convert.ToInt32(getId.Invoke(elem, null)) : -1;
                var rawElem = visuExt != null && elemId >= 0 ? FindModifyableRawElement(visuExt, elemId) : null;

                Guid trendRecGuid = Guid.Empty;
                object trendMember = null;
                object trendMemberVal = null;

                if (rawElem != null)
                {
                    var membersProp = rawElem.GetType().GetProperty("VisualElemMemberList", anyInstance);
                    var members = membersProp?.GetValue(rawElem, null) as System.Collections.IEnumerable;
                    if (members != null)
                    {
                        foreach (var m in members)
                        {
                            if (m == null) continue;
                            string mName = m.GetType().GetProperty("Name", anyInstance)?.GetValue(m, null)?.ToString() ?? string.Empty;
                            var val = m.GetType().GetProperty("Value", anyInstance)?.GetValue(m, null);
                            if (mName.IndexOf("TrendRecording", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                (val != null && val.GetType().Name.IndexOf("TrendRecording", StringComparison.OrdinalIgnoreCase) >= 0))
                            {
                                trendMember = m;
                                trendMemberVal = val;
                                if (val is Guid g && g != Guid.Empty)
                                {
                                    trendRecGuid = g;
                                    break;
                                }
                                if (val != null)
                                {
                                    var gProp = val.GetType().GetProperty("Guid", anyInstance)
                                                ?? val.GetType().GetProperty("ObjectGuid", anyInstance)
                                                ?? val.GetType().GetProperty("TrendRecordingGuid", anyInstance);
                                    if (gProp?.GetValue(val, null) is Guid pg && pg != Guid.Empty)
                                    {
                                        trendRecGuid = pg;
                                        break;
                                    }
                                }
                            }
                        }
                    }
                }

                // Fallback: look for existing TrendRecordingObject under manager
                if (trendRecGuid == Guid.Empty)
                {
                    var allTrendRecs = FindProjectObjectsByTypeGuid(objMgr, projectHandle, TrendRecordingTypeGuid);
                    if (allTrendRecs.Count > 0)
                    {
                        trendRecGuid = allTrendRecs[allTrendRecs.Count - 1];
                    }
                    else
                    {
                        string recName = $"TrendRecording_{Math.Max(1, elemId)}";
                        trendRecGuid = CreateProjectObjectWithFactory(
                            objMgr,
                            projectHandle,
                            mgrGuid,
                            "_3S.CoDeSys.TrendRecordingObjects.TrendRecordingObjectFactory",
                            recName,
                            out _,
                            warnings,
                            label);
                    }
                }

                if (trendRecGuid == Guid.Empty)
                {
                    warnings?.Add($"{label}: failed to find or create TrendRecordingObject.");
                    return false;
                }

                // 3. Configure TrendRecordingObject.Packet
                var trendObj = GetObjectFromMeta(objMgr, projectHandle, trendRecGuid, true);
                if (trendObj == null)
                {
                    warnings?.Add($"{label}: failed to open TrendRecordingObject for modification.");
                    return false;
                }

                var packetProp = trendObj.GetType().GetProperty("Packet", anyInstance);
                object packet = packetProp?.GetValue(trendObj, null);
                if (packet == null)
                {
                    var packetType = FindLoadedType("_3S.CoDeSys.VisualElem.Trace.Objects.TraceMgrPacket");
                    if (packetType == null)
                    {
                        warnings?.Add($"{label}: TraceMgrPacket type not loaded.");
                        return false;
                    }
                    packet = Activator.CreateInstance(packetType, true);
                }

                string resolvedTask = ResolveProjectTaskName(taskName);
                PopulateTracePacket(packet, resolvedTask, traceVars, warnings, label);
                if (packetProp != null && packetProp.CanWrite)
                {
                    packetProp.SetValue(trendObj, packet, null);
                }

                // 4. Link TrendRecordingObject Guid back to element member if applicable
                if (trendMember != null)
                {
                    try
                    {
                        var valProp = trendMember.GetType().GetProperty("Value", anyInstance);
                        if (trendMemberVal is Guid && valProp != null && valProp.CanWrite)
                        {
                            valProp.SetValue(trendMember, trendRecGuid, null);
                        }
                        else if (trendMemberVal != null)
                        {
                            var gProp = trendMemberVal.GetType().GetProperty("Guid", anyInstance)
                                        ?? trendMemberVal.GetType().GetProperty("ObjectGuid", anyInstance)
                                        ?? trendMemberVal.GetType().GetProperty("TrendRecordingGuid", anyInstance);
                            if (gProp != null && gProp.CanWrite)
                            {
                                gProp.SetValue(trendMemberVal, trendRecGuid, null);
                                if (valProp != null && valProp.CanWrite) valProp.SetValue(trendMember, trendMemberVal, null);
                            }
                            else
                            {
                                warnings?.Add($"{label}: TrendRecording member value type is '{trendMemberVal.GetType().Name}' (no writable Guid property).");
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        warnings?.Add($"{label}: TrendRecording link warning: {(ex.InnerException ?? ex).Message}");
                    }
                }
                else
                {
                    // Also check direct packet container as fallback (some Trend versions expose Packet directly)
                    var container = FindElementPacketContainer(rawElem, out object pktMember);
                    if (container != null)
                    {
                        var cp = container.GetType().GetProperty("Packet", anyInstance);
                        if (cp != null && cp.CanWrite) cp.SetValue(container, packet, null);
                        if (pktMember != null)
                        {
                            var vp = pktMember.GetType().GetProperty("Value", anyInstance);
                            if (vp != null && vp.CanWrite) { try { vp.SetValue(pktMember, container, null); } catch { } }
                        }
                    }
                }

                return true;
            }
            catch (Exception ex)
            {
                warnings?.Add($"{label}: Trend configuration failed: {(ex.InnerException ?? ex).Message}");
                return false;
            }
        }

        private static System.Reflection.PropertyInfo FindPropertyIncludingInterfaces(Type type, string propertyName, bool requireWritable)
        {
            if (type == null || string.IsNullOrEmpty(propertyName)) return null;
            const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var prop = type.GetProperty(propertyName, flags);
            if (prop != null && (!requireWritable || prop.CanWrite)) return prop;

            foreach (var iface in type.GetInterfaces())
            {
                var iprop = iface.GetProperty(propertyName, flags);
                if (iprop != null && (!requireWritable || iprop.CanWrite)) return iprop;
            }
            return null;
        }

        public static bool ReadVisuClientSettingsFromObject(object clientObj, WebVisuConfigResult target)
        {
            if (clientObj == null || target == null) return false;
            const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var vsProp = clientObj.GetType().GetProperty("ViewSettings", flags)
                         ?? FindPropertyIncludingInterfaces(clientObj.GetType(), "ViewSettings", false);
            var vs = vsProp?.GetValue(clientObj, null);
            if (vs == null) return false;

            var vt = vs.GetType();
            var startProp = FindPropertyIncludingInterfaces(vt, "StartVisu", false);
            if (startProp != null)
            {
                try { target.startVisualization = startProp.GetValue(vs, null)?.ToString() ?? string.Empty; } catch { }
            }

            var htmProp = FindPropertyIncludingInterfaces(vt, "HtmFileName", false);
            if (htmProp != null)
            {
                try { target.htmFileName = htmProp.GetValue(vs, null)?.ToString() ?? string.Empty; } catch { }
            }

            var loginProp = FindPropertyIncludingInterfaces(vt, "LoginVisu", false);
            if (loginProp != null)
            {
                try { target.loginVisualization = loginProp.GetValue(vs, null)?.ToString() ?? string.Empty; } catch { }
            }

            var rateProp = FindPropertyIncludingInterfaces(vt, "UpdateRate", false);
            if (rateProp != null)
            {
                try
                {
                    var rv = rateProp.GetValue(vs, null);
                    if (rv != null) target.updateRateMs = Convert.ToInt32(rv);
                }
                catch { }
            }

            var bestFitProp = FindPropertyIncludingInterfaces(vt, "BestFit", false);
            if (bestFitProp != null)
            {
                try
                {
                    var bv = bestFitProp.GetValue(vs, null);
                    if (bv != null) target.bestFit = Convert.ToBoolean(bv);
                }
                catch { }
            }

            var mainHtmProp = FindPropertyIncludingInterfaces(vt, "MainStartHtm", false);
            if (mainHtmProp != null)
            {
                try
                {
                    var mv = mainHtmProp.GetValue(vs, null);
                    if (mv != null) target.mainStartHtm = Convert.ToBoolean(mv);
                }
                catch { }
            }

            return true;
        }

        public static bool ApplyVisuClientSettingsToObject(
            object clientObj,
            string startVisualization,
            string htmFileName,
            string loginVisualization,
            out string error)
        {
            error = null;
            if (clientObj == null)
            {
                error = "Target WebVisu/TargetVisu object is null.";
                return false;
            }

            const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var vsProp = clientObj.GetType().GetProperty("ViewSettings", flags)
                         ?? FindPropertyIncludingInterfaces(clientObj.GetType(), "ViewSettings", false);
            var vs = vsProp?.GetValue(clientObj, null);
            if (vs == null)
            {
                error = $"Object '{clientObj.GetType().FullName}' does not expose a non-null ViewSettings instance.";
                return false;
            }

            var vt = vs.GetType();
            if (startVisualization != null)
            {
                var p = FindPropertyIncludingInterfaces(vt, "StartVisu", true);
                if (p == null)
                {
                    error = $"ViewSettings type '{vt.FullName}' does not expose a writable 'StartVisu' property.";
                    return false;
                }
                p.SetValue(vs, startVisualization, null);
            }

            if (htmFileName != null)
            {
                var p = FindPropertyIncludingInterfaces(vt, "HtmFileName", true);
                if (p == null)
                {
                    error = $"ViewSettings type '{vt.FullName}' does not expose a writable 'HtmFileName' property.";
                    return false;
                }
                p.SetValue(vs, htmFileName, null);
            }

            if (loginVisualization != null)
            {
                var p = FindPropertyIncludingInterfaces(vt, "LoginVisu", true);
                if (p == null)
                {
                    error = $"ViewSettings type '{vt.FullName}' does not expose a writable 'LoginVisu' property.";
                    return false;
                }
                p.SetValue(vs, loginVisualization, null);
            }

            return true;
        }

        private static void TryReadVisuClientSettings(object objMgr, int projectHandle, Guid objectGuid, out string startVisu, out string htmFile)
        {
            startVisu = null;
            htmFile = null;
            if (objMgr == null || projectHandle < 0 || objectGuid == Guid.Empty) return;
            try
            {
                var clientObj = GetObjectFromMeta(objMgr, projectHandle, objectGuid, false);
                if (clientObj == null) return;
                var tmp = new WebVisuConfigResult();
                if (ReadVisuClientSettingsFromObject(clientObj, tmp))
                {
                    startVisu = tmp.startVisualization;
                    htmFile = tmp.htmFileName;
                }
            }
            catch { }
        }

        public static WebVisuConfigResult ConfigureWebVisu(
            string webVisuName = null,
            string startVisualization = null,
            string htmFileName = null,
            string loginVisualization = null,
            bool validateTarget = true)
        {
            if (startVisualization != null && string.IsNullOrWhiteSpace(startVisualization))
                throw new ArgumentException("Parameter 'start_visualization' cannot be empty or whitespace.");
            if (htmFileName != null && string.IsNullOrWhiteSpace(htmFileName))
                throw new ArgumentException("Parameter 'htm_file_name' cannot be empty or whitespace.");

            if (!CodesysContext.HasSystem)
            {
                return new WebVisuConfigResult
                {
                    success = false,
                    message = "CODESYS IDE context is not available (offline)."
                };
            }

            return CodesysContext.RunOnPrimaryThread(() =>
            {
                var proj = CodesysContext.PrimaryProject;
                if (proj == null)
                {
                    return new WebVisuConfigResult
                    {
                        success = false,
                        message = "No active project open."
                    };
                }

                var objMgr = GetObjectMgr(out int projectHandle, out _);
                if (objMgr == null || projectHandle < 0)
                {
                    return new WebVisuConfigResult
                    {
                        success = false,
                        message = "CODESYS ObjectManager is not available."
                    };
                }

                var treeObj = proj as IScriptTreeObject ?? GetExtension<IScriptTreeObject>(CodesysContext.PrimaryProjectExtended);
                var allVisus = new List<VisuObjectInfo>();
                if (treeObj != null)
                {
                    CollectVisuNodes(treeObj, string.Empty, allVisus, null, -1);
                }

                var availableVisus = allVisus
                    .Where(v => string.Equals(v.kind, "Visualization", StringComparison.OrdinalIgnoreCase))
                    .Select(v => v.name)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                var clientVisuNames = allVisus
                    .Where(v => string.Equals(v.kind, "WebVisu", StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(v.kind, "TargetVisu", StringComparison.OrdinalIgnoreCase))
                    .Select(v => v.name)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

                Guid targetGuid = Guid.Empty;
                string resolvedName = null;
                string resolvedKind = null;

                if (!string.IsNullOrWhiteSpace(webVisuName))
                {
                    string requested = webVisuName.Trim();
                    var foundObj = FindObjectByName(requested);
                    var so = foundObj as IScriptObject ?? (foundObj as IExtendedObject<IScriptObject>)?.BaseObject;
                    if (so == null)
                    {
                        return new WebVisuConfigResult
                        {
                            success = false,
                            availableVisualizations = availableVisus,
                            hints = McpFeedbackHelper.TrimHints(new List<string>
                            {
                                clientVisuNames.Count > 0
                                    ? $"Available WebVisu/TargetVisu object(s): {string.Join(", ", clientVisuNames)}."
                                    : "No WebVisu or TargetVisu object exists in the active project. Add a WebVisu under Visualization Manager first."
                            }),
                            message = $"WebVisu/TargetVisu object '{requested}' not found."
                        };
                    }
                    targetGuid = so.guid;
                    resolvedName = so.get_name();
                    resolvedKind = ClassifyVisuTypeGuid(so.type.ToString()) ?? "WebVisu";
                }
                else
                {
                    var webGuids = FindProjectObjectsByTypeGuid(objMgr, projectHandle, WebVisuTypeGuid);
                    if (webGuids.Count == 0)
                    {
                        return new WebVisuConfigResult
                        {
                            success = false,
                            availableVisualizations = availableVisus,
                            hints = McpFeedbackHelper.TrimHints(new List<string>
                            {
                                "No WebVisu object found in active project. Add a WebVisu under Visualization Manager first."
                            }),
                            message = "No WebVisu object found in the active project."
                        };
                    }
                    targetGuid = webGuids[0];
                    resolvedKind = "WebVisu";
                    var matchInfo = allVisus.FirstOrDefault(v => string.Equals(v.kind, "WebVisu", StringComparison.OrdinalIgnoreCase));
                    if (matchInfo != null)
                    {
                        resolvedName = matchInfo.name;
                    }
                    else
                    {
                        try
                        {
                            var getStub = objMgr.GetType().GetMethod("GetMetaObjectStub", new[] { typeof(int), typeof(Guid) });
                            var stub = getStub?.Invoke(objMgr, new object[] { projectHandle, targetGuid });
                            resolvedName = stub?.GetType().GetProperty("Name")?.GetValue(stub, null)?.ToString();
                        }
                        catch { }
                    }
                    if (string.IsNullOrWhiteSpace(resolvedName)) resolvedName = "WebVisu";
                }

                var result = new WebVisuConfigResult
                {
                    webVisuName = resolvedName,
                    webVisuKind = resolvedKind,
                    availableVisualizations = availableVisus
                };

                var readObj = GetObjectFromMeta(objMgr, projectHandle, targetGuid, false);
                if (!ReadVisuClientSettingsFromObject(readObj, result))
                {
                    return new WebVisuConfigResult
                    {
                        success = false,
                        webVisuName = resolvedName,
                        webVisuKind = resolvedKind,
                        availableVisualizations = availableVisus,
                        message = $"Object '{resolvedName}' does not expose readable ViewSettings."
                    };
                }

                bool isWrite = startVisualization != null || htmFileName != null || loginVisualization != null;
                if (!isWrite)
                {
                    result.success = true;
                    result.updated = false;
                    result.message = $"Read {resolvedKind} '{resolvedName}' settings (startVisualization='{result.startVisualization}').";
                    return result;
                }

                string previousStart = result.startVisualization;
                string targetStart = null;
                if (startVisualization != null)
                {
                    string trimmedStart = startVisualization.Trim();
                    if (validateTarget && availableVisus.Count > 0)
                    {
                        string canonical = availableVisus.FirstOrDefault(n => string.Equals(n, trimmedStart, StringComparison.OrdinalIgnoreCase));
                        if (canonical == null)
                        {
                            return new WebVisuConfigResult
                            {
                                success = false,
                                updated = false,
                                webVisuName = resolvedName,
                                webVisuKind = resolvedKind,
                                startVisualization = previousStart,
                                previousStartVisualization = previousStart,
                                availableVisualizations = availableVisus,
                                hints = McpFeedbackHelper.TrimHints(new List<string>
                                {
                                    "Choose one of availableVisualizations or pass validate_target=false for a library/external visualization."
                                }),
                                message = $"Target start visualization '{trimmedStart}' not found in project. Available: {string.Join(", ", availableVisus)}."
                            };
                        }
                        targetStart = canonical;
                    }
                    else
                    {
                        targetStart = trimmedStart;
                    }
                }

                string targetHtm = htmFileName != null ? htmFileName.Trim() : null;
                string targetLogin = loginVisualization != null ? loginVisualization.Trim() : null;

                var meta = GetMetaObject(objMgr, projectHandle, targetGuid, true);
                if (meta == null)
                {
                    return new WebVisuConfigResult
                    {
                        success = false,
                        updated = false,
                        webVisuName = resolvedName,
                        webVisuKind = resolvedKind,
                        startVisualization = previousStart,
                        previousStartVisualization = previousStart,
                        availableVisualizations = availableVisus,
                        message = $"Failed to acquire modify lock for '{resolvedName}'."
                    };
                }

                bool committed = false;
                try
                {
                    var modObj = meta.GetType().GetProperty("Object")?.GetValue(meta, null);
                    if (!ApplyVisuClientSettingsToObject(modObj, targetStart, targetHtm, targetLogin, out string applyErr))
                    {
                        return new WebVisuConfigResult
                        {
                            success = false,
                            updated = false,
                            webVisuName = resolvedName,
                            webVisuKind = resolvedKind,
                            startVisualization = previousStart,
                            previousStartVisualization = previousStart,
                            availableVisualizations = availableVisus,
                            message = applyErr
                        };
                    }

                    CommitMetaObject(objMgr, meta, true);
                    committed = true;
                }
                finally
                {
                    if (!committed) CommitMetaObject(objMgr, meta, false);
                }

                var verifyObj = GetObjectFromMeta(objMgr, projectHandle, targetGuid, false);
                ReadVisuClientSettingsFromObject(verifyObj, result);
                result.previousStartVisualization = previousStart;
                result.updated = true;
                result.success = true;

                try
                {
                    var online = CodesysOnlineHelper.GetOnlineStatus();
                    if (online != null && online.isLoggedIn)
                    {
                        result.hints.Add("PLC is currently logged in. Call plc_logout(), compile_project(), and plc_login(mode=\"download\") so the running WebVisu serves the updated start page.");
                    }
                }
                catch { }

                result.hints = McpFeedbackHelper.TrimHints(result.hints);
                result.message = $"Updated {resolvedKind} '{resolvedName}' (startVisualization: '{previousStart}' -> '{result.startVisualization}').";
                return result;
            });
        }

    }
}
