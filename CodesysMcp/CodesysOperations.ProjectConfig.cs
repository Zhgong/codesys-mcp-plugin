using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using _3S.CoDeSys.ScriptEngine;
using _3S.CoDeSys.ScriptEngine.BasicFunctionality;

namespace CodesysMcp
{
    public class TaskWatchdogInfo
    {
        public bool enabled { get; set; }
        public string time { get; set; }
        public string timeUnit { get; set; }
        public string sensitivity { get; set; }
    }

    public class TaskPouCallInfo
    {
        public string name { get; set; }
        public string comment { get; set; }
    }

    public class TaskInfo
    {
        public string name { get; set; }
        public string kind { get; set; }
        public string priority { get; set; }
        public string interval { get; set; }
        public string intervalUnit { get; set; }
        public string formattedInterval { get; set; }
        public string eventName { get; set; }
        public string externalEvent { get; set; }
        public int? coreBinding { get; set; }
        public string parentSynchronTask { get; set; }
        public TaskWatchdogInfo watchdog { get; set; }
        public List<TaskPouCallInfo> pous { get; set; } = new List<TaskPouCallInfo>();
    }

    public class TaskConfigurationResult
    {
        public bool success { get; set; }
        public string applicationName { get; set; }
        public string taskConfigName { get; set; }
        public int taskCount { get; set; }
        public List<TaskInfo> tasks { get; set; } = new List<TaskInfo>();
        public string message { get; set; }
        public List<string> hints { get; set; } = new List<string>();
    }

    public class ConfigureTaskResult
    {
        public bool success { get; set; }
        public bool updated { get; set; }
        public bool created { get; set; }
        public string applicationName { get; set; }
        public string taskName { get; set; }
        public TaskInfo previousTask { get; set; }
        public TaskInfo task { get; set; }
        public List<string> changes { get; set; } = new List<string>();
        public string message { get; set; }
        public List<string> hints { get; set; } = new List<string>();
    }

    public class LibraryReferenceInfo
    {
        public long id { get; set; }
        public string name { get; set; }
        public string namespaceName { get; set; }
        public string kind { get; set; }
        public bool isPlaceholder { get; set; }
        public bool isManaged { get; set; }
        public bool systemLibrary { get; set; }
        public bool qualifiedOnly { get; set; }
        public bool optional { get; set; }
        public string placeholderName { get; set; }
        public string defaultResolution { get; set; }
        public string effectiveResolution { get; set; }
        public bool isRedirected { get; set; }
        public string resolutionInfo { get; set; }
        public string title { get; set; }
        public string company { get; set; }
        public string version { get; set; }
    }

    public class LibraryListResult
    {
        public bool success { get; set; }
        public string scope { get; set; }
        public string applicationName { get; set; }
        public string libraryManagerName { get; set; }
        public bool recursive { get; set; }
        public int totalCount { get; set; }
        public List<LibraryReferenceInfo> libraries { get; set; } = new List<LibraryReferenceInfo>();
        public string message { get; set; }
        public List<string> hints { get; set; } = new List<string>();
    }

    public static partial class CodesysOperations
    {
        public static readonly Guid TaskConfigTypeGuid = new Guid("AE1DE277-A207-4a28-9EFB-456C06BD52F3");
        public static readonly Guid TaskObjectTypeGuid = new Guid("98A2708A-9B18-4f31-82ED-A1465B24FA2D");
        public static readonly Guid LibManTypeGuid = new Guid("ADB5CB65-8E1D-4a00-B70A-375EA27582F3");

        private static readonly string[] ValidTaskKinds =
        {
            "Cyclic",
            "Freewheeling",
            "Event",
            "ExternalEvent",
            "Status",
            "ParentSynchron"
        };

        private static readonly HashSet<string> ValidTaskIntervalUnits =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "us", "ms", "s" };

        private static readonly Regex IecIdentSegmentRegex =
            new Regex(@"^[A-Za-z_][A-Za-z0-9_]*$", RegexOptions.Compiled);

        private static readonly Regex IntervalWithUnitRegex =
            new Regex(@"^(?:[tT]#)?\s*([0-9]+(?:\.[0-9]+)?)\s*(us|ms|s)$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex IntervalNumericOnlyRegex =
            new Regex(@"^([0-9]+(?:\.[0-9]+)?)$", RegexOptions.Compiled);

        public static bool TryParseTaskIntervalSpec(
            string intervalInput,
            string explicitUnit,
            out string normalizedValue,
            out string normalizedUnit,
            out string error)
        {
            normalizedValue = null;
            normalizedUnit = null;
            error = null;

            string cleanUnit = null;
            if (!string.IsNullOrWhiteSpace(explicitUnit))
            {
                cleanUnit = explicitUnit.Trim().ToLowerInvariant();
                if (!ValidTaskIntervalUnits.Contains(cleanUnit))
                {
                    error = $"Invalid interval_unit '{explicitUnit}'. Supported values: 'us', 'ms', 's'.";
                    return false;
                }
            }

            if (string.IsNullOrWhiteSpace(intervalInput))
            {
                error = "Interval value must not be empty. Examples: '20ms', 't#50ms', '500us', '2s', or numeric '20' with interval_unit='ms'.";
                return false;
            }

            string trimmed = intervalInput.Trim();
            var withUnit = IntervalWithUnitRegex.Match(trimmed);
            if (withUnit.Success)
            {
                string numStr = withUnit.Groups[1].Value;
                string embeddedUnit = withUnit.Groups[2].Value.ToLowerInvariant();
                if (!double.TryParse(numStr, NumberStyles.Float, CultureInfo.InvariantCulture, out double val) || val <= 0 || double.IsNaN(val) || double.IsInfinity(val))
                {
                    error = $"Interval '{intervalInput}' must be a positive number.";
                    return false;
                }
                if (cleanUnit != null && !string.Equals(cleanUnit, embeddedUnit, StringComparison.OrdinalIgnoreCase))
                {
                    error = $"Conflicting interval units: '{intervalInput}' specifies '{embeddedUnit}' while interval_unit='{cleanUnit}'.";
                    return false;
                }
                normalizedValue = FormatPositiveIntervalNumber(val);
                normalizedUnit = embeddedUnit;
                return true;
            }

            var numericOnly = IntervalNumericOnlyRegex.Match(trimmed);
            if (numericOnly.Success)
            {
                if (!double.TryParse(numericOnly.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double val) || val <= 0 || double.IsNaN(val) || double.IsInfinity(val))
                {
                    error = $"Interval '{intervalInput}' must be a positive number.";
                    return false;
                }
                normalizedValue = FormatPositiveIntervalNumber(val);
                normalizedUnit = cleanUnit;
                return true;
            }

            error = $"Invalid interval '{intervalInput}'. Examples: '20ms', 't#50ms', '500us', '2s', or positive number with interval_unit ('us', 'ms', 's').";
            return false;
        }

        private static string FormatPositiveIntervalNumber(double val)
        {
            if (Math.Abs(val - Math.Round(val)) < 1e-9)
            {
                return ((long)Math.Round(val)).ToString(CultureInfo.InvariantCulture);
            }
            return val.ToString("0.######", CultureInfo.InvariantCulture);
        }

        public static string NormalizeTaskPriority(string priority)
        {
            if (string.IsNullOrWhiteSpace(priority))
                throw new ArgumentException("Task priority must be an integer between 0 and 31.");

            string trimmed = priority.Trim();
            if (!int.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out int val) || val < 0 || val > 31)
            {
                throw new ArgumentException($"Invalid task priority '{priority}'. Must be an integer between 0 (highest) and 31 (lowest).");
            }
            return val.ToString(CultureInfo.InvariantCulture);
        }

        public static string NormalizeTaskKind(string kind)
        {
            if (string.IsNullOrWhiteSpace(kind))
                throw new ArgumentException($"Task kind must be one of: {string.Join(", ", ValidTaskKinds)}.");

            string trimmed = kind.Trim();
            foreach (string valid in ValidTaskKinds)
            {
                if (string.Equals(valid, trimmed, StringComparison.OrdinalIgnoreCase))
                {
                    return valid;
                }
            }
            throw new ArgumentException($"Invalid task kind '{kind}'. Supported values: {string.Join(", ", ValidTaskKinds)}.");
        }

        public static bool IsValidTaskPouCallName(string pouName)
        {
            if (string.IsNullOrWhiteSpace(pouName)) return false;
            string[] segments = pouName.Trim().Split('.');
            if (segments.Length == 0) return false;
            foreach (string seg in segments)
            {
                if (!IecIdentSegmentRegex.IsMatch(seg)) return false;
            }
            return true;
        }

        public static object FindExtensionByInterfaceName(object obj, string interfaceName)
        {
            if (obj == null || string.IsNullOrEmpty(interfaceName)) return null;

            if (ObjectMatchesInterfaceName(obj, interfaceName)) return obj;

            if (obj is IExtendedObject<IScriptObject> extObj)
            {
                if (ObjectMatchesInterfaceName(extObj.BaseObject, interfaceName)) return extObj.BaseObject;
                if (extObj.Extensions != null)
                {
                    foreach (var ext in extObj.Extensions)
                    {
                        if (ObjectMatchesInterfaceName(ext, interfaceName)) return ext;
                    }
                }
            }

            if (obj is IExtendedObject<IScriptProject> extProj)
            {
                if (ObjectMatchesInterfaceName(extProj.BaseObject, interfaceName)) return extProj.BaseObject;
                if (extProj.Extensions != null)
                {
                    foreach (var ext in extProj.Extensions)
                    {
                        if (ObjectMatchesInterfaceName(ext, interfaceName)) return ext;
                    }
                }
            }

            try
            {
                var baseVal = obj.GetType().GetProperty("BaseObject")?.GetValue(obj, null);
                if (ObjectMatchesInterfaceName(baseVal, interfaceName)) return baseVal;

                var exts = obj.GetType().GetProperty("Extensions")?.GetValue(obj, null) as IEnumerable;
                if (exts != null)
                {
                    foreach (var ext in exts)
                    {
                        if (ObjectMatchesInterfaceName(ext, interfaceName)) return ext;
                    }
                }
            }
            catch { }

            return null;
        }

        private static bool ObjectMatchesInterfaceName(object candidate, string interfaceName)
        {
            if (candidate == null) return false;
            var t = candidate.GetType();
            if (string.Equals(t.Name, interfaceName, StringComparison.Ordinal)) return true;
            try
            {
                foreach (var iface in t.GetInterfaces())
                {
                    if (string.Equals(iface.Name, interfaceName, StringComparison.Ordinal)) return true;
                }
            }
            catch { }
            return false;
        }

        private static object SafeGetProp(object target, string propName)
        {
            if (target == null) return null;
            try
            {
                var prop = target.GetType().GetProperty(propName, BindingFlags.Public | BindingFlags.Instance);
                if (prop != null && prop.CanRead)
                {
                    return prop.GetValue(target, null);
                }
            }
            catch { }
            return null;
        }

        private static List<TaskPouCallInfo> ReadTaskPouCalls(object pousObj)
        {
            var result = new List<TaskPouCallInfo>();
            if (pousObj == null) return result;

            var type = pousObj.GetType();
            var lenMethod = type.GetMethod("__len__", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null);
            var getItemMethod = type.GetMethod("get_Item", BindingFlags.Public | BindingFlags.Instance, null, new[] { typeof(int) }, null);

            if (lenMethod != null && getItemMethod != null)
            {
                try
                {
                    int len = Convert.ToInt32(lenMethod.Invoke(pousObj, null));
                    for (int i = 0; i < len; i++)
                    {
                        var entry = getItemMethod.Invoke(pousObj, new object[] { i });
                        if (entry is IList list && list.Count > 0)
                        {
                            result.Add(new TaskPouCallInfo
                            {
                                name = list[0]?.ToString() ?? string.Empty,
                                comment = list.Count > 1 ? (list[1]?.ToString() ?? string.Empty) : string.Empty
                            });
                        }
                        else if (entry != null)
                        {
                            result.Add(new TaskPouCallInfo
                            {
                                name = entry.ToString(),
                                comment = string.Empty
                            });
                        }
                    }
                    return result;
                }
                catch { }
            }

            if (pousObj is IEnumerable enumerable)
            {
                foreach (var item in enumerable)
                {
                    if (item == null) continue;
                    result.Add(new TaskPouCallInfo
                    {
                        name = item.ToString(),
                        comment = string.Empty
                    });
                }
            }

            return result;
        }

        private static string FormatTaskIntervalPair(string value, string unit)
        {
            if (string.IsNullOrWhiteSpace(value)) return string.Empty;
            string trimmedIv = value.Trim();
            if (IntervalWithUnitRegex.IsMatch(trimmedIv)) return trimmedIv;
            if (!string.IsNullOrWhiteSpace(unit)) return $"{trimmedIv} {unit.Trim()}";
            return trimmedIv;
        }

        public static TaskInfo ReadTaskInfoFromObject(object taskObj, string fallbackName = null)
        {
            if (taskObj == null) return null;

            string name = SafeGetProp(taskObj, "name")?.ToString();
            if (string.IsNullOrWhiteSpace(name)) name = fallbackName;

            string kind = SafeGetProp(taskObj, "kind_of_task")?.ToString();
            string priority = SafeGetProp(taskObj, "priority")?.ToString();
            string interval = SafeGetProp(taskObj, "interval")?.ToString();
            string intervalUnit = SafeGetProp(taskObj, "interval_unit")?.ToString();

            string formattedInterval = null;
            if (!string.IsNullOrWhiteSpace(interval))
            {
                formattedInterval = FormatTaskIntervalPair(interval, intervalUnit);
            }

            int? coreBinding = null;
            var coreObj = SafeGetProp(taskObj, "core_binding");
            if (coreObj != null)
            {
                try { coreBinding = Convert.ToInt32(coreObj); } catch { }
            }

            TaskWatchdogInfo wdInfo = null;
            var wdObj = SafeGetProp(taskObj, "watchdog");
            if (wdObj != null)
            {
                bool wdEnabled = false;
                var enObj = SafeGetProp(wdObj, "enabled");
                if (enObj != null)
                {
                    try { wdEnabled = Convert.ToBoolean(enObj); } catch { }
                }
                wdInfo = new TaskWatchdogInfo
                {
                    enabled = wdEnabled,
                    time = SafeGetProp(wdObj, "time")?.ToString(),
                    timeUnit = SafeGetProp(wdObj, "time_unit")?.ToString(),
                    sensitivity = SafeGetProp(wdObj, "sensitivity")?.ToString()
                };
            }

            return new TaskInfo
            {
                name = name,
                kind = kind,
                priority = priority,
                interval = interval,
                intervalUnit = intervalUnit,
                formattedInterval = formattedInterval,
                eventName = SafeGetProp(taskObj, "event")?.ToString(),
                externalEvent = SafeGetProp(taskObj, "external_event")?.ToString(),
                coreBinding = coreBinding,
                parentSynchronTask = SafeGetProp(taskObj, "parent_synchron_task")?.ToString(),
                watchdog = wdInfo,
                pous = ReadTaskPouCalls(SafeGetProp(taskObj, "pous"))
            };
        }

        public static bool RemovePouFromWriteableList(object pouListObj, string pouName, out string removedName)
        {
            removedName = null;
            if (pouListObj == null || string.IsNullOrWhiteSpace(pouName)) return false;
            string target = pouName.Trim();

            object matchedItem = null;
            int matchedIndex = -1;
            int idx = 0;
            if (pouListObj is IEnumerable enumerable)
            {
                foreach (var item in enumerable)
                {
                    string itemName = SafeGetProp(item, "Name")?.ToString() ?? SafeGetProp(item, "name")?.ToString();
                    if (string.Equals(itemName, target, StringComparison.OrdinalIgnoreCase))
                    {
                        matchedItem = item;
                        matchedIndex = idx;
                        removedName = itemName;
                        break;
                    }
                    idx++;
                }
            }

            if (matchedItem == null) return false;

            var removeMethod = pouListObj.GetType().GetMethod("Remove", BindingFlags.Public | BindingFlags.Instance);
            if (removeMethod != null && removeMethod.GetParameters().Length == 1)
            {
                removeMethod.Invoke(pouListObj, new object[] { matchedItem });
                return true;
            }

            if (pouListObj is IList list && matchedIndex >= 0 && matchedIndex < list.Count)
            {
                list.RemoveAt(matchedIndex);
                return true;
            }

            return false;
        }

        private static bool TryRemoveTaskPouViaObjectManager(Guid taskGuid, string pouName, out string removedName, out string error)
        {
            removedName = null;
            error = null;
            if (taskGuid == Guid.Empty)
            {
                error = "Task GUID is empty.";
                return false;
            }

            var objMgr = GetObjectMgr(out int projectHandle, out _);
            if (objMgr == null || projectHandle < 0)
            {
                error = "IObjectManager is unavailable.";
                return false;
            }

            var meta = GetMetaObject(objMgr, projectHandle, taskGuid, true);
            if (meta == null)
            {
                error = $"Failed to acquire write lock for task '{taskGuid}'.";
                return false;
            }

            bool committed = false;
            try
            {
                var modTask = meta.GetType().GetProperty("Object")?.GetValue(meta, null);
                var pouList = SafeGetProp(modTask, "POUs");
                if (!RemovePouFromWriteableList(pouList, pouName, out removedName))
                {
                    error = $"POU '{pouName}' not found on writeable TaskObject.POUs.";
                    return false;
                }

                CommitMetaObject(objMgr, meta, true);
                committed = true;
                return true;
            }
            catch (Exception ex)
            {
                var inner = (ex is TargetInvocationException tie && tie.InnerException != null) ? tie.InnerException : ex;
                error = inner.Message;
                return false;
            }
            finally
            {
                if (!committed)
                {
                    try { CommitMetaObject(objMgr, meta, false); } catch { }
                }
            }
        }

        public static bool ApplyTaskConfigurationToObject(
            object taskObj,
            string interval,
            string intervalUnit,
            string priority,
            string kind,
            string addPou,
            string pouComment,
            string removePou,
            List<string> changes,
            out string error,
            Func<string, bool> nativeRemovePouFallback = null)
        {
            error = null;
            if (taskObj == null)
            {
                error = "Task object is null.";
                return false;
            }

            var type = taskObj.GetType();
            if (changes == null) changes = new List<string>();

            try
            {
                if (!string.IsNullOrWhiteSpace(kind))
                {
                    string canonicalKind = NormalizeTaskKind(kind);
                    var kindProp = type.GetProperty("kind_of_task", BindingFlags.Public | BindingFlags.Instance);
                    if (kindProp == null || !kindProp.CanWrite)
                    {
                        error = $"Task object '{type.FullName}' does not expose a writable 'kind_of_task' property.";
                        return false;
                    }
                    string prevKind = kindProp.GetValue(taskObj, null)?.ToString();
                    object newKindVal = kindProp.PropertyType.IsEnum
                        ? Enum.Parse(kindProp.PropertyType, canonicalKind, true)
                        : (object)canonicalKind;
                    kindProp.SetValue(taskObj, newKindVal, null);
                    if (!string.Equals(prevKind, canonicalKind, StringComparison.OrdinalIgnoreCase))
                    {
                        changes.Add($"kind: '{prevKind}' -> '{canonicalKind}'");
                    }
                }

                if (!string.IsNullOrWhiteSpace(interval) || !string.IsNullOrWhiteSpace(intervalUnit))
                {
                    var ivProp = type.GetProperty("interval", BindingFlags.Public | BindingFlags.Instance);
                    var unitProp = type.GetProperty("interval_unit", BindingFlags.Public | BindingFlags.Instance);
                    string prevIv = ivProp?.GetValue(taskObj, null)?.ToString();
                    string prevUnit = unitProp?.GetValue(taskObj, null)?.ToString();

                    if (!string.IsNullOrWhiteSpace(interval))
                    {
                        if (!TryParseTaskIntervalSpec(interval, intervalUnit, out string normVal, out string normUnit, out string ivErr))
                        {
                            error = ivErr;
                            return false;
                        }
                        string targetUnit = normUnit ?? (!string.IsNullOrWhiteSpace(prevUnit) ? prevUnit.Trim().ToLowerInvariant() : "ms");

                        if (unitProp != null && unitProp.CanWrite)
                        {
                            unitProp.SetValue(taskObj, targetUnit, null);
                        }
                        if (ivProp == null || !ivProp.CanWrite)
                        {
                            error = $"Task object '{type.FullName}' does not expose a writable 'interval' property.";
                            return false;
                        }

                        try
                        {
                            ivProp.SetValue(taskObj, normVal, null);
                        }
                        catch
                        {
                            ivProp.SetValue(taskObj, $"t#{normVal}{targetUnit}", null);
                        }

                        string newIv = ivProp.GetValue(taskObj, null)?.ToString();
                        string newUnit = unitProp?.GetValue(taskObj, null)?.ToString();
                        if (!string.Equals(prevIv, newIv, StringComparison.OrdinalIgnoreCase) ||
                            !string.Equals(prevUnit, newUnit, StringComparison.OrdinalIgnoreCase))
                        {
                            string oldFmt = FormatTaskIntervalPair(prevIv, prevUnit);
                            string newFmt = FormatTaskIntervalPair(newIv, newUnit);
                            changes.Add($"interval: '{oldFmt}' -> '{newFmt}'");
                        }
                    }
                    else
                    {
                        string targetUnit = intervalUnit.Trim().ToLowerInvariant();
                        if (!ValidTaskIntervalUnits.Contains(targetUnit))
                        {
                            error = $"Invalid interval_unit '{intervalUnit}'. Supported values: 'us', 'ms', 's'.";
                            return false;
                        }
                        if (unitProp == null || !unitProp.CanWrite)
                        {
                            error = $"Task object '{type.FullName}' does not expose a writable 'interval_unit' property.";
                            return false;
                        }
                        unitProp.SetValue(taskObj, targetUnit, null);
                        if (!string.Equals(prevUnit, targetUnit, StringComparison.OrdinalIgnoreCase))
                        {
                            changes.Add($"intervalUnit: '{prevUnit}' -> '{targetUnit}'");
                        }
                    }
                }

                if (!string.IsNullOrWhiteSpace(priority))
                {
                    string canonicalPrio = NormalizeTaskPriority(priority);
                    var prioProp = type.GetProperty("priority", BindingFlags.Public | BindingFlags.Instance);
                    if (prioProp == null || !prioProp.CanWrite)
                    {
                        error = $"Task object '{type.FullName}' does not expose a writable 'priority' property.";
                        return false;
                    }
                    string prevPrio = prioProp.GetValue(taskObj, null)?.ToString();
                    prioProp.SetValue(taskObj, canonicalPrio, null);
                    if (!string.Equals(prevPrio, canonicalPrio, StringComparison.Ordinal))
                    {
                        changes.Add($"priority: '{prevPrio}' -> '{canonicalPrio}'");
                    }
                }

                if (!string.IsNullOrWhiteSpace(removePou))
                {
                    string targetRemove = removePou.Trim();
                    var pousObj = SafeGetProp(taskObj, "pous");
                    if (pousObj == null)
                    {
                        error = "Task object does not expose a 'pous' collection.";
                        return false;
                    }

                    var currentPous = ReadTaskPouCalls(pousObj);
                    int matchIndex = currentPous.FindIndex(p => string.Equals(p.name, targetRemove, StringComparison.OrdinalIgnoreCase));
                    if (matchIndex < 0)
                    {
                        string attached = currentPous.Count > 0 ? string.Join(", ", currentPous.Select(p => p.name)) : "(none)";
                        error = $"POU '{targetRemove}' is not attached to this task. Attached POUs: {attached}.";
                        return false;
                    }

                    string exactName = currentPous[matchIndex].name;
                    var remByIdx = pousObj.GetType().GetMethod("remove", BindingFlags.Public | BindingFlags.Instance, null, new[] { typeof(int) }, null);
                    var remByName = pousObj.GetType().GetMethod("remove", BindingFlags.Public | BindingFlags.Instance, null, new[] { typeof(string) }, null);
                    Exception scriptRemErr = null;
                    bool invokedScriptRem = false;

                    if (remByIdx != null)
                    {
                        invokedScriptRem = true;
                        try
                        {
                            remByIdx.Invoke(pousObj, new object[] { matchIndex });
                        }
                        catch (Exception ex)
                        {
                            scriptRemErr = (ex is TargetInvocationException tie && tie.InnerException != null) ? tie.InnerException : ex;
                        }
                    }
                    else if (remByName != null)
                    {
                        invokedScriptRem = true;
                        try
                        {
                            remByName.Invoke(pousObj, new object[] { exactName });
                        }
                        catch (Exception ex)
                        {
                            scriptRemErr = (ex is TargetInvocationException tie && tie.InnerException != null) ? tie.InnerException : ex;
                        }
                    }

                    // CODESYS ScriptPouObjectList.remove grabs a read-only PouObject reference outside
                    // PerformWithWriteableCopy, causing CollectionBase.List.Remove to throw or silently
                    // fail due to default reference equality. Fall back to writeable IObjectManager.
                    var afterRem = ReadTaskPouCalls(pousObj);
                    bool stillPresent = afterRem.Any(p => string.Equals(p.name, exactName, StringComparison.OrdinalIgnoreCase));
                    if (stillPresent && nativeRemovePouFallback != null)
                    {
                        if (nativeRemovePouFallback(exactName))
                        {
                            afterRem = ReadTaskPouCalls(pousObj);
                            stillPresent = afterRem.Any(p => string.Equals(p.name, exactName, StringComparison.OrdinalIgnoreCase));
                        }
                    }
                    if (stillPresent && remByIdx != null && remByName != null)
                    {
                        try
                        {
                            remByName.Invoke(pousObj, new object[] { exactName });
                            afterRem = ReadTaskPouCalls(pousObj);
                            stillPresent = afterRem.Any(p => string.Equals(p.name, exactName, StringComparison.OrdinalIgnoreCase));
                        }
                        catch (Exception ex)
                        {
                            if (scriptRemErr == null)
                                scriptRemErr = (ex is TargetInvocationException tie && tie.InnerException != null) ? tie.InnerException : ex;
                        }
                    }

                    if (!invokedScriptRem && nativeRemovePouFallback == null)
                    {
                        error = "Task 'pous' collection does not expose remove(int) or remove(string).";
                        return false;
                    }
                    if (stillPresent)
                    {
                        error = scriptRemErr != null
                            ? $"Failed to remove POU '{exactName}' from task: {scriptRemErr.Message}"
                            : $"Failed to remove POU '{exactName}' from task (CODESYS kept it in the POU call list).";
                        return false;
                    }
                    changes.Add($"remove_pou: '{exactName}'");
                }

                if (!string.IsNullOrWhiteSpace(addPou))
                {
                    string targetAdd = addPou.Trim();
                    var pousObj = SafeGetProp(taskObj, "pous");
                    if (pousObj == null)
                    {
                        error = "Task object does not expose a 'pous' collection.";
                        return false;
                    }

                    var currentPous = ReadTaskPouCalls(pousObj);
                    bool alreadyExists = currentPous.Any(p => string.Equals(p.name, targetAdd, StringComparison.OrdinalIgnoreCase));
                    if (alreadyExists)
                    {
                        changes.Add($"add_pou: '{targetAdd}' already attached (no-op)");
                    }
                    else
                    {
                        var addTwoArg = pousObj.GetType().GetMethod("add", BindingFlags.Public | BindingFlags.Instance, null, new[] { typeof(string), typeof(string) }, null);
                        var addOneArg = pousObj.GetType().GetMethod("add", BindingFlags.Public | BindingFlags.Instance, null, new[] { typeof(string) }, null);
                        if (addTwoArg != null)
                        {
                            addTwoArg.Invoke(pousObj, new object[] { targetAdd, pouComment ?? string.Empty });
                        }
                        else if (addOneArg != null)
                        {
                            addOneArg.Invoke(pousObj, new object[] { targetAdd });
                        }
                        else
                        {
                            error = "Task 'pous' collection does not expose add(string, string) or add(string).";
                            return false;
                        }
                        changes.Add($"add_pou: '{targetAdd}'");
                    }
                }

                return true;
            }
            catch (Exception ex)
            {
                var inner = (ex is TargetInvocationException tie && tie.InnerException != null) ? tie.InnerException : ex;
                error = inner.Message;
                return false;
            }
        }

        public static LibraryReferenceInfo ReadLibraryReferenceInfo(object refObj)
        {
            if (refObj == null) return null;

            if (refObj is string libName)
            {
                string trimmed = libName.Trim();
                if (string.IsNullOrEmpty(trimmed)) return null;
                return new LibraryReferenceInfo
                {
                    name = trimmed,
                    kind = "reference"
                };
            }

            long id = 0;
            var idObj = SafeGetProp(refObj, "id");
            if (idObj != null)
            {
                try { id = Convert.ToInt64(idObj); } catch { }
            }

            bool isPlaceholder = false;
            var phFlag = SafeGetProp(refObj, "is_placeholder");
            if (phFlag != null) { try { isPlaceholder = Convert.ToBoolean(phFlag); } catch { } }

            bool isManaged = false;
            var mgFlag = SafeGetProp(refObj, "is_managed");
            if (mgFlag != null) { try { isManaged = Convert.ToBoolean(mgFlag); } catch { } }

            bool systemLib = false;
            var sysFlag = SafeGetProp(refObj, "system_library");
            if (sysFlag != null) { try { systemLib = Convert.ToBoolean(sysFlag); } catch { } }

            bool qualifiedOnly = false;
            var qFlag = SafeGetProp(refObj, "qualified_only");
            if (qFlag != null) { try { qualifiedOnly = Convert.ToBoolean(qFlag); } catch { } }

            bool optional = false;
            var optFlag = SafeGetProp(refObj, "optional");
            if (optFlag != null) { try { optional = Convert.ToBoolean(optFlag); } catch { } }

            var info = new LibraryReferenceInfo
            {
                id = id,
                name = SafeGetProp(refObj, "name")?.ToString(),
                namespaceName = SafeGetProp(refObj, "namespace")?.ToString(),
                isPlaceholder = isPlaceholder,
                isManaged = isManaged,
                systemLibrary = systemLib,
                qualifiedOnly = qualifiedOnly,
                optional = optional,
                kind = isPlaceholder ? "placeholder" : (isManaged ? "managed" : "reference")
            };

            if (isPlaceholder)
            {
                info.placeholderName = SafeGetProp(refObj, "placeholder_name")?.ToString();
                info.defaultResolution = SafeGetProp(refObj, "default_resolution")?.ToString();
                info.effectiveResolution = SafeGetProp(refObj, "effective_resolution")?.ToString();
                var redirObj = SafeGetProp(refObj, "is_redirected");
                if (redirObj != null) { try { info.isRedirected = Convert.ToBoolean(redirObj); } catch { } }
                info.resolutionInfo = SafeGetProp(refObj, "resolution_info")?.ToString();
            }

            if (isManaged)
            {
                var managed = SafeGetProp(refObj, "managed_library");
                if (managed != null)
                {
                    info.title = SafeGetProp(managed, "title")?.ToString() ?? SafeGetProp(managed, "displayname")?.ToString();
                    info.company = SafeGetProp(managed, "company")?.ToString();
                    info.version = SafeGetProp(managed, "version")?.ToString();
                    if (string.IsNullOrWhiteSpace(info.namespaceName))
                    {
                        info.namespaceName = SafeGetProp(managed, "default_namespace")?.ToString();
                    }
                }
            }

            return info;
        }

        public static List<LibraryReferenceInfo> FilterLibraryReferences(
            IEnumerable<LibraryReferenceInfo> libs,
            bool includeSystem,
            string filter)
        {
            var result = new List<LibraryReferenceInfo>();
            if (libs == null) return result;

            string needle = string.IsNullOrWhiteSpace(filter) ? null : filter.Trim();
            foreach (var lib in libs)
            {
                if (lib == null) continue;
                if (!includeSystem && lib.systemLibrary) continue;
                if (needle != null)
                {
                    bool matched =
                        ContainsIgnoreCase(lib.name, needle) ||
                        ContainsIgnoreCase(lib.namespaceName, needle) ||
                        ContainsIgnoreCase(lib.placeholderName, needle) ||
                        ContainsIgnoreCase(lib.defaultResolution, needle) ||
                        ContainsIgnoreCase(lib.effectiveResolution, needle) ||
                        ContainsIgnoreCase(lib.title, needle) ||
                        ContainsIgnoreCase(lib.company, needle);
                    if (!matched) continue;
                }
                result.Add(lib);
            }
            return result;
        }

        private static bool ContainsIgnoreCase(string text, string needle)
        {
            return !string.IsNullOrEmpty(text) && text.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static object ResolveTargetAppContainer(IScriptProject proj, string appName, out string resolvedAppName)
        {
            resolvedAppName = null;
            if (proj == null) return null;

            if (!string.IsNullOrWhiteSpace(appName))
            {
                string trimmed = appName.Trim();
                var found = FindObjectByName(trimmed);
                if (found != null)
                {
                    resolvedAppName = trimmed;
                    return found;
                }
                return null;
            }

            var activeApp = SafeGetActiveApplication(proj);
            if (activeApp != null)
            {
                resolvedAppName = CodesysOnlineHelper.TryExtractScriptObjectName(activeApp);
                return activeApp;
            }

            return null;
        }

        private static object FindChildByInterfaceOrTypeGuid(object root, string interfaceName, Guid typeGuid, string fallbackName, int maxDepth = 4)
        {
            if (root == null || maxDepth < 0) return null;

            var ext = FindExtensionByInterfaceName(root, interfaceName);
            if (ext != null) return root;

            var scriptObj = GetExtension<IScriptObject>(root) ?? root as IScriptObject;
            if (scriptObj != null)
            {
                if (scriptObj.type == typeGuid) return root;
                if (!string.IsNullOrEmpty(fallbackName) && string.Equals(scriptObj.get_name(), fallbackName, StringComparison.OrdinalIgnoreCase))
                {
                    return root;
                }
            }

            if (maxDepth == 0) return null;

            var treeObj = GetExtension<IScriptTreeObject>(root) ?? root as IScriptTreeObject;
            if (treeObj == null) return null;

            IEnumerable children = null;
            try { children = treeObj.get_children(false) as IEnumerable; } catch { }
            if (children == null) return null;

            foreach (var child in children)
            {
                var found = FindChildByInterfaceOrTypeGuid(child, interfaceName, typeGuid, fallbackName, maxDepth - 1);
                if (found != null) return found;
            }
            return null;
        }

        public static TaskConfigurationResult GetTaskConfiguration(string appName = null, string taskName = null)
        {
            return CodesysContext.RunOnPrimaryThread(() =>
            {
                var proj = CodesysContext.PrimaryProject;
                if (proj == null)
                {
                    return new TaskConfigurationResult
                    {
                        success = false,
                        message = "No active CODESYS project is currently open.",
                        hints = McpFeedbackHelper.TrimHints(new List<string>
                        {
                            "Open a CODESYS project first with open_project(path=\"...\")."
                        }).ToList()
                    };
                }

                var appNode = ResolveTargetAppContainer(proj, appName, out string resolvedAppName);
                if (!string.IsNullOrWhiteSpace(appName) && appNode == null)
                {
                    return new TaskConfigurationResult
                    {
                        success = false,
                        message = $"Application '{appName}' not found in the active project.",
                        hints = McpFeedbackHelper.TrimHints(new List<string>
                        {
                            "Call get_project_tree() to inspect available applications, or omit app_name to use the active application."
                        }).ToList()
                    };
                }

                object searchRoot = appNode ?? (object)CodesysContext.PrimaryProjectExtended ?? proj;
                var tcNode = FindChildByInterfaceOrTypeGuid(searchRoot, "IScriptTaskConfigObject", TaskConfigTypeGuid, "Task Configuration", 4);
                if (tcNode == null && appNode != null)
                {
                    object projRoot = (object)CodesysContext.PrimaryProjectExtended ?? proj;
                    tcNode = FindChildByInterfaceOrTypeGuid(projRoot, "IScriptTaskConfigObject", TaskConfigTypeGuid, "Task Configuration", 5);
                }

                if (tcNode == null)
                {
                    return new TaskConfigurationResult
                    {
                        success = false,
                        applicationName = resolvedAppName,
                        message = "No Task Configuration object found in the active project.",
                        hints = McpFeedbackHelper.TrimHints(new List<string>
                        {
                            "Ensure the project contains a PLC application with a Task Configuration node."
                        }).ToList()
                    };
                }

                string tcName = CodesysOnlineHelper.TryExtractScriptObjectName(tcNode) ?? "Task Configuration";
                var tasks = new List<TaskInfo>();
                var tcTree = GetExtension<IScriptTreeObject>(tcNode) ?? tcNode as IScriptTreeObject;
                if (tcTree != null)
                {
                    IEnumerable children = null;
                    try { children = tcTree.get_children(false) as IEnumerable; } catch { }
                    if (children != null)
                    {
                        foreach (var child in children)
                        {
                            var taskExt = FindExtensionByInterfaceName(child, "IScriptTaskObject");
                            if (taskExt == null) continue;
                            string fallbackName = CodesysOnlineHelper.TryExtractScriptObjectName(child);
                            var info = ReadTaskInfoFromObject(taskExt, fallbackName);
                            if (info != null) tasks.Add(info);
                        }
                    }
                }

                if (!string.IsNullOrWhiteSpace(taskName))
                {
                    string needle = taskName.Trim();
                    var filtered = tasks.Where(t => string.Equals(t.name, needle, StringComparison.OrdinalIgnoreCase)).ToList();
                    if (filtered.Count == 0)
                    {
                        string available = tasks.Count > 0 ? string.Join(", ", tasks.Select(t => t.name)) : "(none)";
                        return new TaskConfigurationResult
                        {
                            success = false,
                            applicationName = resolvedAppName,
                            taskConfigName = tcName,
                            taskCount = 0,
                            message = $"Task '{needle}' not found in '{tcName}'. Available tasks: {available}.",
                            hints = McpFeedbackHelper.TrimHints(new List<string>
                            {
                                "Call get_task_configuration() without task_name to list all tasks."
                            }).ToList()
                        };
                    }
                    tasks = filtered;
                }

                return new TaskConfigurationResult
                {
                    success = true,
                    applicationName = resolvedAppName,
                    taskConfigName = tcName,
                    taskCount = tasks.Count,
                    tasks = tasks,
                    message = $"Found {tasks.Count} task(s) in '{tcName}'."
                };
            });
        }

        public static ConfigureTaskResult ConfigureTask(
            string taskName,
            string appName = null,
            bool createIfMissing = false,
            string interval = null,
            string intervalUnit = null,
            string priority = null,
            string kind = null,
            string addPou = null,
            string pouComment = null,
            string removePou = null,
            bool validatePou = true)
        {
            if (string.IsNullOrWhiteSpace(taskName))
                throw new ArgumentException("Parameter 'task_name' is required.");

            string cleanTaskName = taskName.Trim();
            bool hasMutation = createIfMissing
                || !string.IsNullOrWhiteSpace(interval)
                || !string.IsNullOrWhiteSpace(intervalUnit)
                || !string.IsNullOrWhiteSpace(priority)
                || !string.IsNullOrWhiteSpace(kind)
                || !string.IsNullOrWhiteSpace(addPou)
                || !string.IsNullOrWhiteSpace(removePou);
            if (!hasMutation)
                throw new ArgumentException("Provide at least one setting to update (interval, interval_unit, priority, kind, add_pou, remove_pou, or create_if_missing=true).");

            if (!string.IsNullOrWhiteSpace(interval))
            {
                if (!TryParseTaskIntervalSpec(interval, intervalUnit, out _, out _, out string ivErr))
                    throw new ArgumentException(ivErr);
            }
            else if (!string.IsNullOrWhiteSpace(intervalUnit) && !ValidTaskIntervalUnits.Contains(intervalUnit.Trim()))
            {
                throw new ArgumentException($"Invalid interval_unit '{intervalUnit}'. Supported values: 'us', 'ms', 's'.");
            }

            string canonicalPriority = !string.IsNullOrWhiteSpace(priority) ? NormalizeTaskPriority(priority) : null;
            string canonicalKind = !string.IsNullOrWhiteSpace(kind) ? NormalizeTaskKind(kind) : null;

            string cleanAddPou = string.IsNullOrWhiteSpace(addPou) ? null : addPou.Trim();
            if (cleanAddPou != null && !IsValidTaskPouCallName(cleanAddPou))
                throw new ArgumentException($"Invalid add_pou identifier '{cleanAddPou}'. Expected an IEC identifier or dotted library call (e.g. 'PLC_PRG' or 'VisuElems.Visu_Prg').");

            string cleanRemovePou = string.IsNullOrWhiteSpace(removePou) ? null : removePou.Trim();
            if (cleanRemovePou != null && !IsValidTaskPouCallName(cleanRemovePou))
                throw new ArgumentException($"Invalid remove_pou identifier '{cleanRemovePou}'.");

            return CodesysContext.RunOnPrimaryThread(() =>
            {
                var proj = CodesysContext.PrimaryProject;
                if (proj == null)
                {
                    return new ConfigureTaskResult
                    {
                        success = false,
                        taskName = cleanTaskName,
                        message = "No active CODESYS project is currently open.",
                        hints = McpFeedbackHelper.TrimHints(new List<string>
                        {
                            "Open a CODESYS project first with open_project(path=\"...\")."
                        }).ToList()
                    };
                }

                try
                {
                    var online = CodesysOnlineHelper.GetOnlineStatus();
                    if (online != null && online.isLoggedIn)
                    {
                        return new ConfigureTaskResult
                        {
                            success = false,
                            taskName = cleanTaskName,
                            message = "Cannot modify Task Configuration while logged into the PLC.",
                            hints = McpFeedbackHelper.TrimHints(new List<string>
                            {
                                "Call plc_logout() first, then retry configure_task(...)."
                            }).ToList()
                        };
                    }
                }
                catch { }

                var appNode = ResolveTargetAppContainer(proj, appName, out string resolvedAppName);
                if (!string.IsNullOrWhiteSpace(appName) && appNode == null)
                {
                    return new ConfigureTaskResult
                    {
                        success = false,
                        taskName = cleanTaskName,
                        message = $"Application '{appName}' not found in the active project.",
                        hints = McpFeedbackHelper.TrimHints(new List<string>
                        {
                            "Call get_project_tree() to inspect available applications."
                        }).ToList()
                    };
                }

                object searchRoot = appNode ?? (object)CodesysContext.PrimaryProjectExtended ?? proj;
                var tcNode = FindChildByInterfaceOrTypeGuid(searchRoot, "IScriptTaskConfigObject", TaskConfigTypeGuid, "Task Configuration", 4);
                if (tcNode == null && appNode != null)
                {
                    object projRoot = (object)CodesysContext.PrimaryProjectExtended ?? proj;
                    tcNode = FindChildByInterfaceOrTypeGuid(projRoot, "IScriptTaskConfigObject", TaskConfigTypeGuid, "Task Configuration", 5);
                }

                if (tcNode == null)
                {
                    return new ConfigureTaskResult
                    {
                        success = false,
                        applicationName = resolvedAppName,
                        taskName = cleanTaskName,
                        message = "No Task Configuration object found in the active project."
                    };
                }

                object taskNode = null;
                object taskExt = null;
                var availableNames = new List<string>();
                var tcTree = GetExtension<IScriptTreeObject>(tcNode) ?? tcNode as IScriptTreeObject;
                if (tcTree != null)
                {
                    IEnumerable children = null;
                    try { children = tcTree.get_children(false) as IEnumerable; } catch { }
                    if (children != null)
                    {
                        foreach (var child in children)
                        {
                            var candExt = FindExtensionByInterfaceName(child, "IScriptTaskObject");
                            if (candExt == null) continue;
                            string candName = SafeGetProp(candExt, "name")?.ToString() ?? CodesysOnlineHelper.TryExtractScriptObjectName(child);
                            if (!string.IsNullOrWhiteSpace(candName)) availableNames.Add(candName);
                            if (string.Equals(candName, cleanTaskName, StringComparison.OrdinalIgnoreCase))
                            {
                                taskNode = child;
                                taskExt = candExt;
                            }
                        }
                    }
                }

                bool created = false;
                if (taskExt == null)
                {
                    if (!createIfMissing)
                    {
                        string available = availableNames.Count > 0 ? string.Join(", ", availableNames) : "(none)";
                        return new ConfigureTaskResult
                        {
                            success = false,
                            applicationName = resolvedAppName,
                            taskName = cleanTaskName,
                            message = $"Task '{cleanTaskName}' not found. Available tasks: {available}.",
                            hints = McpFeedbackHelper.TrimHints(new List<string>
                            {
                                $"Pass create_if_missing=true to create task '{cleanTaskName}', or choose one of the existing tasks."
                            }).ToList()
                        };
                    }

                    var tcExt = FindExtensionByInterfaceName(tcNode, "IScriptTaskConfigObject");
                    var createMethod = tcExt?.GetType().GetMethod("create_task", BindingFlags.Public | BindingFlags.Instance, null, new[] { typeof(string) }, null);
                    if (createMethod == null)
                    {
                        return new ConfigureTaskResult
                        {
                            success = false,
                            applicationName = resolvedAppName,
                            taskName = cleanTaskName,
                            message = "Task Configuration object does not expose create_task(string)."
                        };
                    }

                    taskNode = createMethod.Invoke(tcExt, new object[] { cleanTaskName });
                    taskExt = FindExtensionByInterfaceName(taskNode, "IScriptTaskObject");
                    if (taskExt == null)
                    {
                        return new ConfigureTaskResult
                        {
                            success = false,
                            applicationName = resolvedAppName,
                            taskName = cleanTaskName,
                            message = $"Created task '{cleanTaskName}' but failed to resolve its IScriptTaskObject interface."
                        };
                    }
                    created = true;
                }

                if (cleanAddPou != null && validatePou && !cleanAddPou.Contains("."))
                {
                    var existingPou = FindObjectByName(cleanAddPou);
                    if (existingPou == null)
                    {
                        return new ConfigureTaskResult
                        {
                            success = false,
                            applicationName = resolvedAppName,
                            taskName = cleanTaskName,
                            created = created,
                            message = $"POU '{cleanAddPou}' was not found in the active project.",
                            hints = McpFeedbackHelper.TrimHints(new List<string>
                            {
                                $"Create '{cleanAddPou}' first via create_pou(), or pass validate_pou=false for an external/library POU call."
                            }).ToList()
                        };
                    }
                }

                string fallbackTaskName = CodesysOnlineHelper.TryExtractScriptObjectName(taskNode) ?? cleanTaskName;
                var prevTask = ReadTaskInfoFromObject(taskExt, fallbackTaskName);
                var changes = new List<string>();
                if (created) changes.Add($"created task '{cleanTaskName}'");

                Guid taskGuid = Guid.Empty;
                try
                {
                    var taskScriptObj = GetExtension<IScriptObject>(taskNode) ?? taskNode as IScriptObject;
                    if (taskScriptObj != null) taskGuid = taskScriptObj.guid;
                }
                catch { }

                bool applied = ApplyTaskConfigurationToObject(
                    taskExt,
                    interval,
                    intervalUnit,
                    canonicalPriority,
                    canonicalKind,
                    cleanAddPou,
                    pouComment,
                    cleanRemovePou,
                    changes,
                    out string applyErr,
                    nativeRemovePouFallback: nameToRemove => TryRemoveTaskPouViaObjectManager(taskGuid, nameToRemove, out _, out _));

                if (!applied)
                {
                    return new ConfigureTaskResult
                    {
                        success = false,
                        updated = false,
                        created = created,
                        applicationName = resolvedAppName,
                        taskName = cleanTaskName,
                        previousTask = prevTask,
                        message = applyErr,
                        hints = McpFeedbackHelper.TrimHints(new List<string>
                        {
                            "Call get_task_configuration() to inspect current task settings and attached POUs."
                        }).ToList()
                    };
                }

                var afterTask = ReadTaskInfoFromObject(taskExt, fallbackTaskName);
                return new ConfigureTaskResult
                {
                    success = true,
                    updated = changes.Count > 0,
                    created = created,
                    applicationName = resolvedAppName,
                    taskName = afterTask?.name ?? cleanTaskName,
                    previousTask = prevTask,
                    task = afterTask,
                    changes = changes,
                    message = changes.Count > 0
                        ? $"Configured task '{afterTask?.name ?? cleanTaskName}': {string.Join("; ", changes)}."
                        : $"Task '{afterTask?.name ?? cleanTaskName}' unchanged (already matched requested settings)."
                };
            });
        }

        public static List<LibraryReferenceInfo> ReadLibraryReferencesFromLibMan(object libManExt, bool recursive)
        {
            var results = new List<LibraryReferenceInfo>();
            if (libManExt == null) return results;

            // Primary: IScriptLibManObject2.references yields rich IScriptLibraryReference objects
            // (whereas IScriptLibManObject.get_libraries(bool) returns IList<string> display names only).
            var refsProp = SafeGetProp(libManExt, "references") as IEnumerable;
            if (refsProp != null)
            {
                var visitedIds = new HashSet<long>();
                var visitedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                CollectLibraryReferencesRecursive(refsProp, recursive, results, visitedIds, visitedNames);
                if (results.Count > 0)
                {
                    return results;
                }
            }

            // Fallback: IScriptLibManObject.get_libraries(recursive) -> IList<string>
            try
            {
                var getLibsMethod = libManExt.GetType().GetMethod("get_libraries", BindingFlags.Public | BindingFlags.Instance, null, new[] { typeof(bool) }, null);
                if (getLibsMethod != null)
                {
                    var rawLibs = getLibsMethod.Invoke(libManExt, new object[] { recursive }) as IEnumerable;
                    if (rawLibs != null)
                    {
                        foreach (var item in rawLibs)
                        {
                            var info = ReadLibraryReferenceInfo(item);
                            if (info != null) results.Add(info);
                        }
                    }
                }
            }
            catch { }

            return results;
        }

        private static void CollectLibraryReferencesRecursive(
            IEnumerable items,
            bool recursive,
            List<LibraryReferenceInfo> output,
            HashSet<long> visitedIds,
            HashSet<string> visitedNames)
        {
            if (items == null) return;

            foreach (var item in items)
            {
                if (item == null) continue;
                var info = ReadLibraryReferenceInfo(item);
                if (info == null) continue;

                bool isNew = true;
                if (info.id != 0)
                {
                    isNew = visitedIds.Add(info.id);
                }
                else if (!string.IsNullOrWhiteSpace(info.name))
                {
                    isNew = visitedNames.Add(info.name);
                }

                if (!isNew) continue;
                output.Add(info);

                if (recursive && !(item is string))
                {
                    try
                    {
                        var depsMethod = item.GetType().GetMethod("get_dependencies", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null);
                        if (depsMethod != null)
                        {
                            var deps = depsMethod.Invoke(item, null) as IEnumerable;
                            if (deps != null)
                            {
                                CollectLibraryReferencesRecursive(deps, true, output, visitedIds, visitedNames);
                            }
                        }
                    }
                    catch { }
                }
            }
        }

        internal static bool ResolveLibraryManagerContainer(
            IScriptProject proj,
            string scope,
            string appName,
            out object libManNode,
            out object libManExt,
            out string resolvedScope,
            out string resolvedAppName,
            out string error,
            bool createIfMissing = false)
        {
            libManNode = null;
            libManExt = null;
            resolvedScope = null;
            resolvedAppName = null;
            error = null;

            if (proj == null)
            {
                error = "No active CODESYS project is currently open.";
                return false;
            }

            string normScope = string.IsNullOrWhiteSpace(scope) ? "auto" : scope.Trim().ToLowerInvariant();
            if (normScope == "app") normScope = "application";
            else if (normScope == "pous" || normScope == "pool") normScope = "project";

            if (normScope != "auto" && normScope != "application" && normScope != "project")
            {
                error = $"Invalid scope '{scope}'. Supported values: 'auto', 'application', 'project'.";
                return false;
            }

            if (normScope == "project")
            {
                object projRoot = (object)CodesysContext.PrimaryProjectExtended ?? proj;
                libManNode = TryGetLibManFromContainer(CodesysContext.PrimaryProjectExtended, out libManExt, createIfMissing);
                if (libManExt == null) libManNode = TryGetLibManFromContainer(proj, out libManExt, createIfMissing);
                if (libManExt == null)
                {
                    libManNode = FindChildByInterfaceOrTypeGuid(projRoot, "IScriptLibManObject", LibManTypeGuid, "Library Manager", 1);
                    libManExt = FindExtensionByInterfaceName(libManNode, "IScriptLibManObject");
                }
                resolvedScope = "project";
                if (libManExt == null)
                {
                    error = "No project-level (POUs) Library Manager object found in the active project.";
                    return false;
                }
                return true;
            }

            bool explicitApp = normScope == "application" || !string.IsNullOrWhiteSpace(appName);
            var appNode = ResolveTargetAppContainer(proj, appName, out resolvedAppName);
            if (!string.IsNullOrWhiteSpace(appName) && appNode == null)
            {
                error = $"Application '{appName}' not found in the active project.";
                return false;
            }

            if (appNode != null)
            {
                libManNode = TryGetLibManFromContainer(appNode, out libManExt, createIfMissing);
                if (libManExt == null)
                {
                    libManNode = FindChildByInterfaceOrTypeGuid(appNode, "IScriptLibManObject", LibManTypeGuid, "Library Manager", 4);
                    libManExt = FindExtensionByInterfaceName(libManNode, "IScriptLibManObject");
                }
                if (libManExt != null)
                {
                    resolvedScope = "application";
                    return true;
                }
            }

            if (explicitApp)
            {
                resolvedScope = "application";
                error = appNode == null
                    ? "No active application found in the active project. Pass scope='project' for a .library project or POUs-level Library Manager."
                    : $"No Library Manager object found under application '{resolvedAppName}'.";
                return false;
            }

            // Auto fallback: project-level / POUs Library Manager (e.g., .library projects where active_application is null)
            object autoProjRoot = (object)CodesysContext.PrimaryProjectExtended ?? proj;
            libManNode = TryGetLibManFromContainer(CodesysContext.PrimaryProjectExtended, out libManExt, createIfMissing);
            if (libManExt == null) libManNode = TryGetLibManFromContainer(proj, out libManExt, createIfMissing);
            if (libManExt == null)
            {
                libManNode = FindChildByInterfaceOrTypeGuid(autoProjRoot, "IScriptLibManObject", LibManTypeGuid, "Library Manager", 5);
                libManExt = FindExtensionByInterfaceName(libManNode, "IScriptLibManObject");
            }
            resolvedScope = "project";
            if (libManExt == null)
            {
                error = "No Library Manager object found in the active project.";
                return false;
            }
            return true;
        }

        internal static object TryGetLibManFromContainer(object container, out object libManExt, bool createIfMissing = false)
        {
            libManExt = null;
            if (container == null) return null;
            var contExt = FindExtensionByInterfaceName(container, "IScriptLibManObjectContainer");
            if (contExt == null) return null;
            try
            {
                if (!createIfMissing)
                {
                    bool hasLibMan = Convert.ToBoolean(SafeGetProp(contExt, "has_library_manager"));
                    if (!hasLibMan) return null;
                }
                var getLibMan = contExt.GetType().GetMethod("get_library_manager", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null);
                if (getLibMan != null)
                {
                    var node = getLibMan.Invoke(contExt, null);
                    libManExt = FindExtensionByInterfaceName(node, "IScriptLibManObject");
                    if (libManExt != null) return node;
                }
            }
            catch { }
            return null;
        }

        public static LibraryListResult ListLibraries(
            string appName = null,
            bool recursive = false,
            bool includeSystem = true,
            string filter = null,
            string scope = "auto")
        {
            return CodesysContext.RunOnPrimaryThread(() =>
            {
                var proj = CodesysContext.PrimaryProject;
                if (proj == null)
                {
                    return new LibraryListResult
                    {
                        success = false,
                        scope = string.IsNullOrWhiteSpace(scope) ? "auto" : scope.Trim().ToLowerInvariant(),
                        recursive = recursive,
                        message = "No active CODESYS project is currently open.",
                        hints = McpFeedbackHelper.TrimHints(new List<string>
                        {
                            "Open a CODESYS project first with open_project(path=\"...\")."
                        }).ToList()
                    };
                }

                if (!ResolveLibraryManagerContainer(
                        proj,
                        scope,
                        appName,
                        out object libManNode,
                        out object libManExt,
                        out string resolvedScope,
                        out string resolvedAppName,
                        out string err))
                {
                    return new LibraryListResult
                    {
                        success = false,
                        scope = resolvedScope ?? scope,
                        applicationName = resolvedAppName,
                        recursive = recursive,
                        message = err,
                        hints = McpFeedbackHelper.TrimHints(new List<string>
                        {
                            "Call get_project_tree() to inspect available applications and Library Manager nodes."
                        }).ToList()
                    };
                }

                string libManName = CodesysOnlineHelper.TryExtractScriptObjectName(libManNode) ?? "Library Manager";
                var parsedLibs = ReadLibraryReferencesFromLibMan(libManExt, recursive);
                var filtered = FilterLibraryReferences(parsedLibs, includeSystem, filter);
                return new LibraryListResult
                {
                    success = true,
                    scope = resolvedScope,
                    applicationName = resolvedAppName,
                    libraryManagerName = libManName,
                    recursive = recursive,
                    totalCount = filtered.Count,
                    libraries = filtered,
                    message = $"Found {filtered.Count} library reference(s) in '{libManName}' (scope={resolvedScope}, recursive={recursive})."
                };
            });
        }
    }
}
