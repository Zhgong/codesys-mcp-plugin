using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using _3S.CoDeSys.ScriptEngine;
using _3S.CoDeSys.ScriptEngine.BasicFunctionality;

namespace CodesysMcp
{
    public class SoftMotionMetricsInfo
    {
        public int numVirtualAxes { get; set; }
        public int numRealAxes { get; set; }
        public int numSmlAxes { get; set; }
        public int numCncInterpolators { get; set; }
        public int numAxisGroups { get; set; }
        public List<string> virtualAxes { get; set; } = new List<string>();
        public List<string> realAxes { get; set; } = new List<string>();
    }

    public class ConfigureSoftMotionResult
    {
        public bool success { get; set; }
        public string action { get; set; }
        public string deviceName { get; set; }
        public bool isSoftMotionEnabled { get; set; }
        public bool canEnable { get; set; }
        public bool canDisable { get; set; }
        public bool axisPoolFound { get; set; }
        public string axisPoolName { get; set; }
        public string backend { get; set; } // "ScriptSoftMotionPLCSettingsProvider", "SoftMotionPLCSettings", or "unavailable"
        public SoftMotionMetricsInfo metrics { get; set; }
        public string message { get; set; }
        public List<string> hints { get; set; } = new List<string>();
    }

    public class AddDeviceResult
    {
        public bool success { get; set; }
        public bool added { get; set; }
        public bool alreadyExists { get; set; }
        public bool overwritten { get; set; }
        public string parentName { get; set; }
        public string name { get; set; }
        public string guid { get; set; }
        public int type { get; set; }
        public string id { get; set; }
        public string version { get; set; }
        public string requestedVersion { get; set; }
        public string module { get; set; }
        public string message { get; set; }
        public List<string> hints { get; set; } = new List<string>();
    }

    public class RemoveDeviceResult
    {
        public bool success { get; set; }
        public bool removed { get; set; }
        public string name { get; set; }
        public string guid { get; set; }
        public int type { get; set; }
        public string id { get; set; }
        public string version { get; set; }
        public string method { get; set; } // "remove" or "unplug"
        public string message { get; set; }
        public List<string> hints { get; set; } = new List<string>();
    }

    public class DeviceParameterEnumOption
    {
        public string value { get; set; }
        public string identifier { get; set; }
        public string visibleName { get; set; }
        public int index { get; set; }
    }

    public class DeviceParameterInfo
    {
        public long id { get; set; }
        public string name { get; set; }
        public string identifier { get; set; }
        public string path { get; set; }
        public string visibleName { get; set; }
        public string section { get; set; }
        public string iecType { get; set; }
        public string baseType { get; set; }
        public string value { get; set; }
        public string defaultValue { get; set; }
        public string unit { get; set; }
        public string minValue { get; set; }
        public string maxValue { get; set; }
        public List<DeviceParameterEnumOption> allowedValues { get; set; }
        public bool hasSubElements { get; set; }
        public bool isCompound { get; set; }
        public bool writable { get; set; }
        public string offlineAccessRights { get; set; }
        public string source { get; set; } // "device" or "connector"
        public int? connectorId { get; set; }
        public string connectorInterface { get; set; }
    }

    public class GetDeviceParametersResult
    {
        public bool success { get; set; }
        public string deviceName { get; set; }
        public int deviceType { get; set; }
        public string deviceId { get; set; }
        public string deviceVersion { get; set; }
        public string filter { get; set; }
        public bool includeSubElements { get; set; }
        public int totalCount { get; set; }
        public int matchedCount { get; set; }
        public List<DeviceParameterInfo> parameters { get; set; } = new List<DeviceParameterInfo>();
        public string message { get; set; }
        public List<string> hints { get; set; } = new List<string>();
    }

    public class SetDeviceParameterItemResult
    {
        public string key { get; set; }
        public string path { get; set; }
        public string oldValue { get; set; }
        public string requestedValue { get; set; }
        public string newValue { get; set; }
        public bool changed { get; set; }
    }

    public class SetDeviceParametersResult
    {
        public bool success { get; set; }
        public string deviceName { get; set; }
        public int updatedCount { get; set; }
        public int unchangedCount { get; set; }
        public List<SetDeviceParameterItemResult> results { get; set; } = new List<SetDeviceParameterItemResult>();
        public string message { get; set; }
        public List<string> hints { get; set; } = new List<string>();
    }

    public static partial class CodesysOperations
    {
        private sealed class FlattenedDeviceParameter
        {
            public IScriptDataElement Element { get; set; }
            public IScriptDeviceParameter OwnerParameter { get; set; }
            public DeviceParameterInfo Info { get; set; }
            public bool IsTopLevel { get; set; }
        }

        public static string NormalizeSoftMotionAction(string action)
        {
            if (string.IsNullOrWhiteSpace(action)) return "status";
            string norm = action.Trim().ToLowerInvariant();
            switch (norm)
            {
                case "status":
                case "enable":
                case "disable":
                    return norm;
                default:
                    throw new ArgumentException($"Invalid SoftMotion action '{action}'. Supported values: 'status', 'enable', 'disable'.");
            }
        }

        public static int CompareDeviceVersions(string a, string b)
        {
            if (string.Equals(a, b, StringComparison.OrdinalIgnoreCase)) return 0;
            if (string.IsNullOrWhiteSpace(a)) return -1;
            if (string.IsNullOrWhiteSpace(b)) return 1;

            var pa = ParseVersionSegments(a);
            var pb = ParseVersionSegments(b);
            int maxLen = Math.Max(pa.Length, pb.Length);
            for (int i = 0; i < maxLen; i++)
            {
                int va = i < pa.Length ? pa[i] : 0;
                int vb = i < pb.Length ? pb[i] : 0;
                if (va != vb) return va.CompareTo(vb);
            }
            return string.Compare(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        private static int[] ParseVersionSegments(string version)
        {
            string clean = (version ?? string.Empty).Trim();
            if (clean.StartsWith("v", StringComparison.OrdinalIgnoreCase) && clean.Length > 1 && char.IsDigit(clean[1]))
            {
                clean = clean.Substring(1);
            }
            var parts = clean.Split('.');
            var segs = new List<int>(parts.Length);
            foreach (var part in parts)
            {
                string digits = new string(part.Trim().TakeWhile(char.IsDigit).ToArray());
                if (int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out int num))
                    segs.Add(num);
                else
                    segs.Add(-1);
            }
            return segs.ToArray();
        }

        public static string SelectLatestDeviceVersion(IEnumerable<string> versions)
        {
            if (versions == null) return null;
            string best = null;
            foreach (var v in versions)
            {
                if (string.IsNullOrWhiteSpace(v)) continue;
                string trimmed = v.Trim();
                if (trimmed == "*") continue;
                if (best == null || CompareDeviceVersions(trimmed, best) > 0)
                {
                    best = trimmed;
                }
            }
            return best;
        }

        public static string NormalizeDeviceParameterValue(object rawValue)
        {
            if (rawValue == null) return string.Empty;
            if (rawValue is bool b) return b ? "TRUE" : "FALSE";
            if (rawValue is string s) return s;
            if (rawValue is IFormattable) return Convert.ToString(rawValue, CultureInfo.InvariantCulture);
            return rawValue.ToString();
        }

        public static bool MatchesDeviceParameterFilter(DeviceParameterInfo item, string filter)
        {
            if (item == null) return false;
            if (string.IsNullOrWhiteSpace(filter)) return true;
            string f = filter.Trim();
            return ContainsIgnoreCase(item.path, f)
                || ContainsIgnoreCase(item.name, f)
                || ContainsIgnoreCase(item.identifier, f)
                || ContainsIgnoreCase(item.visibleName, f)
                || ContainsIgnoreCase(item.section, f)
                || item.id.ToString(CultureInfo.InvariantCulture).IndexOf(f, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static bool IsValidSoftMotionMetricCount(int value)
        {
            return value >= 0 && value < int.MaxValue;
        }

        public static bool ResolveDeviceParameterTarget<T>(
            IList<T> entries,
            Func<T, string> getPath,
            Func<T, string> getName,
            Func<T, string> getIdentifier,
            Func<T, long> getTopLevelId,
            Func<T, bool> isTopLevel,
            string key,
            out T matched,
            out string error,
            Func<T, string> getSection = null)
        {
            matched = default(T);
            error = null;

            if (string.IsNullOrWhiteSpace(key))
            {
                error = "Parameter key must not be empty.";
                return false;
            }
            if (entries == null || entries.Count == 0)
            {
                error = $"Device has no parameters; cannot resolve '{key}'.";
                return false;
            }

            string k = key.Trim();

            // Priority 1: exact case-insensitive match on full qualified path (e.g. "AXIS_REF.fSWLimitPositive")
            for (int i = 0; i < entries.Count; i++)
            {
                string path = getPath(entries[i]);
                if (!string.IsNullOrEmpty(path) && string.Equals(path, k, StringComparison.OrdinalIgnoreCase))
                {
                    matched = entries[i];
                    return true;
                }
            }

            // Priority 2: numeric top-level parameter ID or exact top-level name/identifier
            bool isNumericId = long.TryParse(k, NumberStyles.Integer, CultureInfo.InvariantCulture, out long parsedId);
            if (isNumericId)
            {
                for (int i = 0; i < entries.Count; i++)
                {
                    if (isTopLevel(entries[i]) && getTopLevelId(entries[i]) == parsedId)
                    {
                        matched = entries[i];
                        return true;
                    }
                }
            }

            for (int i = 0; i < entries.Count; i++)
            {
                if (!isTopLevel(entries[i])) continue;
                string name = getName(entries[i]);
                string ident = getIdentifier(entries[i]);
                if ((!string.IsNullOrEmpty(name) && string.Equals(name, k, StringComparison.OrdinalIgnoreCase))
                    || (!string.IsNullOrEmpty(ident) && string.Equals(ident, k, StringComparison.OrdinalIgnoreCase)))
                {
                    matched = entries[i];
                    return true;
                }
            }

            // Priority 3: unique leaf match by identifier or name across all entries
            var leafMatches = new List<T>();
            var leafPaths = new List<string>();
            for (int i = 0; i < entries.Count; i++)
            {
                string ident = getIdentifier(entries[i]);
                string name = getName(entries[i]);
                if ((!string.IsNullOrEmpty(ident) && string.Equals(ident, k, StringComparison.OrdinalIgnoreCase))
                    || (!string.IsNullOrEmpty(name) && string.Equals(name, k, StringComparison.OrdinalIgnoreCase)))
                {
                    leafMatches.Add(entries[i]);
                    leafPaths.Add(getPath(entries[i]) ?? ident ?? name);
                }
            }

            if (leafMatches.Count == 1)
            {
                matched = leafMatches[0];
                return true;
            }

            if (leafMatches.Count > 1)
            {
                error = $"Parameter key '{k}' is ambiguous. Matching qualified paths: {string.Join(", ", leafPaths)}.";
                return false;
            }

            // Priority 4: "<SectionPrefix>.<ParamName>" (e.g. "AXIS_REF.fSWLimitPositive" matches section "AXIS_REF: Standard")
            int dotIdx = k.LastIndexOf('.');
            if (getSection != null && dotIdx > 0 && dotIdx < k.Length - 1)
            {
                string prefix = k.Substring(0, dotIdx).Trim();
                string leaf = k.Substring(dotIdx + 1).Trim();
                var secMatches = new List<T>();
                var secPaths = new List<string>();
                for (int i = 0; i < entries.Count; i++)
                {
                    string name = getName(entries[i]);
                    string ident = getIdentifier(entries[i]);
                    if ((!string.Equals(name, leaf, StringComparison.OrdinalIgnoreCase))
                        && (!string.Equals(ident, leaf, StringComparison.OrdinalIgnoreCase)))
                    {
                        continue;
                    }
                    string section = getSection(entries[i]);
                    if (!string.IsNullOrEmpty(section) && section.TrimStart().StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    {
                        secMatches.Add(entries[i]);
                        secPaths.Add($"{section}:{getPath(entries[i]) ?? name ?? ident}");
                    }
                }

                if (secMatches.Count == 1)
                {
                    matched = secMatches[0];
                    return true;
                }

                if (secMatches.Count > 1)
                {
                    error = $"Parameter key '{k}' is ambiguous across section prefix '{prefix}'. Matching parameters: {string.Join(", ", secPaths)}.";
                    return false;
                }
            }

            error = $"Device parameter '{k}' not found. Call get_device_parameters(device_name=...) to inspect available parameter paths and IDs.";
            return false;
        }

        private static bool IsAccessRightWritable(string accessRights)
        {
            if (string.IsNullOrWhiteSpace(accessRights)) return true;
            return !string.Equals(accessRights, "Read", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(accessRights, "None", StringComparison.OrdinalIgnoreCase);
        }

        private static string GetOfflineAccessRightsString(IScriptDeviceParameter param)
        {
            if (param == null) return null;
            try
            {
                var prop = param.GetType().GetProperty("offline_access_rights", BindingFlags.Public | BindingFlags.Instance);
                return prop?.GetValue(param, null)?.ToString();
            }
            catch
            {
                return null;
            }
        }

        private static IExtendedObject<IScriptObject> AsExtendedObject(object obj)
        {
            return obj as IExtendedObject<IScriptObject>;
        }

        private static bool IsDeviceObjectNode(IExtendedObject<IScriptObject> node)
        {
            if (node == null) return false;
            try
            {
                if (GetExtension<IScriptDeviceObject>(node) != null) return true;
            }
            catch { }
            try
            {
                if (node.BaseObject != null &&
                    string.Equals(node.BaseObject.type.ToString(), DeviceObjectTypeGuid, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            catch { }
            return false;
        }

        private static IExtendedObject<IScriptObject> FindDirectChildByName(IExtendedObject<IScriptObject> parent, string childName)
        {
            if (parent == null || string.IsNullOrWhiteSpace(childName)) return null;
            var treeObj = parent.BaseObject as IScriptTreeObject ?? GetExtension<IScriptTreeObject>(parent);
            if (treeObj == null) return null;
            var children = treeObj.get_children(false);
            if (children == null) return null;
            string target = childName.Trim();
            foreach (var child in children)
            {
                if (child?.BaseObject == null) continue;
                string n = null;
                try { n = child.BaseObject.get_name(); } catch { }
                if (string.Equals(n, target, StringComparison.OrdinalIgnoreCase))
                {
                    return child;
                }
            }
            return null;
        }

        private static void CollectDeviceNodesRecursive(IExtendedObject<IScriptObject> node, List<IExtendedObject<IScriptObject>> devices)
        {
            if (node == null) return;
            if (IsDeviceObjectNode(node))
            {
                devices.Add(node);
            }
            var treeObj = node.BaseObject as IScriptTreeObject ?? GetExtension<IScriptTreeObject>(node);
            if (treeObj == null) return;
            IList<IExtendedObject<IScriptObject>> children = null;
            try { children = treeObj.get_children(false); } catch { }
            if (children == null) return;
            foreach (var child in children)
            {
                CollectDeviceNodesRecursive(child, devices);
            }
        }

        private static List<IExtendedObject<IScriptObject>> ListAllDeviceNodes()
        {
            var devices = new List<IExtendedObject<IScriptObject>>();
            var proj = CodesysContext.PrimaryProject;
            if (proj == null) return devices;
            var treeObj = proj as IScriptTreeObject ?? GetExtension<IScriptTreeObject>(CodesysContext.PrimaryProjectExtended);
            if (treeObj == null) return devices;
            var children = treeObj.get_children(false);
            if (children == null) return devices;
            foreach (var child in children)
            {
                CollectDeviceNodesRecursive(child, devices);
            }
            return devices;
        }

        private static IExtendedObject<IScriptObject> FindDeviceNodeByName(string name)
        {
            var proj = CodesysContext.PrimaryProject;
            if (proj == null) return null;

            if (string.IsNullOrWhiteSpace(name))
            {
                return AsExtendedObject(FindRootDeviceObject());
            }

            string trimmed = name.Trim();
            if (trimmed.Contains("/") || trimmed.Contains("\\"))
            {
                var segments = trimmed
                    .Split(new[] { '/', '\\' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(s => s.Trim())
                    .Where(s => s.Length > 0)
                    .ToArray();
                if (segments.Length > 0)
                {
                    IExtendedObject<IScriptObject> current = FindDeviceNodeByName(segments[0]);
                    for (int i = 1; i < segments.Length && current != null; i++)
                    {
                        current = FindDirectChildByName(current, segments[i]);
                    }
                    if (current != null && IsDeviceObjectNode(current))
                    {
                        return current;
                    }
                    return null;
                }
            }

            if (string.Equals(trimmed, "Device", StringComparison.OrdinalIgnoreCase))
            {
                var root = AsExtendedObject(FindRootDeviceObject());
                if (root != null)
                {
                    string rootName = null;
                    try { rootName = root.BaseObject?.get_name(); } catch { }
                    if (string.Equals(rootName, trimmed, StringComparison.OrdinalIgnoreCase))
                        return root;
                }
            }

            var allDevices = ListAllDeviceNodes();
            var exactMatch = allDevices.FirstOrDefault(d =>
            {
                try { return string.Equals(d.BaseObject?.get_name(), trimmed, StringComparison.OrdinalIgnoreCase); }
                catch { return false; }
            });
            if (exactMatch != null) return exactMatch;

            // Fall back to FindRootDeviceObject when caller passed "Device" but root was renamed
            if (string.Equals(trimmed, "Device", StringComparison.OrdinalIgnoreCase))
            {
                return AsExtendedObject(FindRootDeviceObject());
            }

            return null;
        }

        private static bool IsRootDeviceNode(IExtendedObject<IScriptObject> node)
        {
            if (node?.BaseObject == null) return false;
            var root = AsExtendedObject(FindRootDeviceObject());
            if (root?.BaseObject != null && root.BaseObject.guid == node.BaseObject.guid)
            {
                return true;
            }
            var proj = CodesysContext.PrimaryProject;
            if (proj == null) return false;
            var treeObj = proj as IScriptTreeObject ?? GetExtension<IScriptTreeObject>(CodesysContext.PrimaryProjectExtended);
            var topChildren = treeObj?.get_children(false);
            if (topChildren != null)
            {
                foreach (var child in topChildren)
                {
                    if (child?.BaseObject != null && child.BaseObject.guid == node.BaseObject.guid)
                        return true;
                }
            }
            return false;
        }

        private static string FindAxisPoolChildName(IExtendedObject<IScriptObject> devNode)
        {
            if (devNode == null) return null;
            var treeObj = devNode.BaseObject as IScriptTreeObject ?? GetExtension<IScriptTreeObject>(devNode);
            if (treeObj == null) return null;
            var children = treeObj.get_children(false);
            if (children == null) return null;
            foreach (var child in children)
            {
                if (child?.BaseObject == null) continue;
                string childName = null;
                try { childName = child.BaseObject.get_name(); } catch { }
                if (!string.IsNullOrEmpty(childName) &&
                    childName.IndexOf("Axis Pool", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return childName;
                }
            }
            return null;
        }

        private static Assembly FindLoadedAssemblyByNameContains(string substring)
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                string n = null;
                try { n = asm.GetName().Name; } catch { }
                if (!string.IsNullOrEmpty(n) && n.IndexOf(substring, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return asm;
                }
            }
            return null;
        }

        private static object ResolveRawObjectByGuid(int projectHandle, Guid objectGuid)
        {
            // Try APEnvironment.ObjectMgr from ScriptDriverDeviceObject first (already loaded if device objects work)
            try
            {
                var devDrvAsm = FindLoadedAssemblyByNameContains("ScriptDriverDeviceObject");
                var apEnvType = devDrvAsm?.GetType("_3S.CoDeSys.ScriptDriverDeviceObject.APEnvironment", false);
                var objMgrProp = apEnvType?.GetProperty("ObjectMgr", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                var objMgr = objMgrProp?.GetValue(null, null);
                if (objMgr != null)
                {
                    var getToRead = objMgr.GetType().GetMethod("GetObjectToRead", new[] { typeof(int), typeof(Guid) });
                    var meta = getToRead?.Invoke(objMgr, new object[] { projectHandle, objectGuid });
                    var objProp = meta?.GetType().GetProperty("Object", BindingFlags.Public | BindingFlags.Instance);
                    var raw = objProp?.GetValue(meta, null);
                    if (raw != null) return raw;
                }
            }
            catch { }

            // Fallback: try SoftMotion.plugin.dll APEnvironment.ObjectMgr or IObjectManager via ScriptDriverSoftMotion
            try
            {
                var smDrvAsm = FindLoadedAssemblyByNameContains("ScriptDriverSoftMotion");
                var apEnvType = smDrvAsm?.GetType("_3S.CoDeSys.ScriptDriverSoftMotion.APEnvironment", false);
                var objMgrProp = apEnvType?.GetProperty("ObjectMgr", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                var objMgr = objMgrProp?.GetValue(null, null);
                if (objMgr != null)
                {
                    var getToRead = objMgr.GetType().GetMethod("GetObjectToRead", new[] { typeof(int), typeof(Guid) });
                    var meta = getToRead?.Invoke(objMgr, new object[] { projectHandle, objectGuid });
                    var objProp = meta?.GetType().GetProperty("Object", BindingFlags.Public | BindingFlags.Instance);
                    var raw = objProp?.GetValue(meta, null);
                    if (raw != null) return raw;
                }
            }
            catch { }

            return null;
        }

        private static SoftMotionMetricsInfo TryReadSoftMotionMetrics(IScriptProject proj)
        {
            try
            {
                var smDrvAsm = FindLoadedAssemblyByNameContains("ScriptDriverSoftMotion");
                var providerType = smDrvAsm?.GetType("_3S.CoDeSys.ScriptDriverSoftMotion.ScriptSoftMotionMetricsProvider", false);
                if (providerType == null) return null;

                var activeAppObj = GetActiveApplicationObject(proj);
                if (activeAppObj == null) return null;

                object executor = CodesysContext.TryExtractScriptExecutor(CodesysContext.RawSystem);
                if (executor == null) return null;

                object provider = Activator.CreateInstance(
                    providerType,
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance,
                    null,
                    new[] { executor },
                    null);
                if (provider == null) return null;

                var getMethod = providerType.GetMethod("get_metrics_for_application");
                object metrics = getMethod?.Invoke(provider, new[] { activeAppObj });
                if (metrics == null) return null;

                var mType = metrics.GetType();
                int rawVirt = ReadIntProperty(mType, metrics, "num_virtual_axes");
                int rawReal = ReadIntProperty(mType, metrics, "num_real_axes");
                int rawSml = ReadIntProperty(mType, metrics, "num_sml_axes");
                int rawCnc = ReadIntProperty(mType, metrics, "num_cnc_interpolators");
                int rawGrp = ReadIntProperty(mType, metrics, "num_axis_groups");
                var virtAxes = ReadAxisNames(mType, metrics, "virtual_axes");
                var realAxes = ReadAxisNames(mType, metrics, "real_axes");

                bool anyValidCount = IsValidSoftMotionMetricCount(rawVirt)
                    || IsValidSoftMotionMetricCount(rawReal)
                    || IsValidSoftMotionMetricCount(rawSml)
                    || IsValidSoftMotionMetricCount(rawCnc)
                    || IsValidSoftMotionMetricCount(rawGrp);

                if (!anyValidCount && virtAxes.Count == 0 && realAxes.Count == 0)
                {
                    return null;
                }

                var info = new SoftMotionMetricsInfo
                {
                    numVirtualAxes = IsValidSoftMotionMetricCount(rawVirt) ? rawVirt : virtAxes.Count,
                    numRealAxes = IsValidSoftMotionMetricCount(rawReal) ? rawReal : realAxes.Count,
                    numSmlAxes = IsValidSoftMotionMetricCount(rawSml) ? rawSml : 0,
                    numCncInterpolators = IsValidSoftMotionMetricCount(rawCnc) ? rawCnc : 0,
                    numAxisGroups = IsValidSoftMotionMetricCount(rawGrp) ? rawGrp : 0,
                    virtualAxes = virtAxes,
                    realAxes = realAxes
                };
                return info;
            }
            catch (Exception ex)
            {
                CodesysContext.LogToIde($"[SoftMotion] Metrics query skipped: {ex.InnerException?.Message ?? ex.Message}");
                return null;
            }
        }

        private static int ReadIntProperty(Type type, object instance, string propName)
        {
            try
            {
                var p = type.GetProperty(propName, BindingFlags.Public | BindingFlags.Instance);
                var val = p?.GetValue(instance, null);
                return val != null ? Convert.ToInt32(val, CultureInfo.InvariantCulture) : 0;
            }
            catch
            {
                return 0;
            }
        }

        private static List<string> ReadAxisNames(Type type, object instance, string propName)
        {
            var names = new List<string>();
            try
            {
                var p = type.GetProperty(propName, BindingFlags.Public | BindingFlags.Instance);
                var enumerable = p?.GetValue(instance, null) as IEnumerable;
                if (enumerable == null) return names;
                foreach (var item in enumerable)
                {
                    if (item == null) continue;
                    if (item is IExtendedObject<IScriptObject> ext && ext.BaseObject != null)
                    {
                        names.Add(ext.BaseObject.get_name());
                    }
                    else if (item is IScriptObject so)
                    {
                        names.Add(so.get_name());
                    }
                    else
                    {
                        names.Add(item.ToString());
                    }
                }
            }
            catch { }
            return names;
        }

        public static ConfigureSoftMotionResult ConfigureSoftMotion(string action = "status", string deviceName = "Device")
        {
            string normalizedAction = NormalizeSoftMotionAction(action);

            return CodesysContext.RunOnPrimaryThread(() =>
            {
                var proj = CodesysContext.PrimaryProject;
                if (proj == null)
                {
                    return new ConfigureSoftMotionResult
                    {
                        success = false,
                        action = normalizedAction,
                        deviceName = deviceName,
                        backend = "unavailable",
                        message = "No CODESYS project is currently open.",
                        hints = { "Open or create a project first using open_project() or create_project()." }
                    };
                }

                if ((normalizedAction == "enable" || normalizedAction == "disable") && IsLoggedInToPlc())
                {
                    return new ConfigureSoftMotionResult
                    {
                        success = false,
                        action = normalizedAction,
                        deviceName = deviceName,
                        message = $"Cannot {normalizedAction} SoftMotion while logged into the PLC.",
                        hints = { "Call plc_logout() first before enabling or disabling SoftMotion." }
                    };
                }

                var devNode = FindDeviceNodeByName(deviceName);
                if (devNode?.BaseObject == null)
                {
                    return new ConfigureSoftMotionResult
                    {
                        success = false,
                        action = normalizedAction,
                        deviceName = deviceName,
                        message = $"Target PLC device '{deviceName ?? "Device"}' not found in project.",
                        hints = { "Call get_project_tree(full=true) to inspect the root PLC device name." }
                    };
                }

                string resolvedDeviceName = devNode.BaseObject.get_name();
                var res = new ConfigureSoftMotionResult
                {
                    action = normalizedAction,
                    deviceName = resolvedDeviceName
                };

                // Primary backend: SP22+ ScriptSoftMotionPLCSettingsProvider (ScriptDriverSoftMotion >= 4.20)
                var smDrvAsm = FindLoadedAssemblyByNameContains("ScriptDriverSoftMotion");
                var providerType = smDrvAsm?.GetType("_3S.CoDeSys.ScriptDriverSoftMotion.ScriptSoftMotionPLCSettingsProvider", false);
                if (providerType != null)
                {
                    res.backend = "ScriptSoftMotionPLCSettingsProvider";
                    object provider = Activator.CreateInstance(providerType);
                    var mIsEnabled = providerType.GetMethod("is_softmotion_enabled");
                    var mCanEnable = providerType.GetMethod("can_enable_softmotion");
                    var mCanDisable = providerType.GetMethod("can_disable_softmotion");
                    var mEnable = providerType.GetMethod("enable_softmotion");
                    var mDisable = providerType.GetMethod("disable_softmotion");

                    bool isEnabled = Convert.ToBoolean(mIsEnabled.Invoke(provider, new object[] { devNode }));
                    bool canEnable = Convert.ToBoolean(mCanEnable.Invoke(provider, new object[] { devNode }));
                    bool canDisable = Convert.ToBoolean(mCanDisable.Invoke(provider, new object[] { devNode }));

                    if (normalizedAction == "enable")
                    {
                        if (isEnabled)
                        {
                            res.success = true;
                            res.message = $"SoftMotion is already enabled on '{resolvedDeviceName}'.";
                        }
                        else if (!canEnable)
                        {
                            res.success = false;
                            res.message = $"SoftMotion cannot be enabled on '{resolvedDeviceName}' (can_enable_softmotion returned false).";
                        }
                        else
                        {
                            using (new DeviceLogonWatchdog(DeviceLogonWatchdog.GetCurrentThreadId(), null, null, confirmGenericPrompts: true))
                            {
                                bool ok = Convert.ToBoolean(mEnable.Invoke(provider, new object[] { devNode }));
                                isEnabled = Convert.ToBoolean(mIsEnabled.Invoke(provider, new object[] { devNode }));
                                canEnable = Convert.ToBoolean(mCanEnable.Invoke(provider, new object[] { devNode }));
                                canDisable = Convert.ToBoolean(mCanDisable.Invoke(provider, new object[] { devNode }));
                                res.success = ok && isEnabled;
                                res.message = res.success
                                    ? $"Enabled SoftMotion on '{resolvedDeviceName}'."
                                    : $"enable_softmotion returned {ok}, is_softmotion_enabled={isEnabled} on '{resolvedDeviceName}'.";
                            }
                        }
                    }
                    else if (normalizedAction == "disable")
                    {
                        if (!isEnabled)
                        {
                            res.success = true;
                            res.message = $"SoftMotion is already disabled on '{resolvedDeviceName}'.";
                        }
                        else if (!canDisable)
                        {
                            res.success = false;
                            res.message = $"SoftMotion cannot be disabled on '{resolvedDeviceName}' (can_disable_softmotion returned false).";
                        }
                        else
                        {
                            using (new DeviceLogonWatchdog(DeviceLogonWatchdog.GetCurrentThreadId(), null, null, confirmGenericPrompts: true))
                            {
                                bool ok = Convert.ToBoolean(mDisable.Invoke(provider, new object[] { devNode }));
                                isEnabled = Convert.ToBoolean(mIsEnabled.Invoke(provider, new object[] { devNode }));
                                canEnable = Convert.ToBoolean(mCanEnable.Invoke(provider, new object[] { devNode }));
                                canDisable = Convert.ToBoolean(mCanDisable.Invoke(provider, new object[] { devNode }));
                                res.success = ok && !isEnabled;
                                res.message = res.success
                                    ? $"Disabled SoftMotion on '{resolvedDeviceName}'."
                                    : $"disable_softmotion returned {ok}, is_softmotion_enabled={isEnabled} on '{resolvedDeviceName}'.";
                            }
                        }
                    }
                    else
                    {
                        res.success = true;
                        res.message = $"SoftMotion status on '{resolvedDeviceName}': enabled={isEnabled}, canEnable={canEnable}, canDisable={canDisable}.";
                    }

                    res.isSoftMotionEnabled = isEnabled;
                    res.canEnable = canEnable;
                    res.canDisable = canDisable;
                    res.axisPoolName = FindAxisPoolChildName(devNode);
                    res.axisPoolFound = !string.IsNullOrEmpty(res.axisPoolName);
                    res.metrics = TryReadSoftMotionMetrics(proj);
                    return res;
                }

                // Fallback backend: SP20 SoftMotion.plugin.dll (SoftMotionPLCSettings + CH)
                var smPluginAsm = FindLoadedAssemblyByNameContains("SoftMotion.plugin");
                var plcSettingsType = smPluginAsm?.GetType("_3S.CoDeSys.SoftMotion.SoftMotionPLCSettings", false);
                var chType = smPluginAsm?.GetType("_3S.CoDeSys.SoftMotion.CH", false);
                if (plcSettingsType != null && chType != null)
                {
                    res.backend = "SoftMotionPLCSettings";
                    object rawDev = null;
                    try
                    {
                        var findRoot = chType.GetMethod("FindRootDeviceByName", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                        if (findRoot != null)
                        {
                            var treeObj = proj as IScriptTreeObject ?? GetExtension<IScriptTreeObject>(CodesysContext.PrimaryProjectExtended);
                            int handle = treeObj != null ? treeObj.handle : 0;
                            rawDev = findRoot.Invoke(null, new object[] { handle, resolvedDeviceName });
                        }
                    }
                    catch { }

                    if (rawDev == null)
                    {
                        var treeObj = proj as IScriptTreeObject ?? GetExtension<IScriptTreeObject>(CodesysContext.PrimaryProjectExtended);
                        int handle = treeObj != null ? treeObj.handle : 0;
                        rawDev = ResolveRawObjectByGuid(handle, devNode.BaseObject.guid);
                    }

                    if (rawDev == null)
                    {
                        res.success = false;
                        res.message = $"Could not resolve internal IDeviceObject for '{resolvedDeviceName}' using SP20 SoftMotion fallback.";
                        return res;
                    }

                    var mGetStatus = plcSettingsType.GetMethod("GetStatus", BindingFlags.Static | BindingFlags.Public);
                    var mChEnable = chType.GetMethod("EnableSoftMotion", BindingFlags.Static | BindingFlags.Public);
                    var mChDisable = chType.GetMethod("DisableSoftMotion", BindingFlags.Static | BindingFlags.Public);

                    // ESoftMotionPLCStatus: Disabled=0, Possible=1, Enabled=2, MotionPLC=3
                    Func<int> readStatus = () => Convert.ToInt32(mGetStatus.Invoke(null, new[] { rawDev }), CultureInfo.InvariantCulture);
                    int st = readStatus();
                    bool isEnabled = st == 2 || st == 3;
                    bool canEnable = st == 1;
                    bool canDisable = st == 2;

                    if (normalizedAction == "enable")
                    {
                        if (isEnabled)
                        {
                            res.success = true;
                            res.message = $"SoftMotion is already enabled on '{resolvedDeviceName}'.";
                        }
                        else if (!canEnable || mChEnable == null)
                        {
                            res.success = false;
                            res.message = $"SoftMotion cannot be enabled on '{resolvedDeviceName}' (ESoftMotionPLCStatus={st}).";
                        }
                        else
                        {
                            using (new DeviceLogonWatchdog(DeviceLogonWatchdog.GetCurrentThreadId(), null, null, confirmGenericPrompts: true))
                            {
                                bool ok = Convert.ToBoolean(mChEnable.Invoke(null, new[] { rawDev }));
                                st = readStatus();
                                isEnabled = st == 2 || st == 3;
                                canEnable = st == 1;
                                canDisable = st == 2;
                                res.success = ok && isEnabled;
                                res.message = res.success
                                    ? $"Enabled SoftMotion on '{resolvedDeviceName}' (SP20 fallback)."
                                    : $"CH.EnableSoftMotion returned {ok}, status={st} on '{resolvedDeviceName}'.";
                            }
                        }
                    }
                    else if (normalizedAction == "disable")
                    {
                        if (!isEnabled)
                        {
                            res.success = true;
                            res.message = $"SoftMotion is already disabled on '{resolvedDeviceName}'.";
                        }
                        else if (!canDisable || mChDisable == null)
                        {
                            res.success = false;
                            res.message = $"SoftMotion cannot be disabled on '{resolvedDeviceName}' (ESoftMotionPLCStatus={st}).";
                        }
                        else
                        {
                            using (new DeviceLogonWatchdog(DeviceLogonWatchdog.GetCurrentThreadId(), null, null, confirmGenericPrompts: true))
                            {
                                bool ok = Convert.ToBoolean(mChDisable.Invoke(null, new[] { rawDev }));
                                st = readStatus();
                                isEnabled = st == 2 || st == 3;
                                canEnable = st == 1;
                                canDisable = st == 2;
                                res.success = ok && !isEnabled;
                                res.message = res.success
                                    ? $"Disabled SoftMotion on '{resolvedDeviceName}' (SP20 fallback)."
                                    : $"CH.DisableSoftMotion returned {ok}, status={st} on '{resolvedDeviceName}'.";
                            }
                        }
                    }
                    else
                    {
                        res.success = true;
                        res.message = $"SoftMotion status on '{resolvedDeviceName}' (SP20 fallback): enabled={isEnabled}, canEnable={canEnable}, canDisable={canDisable}, status={st}.";
                    }

                    res.isSoftMotionEnabled = isEnabled;
                    res.canEnable = canEnable;
                    res.canDisable = canDisable;
                    res.axisPoolName = FindAxisPoolChildName(devNode);
                    res.axisPoolFound = !string.IsNullOrEmpty(res.axisPoolName);
                    res.metrics = TryReadSoftMotionMetrics(proj);
                    return res;
                }

                res.backend = "unavailable";
                res.success = false;
                res.message = "CODESYS SoftMotion plugin is not installed or loaded in this IDE profile.";
                res.hints.Add("Ensure the CODESYS SoftMotion AddOn is installed and launch CODESYS with the matching --additionalfolder profile.");
                return res;
            }, 60000);
        }

        public static AddDeviceResult AddDevice(
            string parent,
            string name,
            int type,
            string id,
            string version = null,
            string module = null,
            bool overwrite = false)
        {
            if (string.IsNullOrWhiteSpace(parent))
                throw new ArgumentException("Parameter 'parent' is required.");
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("Parameter 'name' is required.");
            if (type <= 0)
                throw new ArgumentException("Parameter 'type' must be a positive integer (e.g. 1024 for SoftMotion virtual drive).");
            if (string.IsNullOrWhiteSpace(id))
                throw new ArgumentException("Parameter 'id' is required (e.g. 'FFFF 0001').");

            string cleanParent = parent.Trim();
            string cleanName = name.Trim();
            string cleanId = id.Trim();
            string reqVersion = string.IsNullOrWhiteSpace(version) ? null : version.Trim();
            string cleanModule = string.IsNullOrWhiteSpace(module) ? null : module.Trim();

            return CodesysContext.RunOnPrimaryThread(() =>
            {
                var proj = CodesysContext.PrimaryProject;
                if (proj == null)
                {
                    return new AddDeviceResult
                    {
                        success = false,
                        parentName = cleanParent,
                        name = cleanName,
                        type = type,
                        id = cleanId,
                        requestedVersion = reqVersion,
                        module = cleanModule,
                        message = "No CODESYS project is currently open.",
                        hints = { "Open or create a project first using open_project() or create_project()." }
                    };
                }

                if (IsLoggedInToPlc())
                {
                    return new AddDeviceResult
                    {
                        success = false,
                        parentName = cleanParent,
                        name = cleanName,
                        type = type,
                        id = cleanId,
                        requestedVersion = reqVersion,
                        module = cleanModule,
                        message = $"Cannot add device '{cleanName}' while logged into the PLC.",
                        hints = { "Call plc_logout() first before modifying the Device Tree." }
                    };
                }

                var parentNode = FindDeviceNodeByName(cleanParent);
                var parentDev = parentNode != null ? GetExtension<IScriptDeviceObject>(parentNode) : null;
                if (parentNode == null || parentDev == null)
                {
                    var available = ListAllDeviceNodes()
                        .Select(d => { try { return d.BaseObject?.get_name(); } catch { return null; } })
                        .Where(n => !string.IsNullOrEmpty(n))
                        .Take(10)
                        .ToList();
                    string availStr = available.Count > 0 ? string.Join(", ", available) : "(none)";
                    return new AddDeviceResult
                    {
                        success = false,
                        parentName = cleanParent,
                        name = cleanName,
                        type = type,
                        id = cleanId,
                        requestedVersion = reqVersion,
                        module = cleanModule,
                        message = $"Parent device '{cleanParent}' not found or does not implement IScriptDeviceObject. Available devices: {availStr}.",
                        hints = { "Call get_project_tree(full=true) to inspect device nodes (e.g. 'SoftMotion General Axis Pool')." }
                    };
                }

                string resolvedParentName = parentNode.BaseObject?.get_name() ?? cleanParent;
                bool versionWildcard = string.IsNullOrEmpty(reqVersion) || reqVersion == "*";
                string resolvedVersion = reqVersion;

                if (versionWildcard)
                {
                    var repo = CodesysContext.ResolveDeviceRepository();
                    if (repo == null)
                    {
                        return new AddDeviceResult
                        {
                            success = false,
                            parentName = resolvedParentName,
                            name = cleanName,
                            type = type,
                            id = cleanId,
                            requestedVersion = reqVersion,
                            module = cleanModule,
                            message = "Could not resolve IScriptDeviceRepository to auto-detect the latest installed device version.",
                            hints = { "Pass an explicit 'version' parameter (e.g. '4.18.0.0')." }
                        };
                    }

                    var candidates = new List<string>();
                    try
                    {
                        var wildcardId = repo.create_device_identification(type, cleanId, "*");
                        var coll = repo.get_all_devices(wildcardId);
                        if (coll != null)
                        {
                            foreach (var desc in coll)
                            {
                                if (desc?.device_id != null &&
                                    desc.device_id.type == type &&
                                    string.Equals((desc.device_id.id ?? string.Empty).Trim(), cleanId, StringComparison.OrdinalIgnoreCase))
                                {
                                    candidates.Add(desc.device_id.version);
                                }
                            }
                        }
                    }
                    catch { }

                    if (candidates.Count == 0)
                    {
                        try
                        {
                            var all = repo.get_all_devices();
                            if (all != null)
                            {
                                foreach (var desc in all)
                                {
                                    if (desc?.device_id != null &&
                                        desc.device_id.type == type &&
                                        string.Equals((desc.device_id.id ?? string.Empty).Trim(), cleanId, StringComparison.OrdinalIgnoreCase))
                                    {
                                        candidates.Add(desc.device_id.version);
                                    }
                                }
                            }
                        }
                        catch { }
                    }

                    resolvedVersion = SelectLatestDeviceVersion(candidates);
                    if (string.IsNullOrEmpty(resolvedVersion))
                    {
                        return new AddDeviceResult
                        {
                            success = false,
                            parentName = resolvedParentName,
                            name = cleanName,
                            type = type,
                            id = cleanId,
                            requestedVersion = reqVersion,
                            module = cleanModule,
                            message = $"No installed device description found matching type={type}, id='{cleanId}'.",
                            hints = { "Install the required device package/description in CODESYS or pass an explicit 'version'." }
                        };
                    }
                }

                bool wasOverwritten = false;
                var existing = FindDirectChildByName(parentNode, cleanName);
                if (existing != null)
                {
                    var existingDev = GetExtension<IScriptDeviceObject>(existing);
                    IDeviceId existingDevId = null;
                    try { existingDevId = existingDev?.get_device_identification(); } catch { }

                    bool sameIdentity = existingDevId != null
                        && existingDevId.type == type
                        && string.Equals((existingDevId.id ?? string.Empty).Trim(), cleanId, StringComparison.OrdinalIgnoreCase)
                        && (versionWildcard || string.Equals((existingDevId.version ?? string.Empty).Trim(), resolvedVersion, StringComparison.OrdinalIgnoreCase));

                    if (!overwrite)
                    {
                        if (sameIdentity)
                        {
                            return new AddDeviceResult
                            {
                                success = true,
                                added = false,
                                alreadyExists = true,
                                overwritten = false,
                                parentName = resolvedParentName,
                                name = existing.BaseObject?.get_name() ?? cleanName,
                                guid = existing.BaseObject?.guid.ToString(),
                                type = existingDevId.type,
                                id = existingDevId.id,
                                version = existingDevId.version,
                                requestedVersion = reqVersion,
                                module = cleanModule,
                                message = $"Device '{cleanName}' already exists under '{resolvedParentName}' with matching type={existingDevId.type}, id='{existingDevId.id}', version='{existingDevId.version}'."
                            };
                        }

                        return new AddDeviceResult
                        {
                            success = false,
                            added = false,
                            alreadyExists = true,
                            parentName = resolvedParentName,
                            name = cleanName,
                            guid = existing.BaseObject?.guid.ToString(),
                            type = existingDevId?.type ?? type,
                            id = existingDevId?.id ?? cleanId,
                            version = existingDevId?.version ?? resolvedVersion,
                            requestedVersion = reqVersion,
                            module = cleanModule,
                            message = $"A child node named '{cleanName}' already exists under '{resolvedParentName}' with different device identity.",
                            hints = { "Pass overwrite=true to replace it, or choose a different device name." }
                        };
                    }

                    // Overwrite requested: remove existing child first
                    try
                    {
                        existing.BaseObject.remove();
                    }
                    catch
                    {
                        if (existingDev != null) existingDev.unplug();
                        else throw;
                    }
                    wasOverwritten = true;
                }

                using (new DeviceLogonWatchdog(DeviceLogonWatchdog.GetCurrentThreadId(), null, null, confirmGenericPrompts: true))
                {
                    parentDev.add(cleanName, type, cleanId, resolvedVersion, cleanModule);
                }

                var created = FindDirectChildByName(parentNode, cleanName);
                var createdDev = created != null ? GetExtension<IScriptDeviceObject>(created) : null;
                IDeviceId createdId = null;
                try { createdId = createdDev?.get_device_identification(); } catch { }

                return new AddDeviceResult
                {
                    success = created != null,
                    added = created != null,
                    alreadyExists = false,
                    overwritten = wasOverwritten,
                    parentName = resolvedParentName,
                    name = created?.BaseObject?.get_name() ?? cleanName,
                    guid = created?.BaseObject?.guid.ToString(),
                    type = createdId?.type ?? type,
                    id = createdId?.id ?? cleanId,
                    version = createdId?.version ?? resolvedVersion,
                    requestedVersion = reqVersion,
                    module = cleanModule,
                    message = created != null
                        ? $"Added device '{cleanName}' (type={createdId?.type ?? type}, id='{createdId?.id ?? cleanId}', version='{createdId?.version ?? resolvedVersion}') under '{resolvedParentName}'."
                        : $"parentDev.add completed but child '{cleanName}' was not found under '{resolvedParentName}'."
                };
            }, 60000);
        }

        public static RemoveDeviceResult RemoveDevice(string name, bool confirmRoot = false)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("Parameter 'name' is required.");

            string cleanName = name.Trim();

            return CodesysContext.RunOnPrimaryThread(() =>
            {
                var proj = CodesysContext.PrimaryProject;
                if (proj == null)
                {
                    return new RemoveDeviceResult
                    {
                        success = false,
                        name = cleanName,
                        message = "No CODESYS project is currently open.",
                        hints = { "Open a project first using open_project()." }
                    };
                }

                if (IsLoggedInToPlc())
                {
                    return new RemoveDeviceResult
                    {
                        success = false,
                        name = cleanName,
                        message = $"Cannot remove device '{cleanName}' while logged into the PLC.",
                        hints = { "Call plc_logout() first before removing devices." }
                    };
                }

                var devNode = FindDeviceNodeByName(cleanName);
                var devExt = devNode != null ? GetExtension<IScriptDeviceObject>(devNode) : null;
                if (devNode?.BaseObject == null || devExt == null)
                {
                    return new RemoveDeviceResult
                    {
                        success = false,
                        name = cleanName,
                        message = $"Device node '{cleanName}' not found (refusing to remove non-device objects).",
                        hints = { "Call get_project_tree(full=true) to verify the device name." }
                    };
                }

                string resolvedName = devNode.BaseObject.get_name();
                if (IsRootDeviceNode(devNode) && !confirmRoot)
                {
                    return new RemoveDeviceResult
                    {
                        success = false,
                        name = resolvedName,
                        message = $"Refusing to remove root PLC device '{resolvedName}' without confirm_root=true.",
                        hints = { "Pass confirm_root=true only if you truly intend to remove the root PLC device." }
                    };
                }

                string guidStr = devNode.BaseObject.guid.ToString();
                IDeviceId devId = null;
                try { devId = devExt.get_device_identification(); } catch { }

                string usedMethod = "remove";
                try
                {
                    devNode.BaseObject.remove();
                }
                catch (Exception removeEx)
                {
                    CodesysContext.LogToIde($"[Device] remove() failed on '{resolvedName}' ({removeEx.Message}); trying unplug()...");
                    usedMethod = "unplug";
                    devExt.unplug();
                }

                return new RemoveDeviceResult
                {
                    success = true,
                    removed = true,
                    name = resolvedName,
                    guid = guidStr,
                    type = devId?.type ?? 0,
                    id = devId?.id,
                    version = devId?.version,
                    method = usedMethod,
                    message = $"Removed device '{resolvedName}' using {usedMethod}()."
                };
            }, 60000);
        }

        private static List<FlattenedDeviceParameter> FlattenAllDeviceParameters(
            IScriptDeviceObject3 dev3,
            bool includeSubElements)
        {
            var results = new List<FlattenedDeviceParameter>();
            if (dev3 == null) return results;

            try
            {
                var devParams = dev3.device_parameters;
                if (devParams != null)
                {
                    FlattenDeviceParameterSet(devParams, includeSubElements, "device", null, null, results);
                }
            }
            catch { }

            try
            {
                var connectors = dev3.connectors;
                if (connectors != null)
                {
                    foreach (var conn in connectors)
                    {
                        if (conn == null) continue;
                        IScriptDeviceParameterSet hostParams = null;
                        int? connId = null;
                        string connIface = null;
                        try { connId = conn.connector_id; } catch { }
                        try { connIface = !string.IsNullOrWhiteSpace(conn.interface_name) ? conn.interface_name : conn.@interface; } catch { }
                        try { hostParams = conn.host_parameters; } catch { }
                        if (hostParams != null)
                        {
                            FlattenDeviceParameterSet(hostParams, includeSubElements, "connector", connId, connIface, results);
                        }
                    }
                }
            }
            catch { }

            return results;
        }

        private static void FlattenDeviceParameterSet(
            IScriptDeviceParameterSet paramSet,
            bool includeSubElements,
            string source,
            int? connectorId,
            string connectorInterface,
            List<FlattenedDeviceParameter> results)
        {
            if (paramSet == null) return;

            var visited = new HashSet<object>(ReferenceEqualityComparer.Instance);
            foreach (var param in paramSet)
            {
                if (param == null) continue;
                string topName = !string.IsNullOrWhiteSpace(param.name)
                    ? param.name.Trim()
                    : (!string.IsNullOrWhiteSpace(param.identifier)
                        ? param.identifier.Trim()
                        : param.id.ToString(CultureInfo.InvariantCulture));
                string accessStr = GetOfflineAccessRightsString(param);
                FlattenElementRecursive(param, param, topName, true, accessStr, source, connectorId, connectorInterface, includeSubElements, 0, visited, results);
            }
        }

        private static void FlattenElementRecursive(
            IScriptDataElement elem,
            IScriptDeviceParameter ownerParam,
            string path,
            bool isTopLevel,
            string accessStr,
            string source,
            int? connectorId,
            string connectorInterface,
            bool includeSubElements,
            int depth,
            HashSet<object> visited,
            List<FlattenedDeviceParameter> output)
        {
            if (elem == null || depth > 8) return;
            if (!visited.Add(elem)) return;

            var valElem = elem as IScriptValueDataElement;
            var rangeElem = elem as IScriptRangeDataElement;
            var enumElem = elem as IScriptEnumerationDataElement;
            var compoundElem = elem as IScriptCompoundDataElement;

            string safeValue = null;
            string safeDefault = null;
            string safeBaseType = null;
            if (valElem != null)
            {
                try { safeValue = valElem.value; } catch { }
                try { safeDefault = valElem.default_value; } catch { }
                try { safeBaseType = valElem.base_type; } catch { }
            }

            string minVal = null;
            string maxVal = null;
            if (rangeElem != null)
            {
                try { minVal = rangeElem.min_value; } catch { }
                try { maxVal = rangeElem.max_value; } catch { }
            }

            List<DeviceParameterEnumOption> allowed = null;
            if (enumElem != null)
            {
                try
                {
                    var vals = enumElem.allowed_values;
                    if (vals != null)
                    {
                        allowed = new List<DeviceParameterEnumOption>();
                        foreach (var opt in vals)
                        {
                            if (opt == null) continue;
                            allowed.Add(new DeviceParameterEnumOption
                            {
                                value = opt.value,
                                identifier = opt.identifier,
                                visibleName = opt.visible_name,
                                index = opt.index
                            });
                        }
                    }
                }
                catch { }
            }

            bool hasSubs = false;
            try { hasSubs = elem.has_sub_elements; } catch { }
            bool isCompound = compoundElem != null || hasSubs;

            string elemName = isTopLevel ? ownerParam.name : elem.identifier;
            string elemIdent = null;
            try { elemIdent = elem.identifier; } catch { }
            string visName = null;
            try { visName = elem.visible_name; } catch { }
            string unit = null;
            try { unit = elem.unit; } catch { }

            string section = null;
            string iecType = null;
            try { section = ownerParam.section; } catch { }
            try { iecType = ownerParam.iec_type; } catch { }

            var info = new DeviceParameterInfo
            {
                id = ownerParam.id,
                name = elemName,
                identifier = elemIdent,
                path = path,
                visibleName = visName,
                section = section,
                iecType = iecType,
                baseType = safeBaseType,
                value = safeValue,
                defaultValue = safeDefault,
                unit = unit,
                minValue = minVal,
                maxValue = maxVal,
                allowedValues = allowed,
                hasSubElements = hasSubs,
                isCompound = isCompound,
                writable = valElem != null && IsAccessRightWritable(accessStr),
                offlineAccessRights = accessStr,
                source = source,
                connectorId = connectorId,
                connectorInterface = connectorInterface
            };

            output.Add(new FlattenedDeviceParameter
            {
                Element = elem,
                OwnerParameter = ownerParam,
                Info = info,
                IsTopLevel = isTopLevel
            });

            if (includeSubElements && compoundElem != null)
            {
                int idx = 0;
                foreach (var sub in compoundElem)
                {
                    if (sub == null) { idx++; continue; }
                    string subIdent = null;
                    try { subIdent = sub.identifier; } catch { }
                    if (string.IsNullOrWhiteSpace(subIdent))
                    {
                        subIdent = idx.ToString(CultureInfo.InvariantCulture);
                    }
                    string childPath = $"{path}.{subIdent.Trim()}";
                    FlattenElementRecursive(sub, ownerParam, childPath, false, accessStr, source, connectorId, connectorInterface, true, depth + 1, visited, output);
                    idx++;
                }
            }
        }

        private sealed class ReferenceEqualityComparer : IEqualityComparer<object>
        {
            public static readonly ReferenceEqualityComparer Instance = new ReferenceEqualityComparer();
            public new bool Equals(object x, object y) => ReferenceEquals(x, y);
            public int GetHashCode(object obj) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(obj);
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static GetDeviceParametersResult GetDeviceParametersCore(
            string cleanName,
            string filter,
            bool includeSubElements)
        {
            var devNode = FindDeviceNodeByName(cleanName);
            var dev3 = devNode != null ? GetExtension<IScriptDeviceObject3>(devNode) : null;
            if (devNode?.BaseObject == null || dev3 == null)
            {
                return new GetDeviceParametersResult
                {
                    success = false,
                    deviceName = cleanName,
                    filter = filter,
                    includeSubElements = includeSubElements,
                    message = $"Device '{cleanName}' not found or does not expose IScriptDeviceObject3.device_parameters.",
                    hints = { "Call get_project_tree(full=true) to inspect device nodes." }
                };
            }

            string resolvedName = devNode.BaseObject.get_name();
            IDeviceId devId = null;
            try { devId = dev3.get_device_identification(); } catch { }

            var all = FlattenAllDeviceParameters(dev3, includeSubElements);
            var matched = all
                .Select(x => x.Info)
                .Where(info => MatchesDeviceParameterFilter(info, filter))
                .ToList();

            return new GetDeviceParametersResult
            {
                success = true,
                deviceName = resolvedName,
                deviceType = devId?.type ?? 0,
                deviceId = devId?.id,
                deviceVersion = devId?.version,
                filter = filter,
                includeSubElements = includeSubElements,
                totalCount = all.Count,
                matchedCount = matched.Count,
                parameters = matched,
                message = $"Read {matched.Count}/{all.Count} parameter(s) from device '{resolvedName}'."
            };
        }

        public static GetDeviceParametersResult GetDeviceParameters(
            string deviceName,
            string filter = null,
            bool includeSubElements = true)
        {
            if (string.IsNullOrWhiteSpace(deviceName))
                throw new ArgumentException("Parameter 'device_name' is required.");

            string cleanName = deviceName.Trim();

            return CodesysContext.RunOnPrimaryThread(() =>
            {
                var proj = CodesysContext.PrimaryProject;
                if (proj == null)
                {
                    return new GetDeviceParametersResult
                    {
                        success = false,
                        deviceName = cleanName,
                        filter = filter,
                        includeSubElements = includeSubElements,
                        message = "No CODESYS project is currently open.",
                        hints = { "Open a project first using open_project()." }
                    };
                }

                return GetDeviceParametersCore(cleanName, filter, includeSubElements);
            }, 60000);
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static SetDeviceParametersResult SetDeviceParametersCore(
            string cleanName,
            Dictionary<string, object> parameters)
        {
            var devNode = FindDeviceNodeByName(cleanName);
            var dev3 = devNode != null ? GetExtension<IScriptDeviceObject3>(devNode) : null;
            if (devNode?.BaseObject == null || dev3 == null)
            {
                return new SetDeviceParametersResult
                {
                    success = false,
                    deviceName = cleanName,
                    message = $"Device '{cleanName}' not found or does not expose IScriptDeviceObject3.device_parameters.",
                    hints = { "Call get_project_tree(full=true) to inspect device nodes." }
                };
            }

            string resolvedName = devNode.BaseObject.get_name();
            var flattened = FlattenAllDeviceParameters(dev3, includeSubElements: true);

            // Phase 1: Fail-fast validation (zero writes performed if any key fails resolution or writability)
            var plan = new List<(string key, string requestedValue, FlattenedDeviceParameter target, IScriptValueDataElement valElem)>();
            foreach (var kv in parameters)
            {
                if (!ResolveDeviceParameterTarget(
                        flattened,
                        e => e.Info.path,
                        e => e.Info.name,
                        e => e.Info.identifier,
                        e => e.Info.id,
                        e => e.IsTopLevel,
                        kv.Key,
                        out var target,
                        out var err,
                        e => e.Info.section))
                {
                    return new SetDeviceParametersResult
                    {
                        success = false,
                        deviceName = resolvedName,
                        message = err,
                        hints = { $"Call get_device_parameters(device_name=\"{resolvedName}\") to list valid parameter paths." }
                    };
                }

                var valElem = target.Element as IScriptValueDataElement;
                if (valElem == null)
                {
                    return new SetDeviceParametersResult
                    {
                        success = false,
                        deviceName = resolvedName,
                        message = $"Parameter '{target.Info.path}' is a compound/container parameter and cannot be assigned a scalar value directly.",
                        hints = { $"Use a leaf sub-element path such as '{target.Info.path}.<field>'." }
                    };
                }

                if (!IsAccessRightWritable(target.Info.offlineAccessRights))
                {
                    return new SetDeviceParametersResult
                    {
                        success = false,
                        deviceName = resolvedName,
                        message = $"Parameter '{target.Info.path}' is not writable offline (offline_access_rights={target.Info.offlineAccessRights})."
                    };
                }

                plan.Add((kv.Key, NormalizeDeviceParameterValue(kv.Value), target, valElem));
            }

            // Phase 2: Apply + Read-back
            var itemResults = new List<SetDeviceParameterItemResult>(plan.Count);
            int updatedCount = 0;
            int unchangedCount = 0;

            foreach (var step in plan)
            {
                string oldVal = null;
                try { oldVal = step.valElem.value; } catch { }

                try
                {
                    step.valElem.value = step.requestedValue;
                }
                catch (Exception setEx)
                {
                    var enumElem = step.target.Element as IScriptEnumerationDataElement;
                    if (enumElem != null)
                    {
                        IScriptEnumerationValue matchedEnum = null;
                        try
                        {
                            var opts = enumElem.allowed_values;
                            if (opts != null)
                            {
                                foreach (var opt in opts)
                                {
                                    if (opt == null) continue;
                                    if (string.Equals(opt.value, step.requestedValue, StringComparison.OrdinalIgnoreCase)
                                        || string.Equals(opt.identifier, step.requestedValue, StringComparison.OrdinalIgnoreCase)
                                        || string.Equals(opt.visible_name, step.requestedValue, StringComparison.OrdinalIgnoreCase))
                                    {
                                        matchedEnum = opt;
                                        break;
                                    }
                                }
                            }
                        }
                        catch { }

                        if (matchedEnum != null)
                        {
                            enumElem.enum_value = matchedEnum;
                        }
                        else
                        {
                            return new SetDeviceParametersResult
                            {
                                success = false,
                                deviceName = resolvedName,
                                updatedCount = updatedCount,
                                unchangedCount = unchangedCount,
                                results = itemResults,
                                message = $"Failed to set enum parameter '{step.target.Info.path}' to '{step.requestedValue}': {setEx.Message}"
                            };
                        }
                    }
                    else
                    {
                        return new SetDeviceParametersResult
                        {
                            success = false,
                            deviceName = resolvedName,
                            updatedCount = updatedCount,
                            unchangedCount = unchangedCount,
                            results = itemResults,
                            message = $"Failed to set parameter '{step.target.Info.path}' to '{step.requestedValue}': {setEx.Message}"
                        };
                    }
                }

                string newVal = null;
                try { newVal = step.valElem.value; } catch { }
                bool changed = !string.Equals(oldVal, newVal, StringComparison.Ordinal);
                if (changed) updatedCount++; else unchangedCount++;

                itemResults.Add(new SetDeviceParameterItemResult
                {
                    key = step.key,
                    path = step.target.Info.path,
                    oldValue = oldVal,
                    requestedValue = step.requestedValue,
                    newValue = newVal,
                    changed = changed
                });
            }

            return new SetDeviceParametersResult
            {
                success = true,
                deviceName = resolvedName,
                updatedCount = updatedCount,
                unchangedCount = unchangedCount,
                results = itemResults,
                message = $"Applied {plan.Count} parameter(s) on '{resolvedName}' ({updatedCount} changed, {unchangedCount} unchanged)."
            };
        }

        public static SetDeviceParametersResult SetDeviceParameters(
            string deviceName,
            Dictionary<string, object> parameters)
        {
            if (string.IsNullOrWhiteSpace(deviceName))
                throw new ArgumentException("Parameter 'device_name' is required.");
            if (parameters == null || parameters.Count == 0)
                throw new ArgumentException("Parameter 'parameters' must be a non-empty object mapping parameter path/name/ID to value.");

            string cleanName = deviceName.Trim();

            return CodesysContext.RunOnPrimaryThread(() =>
            {
                var proj = CodesysContext.PrimaryProject;
                if (proj == null)
                {
                    return new SetDeviceParametersResult
                    {
                        success = false,
                        deviceName = cleanName,
                        message = "No CODESYS project is currently open.",
                        hints = { "Open a project first using open_project()." }
                    };
                }

                if (IsLoggedInToPlc())
                {
                    return new SetDeviceParametersResult
                    {
                        success = false,
                        deviceName = cleanName,
                        message = $"Cannot modify parameters on device '{cleanName}' while logged into the PLC.",
                        hints = { "Call plc_logout() first before modifying device parameters." }
                    };
                }

                return SetDeviceParametersCore(cleanName, parameters);
            }, 60000);
        }
    }
}
