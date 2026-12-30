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
        public static int NextMcpElemIndex(IEnumerable<string> existingNames)
        {
            int max = 0;
            if (existingNames != null)
            {
                foreach (var name in existingNames)
                {
                    if (string.IsNullOrWhiteSpace(name)) continue;
                    string s = name.Trim();
                    if (s.StartsWith("McpElem_", StringComparison.OrdinalIgnoreCase))
                    {
                        int n;
                        if (int.TryParse(s.Substring("McpElem_".Length), out n) && n > max)
                        {
                            max = n;
                        }
                    }
                }
            }
            return max + 1;
        }

        public static VisuElementInfo ResolveVisuElementSelector(IList<VisuElementInfo> elements, VisuElementPatch patch, out string error)
        {
            error = null;
            if (patch == null)
            {
                error = "Patch entry is null.";
                return null;
            }
            if (elements == null)
            {
                error = "Element list is null.";
                return null;
            }

            if (patch.id.HasValue)
            {
                var matches = elements.Where(e => e.id == patch.id.Value).ToList();
                if (matches.Count == 1) return matches[0];
                error = matches.Count == 0
                    ? $"No element found with id={patch.id.Value}."
                    : $"Ambiguous selector: {matches.Count} elements matched id={patch.id.Value}.";
                return null;
            }

            if (!string.IsNullOrWhiteSpace(patch.name))
            {
                string target = patch.name.Trim();
                var matches = elements.Where(e => string.Equals(e.name, target, StringComparison.OrdinalIgnoreCase)).ToList();
                if (matches.Count == 1) return matches[0];
                error = matches.Count == 0
                    ? $"No element found with name='{target}'."
                    : $"Ambiguous selector: {matches.Count} elements matched name='{target}'.";
                return null;
            }

            if (patch.index.HasValue)
            {
                int idx = patch.index.Value;
                if (idx >= 0 && idx < elements.Count) return elements[idx];
                error = $"Element index={idx} is out of range (0..{Math.Max(0, elements.Count - 1)}).";
                return null;
            }

            error = "Operation requires at least one selector: 'id', 'name', or 'index'.";
            return null;
        }

        private static object TryGetVisuPropertyValue(object elem, string[] candidatePaths)
        {
            if (elem == null || candidatePaths == null) return null;
            var getProp = elem.GetType().GetMethod("get_property", new[] { typeof(string) });
            if (getProp == null) return null;
            foreach (var path in candidatePaths)
            {
                try
                {
                    var val = getProp.Invoke(elem, new object[] { path });
                    if (val != null) return val;
                }
                catch { }
            }
            return null;
        }

        private static int? TryGetIntProp(object elem, string path)
        {
            var val = TryGetVisuPropertyValue(elem, new[] { path });
            if (val == null) return null;
            try { return Convert.ToInt32(val); }
            catch { return null; }
        }

        public static System.Drawing.Point[] ParseVisuPoints(IList<int[]> rawPoints)
        {
            if (rawPoints == null || rawPoints.Count == 0) return null;
            var pts = new List<System.Drawing.Point>();
            foreach (var p in rawPoints)
            {
                if (p == null || p.Length < 2) continue;
                pts.Add(new System.Drawing.Point(p[0], p[1]));
            }
            return pts.Count > 0 ? pts.ToArray() : null;
        }

        private static VisuElementInfo ReadVisuElementInfo(object elem, int index)
        {
            var info = new VisuElementInfo { index = index };
            if (elem == null) return info;

            try
            {
                var getId = elem.GetType().GetMethod("get_id", Type.EmptyTypes);
                if (getId != null) info.id = Convert.ToInt32(getId.Invoke(elem, null));
            }
            catch { }

            object raw = GetReadOnlyRawElement(elem);
            bool nonRect = false;
            try
            {
                if (raw != null)
                {
                    var rt = raw.GetType();
                    var instName = rt.GetProperty("InstanceName")?.GetValue(raw, null)?.ToString();
                    var elemName = rt.GetProperty("ElementName")?.GetValue(raw, null)?.ToString();
                    var typeName = rt.GetProperty("TypeName")?.GetValue(raw, null)?.ToString();
                    info.name = instName ?? string.Empty;
                    info.type = !string.IsNullOrEmpty(typeName) ? typeName : (elemName ?? string.Empty);

                    var rectTypeProp = rt.GetProperty("RectangleType");
                    if (rectTypeProp != null) nonRect = !Convert.ToBoolean(rectTypeProp.GetValue(raw, null));
                }
            }
            catch { }

            info.x = TryGetIntProp(elem, "Position.X");
            info.y = TryGetIntProp(elem, "Position.Y");
            info.width = TryGetIntProp(elem, "Position.Width");
            info.height = TryGetIntProp(elem, "Position.Height");

            if (raw != null && (nonRect || !info.x.HasValue || !info.y.HasValue))
            {
                System.Drawing.Rectangle r;
                if (TryGetSurroundingRect(raw, out r))
                {
                    info.x = r.X;
                    info.y = r.Y;
                    info.width = r.Width;
                    info.height = r.Height;
                }
                if (nonRect)
                {
                    try
                    {
                        var ptsVal = raw.GetType().GetProperty("Points")?.GetValue(raw, null) as System.Drawing.Point[];
                        if (ptsVal != null && ptsVal.Length > 0)
                        {
                            info.points = ptsVal.Select(pt => new[] { pt.X, pt.Y }).ToList();
                        }
                    }
                    catch { }
                }
            }

            var txtObj = TryGetVisuPropertyValue(elem, new[] { "Texts.Text", "Text properties.Text", "Text" });
            info.text = txtObj != null ? txtObj.ToString() : string.Empty;
            return info;
        }

        private static List<object> GetScriptVisualElementObjects(object elemListObj)
        {
            var result = new List<object>();
            if (elemListObj == null) return result;

            var lenMethod = elemListObj.GetType().GetMethod("__len__",
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var getItemMethod = elemListObj.GetType().GetMethod("get_Item", new[] { typeof(int) });
            if (lenMethod != null && getItemMethod != null)
            {
                int count = Convert.ToInt32(lenMethod.Invoke(elemListObj, null));
                for (int i = 0; i < count; i++)
                {
                    result.Add(getItemMethod.Invoke(elemListObj, new object[] { i }));
                }
                return result;
            }

            var enumerable = elemListObj as System.Collections.IEnumerable;
            if (enumerable != null)
            {
                foreach (var item in enumerable)
                {
                    result.Add(item);
                }
            }
            return result;
        }

        private static List<VisuElementInfo> ReadAllVisuElements(object elemListObj)
        {
            var list = new List<VisuElementInfo>();
            var objs = GetScriptVisualElementObjects(elemListObj);
            for (int i = 0; i < objs.Count; i++)
            {
                list.Add(ReadVisuElementInfo(objs[i], i));
            }
            return list;
        }

        private static object FindScriptVisualElementById(object elemListObj, int elemId)
        {
            foreach (var elem in GetScriptVisualElementObjects(elemListObj))
            {
                if (elem == null) continue;
                try
                {
                    var getId = elem.GetType().GetMethod("get_id", Type.EmptyTypes);
                    if (getId != null && Convert.ToInt32(getId.Invoke(elem, null)) == elemId)
                        return elem;
                }
                catch { }
            }
            return null;
        }

        private static bool TryClearInputActions(object visuExt, int elemId, List<string> warnings, string label)
        {
            if (visuExt == null) return false;
            try
            {
                var targetRawElem = FindModifyableRawElement(visuExt, elemId);
                if (targetRawElem == null)
                {
                    warnings?.Add($"{label}: raw element id={elemId} not found in VisualElemList.");
                    return false;
                }

                var inputConfig = targetRawElem.GetType().GetProperty("InputConfiguration")?.GetValue(targetRawElem, null);
                if (inputConfig == null) return true;

                var inputEvents = inputConfig.GetType().GetProperty("InputEvents")?.GetValue(inputConfig, null) as System.Collections.IEnumerable;
                if (inputEvents == null) return true;

                var setMethod = inputConfig.GetType().GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance)
                    .FirstOrDefault(m => m.Name == "SetInputActions" && m.GetParameters().Length == 2);
                if (setMethod == null)
                {
                    warnings?.Add($"{label}: InputConfigurationImpl.SetInputActions not found.");
                    return false;
                }

                var iInputActionType = FindLoadedType("_3S.CoDeSys.VisualElem.IInputAction");
                if (iInputActionType == null)
                {
                    var paramType = setMethod.GetParameters()[1].ParameterType;
                    if (paramType.IsGenericType) iInputActionType = paramType.GetGenericArguments()[0];
                }
                if (iInputActionType == null)
                {
                    warnings?.Add($"{label}: IInputAction type not found.");
                    return false;
                }

                var emptyActions = Array.CreateInstance(iInputActionType, 0);
                var eventsSnapshot = new List<object>();
                foreach (var ev in inputEvents)
                {
                    if (ev != null) eventsSnapshot.Add(ev);
                }
                foreach (var ev in eventsSnapshot)
                {
                    setMethod.Invoke(inputConfig, new object[] { ev, emptyActions });
                }
                return true;
            }
            catch (Exception ex)
            {
                warnings?.Add($"{label}: failed to clear existing input actions: {(ex.InnerException ?? ex).Message}");
                return false;
            }
        }

        public static string NormalizeVisuInterfaceDeclaration(string raw)
        {
            if (raw == null) return null;
            return raw.Replace("\r\n", "\n").Replace("\r", "\n").Replace("\n", "\r\n").TrimEnd();
        }

        private static string TryReadVisuInterfaceDeclaration(object visuExt)
        {
            if (visuExt == null) return null;
            try
            {
                const System.Reflection.BindingFlags anyInstance =
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                var getReadable = visuExt.GetType().GetMethod("GetReadable", anyInstance, null, Type.EmptyTypes, null);
                var vo = getReadable?.Invoke(visuExt, null);
                if (vo == null) return null;
                var ifaceDoc = vo.GetType().GetProperty("Interface", anyInstance)?.GetValue(vo, null);
                if (ifaceDoc == null) return null;
                var textProp = ifaceDoc.GetType().GetProperty("Text", anyInstance);
                return textProp?.GetValue(ifaceDoc, null)?.ToString();
            }
            catch
            {
                return null;
            }
        }

        private static bool TryApplyVisuInterfaceDeclaration(object visuExt, string interfaceDeclaration, List<string> warnings)
        {
            if (visuExt == null || interfaceDeclaration == null) return false;
            try
            {
                const System.Reflection.BindingFlags anyInstance =
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                var getMod = visuExt.GetType().GetMethod("GetModifyable", anyInstance, null, Type.EmptyTypes, null);
                var modWrapper = getMod?.Invoke(visuExt, null);
                var modObj = modWrapper?.GetType().GetProperty("Object", anyInstance)?.GetValue(modWrapper, null);
                if (modObj == null)
                {
                    warnings?.Add("interface_declaration: GetModifyable().Object returned null.");
                    return false;
                }

                var ifaceDoc = modObj.GetType().GetProperty("Interface", anyInstance)?.GetValue(modObj, null);
                if (ifaceDoc == null)
                {
                    warnings?.Add("interface_declaration: IVisualObject.Interface is null.");
                    return false;
                }

                var textProp = ifaceDoc.GetType().GetProperty("Text", anyInstance);
                if (textProp == null || !textProp.CanWrite)
                {
                    warnings?.Add("interface_declaration: ITextDocument.Text setter not available.");
                    return false;
                }

                string normalized = NormalizeVisuInterfaceDeclaration(interfaceDeclaration);
                textProp.SetValue(ifaceDoc, normalized, null);

                // Ensure FrameInterfaceConfiguration exists (IVisualObject9) so consumer VisuFbFrame resolves parameters.
                try
                {
                    var ficProp = modObj.GetType().GetProperty("FrameInterfaceConfiguration", anyInstance);
                    var ficVal = ficProp?.GetValue(modObj, null);
                    if (ficVal == null)
                    {
                        var createFic = modObj.GetType().GetMethod("CreateFrameInterfaceConfiguration", anyInstance, null, Type.EmptyTypes, null);
                        createFic?.Invoke(modObj, null);
                    }
                }
                catch (Exception ficEx)
                {
                    warnings?.Add($"interface_declaration: CreateFrameInterfaceConfiguration warning: {(ficEx.InnerException ?? ficEx).Message}");
                }

                try
                {
                    var updateLm = modObj.GetType().GetMethod("UpdateLanguageModel", anyInstance, null, Type.EmptyTypes, null);
                    updateLm?.Invoke(modObj, null);
                }
                catch (Exception lmEx)
                {
                    warnings?.Add($"interface_declaration: UpdateLanguageModel warning: {(lmEx.InnerException ?? lmEx).Message}");
                }

                return true;
            }
            catch (Exception ex)
            {
                warnings?.Add($"interface_declaration: failed to apply declaration: {(ex.InnerException ?? ex).Message}");
                return false;
            }
        }

        private static VisuCreateResult TryCreateVisualizationNative(
            string visuName,
            int width,
            int height,
            List<VisuControlSpec> controls,
            string parentPath,
            bool overwrite,
            string interfaceDeclaration,
            out string fallbackReason)
        {
            fallbackReason = null;

            var visualElemEnumType = FindLoadedType("_3S.CoDeSys.ScriptDriverVisualization.VisualObject.VisualElementType");
            var containerType = FindLoadedType("_3S.CoDeSys.ScriptDriverVisualization.VisualObject.IScriptVisualObjectContainer");
            var visuObjType = FindLoadedType("_3S.CoDeSys.ScriptDriverVisualization.VisualObject.IScriptVisualObject");
            var eventEnumType = FindLoadedType("_3S.CoDeSys.ScriptDriverVisualization.VisualObject.InputActionEventType");
            var actionFactoryType = FindLoadedType("_3S.CoDeSys.ScriptDriverVisualization.VisualObject.ScriptInputActionFactory");

            if (visualElemEnumType == null || containerType == null || visuObjType == null)
            {
                fallbackReason = "ScriptDriverVisualization plugin types not loaded in AppDomain.";
                return null;
            }

            int timeoutMs = ComputeVisuOperationTimeoutMs(controls != null ? controls.Count : 0);
            try
            {
                return CodesysContext.RunOnPrimaryThread(() =>
                {
                    var warnings = new List<string>();
                    var proj = CodesysContext.PrimaryProject;
                    if (proj == null) throw new InvalidOperationException("No active project open.");

                    var activeAppObj = GetActiveApplicationObject(proj);
                    object targetObj = string.IsNullOrWhiteSpace(parentPath)
                        ? (activeAppObj ?? (object)CodesysContext.PrimaryProjectExtended ?? proj)
                        : (FindObjectByName(parentPath.Trim()) ?? EnsureFolderPath(parentPath.Trim()));

                    int conflictsResolved = 0;
                    object createdObj = null;
                    bool reusedExisting = false;
                    var parentTree = targetObj as IScriptTreeObject ?? GetExtension<IScriptTreeObject>(targetObj);
                    if (parentTree != null)
                    {
                        var existing = parentTree.find(visuName, false);
                        if (existing != null && existing.Count > 0)
                        {
                            if (!overwrite)
                            {
                                return new VisuCreateResult
                                {
                                    success = false,
                                    visuName = visuName,
                                    elementCount = 0,
                                    creationMode = "native_api",
                                    conflictsResolved = 0,
                                    message = $"Visualization '{visuName}' already exists and overwrite=false."
                                };
                            }
                            foreach (var exObj in existing)
                            {
                                var exVisuExt = GetExtensionByType(exObj, visuObjType);
                                if (exVisuExt != null && createdObj == null)
                                {
                                    createdObj = exObj;
                                    reusedExisting = true;
                                    conflictsResolved++;
                                }
                                else
                                {
                                    var so = exObj as IScriptObject ?? (exObj as IExtendedObject<IScriptObject>)?.BaseObject;
                                    so?.remove();
                                    conflictsResolved++;
                                }
                            }
                        }
                    }

                    if (createdObj == null)
                    {
                        var container = GetExtensionByType(targetObj, containerType);
                        if (container != null)
                        {
                            var createMethod = container.GetType().GetMethod("create_visualobject", new[] { typeof(string) });
                            if (createMethod == null)
                            {
                                throw new InvalidOperationException("IScriptVisualObjectContainer.create_visualobject(string) not found.");
                            }

                            createdObj = createMethod.Invoke(container, new object[] { visuName });
                            if (createdObj == null)
                            {
                                throw new InvalidOperationException($"create_visualobject('{visuName}') returned null.");
                            }
                        }
                        else
                        {
                            // Subfolder under Application: walk up IScriptObject.parent to find an ancestor IScriptVisualObjectContainer,
                            // create the Visualization there, and move it into the target folder.
                            object ancestorContainer = null;
                            object cur = targetObj;
                            for (int hop = 0; hop < 32 && cur != null; hop++)
                            {
                                var curScript = GetExtension<IScriptObject>(cur) ?? cur as IScriptObject;
                                object parent = curScript?.parent;
                                if (parent == null) break;
                                var candidate = GetExtensionByType(parent, containerType);
                                if (candidate != null)
                                {
                                    ancestorContainer = candidate;
                                    break;
                                }
                                cur = parent;
                            }

                            string pouSubIgnored;
                            if (ancestorContainer == null &&
                                (string.IsNullOrWhiteSpace(parentPath) || !IsPouPoolRootPath(parentPath, out pouSubIgnored)) &&
                                activeAppObj != null)
                            {
                                ancestorContainer = GetExtensionByType(activeAppObj, containerType);
                            }

                            var targetExt = targetObj as IExtendedObject<IScriptObject>;
                            if (ancestorContainer == null || targetExt == null)
                            {
                                throw new InvalidOperationException($"Target container '{parentPath ?? "Application"}' does not expose IScriptVisualObjectContainer.");
                            }

                            var createMethod = ancestorContainer.GetType().GetMethod("create_visualobject", new[] { typeof(string) });
                            if (createMethod == null)
                            {
                                throw new InvalidOperationException("IScriptVisualObjectContainer.create_visualobject(string) not found.");
                            }

                            createdObj = createMethod.Invoke(ancestorContainer, new object[] { visuName });
                            if (createdObj == null)
                            {
                                throw new InvalidOperationException($"create_visualobject('{visuName}') returned null.");
                            }

                            var createdScriptObj = GetExtension<IScriptObject>(createdObj) ?? createdObj as IScriptObject;
                            if (createdScriptObj == null)
                            {
                                throw new InvalidOperationException($"Created visualization '{visuName}' does not expose IScriptObject for moving into '{parentPath}'.");
                            }
                            try
                            {
                                createdScriptObj.move(targetExt, -1);
                            }
                            catch
                            {
                                try { createdScriptObj.remove(); } catch { }
                                throw;
                            }
                        }
                    }

                    var visuExt = GetExtensionByType(createdObj, visuObjType);
                    if (visuExt == null)
                    {
                        throw new InvalidOperationException($"Created visualization '{visuName}' does not expose IScriptVisualObject.");
                    }

                    var beginMod = visuExt.GetType().GetMethod("begin_modify",
                        System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    var endMod = visuExt.GetType().GetMethod("end_modify",
                        System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

                    object actionFactory = null;
                    if (actionFactoryType != null)
                    {
                        try { actionFactory = Activator.CreateInstance(actionFactoryType, true); }
                        catch (Exception ex) { warnings.Add($"ScriptInputActionFactory init failed: {(ex.InnerException ?? ex).Message}"); }
                    }

                    int addedCount = 0;
                    var list = controls ?? new List<VisuControlSpec>();
                    var pendingTrends = new List<PendingTrendConfig>();

                    // Pre-create project-level AlarmConfiguration outside begin_modify/end_modify
                    for (int i = 0; i < list.Count; i++)
                    {
                        var ctrl = list[i] ?? new VisuControlSpec();
                        var map = ResolveNativeVisuControl(ctrl.type);
                        string repoTypeName = map.RepositoryTypeName ?? string.Empty;
                        if (string.Equals(repoTypeName, "VisuFbElemAlarmBanner", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(repoTypeName, "VisuFbElemAlarmTable", StringComparison.OrdinalIgnoreCase))
                        {
                            string alarmExpr = !string.IsNullOrWhiteSpace(ctrl.alarmExpression) ? ctrl.alarmExpression : ctrl.variable;
                            EnsureAlarmConfiguration(alarmExpr, ctrl.alarmMessage, warnings, $"ctrl[{i}:{map.NormalizedType}].alarm");
                        }
                    }

                    Guid owningVisuGuid = Guid.Empty;
                    if (beginMod != null) beginMod.Invoke(visuExt, null);
                    try
                    {
                        if (interfaceDeclaration != null)
                        {
                            TryApplyVisuInterfaceDeclaration(visuExt, interfaceDeclaration, warnings);
                        }

                        var elemListProp = visuExt.GetType().GetProperty("visual_element_list");
                        var elemListObj = elemListProp?.GetValue(visuExt, null);
                        if (elemListObj == null)
                            throw new InvalidOperationException("IScriptVisualObject.visual_element_list is null.");

                        if (reusedExisting)
                        {
                            var lenMethod = elemListObj.GetType().GetMethod("__len__",
                                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                            var removeAtMethod = elemListObj.GetType().GetMethod("remove_at", new[] { typeof(int) });
                            if (lenMethod != null && removeAtMethod != null)
                            {
                                int safety = 0;
                                while (safety++ < 2000 && Convert.ToInt32(lenMethod.Invoke(elemListObj, null)) > 0)
                                {
                                    removeAtMethod.Invoke(elemListObj, new object[] { 0 });
                                }
                            }
                        }

                        var addByEnum = elemListObj.GetType().GetMethod("add_element", new[] { visualElemEnumType });
                        var createdScriptObj = createdObj as IScriptObject ?? (createdObj as IExtendedObject<IScriptObject>)?.BaseObject;
                        owningVisuGuid = createdScriptObj != null ? createdScriptObj.guid : Guid.Empty;

                        for (int i = 0; i < list.Count; i++)
                        {
                            var ctrl = list[i] ?? new VisuControlSpec();
                            var map = ResolveNativeVisuControl(ctrl.type);
                            string label = $"ctrl[{i}:{map.NormalizedType}]";
                            var elem = AddVisuControlElement(
                                visuExt,
                                elemListObj,
                                addByEnum,
                                visualElemEnumType,
                                owningVisuGuid,
                                ctrl,
                                $"McpElem_{i + 1}",
                                actionFactory,
                                eventEnumType,
                                warnings,
                                label);
                            if (elem != null)
                            {
                                addedCount++;
                                if (string.Equals(map.RepositoryTypeName, "VisuFbElemTrend", StringComparison.OrdinalIgnoreCase))
                                {
                                    var getId = elem.GetType().GetMethod("get_id", Type.EmptyTypes);
                                    int elemId = getId != null ? Convert.ToInt32(getId.Invoke(elem, null)) : -1;
                                    string pktName = null;
                                    var rawElem = elemId >= 0 ? FindModifyableRawElement(visuExt, elemId) : null;
                                    var ctn = FindElementPacketContainer(rawElem, out _);
                                    if (ctn != null)
                                    {
                                        var anyI = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                                        var pkt = ctn.GetType().GetProperty("Packet", anyI)?.GetValue(ctn, null);
                                        pktName = pkt?.GetType().GetProperty("PacketName", anyI)?.GetValue(pkt, null)?.ToString();
                                    }
                                    if (!string.IsNullOrWhiteSpace(pktName))
                                    {
                                        pendingTrends.Add(new PendingTrendConfig
                                        {
                                            ElementId = elemId,
                                            PacketName = pktName,
                                            TaskName = ctrl.taskName,
                                            TraceVariables = NormalizeTraceVariableList(ctrl.traceVariables, ctrl.variable),
                                            Label = $"{label}.trend"
                                        });
                                    }
                                }
                            }
                        }
                    }
                    finally
                    {
                        if (endMod != null) endMod.Invoke(visuExt, null);
                    }

                    // Ensure matching TrendRecordingObject exists and is configured outside begin_modify/end_modify
                    foreach (var pt in pendingTrends)
                    {
                        EnsureTrendRecordingObject(pt.PacketName, pt.TaskName, pt.TraceVariables, warnings, pt.Label);
                    }

                    var hints = new List<string>();
                    AnalyzeVisuPreventiveDiagnostics(BuildVisuDiagnosticSnapshots(list), warnings, hints);

                    return new VisuCreateResult
                    {
                        success = true,
                        visuName = visuName,
                        elementCount = addedCount,
                        creationMode = "native_api",
                        importResult = "native_ok",
                        conflictsResolved = conflictsResolved,
                        warnings = warnings,
                        hints = hints,
                        interfaceDeclaration = TryReadVisuInterfaceDeclaration(visuExt),
                        message = $"Created native Visualization '{visuName}' with {addedCount} control(s)" +
                                  (warnings.Count > 0 ? $" ({warnings.Count} warning(s))." : ".")
                    };
                }, timeoutMs);
            }
            catch (TimeoutException tex)
            {
                CodesysContext.LogToIde($"[Visu] TryCreateVisualizationNative('{visuName}') timed out after {timeoutMs}ms (UI thread work may still be completing): {tex}", 4);
                throw new TimeoutException(
                    $"Native Visualization creation for '{visuName}' timed out after {timeoutMs}ms while waiting for the CODESYS UI thread (controls={(controls != null ? controls.Count : 0)}). Skipped XML fallback because the UI thread operation may still be completing; inspect the visualization before retrying.",
                    tex);
            }
            catch (Exception ex)
            {
                CodesysContext.LogToIde($"[Visu] TryCreateVisualizationNative('{visuName}') failed, falling back to XML: {ex}", 4);
                fallbackReason = FormatVisuNativeException(ex);
                return null;
            }
        }

        public static int ComputeVisuOperationTimeoutMs(int itemCount)
        {
            const int baseMs = 60000;
            const int perItemMs = 1500;
            const int maxMs = 300000;
            int count = itemCount < 0 ? 0 : itemCount;
            long total = baseMs + (long)count * perItemMs;
            return (int)Math.Min(maxMs, Math.Max(baseMs, total));
        }

        public static string FormatVisuNativeException(Exception ex)
        {
            if (ex == null) return string.Empty;
            var cur = ex;
            while (cur is System.Reflection.TargetInvocationException && cur.InnerException != null)
            {
                cur = cur.InnerException;
            }
            return $"{cur.GetType().Name}: {cur.Message}";
        }

        public static string FormatVisuFallbackFailureMessage(string visuName, string nativeFallbackReason, Exception xmlFallbackException)
        {
            string xmlErr = xmlFallbackException == null
                ? "unknown XML fallback error"
                : FormatVisuNativeException(xmlFallbackException);
            if (!string.IsNullOrWhiteSpace(nativeFallbackReason))
            {
                return $"Failed to create Visualization '{visuName}'. Native API failed ({nativeFallbackReason}); XML fallback also failed: {xmlErr}";
            }
            return $"Failed to create Visualization '{visuName}'. XML fallback failed: {xmlErr}";
        }

        public static VisuCreateResult CreateVisualization(
            string visuName,
            int width = 800,
            int height = 600,
            List<VisuControlSpec> controls = null,
            string parentPath = null,
            bool overwrite = true,
            string interfaceDeclaration = null,
            VisuLayoutLintOptions lintOptions = null)
        {
            if (string.IsNullOrWhiteSpace(visuName))
                throw new ArgumentException("Parameter 'visu_name' is required.");

            string cleanName = visuName.Trim();
            VisuLayoutLintReport lintReport = null;
            if (lintOptions != null && lintOptions.enabled)
            {
                var effOpts = new VisuLayoutLintOptions
                {
                    enabled = true,
                    canvasWidth = lintOptions.canvasWidth ?? width,
                    canvasHeight = lintOptions.canvasHeight ?? height,
                    reservedZones = lintOptions.reservedZones,
                    includeDemoWatermarkZone = lintOptions.includeDemoWatermarkZone
                };
                lintReport = LintVisuLayout(ConvertControlsToElementInfos(controls), effOpts);
            }

            string fallbackReason;
            var nativeRes = TryCreateVisualizationNative(cleanName, width, height, controls, parentPath, overwrite, interfaceDeclaration, out fallbackReason);
            if (nativeRes != null)
            {
                if (lintReport != null)
                {
                    nativeRes.layoutLint = lintReport;
                    if (lintReport.totalIssues > 0)
                    {
                        nativeRes.warnings.Add($"Layout lint found {lintReport.totalIssues} issue(s): {lintReport.outOfBoundsCount} out-of-bounds, {lintReport.overlapCount} overlap(s), {lintReport.reservedZoneCount} reserved-zone collision(s).");
                    }
                }
                return nativeRes;
            }

            string xml = BuildNativeVisuXml(cleanName, width, height, controls, interfaceDeclaration, parentPath);
            string tempDir = Path.Combine(Path.GetTempPath(), "codesys_visu_created");
            if (!Directory.Exists(tempDir)) Directory.CreateDirectory(tempDir);
            string tempPath = Path.Combine(tempDir, $"{cleanName}_{DateTime.UtcNow:yyyyMMdd_HHmmss_fff}.export");
            File.WriteAllText(tempPath, xml, new UTF8Encoding(false));

            VisuImportResult imp;
            try
            {
                imp = ImportVisuXml(tempPath, parentPath, overwrite);
            }
            catch (Exception impEx)
            {
                throw new InvalidOperationException(
                    FormatVisuFallbackFailureMessage(cleanName, fallbackReason, impEx),
                    impEx);
            }
            var warnings = new List<string>();
            if (!string.IsNullOrEmpty(fallbackReason))
                warnings.Add($"Native API unavailable, used XML fallback: {fallbackReason}");

            bool noChanges = string.Equals(imp.importResult, "no_changes", StringComparison.OrdinalIgnoreCase);
            var hints = McpFeedbackHelper.BuildVisuCreateHints(cleanName, fallbackReason, imp.importResult);
            var preventiveHints = new List<string>();
            AnalyzeVisuPreventiveDiagnostics(BuildVisuDiagnosticSnapshots(controls), warnings, preventiveHints);
            var seenHints = new HashSet<string>(hints, StringComparer.OrdinalIgnoreCase);
            foreach (var ph in preventiveHints)
            {
                if (!string.IsNullOrWhiteSpace(ph) && seenHints.Add(ph))
                    hints.Add(ph);
            }
            hints = McpFeedbackHelper.TrimHints(hints);
            bool effectiveSuccess = imp.success && !noChanges;

            string msg;
            if (noChanges)
                msg = $"Visualization '{cleanName}' was NOT modified (XML fallback returned no_changes).";
            else if (imp.success)
                msg = $"Created Visualization '{cleanName}' with {(controls != null ? controls.Count : 0)} control(s) via XML fallback ({imp.importResult}).";
            else
                msg = imp.message;

            if (lintReport != null && lintReport.totalIssues > 0)
            {
                warnings.Add($"Layout lint found {lintReport.totalIssues} issue(s): {lintReport.outOfBoundsCount} out-of-bounds, {lintReport.overlapCount} overlap(s), {lintReport.reservedZoneCount} reserved-zone collision(s).");
            }

            return new VisuCreateResult
            {
                success = effectiveSuccess,
                visuName = cleanName,
                elementCount = controls != null ? controls.Count : 0,
                creationMode = "xml_fallback",
                importResult = imp.importResult,
                conflictsResolved = imp.conflictsResolved,
                xmlPath = tempPath,
                warnings = warnings,
                hints = hints,
                layoutLint = lintReport,
                message = msg
            };
        }

        public static VisuEditResult EditVisualization(
            string visuName,
            List<VisuElementPatch> operations = null,
            string interfaceDeclaration = null,
            VisuLayoutLintOptions lintOptions = null)
        {
            if (string.IsNullOrWhiteSpace(visuName))
                throw new ArgumentException("Parameter 'visu_name' is required.");

            string cleanName = visuName.Trim();
            var ops = operations ?? new List<VisuElementPatch>();

            // Pure validation before touching IDE
            for (int i = 0; i < ops.Count; i++)
            {
                var p = ops[i];
                if (p == null)
                    throw new ArgumentException($"operations[{i}] is null.");
                string op = (p.op ?? string.Empty).Trim().ToLowerInvariant();
                if (op != "add" && op != "update" && op != "delete")
                    throw new ArgumentException($"operations[{i}]: invalid op '{p.op}'. Supported: 'add', 'update', 'delete'.");
                if ((op == "update" || op == "delete") && !p.id.HasValue && string.IsNullOrWhiteSpace(p.name) && !p.index.HasValue)
                    throw new ArgumentException($"operations[{i}] ('{op}'): requires at least one selector ('id', 'name', or 'index').");
            }

            if (!CodesysContext.HasSystem)
            {
                return new VisuEditResult
                {
                    success = false,
                    visuName = cleanName,
                    message = "CODESYS IDE context is not available (offline)."
                };
            }

            var visualElemEnumType = FindLoadedType("_3S.CoDeSys.ScriptDriverVisualization.VisualObject.VisualElementType");
            var visuObjType = FindLoadedType("_3S.CoDeSys.ScriptDriverVisualization.VisualObject.IScriptVisualObject");
            var eventEnumType = FindLoadedType("_3S.CoDeSys.ScriptDriverVisualization.VisualObject.InputActionEventType");
            var actionFactoryType = FindLoadedType("_3S.CoDeSys.ScriptDriverVisualization.VisualObject.ScriptInputActionFactory");

            if (visualElemEnumType == null || visuObjType == null)
            {
                return new VisuEditResult
                {
                    success = false,
                    visuName = cleanName,
                    message = "ScriptDriverVisualization plugin types not loaded in AppDomain (no XML fallback for incremental editing)."
                };
            }

            int editTimeoutMs = ComputeVisuOperationTimeoutMs(ops.Count);
            return CodesysContext.RunOnPrimaryThread(() =>
            {
                var warnings = new List<string>();
                var proj = CodesysContext.PrimaryProject;
                if (proj == null)
                    throw new InvalidOperationException("No active project open.");

                var foundObj = FindObjectByName(cleanName);
                if (foundObj == null)
                {
                    return new VisuEditResult
                    {
                        success = false,
                        visuName = cleanName,
                        message = $"Visualization '{cleanName}' not found. Use create_visualization to create a new Visualization."
                    };
                }

                var visuExt = GetExtensionByType(foundObj, visuObjType);
                if (visuExt == null)
                {
                    return new VisuEditResult
                    {
                        success = false,
                        visuName = cleanName,
                        message = $"Object '{cleanName}' does not expose IScriptVisualObject."
                    };
                }

                var elemListProp = visuExt.GetType().GetProperty("visual_element_list");
                var elemListObj = elemListProp?.GetValue(visuExt, null);
                if (elemListObj == null)
                    throw new InvalidOperationException("IScriptVisualObject.visual_element_list is null.");

                var beforeList = ReadAllVisuElements(elemListObj);

                if (ops.Count == 0 && interfaceDeclaration == null)
                {
                    var roHints = new List<string>();
                    AnalyzeVisuPreventiveDiagnostics(ReadLiveVisuDiagnosticSnapshots(elemListObj), warnings, roHints);
                    VisuLayoutLintReport roLint = null;
                    if (lintOptions != null && lintOptions.enabled)
                    {
                        roLint = LintVisuLayout(beforeList, lintOptions);
                        if (roLint.totalIssues > 0)
                        {
                            warnings.Add($"Layout lint found {roLint.totalIssues} issue(s): {roLint.outOfBoundsCount} out-of-bounds, {roLint.overlapCount} overlap(s), {roLint.reservedZoneCount} reserved-zone collision(s).");
                        }
                    }
                    return new VisuEditResult
                    {
                        success = true,
                        visuName = cleanName,
                        elementsBefore = beforeList.Count,
                        elementsAfter = beforeList.Count,
                        elements = beforeList,
                        warnings = warnings,
                        hints = roHints,
                        interfaceDeclaration = TryReadVisuInterfaceDeclaration(visuExt),
                        layoutLint = roLint,
                        message = $"Read-only inventory of Visualization '{cleanName}': {beforeList.Count} element(s)" +
                                  (warnings.Count > 0 ? $" ({warnings.Count} warning(s))." : ".")
                    };
                }

                // Fail-fast pre-validation: resolve every update/delete selector before any mutation
                var resolvedTargets = new Dictionary<int, VisuElementInfo>();
                var deletedIds = new HashSet<int>();
                for (int i = 0; i < ops.Count; i++)
                {
                    var p = ops[i];
                    string op = p.op.Trim().ToLowerInvariant();
                    if (op == "add") continue;

                    string selErr;
                    var target = ResolveVisuElementSelector(beforeList, p, out selErr);
                    if (target == null)
                    {
                        return new VisuEditResult
                        {
                            success = false,
                            visuName = cleanName,
                            elementsBefore = beforeList.Count,
                            elementsAfter = beforeList.Count,
                            elements = beforeList,
                            message = $"Aborted before modification — operations[{i}] ('{op}'): {selErr}"
                        };
                    }
                    if (deletedIds.Contains(target.id))
                    {
                        return new VisuEditResult
                        {
                            success = false,
                            visuName = cleanName,
                            elementsBefore = beforeList.Count,
                            elementsAfter = beforeList.Count,
                            elements = beforeList,
                            message = $"Aborted before modification — operations[{i}] ('{op}'): element id={target.id} was already targeted for deletion."
                        };
                    }
                    resolvedTargets[i] = target;
                    if (op == "delete") deletedIds.Add(target.id);
                }

                var beginMod = visuExt.GetType().GetMethod("begin_modify",
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var endMod = visuExt.GetType().GetMethod("end_modify",
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

                object actionFactory = null;
                if (actionFactoryType != null)
                {
                    try { actionFactory = Activator.CreateInstance(actionFactoryType, true); }
                    catch (Exception ex) { warnings.Add($"ScriptInputActionFactory init failed: {(ex.InnerException ?? ex).Message}"); }
                }

                var foundScriptObj = foundObj as IScriptObject ?? (foundObj as IExtendedObject<IScriptObject>)?.BaseObject;
                Guid owningVisuGuid = foundScriptObj != null ? foundScriptObj.guid : Guid.Empty;
                int nextIdx = NextMcpElemIndex(beforeList.Select(e => e.name));
                int added = 0, updated = 0, deleted = 0;
                var pendingTrends = new List<PendingTrendConfig>();
                var appliedPropsById = new Dictionary<int, IDictionary<string, object>>();

                // Pre-create project-level AlarmConfiguration outside begin_modify/end_modify
                for (int i = 0; i < ops.Count; i++)
                {
                    var p = ops[i];
                    if (p == null) continue;
                    string op = (p.op ?? string.Empty).Trim().ToLowerInvariant();
                    if (op == "add")
                    {
                        var map = ResolveNativeVisuControl(p.type ?? "label");
                        string repoTypeName = map.RepositoryTypeName ?? string.Empty;
                        if (string.Equals(repoTypeName, "VisuFbElemAlarmBanner", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(repoTypeName, "VisuFbElemAlarmTable", StringComparison.OrdinalIgnoreCase))
                        {
                            string alarmExpr = !string.IsNullOrWhiteSpace(p.alarmExpression) ? p.alarmExpression : p.variable;
                            EnsureAlarmConfiguration(alarmExpr, p.alarmMessage, warnings, $"ops[{i}:add].alarm");
                        }
                    }
                    else if (op == "update" && resolvedTargets.ContainsKey(i))
                    {
                        string targetType = resolvedTargets[i].type ?? string.Empty;
                        if (targetType.IndexOf("AlarmBanner", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            targetType.IndexOf("AlarmTable", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            !string.IsNullOrWhiteSpace(p.alarmExpression))
                        {
                            string alarmExpr = !string.IsNullOrWhiteSpace(p.alarmExpression) ? p.alarmExpression : p.variable;
                            EnsureAlarmConfiguration(alarmExpr, p.alarmMessage, warnings, $"ops[{i}:update].alarm");
                        }
                    }
                }

                if (beginMod != null) beginMod.Invoke(visuExt, null);
                try
                {
                    if (interfaceDeclaration != null)
                    {
                        TryApplyVisuInterfaceDeclaration(visuExt, interfaceDeclaration, warnings);
                    }

                    var addByEnum = elemListObj.GetType().GetMethod("add_element", new[] { visualElemEnumType });
                    var removeById = elemListObj.GetType().GetMethod("remove_id", new[] { typeof(int) });

                    for (int i = 0; i < ops.Count; i++)
                    {
                        var p = ops[i];
                        string op = p.op.Trim().ToLowerInvariant();
                        string label = $"ops[{i}:{op}]";

                        if (op == "delete")
                        {
                            var target = resolvedTargets[i];
                            if (removeById == null)
                                throw new InvalidOperationException("IScriptVisualElementList.remove_id(int) not found.");
                            removeById.Invoke(elemListObj, new object[] { target.id });
                            deleted++;
                        }
                        else if (op == "update")
                        {
                            var target = resolvedTargets[i];
                            var elem = FindScriptVisualElementById(elemListObj, target.id);
                            if (elem == null)
                            {
                                warnings.Add($"{label}: element id={target.id} no longer found during update.");
                                continue;
                            }

                            if ((p.points != null && p.points.Count >= 2) ||
                                (IsNonRectangularElement(elem) && (p.x.HasValue || p.y.HasValue || p.width.HasValue || p.height.HasValue)))
                            {
                                TryApplyVertexGeometry(visuExt, elem, p.points, p.x, p.y, p.width, p.height, true, warnings, label);
                            }
                            else
                            {
                                if (p.x.HasValue) TrySetVisuProperty(elem, new[] { "Position.X" }, p.x.Value, warnings, label);
                                if (p.y.HasValue) TrySetVisuProperty(elem, new[] { "Position.Y" }, p.y.Value, warnings, label);
                                if (p.width.HasValue) TrySetVisuProperty(elem, new[] { "Position.Width" }, p.width.Value, warnings, label);
                                if (p.height.HasValue) TrySetVisuProperty(elem, new[] { "Position.Height" }, p.height.Value, warnings, label);
                            }

                            if (p.text != null)
                            {
                                TrySetVisuProperty(elem, new[] { "Texts.Text", "Text properties.Text", "Text" }, p.text, warnings, label);
                            }

                            if (p.fontSize.HasValue && p.fontSize.Value > 0)
                            {
                                TrySetVisuProperty(elem, new[] { "Font variables.Font size", "Text properties.Font size" }, p.fontSize.Value, null, null);
                            }

                            if (p.variable != null)
                            {
                                var map = ResolveNativeVisuControl(target.type);
                                if (map.UsesValueVariable)
                                {
                                    TrySetVisuProperty(elem, new[] { "Variable", "Value" }, p.variable, warnings, label);
                                }
                                else
                                {
                                    TrySetVisuProperty(elem, new[] { "Text variables.Text variable", "TextVariable" }, p.variable, warnings, label);
                                }
                            }

                            if (p.frameReferences != null || (p.frameReferenceParameters != null && p.frameReferenceParameters.Count > 0))
                            {
                                var effectiveRefs = (p.frameReferences != null && p.frameReferences.Count > 0)
                                    ? p.frameReferences
                                    : p.frameReferenceParameters.Keys.ToList();
                                TrySetFrameReferences(visuExt, elem, effectiveRefs, p.frameReferenceParameters, warnings, label);
                            }

                            if (p.action != null || p.stCode != null || p.targetVisu != null)
                            {
                                string effAction = (p.action ?? string.Empty).Trim().ToLowerInvariant();
                                if (string.IsNullOrEmpty(effAction) && !string.IsNullOrWhiteSpace(p.stCode))
                                {
                                    effAction = "st_code";
                                }
                                if (TryClearInputActions(visuExt, target.id, warnings, label) && effAction != "none")
                                {
                                    ApplyVisuInputAction(
                                        elem, effAction, p.variable, p.stCode,
                                        p.targetVisu, p.dialogResult, p.dialogModal, p.dialogCentered,
                                        actionFactory, eventEnumType, warnings, label);
                                }
                            }

                            if (!string.IsNullOrWhiteSpace(p.toggleColorVariable))
                            {
                                TrySetVisuProperty(elem, new[] { "Color variables.Toggle color" }, p.toggleColorVariable.Trim(), warnings, $"{label}.toggle_color_variable");
                            }
                            if (!string.IsNullOrWhiteSpace(p.fillColor))
                            {
                                ApplyVisuColorProperty(elem, "Normal state.Fill color", p.fillColor, warnings, $"{label}.fill_color");
                            }
                            if (!string.IsNullOrWhiteSpace(p.frameColor))
                            {
                                ApplyVisuColorProperty(elem, "Normal state.Frame color", p.frameColor, warnings, $"{label}.frame_color");
                            }
                            if (!string.IsNullOrWhiteSpace(p.alarmFillColor))
                            {
                                ApplyVisuColorProperty(elem, "Alarm state.Fill color", p.alarmFillColor, warnings, $"{label}.alarm_fill_color");
                            }
                            if (!string.IsNullOrWhiteSpace(p.alarmFrameColor))
                            {
                                ApplyVisuColorProperty(elem, "Alarm state.Frame color", p.alarmFrameColor, warnings, $"{label}.alarm_frame_color");
                            }

                            if (!string.IsNullOrWhiteSpace(p.dataArray))
                            {
                                TryApplyDataArrayConfig(visuExt, elem, owningVisuGuid, p.dataArray, warnings, $"{label}.data_array");
                            }

                            if ((p.curves != null && p.curves.Count > 0) ||
                                (!string.IsNullOrWhiteSpace(p.xVariable) && !string.IsNullOrWhiteSpace(p.yVariable)))
                            {
                                TryApplyXyChartConfig(visuExt, elem, p.xVariable, p.yVariable, p.curves, warnings, $"{label}.xy_chart");
                            }

                            string targetType = target.type ?? string.Empty;
                            if (targetType.IndexOf("RuntimeTrace", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                targetType.IndexOf("Trend", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                var traceVars = NormalizeTraceVariableList(p.traceVariables, p.variable);
                                if (!string.IsNullOrWhiteSpace(p.taskName) || traceVars.Count > 0)
                                {
                                    string cfgLabel = targetType.IndexOf("Trend", StringComparison.OrdinalIgnoreCase) >= 0
                                        ? $"{label}.trend"
                                        : $"{label}.runtime_trace";
                                    TryApplyRuntimeTraceConfig(visuExt, elem, p.taskName, traceVars, warnings, cfgLabel, out string outPktName);
                                    if (targetType.IndexOf("Trend", StringComparison.OrdinalIgnoreCase) >= 0 && !string.IsNullOrWhiteSpace(outPktName))
                                    {
                                        pendingTrends.Add(new PendingTrendConfig
                                        {
                                            ElementId = target.id,
                                            PacketName = outPktName,
                                            TaskName = p.taskName,
                                            TraceVariables = traceVars,
                                            Label = cfgLabel
                                        });
                                    }
                                }
                            }

                            if (p.properties != null)
                            {
                                IDictionary<string, object> tracked;
                                if (!appliedPropsById.TryGetValue(target.id, out tracked))
                                {
                                    tracked = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
                                    appliedPropsById[target.id] = tracked;
                                }
                                float? currentSubscale = TryReadFloatVisuProperty(elem, "Scale.Subscale");
                                foreach (var kv in OrderVisuProperties(p.properties, currentSubscale))
                                {
                                    tracked[kv.Key] = kv.Value;
                                    TrySetVisuProperty(elem, new[] { kv.Key }, kv.Value, warnings, $"{label}.{kv.Key}");
                                }
                            }

                            updated++;
                        }
                        else if (op == "add")
                        {
                            var spec = new VisuControlSpec
                            {
                                type = !string.IsNullOrWhiteSpace(p.type) ? p.type : "label",
                                text = p.text ?? string.Empty,
                                variable = p.variable ?? string.Empty,
                                dataArray = p.dataArray ?? string.Empty,
                                xVariable = p.xVariable ?? string.Empty,
                                yVariable = p.yVariable ?? string.Empty,
                                curves = p.curves,
                                taskName = p.taskName ?? string.Empty,
                                traceVariables = p.traceVariables,
                                alarmExpression = p.alarmExpression ?? string.Empty,
                                alarmMessage = p.alarmMessage ?? string.Empty,
                                action = p.action ?? string.Empty,
                                stCode = p.stCode ?? string.Empty,
                                targetVisu = p.targetVisu ?? string.Empty,
                                dialogResult = p.dialogResult ?? string.Empty,
                                dialogModal = p.dialogModal,
                                dialogCentered = p.dialogCentered,
                                frameReferences = p.frameReferences,
                                frameReferenceParameters = p.frameReferenceParameters,
                                toggleColorVariable = p.toggleColorVariable ?? string.Empty,
                                fillColor = p.fillColor ?? string.Empty,
                                frameColor = p.frameColor ?? string.Empty,
                                alarmFillColor = p.alarmFillColor ?? string.Empty,
                                alarmFrameColor = p.alarmFrameColor ?? string.Empty,
                                properties = p.properties,
                                x = p.x ?? 20,
                                y = p.y ?? 20,
                                width = p.width ?? 180,
                                height = p.height ?? 40,
                                points = p.points,
                                fontSize = p.fontSize ?? 12
                            };
                            var elem = AddVisuControlElement(
                                visuExt,
                                elemListObj,
                                addByEnum,
                                visualElemEnumType,
                                owningVisuGuid,
                                spec,
                                $"McpElem_{nextIdx++}",
                                actionFactory,
                                eventEnumType,
                                warnings,
                                label);
                            if (elem != null)
                            {
                                if (p.properties != null)
                                {
                                    try
                                    {
                                        var getId = elem.GetType().GetMethod("get_id", Type.EmptyTypes);
                                        if (getId != null)
                                        {
                                            int newElemId = Convert.ToInt32(getId.Invoke(elem, null));
                                            appliedPropsById[newElemId] = new Dictionary<string, object>(p.properties, StringComparer.OrdinalIgnoreCase);
                                        }
                                    }
                                    catch { }
                                }
                                added++;
                            }
                        }
                    }
                }
                finally
                {
                    if (endMod != null) endMod.Invoke(visuExt, null);
                }

                    // Ensure matching TrendRecordingObject exists and is configured outside begin_modify/end_modify
                    foreach (var pt in pendingTrends)
                    {
                        EnsureTrendRecordingObject(pt.PacketName, pt.TaskName, pt.TraceVariables, warnings, pt.Label);
                    }

                var afterList = ReadAllVisuElements(elemListObj);
                var editHints = new List<string>();
                AnalyzeVisuPreventiveDiagnostics(ReadLiveVisuDiagnosticSnapshots(elemListObj, appliedPropsById), warnings, editHints);
                VisuLayoutLintReport editLint = null;
                if (lintOptions != null && lintOptions.enabled)
                {
                    editLint = LintVisuLayout(afterList, lintOptions);
                    if (editLint.totalIssues > 0)
                    {
                        warnings.Add($"Layout lint found {editLint.totalIssues} issue(s): {editLint.outOfBoundsCount} out-of-bounds, {editLint.overlapCount} overlap(s), {editLint.reservedZoneCount} reserved-zone collision(s).");
                    }
                }
                return new VisuEditResult
                {
                    success = true,
                    visuName = cleanName,
                    elementsBefore = beforeList.Count,
                    elementsAfter = afterList.Count,
                    added = added,
                    updated = updated,
                    deleted = deleted,
                    elements = afterList,
                    warnings = warnings,
                    hints = editHints,
                    interfaceDeclaration = TryReadVisuInterfaceDeclaration(visuExt),
                    layoutLint = editLint,
                    message = $"Edited Visualization '{cleanName}': +{added} ~{updated} -{deleted} (elements {beforeList.Count} -> {afterList.Count})" +
                              (warnings.Count > 0 ? $" ({warnings.Count} warning(s))." : ".")
                };
            }, editTimeoutMs);
        }

        private static string NormalizeInvisibleValue(object rawValue)
        {
            if (rawValue == null) return string.Empty;
            string s = rawValue.ToString().Trim();
            if (string.IsNullOrEmpty(s)) return string.Empty;
            if (string.Equals(s, "TRUE", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(s, "FALSE", StringComparison.OrdinalIgnoreCase))
            {
                return string.Empty;
            }
            return s;
        }

        public static string ExtractInvisibleExpression(IDictionary<string, object> properties)
        {
            if (properties == null || properties.Count == 0) return string.Empty;
            foreach (var kv in properties)
            {
                if (string.IsNullOrWhiteSpace(kv.Key)) continue;
                string key = kv.Key.Trim();
                if (string.Equals(key, "State variables.Invisible", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(key, "Invisible", StringComparison.OrdinalIgnoreCase))
                {
                    return NormalizeInvisibleValue(kv.Value);
                }
            }
            return string.Empty;
        }

        private static bool IsNonEmptyUrlValue(object rawValue)
        {
            if (rawValue == null) return false;
            string s = rawValue.ToString().Trim();
            if (string.IsNullOrEmpty(s)) return false;
            if (s == "\"\"" || s == "''") return false;
            return true;
        }

        public static bool HasConfiguredWebBrowserUrl(IDictionary<string, object> properties)
        {
            if (properties == null || properties.Count == 0) return false;
            foreach (var kv in properties)
            {
                if (string.IsNullOrWhiteSpace(kv.Key)) continue;
                string key = kv.Key.Trim();
                if (string.Equals(key, "URL", StringComparison.OrdinalIgnoreCase) ||
                    key.EndsWith(".URL", StringComparison.OrdinalIgnoreCase) ||
                    key.IndexOf("url", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    if (IsNonEmptyUrlValue(kv.Value)) return true;
                }
            }
            return false;
        }

        public static List<VisuElementDiagnosticSnapshot> BuildVisuDiagnosticSnapshots(IList<VisuControlSpec> controls)
        {
            var snapshots = new List<VisuElementDiagnosticSnapshot>();
            if (controls == null) return snapshots;

            for (int i = 0; i < controls.Count; i++)
            {
                var ctrl = controls[i] ?? new VisuControlSpec();
                var map = ResolveNativeVisuControl(ctrl.type);
                string repoType = map.RepositoryTypeName ?? string.Empty;
                snapshots.Add(new VisuElementDiagnosticSnapshot
                {
                    label = $"ctrl[{i}:{map.NormalizedType}]",
                    typeName = map.NormalizedType ?? string.Empty,
                    repositoryTypeName = repoType,
                    invisibleExpression = ExtractInvisibleExpression(ctrl.properties),
                    nestedElementCount = string.Equals(repoType, "VisuFbGroup", StringComparison.OrdinalIgnoreCase)
                        ? (int?)0
                        : null,
                    hasUrlConfigured = HasConfiguredWebBrowserUrl(ctrl.properties)
                });
            }
            return snapshots;
        }

        private static List<VisuElementDiagnosticSnapshot> ReadLiveVisuDiagnosticSnapshots(
            object elemListObj,
            Dictionary<int, IDictionary<string, object>> appliedPropsById = null)
        {
            var snapshots = new List<VisuElementDiagnosticSnapshot>();
            var elems = GetScriptVisualElementObjects(elemListObj);
            const System.Reflection.BindingFlags anyInstance =
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;

            for (int i = 0; i < elems.Count; i++)
            {
                var elem = elems[i];
                if (elem == null) continue;
                var info = ReadVisuElementInfo(elem, i);
                var raw = GetReadOnlyRawElement(elem);
                string repoType = string.Empty;
                if (raw != null)
                {
                    try { repoType = raw.GetType().GetProperty("TypeName")?.GetValue(raw, null)?.ToString() ?? string.Empty; }
                    catch { }
                }
                if (string.IsNullOrEmpty(repoType)) repoType = info.type ?? string.Empty;

                IDictionary<string, object> appliedProps = null;
                if (appliedPropsById != null)
                {
                    appliedPropsById.TryGetValue(info.id, out appliedProps);
                }

                string invisible = NormalizeInvisibleValue(
                    TryGetVisuPropertyValue(elem, new[] { "State variables.Invisible", "Invisible" }));
                if (string.IsNullOrEmpty(invisible) && appliedProps != null)
                {
                    invisible = ExtractInvisibleExpression(appliedProps);
                }

                int? nestedCount = null;
                if (string.Equals(repoType, "VisuFbGroup", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(info.type, "VisuFbGroup", StringComparison.OrdinalIgnoreCase))
                {
                    int count = 0;
                    try
                    {
                        var innerField = raw?.GetType().GetField("_veVisualElem", anyInstance);
                        var inner = innerField != null ? innerField.GetValue(raw) : null;
                        var nestedObj = inner?.GetType().GetProperty("NestedElements", anyInstance)?.GetValue(inner, null);
                        if (nestedObj is Array arr) count = arr.Length;
                        else if (nestedObj is System.Collections.ICollection col) count = col.Count;
                    }
                    catch { }
                    nestedCount = count;
                }

                bool hasUrl = HasConfiguredWebBrowserUrl(appliedProps);
                if (!hasUrl &&
                    (string.Equals(repoType, "VisuFbWebBrowser", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(info.type, "VisuFbWebBrowser", StringComparison.OrdinalIgnoreCase)))
                {
                    var liveUrl = TryGetVisuPropertyValue(elem, new[] { "Control variables.URL", "URL", "Web browser.URL", "Control variables.Url" });
                    hasUrl = IsNonEmptyUrlValue(liveUrl);
                }

                string label = !string.IsNullOrWhiteSpace(info.name)
                    ? $"{info.name} (id={info.id})"
                    : $"elem[{i}] (id={info.id})";

                snapshots.Add(new VisuElementDiagnosticSnapshot
                {
                    label = label,
                    typeName = info.type ?? string.Empty,
                    repositoryTypeName = repoType,
                    invisibleExpression = invisible,
                    nestedElementCount = nestedCount,
                    hasUrlConfigured = hasUrl
                });
            }

            return snapshots;
        }

        public static void AnalyzeVisuPreventiveDiagnostics(
            IList<VisuElementDiagnosticSnapshot> elements,
            List<string> warnings,
            List<string> hints)
        {
            if (elements == null || elements.Count == 0) return;

            var localHints = new List<string>();
            if (hints != null) localHints.AddRange(hints);

            // 1. Duplicate State variables.Invisible across multiple controls (SP22 compiler cache poisoning)
            var invGroups = elements
                .Where(e => e != null && !string.IsNullOrWhiteSpace(e.invisibleExpression))
                .GroupBy(e => e.invisibleExpression.Trim(), StringComparer.OrdinalIgnoreCase);

            foreach (var g in invGroups)
            {
                var items = g.ToList();
                if (items.Count < 2) continue;

                string labels = string.Join(", ", items.Select(x => string.IsNullOrWhiteSpace(x.label) ? x.typeName : x.label));
                string expr = g.Key;
                warnings?.Add($"Preventive [duplicate-invisible]: {items.Count} controls ({labels}) share the same 'State variables.Invisible' variable '{expr}'. In CODESYS 3.5.22.20 this triggers 'Item has already been added' and poisons the in-process compiler cache.");
                localHints.Add($"Assign a distinct BOOL variable per control for 'State variables.Invisible' (e.g. PLC_PRG.xHide_<ControlName>) instead of sharing '{expr}'.");
            }

            // 2. Empty VisuFbGroup (0 child elements; excludes VisuFbGroupBox)
            foreach (var e in elements)
            {
                if (e == null) continue;
                bool isExactGroup =
                    string.Equals(e.repositoryTypeName, "VisuFbGroup", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(e.typeName, "VisuFbGroup", StringComparison.OrdinalIgnoreCase);
                if (isExactGroup && (e.nestedElementCount ?? 0) <= 0)
                {
                    string lbl = string.IsNullOrWhiteSpace(e.label) ? "VisuFbGroup" : e.label;
                    warnings?.Add($"Preventive [empty-group]: {lbl} ('VisuFbGroup') has 0 child elements. An empty VisuFbGroup throws a WebVisu client exception at runtime.");
                    localHints.Add("Avoid creating an empty VisuFbGroup; use 'VisuFbGroupBox' (bordered container) or group existing controls inside the CODESYS IDE.");
                }
            }

            // 3. Unconfigured VisuFbWebBrowser (missing URL expression)
            foreach (var e in elements)
            {
                if (e == null) continue;
                bool isWebBrowser =
                    string.Equals(e.repositoryTypeName, "VisuFbWebBrowser", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(e.typeName, "VisuFbWebBrowser", StringComparison.OrdinalIgnoreCase);
                if (isWebBrowser && !e.hasUrlConfigured)
                {
                    string lbl = string.IsNullOrWhiteSpace(e.label) ? "VisuFbWebBrowser" : e.label;
                    warnings?.Add($"Preventive [unconfigured-webbrowser]: {lbl} ('VisuFbWebBrowser') has no URL expression configured. An unconfigured WebBrowser restarts the WebVisu client at runtime.");
                    localHints.Add("Configure a URL variable or string literal on VisuFbWebBrowser via properties (e.g. {\"Control variables.URL\": \"PLC_PRG.sWebUrl\"} or {\"URL\": \"'https://example.com'\"}) before opening WebVisu.");
                }
            }

            if (hints != null)
            {
                hints.Clear();
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var h in localHints)
                {
                    if (!string.IsNullOrWhiteSpace(h) && seen.Add(h))
                    {
                        hints.Add(h);
                    }
                }
                var trimmed = McpFeedbackHelper.TrimHints(hints).ToList();
                hints.Clear();
                hints.AddRange(trimmed);
            }
        }
    }
}
