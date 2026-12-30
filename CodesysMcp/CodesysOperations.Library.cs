using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using _3S.CoDeSys.ScriptEngine;
using _3S.CoDeSys.ScriptEngine.BasicFunctionality;

namespace CodesysMcp
{
    public class ProjectMetadataInfo
    {
        public bool hasProjectInfo { get; set; }
        public string company { get; set; }
        public string title { get; set; }
        public string version { get; set; }
        public string defaultNamespace { get; set; }
        public string author { get; set; }
        public string description { get; set; }
        public bool released { get; set; }
        public Dictionary<string, object> properties { get; set; } = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
    }

    public class CreateLibraryProjectResult
    {
        public bool success { get; set; }
        public string path { get; set; }
        public string name { get; set; }
        public bool isLibrary { get; set; }
        public string template { get; set; }
        public ProjectMetadataInfo projectInfo { get; set; }
        public string message { get; set; }
    }

    public class SetProjectInfoResult
    {
        public bool success { get; set; }
        public bool updated { get; set; }
        public List<string> changes { get; set; } = new List<string>();
        public ProjectMetadataInfo metadata { get; set; }
        public string message { get; set; }
        public List<string> hints { get; set; } = new List<string>();
    }

    public class SaveCompiledLibraryResult
    {
        public bool success { get; set; }
        public string outputPath { get; set; }
        public long fileSizeBytes { get; set; }
        public bool checkedPool { get; set; }
        public int errorCount { get; set; }
        public int warningCount { get; set; }
        public List<CompilerMessageResult> messages { get; set; } = new List<CompilerMessageResult>();
        public ProjectMetadataInfo metadata { get; set; }
        public string message { get; set; }
        public List<string> hints { get; set; } = new List<string>();
    }

    public class LibraryRepositoryInfo
    {
        public string name { get; set; }
        public string rootFolder { get; set; }
        public bool editable { get; set; }
    }

    public class ManagedLibraryInfo
    {
        public string displayName { get; set; }
        public string title { get; set; }
        public string company { get; set; }
        public string version { get; set; }
        public string defaultNamespace { get; set; }
    }

    public class InstallLibraryResult
    {
        public bool success { get; set; }
        public string filePath { get; set; }
        public string repositoryName { get; set; }
        public string repositoryFolder { get; set; }
        public string displayName { get; set; }
        public string title { get; set; }
        public string company { get; set; }
        public string version { get; set; }
        public string defaultNamespace { get; set; }
        public bool overwrite { get; set; }
        public bool compiledExported { get; set; }
        public LibDocInstallInfo libDoc { get; set; }
        public List<LibraryRepositoryInfo> repositories { get; set; } = new List<LibraryRepositoryInfo>();
        public string message { get; set; }
        public List<string> hints { get; set; } = new List<string>();
    }

    public class UninstallLibraryResult
    {
        public bool success { get; set; }
        public bool uninstalled { get; set; }
        public string repositoryName { get; set; }
        public string repositoryFolder { get; set; }
        public string displayName { get; set; }
        public string title { get; set; }
        public string company { get; set; }
        public string version { get; set; }
        public string defaultNamespace { get; set; }
        public List<ManagedLibraryInfo> matches { get; set; } = new List<ManagedLibraryInfo>();
        public List<LibraryRepositoryInfo> repositories { get; set; } = new List<LibraryRepositoryInfo>();
        public string message { get; set; }
        public List<string> hints { get; set; } = new List<string>();
    }

    public class AddLibraryResult
    {
        public bool success { get; set; }
        public bool added { get; set; }
        public bool alreadyReferenced { get; set; }
        public string scope { get; set; }
        public string applicationName { get; set; }
        public string libraryManagerName { get; set; }
        public LibraryReferenceInfo library { get; set; }
        public string message { get; set; }
        public List<string> hints { get; set; } = new List<string>();
    }

    public class RemoveLibraryResult
    {
        public bool success { get; set; }
        public bool removed { get; set; }
        public string scope { get; set; }
        public string applicationName { get; set; }
        public string libraryManagerName { get; set; }
        public LibraryReferenceInfo removedLibrary { get; set; }
        public string message { get; set; }
        public List<string> hints { get; set; } = new List<string>();
    }

    public static partial class CodesysOperations
    {
        internal static bool IsLibraryProject(IScriptProject proj)
        {
            if (proj == null) return false;
            try { if (proj.library) return true; } catch { }
            try
            {
                string p = proj.path;
                if (!string.IsNullOrWhiteSpace(p) &&
                    (p.EndsWith(".library", StringComparison.OrdinalIgnoreCase) ||
                     p.EndsWith(".compiled-library", StringComparison.OrdinalIgnoreCase)))
                {
                    return true;
                }
            }
            catch { }
            return false;
        }

        public static string NormalizeLibraryPath(string path, string expectedExtension = ".library")
        {
            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("Parameter 'path' is required.");

            string trimmed = path.Trim();
            string ext = string.IsNullOrWhiteSpace(expectedExtension) ? ".library" : expectedExtension.Trim();
            if (!ext.StartsWith(".", StringComparison.Ordinal)) ext = "." + ext;

            if (string.Equals(ext, ".library", StringComparison.OrdinalIgnoreCase) &&
                trimmed.EndsWith(".project", StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException($"Path '{trimmed}' ends with '.project'. Use create_project() for PLC projects or pass a '.library' path for create_library_project().");
            }

            if (!trimmed.EndsWith(ext, StringComparison.OrdinalIgnoreCase))
            {
                trimmed += ext;
            }
            return trimmed;
        }

        public static bool TryParseLibraryVersion(string versionInput, out Version version, out string error)
        {
            version = null;
            error = null;

            if (string.IsNullOrWhiteSpace(versionInput))
            {
                error = "Library version must not be empty. Example: '1.0.0.0' or '1.2.3'.";
                return false;
            }

            string clean = versionInput.Trim();
            if (clean.StartsWith("v", StringComparison.OrdinalIgnoreCase) && clean.Length > 1 && char.IsDigit(clean[1]))
            {
                clean = clean.Substring(1);
            }

            var parts = clean.Split('.');
            if (parts.Length < 2 || parts.Length > 4)
            {
                error = $"Invalid library version '{versionInput}'. Expected 2 to 4 non-negative numeric segments (e.g. '1.0', '1.2.3', or '1.2.3.4').";
                return false;
            }

            int[] nums = new int[4];
            for (int i = 0; i < parts.Length; i++)
            {
                if (!int.TryParse(parts[i], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int seg) || seg < 0)
                {
                    error = $"Invalid library version segment '{parts[i]}' in '{versionInput}'. Each segment must be a non-negative integer.";
                    return false;
                }
                nums[i] = seg;
            }

            version = new Version(nums[0], nums[1], nums[2], nums[3]);
            return true;
        }

        public static bool SelectTargetRepository(
            IList<LibraryRepositoryInfo> repos,
            string requestedName,
            out LibraryRepositoryInfo selected,
            out string error)
        {
            selected = null;
            error = null;

            if (repos == null || repos.Count == 0)
            {
                error = "No CODESYS library repositories were returned by ILibManager.";
                return false;
            }

            if (!string.IsNullOrWhiteSpace(requestedName))
            {
                string req = requestedName.Trim();
                var match = repos.FirstOrDefault(r =>
                    r != null &&
                    (string.Equals(r.name, req, StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(r.rootFolder, req, StringComparison.OrdinalIgnoreCase)));
                if (match == null)
                {
                    string available = string.Join(", ", repos.Where(r => r != null).Select(r => $"{r.name} (editable={r.editable})"));
                    error = $"Library repository '{req}' not found. Available repositories: {available}.";
                    return false;
                }
                // Note: In CODESYS, IManagedLibraryRepository.Editable governs editing/removing
                // the repository entry itself, NOT installing/uninstalling libraries inside the
                // stock 'System' repository (verified via IL inspection of LibManObject.plugin.dll).
                selected = match;
                return true;
            }

            var userEditable = repos.FirstOrDefault(r =>
                r != null && r.editable && string.Equals(r.name, "User", StringComparison.OrdinalIgnoreCase));
            if (userEditable != null)
            {
                selected = userEditable;
                return true;
            }

            var firstEditable = repos.FirstOrDefault(r => r != null && r.editable);
            if (firstEditable != null)
            {
                selected = firstEditable;
                return true;
            }

            var systemRepo = repos.FirstOrDefault(r =>
                r != null && string.Equals(r.name, "System", StringComparison.OrdinalIgnoreCase));
            if (systemRepo != null)
            {
                selected = systemRepo;
                return true;
            }

            var firstAny = repos.FirstOrDefault(r => r != null);
            if (firstAny != null)
            {
                selected = firstAny;
                return true;
            }

            error = "No CODESYS library repository is available.";
            return false;
        }

        public static string FormatLibraryDisplayName(string title, string version = null, string company = null)
        {
            string t = (title ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(t)) return string.Empty;
            if (t.Contains(",") && t.Contains("(")) return t;

            string v = (version ?? string.Empty).Trim();
            string c = (company ?? string.Empty).Trim();
            if (!string.IsNullOrEmpty(v) && !string.IsNullOrEmpty(c))
            {
                return $"{t}, {v} ({c})";
            }
            if (!string.IsNullOrEmpty(c))
            {
                return $"{t}, * ({c})";
            }
            return t;
        }

        private static bool VersionsMatch(string candidateVersion, string filterVersion)
        {
            if (string.IsNullOrWhiteSpace(filterVersion) || string.Equals(filterVersion.Trim(), "*", StringComparison.Ordinal))
                return true;
            if (string.IsNullOrWhiteSpace(candidateVersion))
                return false;

            if (TryParseLibraryVersion(candidateVersion, out var cVer, out _) &&
                TryParseLibraryVersion(filterVersion, out var fVer, out _))
            {
                return cVer.Equals(fVer);
            }

            return string.Equals(candidateVersion.Trim(), filterVersion.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        public static LibraryReferenceInfo FindMatchingLibraryReference(
            IEnumerable<LibraryReferenceInfo> refs,
            string name,
            string version = null,
            string company = null)
        {
            if (refs == null || string.IsNullOrWhiteSpace(name)) return null;
            string needle = name.Trim();
            string compNeedle = string.IsNullOrWhiteSpace(company) ? null : company.Trim();
            string verNeedle = string.IsNullOrWhiteSpace(version) ? null : version.Trim();

            foreach (var r in refs)
            {
                if (r == null) continue;
                bool nameMatch =
                    string.Equals(r.name, needle, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(r.title, needle, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(r.namespaceName, needle, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(r.placeholderName, needle, StringComparison.OrdinalIgnoreCase) ||
                    (!string.IsNullOrEmpty(r.name) && r.name.StartsWith(needle + ",", StringComparison.OrdinalIgnoreCase));
                if (!nameMatch) continue;

                if (compNeedle != null)
                {
                    bool compMatch =
                        string.Equals(r.company, compNeedle, StringComparison.OrdinalIgnoreCase) ||
                        (!string.IsNullOrEmpty(r.name) && r.name.IndexOf($"({compNeedle})", StringComparison.OrdinalIgnoreCase) >= 0);
                    if (!compMatch) continue;
                }

                if (verNeedle != null && !string.Equals(verNeedle, "*", StringComparison.Ordinal))
                {
                    bool verMatch = VersionsMatch(r.version, verNeedle) ||
                        (!string.IsNullOrEmpty(r.name) && r.name.IndexOf($", {verNeedle}", StringComparison.OrdinalIgnoreCase) >= 0);
                    if (!verMatch) continue;
                }

                return r;
            }
            return null;
        }

        public static List<ManagedLibraryInfo> FilterManagedLibraries(
            IEnumerable<ManagedLibraryInfo> libs,
            string name,
            string version = null,
            string company = null)
        {
            var matched = new List<ManagedLibraryInfo>();
            if (libs == null || string.IsNullOrWhiteSpace(name)) return matched;

            string needle = name.Trim();
            string compNeedle = string.IsNullOrWhiteSpace(company) ? null : company.Trim();
            string verNeedle = string.IsNullOrWhiteSpace(version) ? null : version.Trim();

            foreach (var lib in libs)
            {
                if (lib == null) continue;
                bool nameMatch =
                    string.Equals(lib.displayName, needle, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(lib.title, needle, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(lib.defaultNamespace, needle, StringComparison.OrdinalIgnoreCase) ||
                    (!string.IsNullOrEmpty(lib.displayName) && lib.displayName.StartsWith(needle + ",", StringComparison.OrdinalIgnoreCase));
                if (!nameMatch) continue;

                if (compNeedle != null && !string.Equals(lib.company, compNeedle, StringComparison.OrdinalIgnoreCase))
                    continue;

                if (verNeedle != null && !VersionsMatch(lib.version, verNeedle))
                    continue;

                matched.Add(lib);
            }

            return matched
                .OrderByDescending(l =>
                {
                    if (TryParseLibraryVersion(l.version, out var parsed, out _)) return parsed;
                    return new Version(0, 0, 0, 0);
                })
                .ThenBy(l => l.displayName ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private static IScriptProjectInfoObject ResolveProjectInfoObject(IScriptProject proj, bool createIfMissing, out bool hasProjectInfo)
        {
            hasProjectInfo = false;
            if (proj == null) return null;

            var proj5 = GetExtension<IScriptProject5>(CodesysContext.PrimaryProjectExtended) ?? proj as IScriptProject5;
            if (proj5 == null) return null;

            try
            {
                if (!createIfMissing)
                {
                    hasProjectInfo = proj5.has_project_info;
                    if (!hasProjectInfo) return null;
                }
                // Note: IScriptProject5.get_project_info() natively creates the Project Information node
                // if it does not yet exist (verified via IL inspection of ScriptDriverProjects.plugin.dll).
                var infoNode = proj5.get_project_info();
                hasProjectInfo = infoNode != null;
                return GetExtension<IScriptProjectInfoObject>(infoNode) ?? infoNode as IScriptProjectInfoObject;
            }
            catch
            {
                return null;
            }
        }

        public static ProjectMetadataInfo ReadProjectMetadataSafe(IScriptProject proj)
        {
            var meta = new ProjectMetadataInfo { hasProjectInfo = false };
            if (proj == null) return meta;

            try
            {
                var info = ResolveProjectInfoObject(proj, createIfMissing: false, out bool hasInfo);
                if (!hasInfo || info == null) return meta;

                meta.hasProjectInfo = true;
                try { meta.company = info.company; } catch { }
                try { meta.title = info.title; } catch { }
                try { meta.version = info.version?.ToString(); } catch { }
                try { meta.defaultNamespace = info.default_namespace; } catch { }
                try { meta.author = info.author; } catch { }
                try { meta.description = info.description; } catch { }
                try { meta.released = info.released; } catch { }
                try { meta.properties = ReadProjectInfoPropertiesSafe(info.values); } catch { }
            }
            catch { }

            return meta;
        }

        private static readonly HashSet<string> KnownVersionProjectInfoKeys =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "CompiledLibraryCompatibilityVersion",
                "Version"
            };

        public static bool CoerceProjectInfoPropertyValue(
            string key,
            object rawValue,
            out object coercedValue,
            out bool isRemoval,
            out string error)
        {
            coercedValue = null;
            isRemoval = false;
            error = null;

            if (string.IsNullOrWhiteSpace(key))
            {
                error = "Project Information property key must not be empty.";
                return false;
            }

            if (rawValue == null)
            {
                isRemoval = true;
                return true;
            }

            if (rawValue is IDictionary dict)
            {
                object typeObj = null;
                object valObj = null;
                bool hasType = false;
                bool hasValue = false;
                foreach (DictionaryEntry entry in dict)
                {
                    string ek = entry.Key?.ToString();
                    if (string.Equals(ek, "type", StringComparison.OrdinalIgnoreCase))
                    {
                        hasType = true;
                        typeObj = entry.Value;
                    }
                    else if (string.Equals(ek, "value", StringComparison.OrdinalIgnoreCase))
                    {
                        hasValue = true;
                        valObj = entry.Value;
                    }
                }

                if (!hasType || !hasValue)
                {
                    error = $"Typed property descriptor for '{key}' must contain both 'type' and 'value' fields.";
                    return false;
                }

                string typeName = (typeObj?.ToString() ?? string.Empty).Trim().ToLowerInvariant();
                try
                {
                    switch (typeName)
                    {
                        case "string":
                        case "text":
                            coercedValue = Convert.ToString(valObj, System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;
                            return true;
                        case "bool":
                        case "boolean":
                            coercedValue = Convert.ToBoolean(valObj, System.Globalization.CultureInfo.InvariantCulture);
                            return true;
                        case "int":
                        case "integer":
                        case "number":
                            coercedValue = Convert.ToInt32(valObj, System.Globalization.CultureInfo.InvariantCulture);
                            return true;
                        case "version":
                            if (!TryParseLibraryVersion(Convert.ToString(valObj, System.Globalization.CultureInfo.InvariantCulture), out Version parsedDescVer, out string verErr))
                            {
                                error = $"Invalid version for property '{key}': {verErr}";
                                return false;
                            }
                            coercedValue = parsedDescVer;
                            return true;
                        default:
                            error = $"Unsupported property type '{typeName}' for '{key}'. Supported: string, bool, int, version.";
                            return false;
                    }
                }
                catch (Exception ex)
                {
                    error = $"Failed to coerce property '{key}' as '{typeName}': {ex.Message}";
                    return false;
                }
            }

            if (rawValue is bool || rawValue is Version)
            {
                coercedValue = rawValue;
                return true;
            }

            if (rawValue is byte || rawValue is sbyte || rawValue is short || rawValue is ushort || rawValue is int)
            {
                coercedValue = Convert.ToInt32(rawValue, System.Globalization.CultureInfo.InvariantCulture);
                return true;
            }

            if (rawValue is long lv)
            {
                coercedValue = (lv >= int.MinValue && lv <= int.MaxValue) ? (object)(int)lv : lv;
                return true;
            }

            if (rawValue is double || rawValue is float || rawValue is decimal)
            {
                double dv = Convert.ToDouble(rawValue, System.Globalization.CultureInfo.InvariantCulture);
                if (Math.Floor(dv) == dv && dv >= int.MinValue && dv <= int.MaxValue)
                {
                    coercedValue = (int)dv;
                }
                else
                {
                    coercedValue = dv;
                }
                return true;
            }

            if (rawValue is string s)
            {
                if (KnownVersionProjectInfoKeys.Contains(key.Trim()) &&
                    TryParseLibraryVersion(s, out Version parsedVer, out _))
                {
                    coercedValue = parsedVer;
                    return true;
                }
                coercedValue = s;
                return true;
            }

            error = $"Unsupported property value type '{rawValue.GetType().Name}' for '{key}'. Use string, bool, number, null, or {{type, value}}.";
            return false;
        }

        public static bool ConvertProjectInfoValueForJson(object value, out object jsonValue)
        {
            if (value == null)
            {
                jsonValue = null;
                return true;
            }

            if (value is string || value is bool || value is int || value is long ||
                value is double || value is float || value is decimal)
            {
                jsonValue = value;
                return true;
            }

            if (value is Version v)
            {
                jsonValue = v.ToString();
                return true;
            }

            if (value is Guid g)
            {
                jsonValue = g.ToString();
                return true;
            }

            if (value.GetType().Name.IndexOf("Version", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                jsonValue = value.ToString();
                return true;
            }

            jsonValue = null;
            return false;
        }

        public static Dictionary<string, object> ReadProjectInfoPropertiesSafe(IDictionary<string, object> values)
        {
            var result = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            if (values == null) return result;

            try
            {
                var keys = new List<string>();
                foreach (var k in values.Keys)
                {
                    if (!string.IsNullOrEmpty(k)) keys.Add(k);
                }
                keys.Sort(StringComparer.OrdinalIgnoreCase);

                foreach (var key in keys)
                {
                    try
                    {
                        if (values.TryGetValue(key, out object val) &&
                            ConvertProjectInfoValueForJson(val, out object jsonVal))
                        {
                            result[key] = jsonVal;
                        }
                    }
                    catch { }
                }
            }
            catch { }

            return result;
        }

        public static List<string> ApplyProjectInfoProperties(
            IDictionary<string, object> targetValues,
            IDictionary<string, object> requestedProperties)
        {
            var changes = new List<string>();
            if (requestedProperties == null || requestedProperties.Count == 0) return changes;

            var coercedList = new List<Tuple<string, object, bool>>();
            foreach (var kv in requestedProperties)
            {
                if (!CoerceProjectInfoPropertyValue(kv.Key, kv.Value, out object coerced, out bool isRemoval, out string err))
                {
                    throw new ArgumentException(err);
                }
                coercedList.Add(Tuple.Create(kv.Key.Trim(), coerced, isRemoval));
            }

            if (targetValues == null)
            {
                throw new InvalidOperationException("Project Information object does not expose a writable 'values' dictionary.");
            }

            foreach (var item in coercedList)
            {
                string key = item.Item1;
                object coerced = item.Item2;
                bool isRemoval = item.Item3;

                if (isRemoval)
                {
                    if (targetValues.ContainsKey(key))
                    {
                        targetValues.Remove(key);
                        changes.Add($"property '{key}' removed");
                    }
                    continue;
                }

                bool existed = targetValues.TryGetValue(key, out object prevRaw);
                string prevStr = null;
                if (existed && ConvertProjectInfoValueForJson(prevRaw, out object prevJson))
                {
                    prevStr = prevJson?.ToString();
                }

                try
                {
                    targetValues[key] = coerced;
                }
                catch when (coerced is Version v)
                {
                    targetValues[key] = v.ToString(4);
                }

                string afterStr = null;
                try
                {
                    if (targetValues.TryGetValue(key, out object afterRaw) &&
                        ConvertProjectInfoValueForJson(afterRaw, out object afterJson))
                    {
                        afterStr = afterJson?.ToString();
                    }
                    else
                    {
                        afterStr = coerced?.ToString();
                    }
                }
                catch
                {
                    afterStr = coerced?.ToString();
                }

                if (!existed)
                {
                    changes.Add($"property '{key}' = '{afterStr}'");
                }
                else if (!string.Equals(prevStr, afterStr, StringComparison.Ordinal))
                {
                    changes.Add($"property '{key}': '{prevStr}' -> '{afterStr}'");
                }
            }

            return changes;
        }

        private static List<string> ApplyProjectMetadata(
            IScriptProjectInfoObject info,
            string company,
            string title,
            string version,
            string defaultNamespace,
            string author,
            string description,
            bool? released,
            IDictionary<string, object> properties = null)
        {
            var changes = new List<string>();
            if (info == null) return changes;

            if (company != null)
            {
                string prev = null;
                try { prev = info.company; } catch { }
                info.company = company;
                if (!string.Equals(prev, company, StringComparison.Ordinal))
                    changes.Add($"company: '{prev}' -> '{company}'");
            }

            if (title != null)
            {
                string prev = null;
                try { prev = info.title; } catch { }
                info.title = title;
                if (!string.Equals(prev, title, StringComparison.Ordinal))
                    changes.Add($"title: '{prev}' -> '{title}'");
            }

            if (version != null)
            {
                if (!TryParseLibraryVersion(version, out var parsedVer, out string verErr))
                    throw new ArgumentException(verErr);

                string prev = null;
                try { prev = info.version?.ToString(); } catch { }
                try
                {
                    info.version = parsedVer;
                }
                catch
                {
                    info.version = parsedVer.ToString(4);
                }
                string after = null;
                try { after = info.version?.ToString(); } catch { }
                if (!string.Equals(prev, after, StringComparison.Ordinal))
                    changes.Add($"version: '{prev}' -> '{after}'");
            }

            if (defaultNamespace != null)
            {
                string trimmedNs = defaultNamespace.Trim();
                if (trimmedNs.Length > 0 && !IsValidIecIdentifier(trimmedNs))
                    throw new ArgumentException($"Invalid default_namespace '{defaultNamespace}'. Must be a valid IEC 61131-3 identifier.");

                string prev = null;
                try { prev = info.default_namespace; } catch { }
                info.default_namespace = trimmedNs;
                if (!string.Equals(prev, trimmedNs, StringComparison.Ordinal))
                    changes.Add($"default_namespace: '{prev}' -> '{trimmedNs}'");
            }

            if (author != null)
            {
                string prev = null;
                try { prev = info.author; } catch { }
                info.author = author;
                if (!string.Equals(prev, author, StringComparison.Ordinal))
                    changes.Add($"author: '{prev}' -> '{author}'");
            }

            if (description != null)
            {
                string prev = null;
                try { prev = info.description; } catch { }
                info.description = description;
                if (!string.Equals(prev, description, StringComparison.Ordinal))
                    changes.Add($"description updated");
            }

            if (released.HasValue)
            {
                bool prev = false;
                try { prev = info.released; } catch { }
                info.released = released.Value;
                if (prev != released.Value)
                    changes.Add($"released: {prev} -> {released.Value}");
            }

            if (properties != null && properties.Count > 0)
            {
                changes.AddRange(ApplyProjectInfoProperties(info.values, properties));
            }

            return changes;
        }

        private static string FindStandardLibraryTemplatePath(string ideExePath)
        {
            if (string.IsNullOrWhiteSpace(ideExePath)) return null;
            string exeDir = Path.GetDirectoryName(ideExePath);
            if (string.IsNullOrWhiteSpace(exeDir)) return null;

            string cand1 = Path.GetFullPath(Path.Combine(exeDir, "..", "Templates", "Library_Template", "CODESYS_Template.library"));
            if (File.Exists(cand1)) return cand1;

            string cand2 = Path.Combine(exeDir, "Templates", "Library_Template", "CODESYS_Template.library");
            if (File.Exists(cand2)) return cand2;

            return null;
        }

        public static CreateLibraryProjectResult CreateLibraryProject(
            string projectPath,
            string company = null,
            string title = null,
            string version = null,
            string defaultNamespace = null,
            string author = null,
            string description = null,
            bool? released = null,
            string template = "empty",
            bool closeExisting = true,
            IDictionary<string, object> properties = null)
        {
            string targetPath = NormalizeLibraryPath(projectPath, ".library");
            string normTemplate = string.IsNullOrWhiteSpace(template) ? "empty" : template.Trim().ToLowerInvariant();
            if (normTemplate != "empty" && normTemplate != "standard")
                throw new ArgumentException($"Invalid template '{template}'. Supported values: 'empty', 'standard'.");

            if (version != null && !TryParseLibraryVersion(version, out _, out string verErr))
                throw new ArgumentException(verErr);

            if (defaultNamespace != null && defaultNamespace.Trim().Length > 0 && !IsValidIecIdentifier(defaultNamespace))
                throw new ArgumentException($"Invalid default_namespace '{defaultNamespace}'. Must be a valid IEC 61131-3 identifier.");

            if (properties != null)
            {
                foreach (var kv in properties)
                {
                    if (!CoerceProjectInfoPropertyValue(kv.Key, kv.Value, out _, out _, out string propErr))
                        throw new ArgumentException(propErr);
                }
            }

            if (closeExisting)
            {
                CloseProject();
            }

            return CodesysContext.RunOnPrimaryThread(() =>
            {
                if (CodesysContext.Projects == null)
                    throw new InvalidOperationException("CodesysContext.Projects is not initialized.");

                if (CodesysContext.PrimaryProject != null)
                    throw new InvalidOperationException("A primary project is already open. Pass close_existing=true or close it first.");

                string dir = Path.GetDirectoryName(targetPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                var env = CodesysIdeUiHelper.GetIdeEnvironmentInfo();
                using (new DeviceLogonWatchdog(DeviceLogonWatchdog.GetCurrentThreadId(), null, null, confirmGenericPrompts: true))
                {
                    if (normTemplate == "standard")
                    {
                        string tplPath = FindStandardLibraryTemplatePath(env.ideExePath);
                        if (string.IsNullOrEmpty(tplPath))
                            throw new FileNotFoundException("Standard library template 'Templates\\Library_Template\\CODESYS_Template.library' was not found.");
                        File.Copy(tplPath, targetPath, true);
                        CodesysContext.Projects.open(targetPath);
                    }
                    else
                    {
                        CodesysContext.Projects.create(targetPath, true);
                    }

                    var proj = CodesysContext.PrimaryProject;
                    if (proj == null)
                        throw new InvalidOperationException($"Failed to open newly created library project '{targetPath}'.");

                    var infoObj = ResolveProjectInfoObject(proj, createIfMissing: true, out bool hasInfo);
                    if (hasInfo && infoObj != null)
                    {
                        string effectiveTitle = title ?? Path.GetFileNameWithoutExtension(targetPath);
                        ApplyProjectMetadata(infoObj, company, effectiveTitle, version, defaultNamespace, author, description, released, properties);
                    }

                    // Ensure project-level Library Manager exists even when created via Projects.create()
                    try
                    {
                        TryGetLibManFromContainer(CodesysContext.PrimaryProjectExtended, out _, createIfMissing: true);
                    }
                    catch { }

                    proj.save();
                }

                _snapshots.Clear();
                _projectBaselines.Clear();
                CodesysOnlineHelper.ClearDutMembersCache();
                _autoBoundProjectPath = null;

                var projInfo = GetProjectInfo();
                try
                {
                    EnsureDefaultMirrorForOpenProjectInternal();
                }
                catch (Exception ex)
                {
                    CodesysContext.LogToIde($"[CodesysMcp] Auto-mirror on create_library_project failed: {ex.Message}");
                }
                try
                {
                    InstanceRegistry.UpdateProject(System.Diagnostics.Process.GetCurrentProcess().Id, projInfo?.name, projInfo?.path);
                }
                catch { }
                CodesysIdeUiHelper.EnsureIndicatorVisible();

                return new CreateLibraryProjectResult
                {
                    success = true,
                    path = projInfo?.path ?? targetPath,
                    name = projInfo?.name ?? Path.GetFileName(targetPath),
                    isLibrary = projInfo != null && projInfo.isLibrary,
                    template = normTemplate,
                    projectInfo = projInfo?.projectMetadata,
                    message = $"Created library project '{targetPath}' (template={normTemplate}, isLibrary={projInfo?.isLibrary})."
                };
            }, 120000);
        }

        public static SetProjectInfoResult SetProjectInfo(
            string company = null,
            string title = null,
            string version = null,
            string defaultNamespace = null,
            string author = null,
            string description = null,
            bool? released = null,
            IDictionary<string, object> properties = null)
        {
            bool hasAny = company != null || title != null || version != null ||
                          defaultNamespace != null || author != null || description != null ||
                          released.HasValue || (properties != null && properties.Count > 0);
            if (!hasAny)
                throw new ArgumentException("Provide at least one field to update: company, title, version, default_namespace, author, description, released, or properties.");

            if (version != null && !TryParseLibraryVersion(version, out _, out string verErr))
                throw new ArgumentException(verErr);

            if (defaultNamespace != null && defaultNamespace.Trim().Length > 0 && !IsValidIecIdentifier(defaultNamespace))
                throw new ArgumentException($"Invalid default_namespace '{defaultNamespace}'. Must be a valid IEC 61131-3 identifier.");

            if (properties != null)
            {
                foreach (var kv in properties)
                {
                    if (!CoerceProjectInfoPropertyValue(kv.Key, kv.Value, out _, out _, out string propErr))
                        throw new ArgumentException(propErr);
                }
            }

            return CodesysContext.RunOnPrimaryThread(() =>
            {
                var proj = CodesysContext.PrimaryProject;
                if (proj == null)
                {
                    return new SetProjectInfoResult
                    {
                        success = false,
                        message = "No active CODESYS project or library is currently open.",
                        hints = McpFeedbackHelper.TrimHints(new List<string>
                        {
                            "Open a project/library with open_project() or create one with create_library_project()."
                        }).ToList()
                    };
                }

                var infoObj = ResolveProjectInfoObject(proj, createIfMissing: true, out bool hasInfo);
                if (!hasInfo || infoObj == null)
                {
                    return new SetProjectInfoResult
                    {
                        success = false,
                        message = "The active project does not expose a Project Information object (IScriptProject5.get_project_info).",
                        hints = McpFeedbackHelper.TrimHints(new List<string>
                        {
                            "Ensure the project contains a 'Project Information' node (created automatically for standard projects and libraries)."
                        }).ToList()
                    };
                }

                var changes = ApplyProjectMetadata(infoObj, company, title, version, defaultNamespace, author, description, released, properties);
                var updatedMeta = ReadProjectMetadataSafe(proj);
                return new SetProjectInfoResult
                {
                    success = true,
                    updated = changes.Count > 0,
                    changes = changes,
                    metadata = updatedMeta,
                    message = changes.Count > 0
                        ? $"Updated Project Information: {string.Join("; ", changes)}."
                        : "Project Information unchanged (already matched requested values)."
                };
            });
        }

        public static CompileResult CheckAllPoolObjects(string minSeverity = "Warning")
        {
            return CodesysContext.RunOnPrimaryThread(() =>
            {
                var proj = CodesysContext.PrimaryProject;
                if (proj == null) throw new InvalidOperationException("No active project or library open.");

                var proj5 = GetExtension<IScriptProject5>(CodesysContext.PrimaryProjectExtended) ?? proj as IScriptProject5;
                if (proj5 == null)
                    throw new InvalidOperationException("Active project does not implement IScriptProject5.check_all_pool_objects().");

                using (new DeviceLogonWatchdog(DeviceLogonWatchdog.GetCurrentThreadId(), null, null, confirmGenericPrompts: true))
                {
                    proj5.check_all_pool_objects();
                }

                return CollectCompilerMessages("Build", minSeverity);
            }, 120000);
        }

        public static SaveCompiledLibraryResult SaveCompiledLibrary(
            string outputPath = null,
            bool checkBeforeExport = true,
            bool saveSourceLibrary = true)
        {
            return CodesysContext.RunOnPrimaryThread(() =>
            {
                var proj = CodesysContext.PrimaryProject;
                if (proj == null)
                {
                    return new SaveCompiledLibraryResult
                    {
                        success = false,
                        message = "No active CODESYS library project is currently open.",
                        hints = McpFeedbackHelper.TrimHints(new List<string>
                        {
                            "Open or create a .library project first."
                        }).ToList()
                    };
                }

                var proj5 = GetExtension<IScriptProject5>(CodesysContext.PrimaryProjectExtended) ?? proj as IScriptProject5;
                if (proj5 == null)
                {
                    return new SaveCompiledLibraryResult
                    {
                        success = false,
                        message = "Active project does not implement IScriptProject5.save_as_compiled_library()."
                    };
                }

                string resolvedOutput;
                if (!string.IsNullOrWhiteSpace(outputPath))
                {
                    resolvedOutput = NormalizeLibraryPath(outputPath, ".compiled-library");
                }
                else
                {
                    string projPath = proj.path;
                    if (string.IsNullOrWhiteSpace(projPath))
                    {
                        return new SaveCompiledLibraryResult
                        {
                            success = false,
                            message = "Project has no file path yet. Pass an explicit 'output_path' ending in '.compiled-library'."
                        };
                    }
                    resolvedOutput = Path.ChangeExtension(projPath, ".compiled-library");
                }

                var meta = ReadProjectMetadataSafe(proj);
                var missingFields = new List<string>();
                if (string.IsNullOrWhiteSpace(meta.company)) missingFields.Add("company");
                if (string.IsNullOrWhiteSpace(meta.title)) missingFields.Add("title");
                if (string.IsNullOrWhiteSpace(meta.version)) missingFields.Add("version");
                if (missingFields.Count > 0)
                {
                    return new SaveCompiledLibraryResult
                    {
                        success = false,
                        outputPath = resolvedOutput,
                        metadata = meta,
                        message = $"Cannot export compiled library: missing required Project Information field(s): {string.Join(", ", missingFields)}.",
                        hints = McpFeedbackHelper.TrimHints(new List<string>
                        {
                            "Call set_project_info(company=\"...\", title=\"...\", version=\"1.0.0.0\", default_namespace=\"...\") first."
                        }).ToList()
                    };
                }

                CompileResult checkRes = null;
                if (checkBeforeExport)
                {
                    checkRes = CheckAllPoolObjects("Warning");
                    if (checkRes.errorCount > 0)
                    {
                        return new SaveCompiledLibraryResult
                        {
                            success = false,
                            outputPath = resolvedOutput,
                            checkedPool = true,
                            errorCount = checkRes.errorCount,
                            warningCount = checkRes.warningCount,
                            messages = checkRes.messages,
                            metadata = meta,
                            message = $"Aborted compiled library export: check_all_pool_objects reported {checkRes.errorCount} error(s) and {checkRes.warningCount} warning(s)."
                        };
                    }
                }

                string dir = Path.GetDirectoryName(resolvedOutput);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                using (new DeviceLogonWatchdog(DeviceLogonWatchdog.GetCurrentThreadId(), null, null, confirmGenericPrompts: true))
                {
                    if (saveSourceLibrary)
                    {
                        proj.save();
                    }
                    proj5.save_as_compiled_library(resolvedOutput);
                }

                long size = File.Exists(resolvedOutput) ? new FileInfo(resolvedOutput).Length : 0;
                return new SaveCompiledLibraryResult
                {
                    success = size > 0,
                    outputPath = resolvedOutput,
                    fileSizeBytes = size,
                    checkedPool = checkBeforeExport,
                    errorCount = checkRes?.errorCount ?? 0,
                    warningCount = checkRes?.warningCount ?? 0,
                    messages = checkRes?.messages ?? new List<CompilerMessageResult>(),
                    metadata = meta,
                    message = size > 0
                        ? $"Exported compiled library '{resolvedOutput}' ({size} bytes)."
                        : $"save_as_compiled_library completed, but output file '{resolvedOutput}' was not found or is empty."
                };
            }, 120000);
        }

        private static List<Tuple<ILibRepository, LibraryRepositoryInfo>> ReadRepositories(ILibManager libMgr)
        {
            var list = new List<Tuple<ILibRepository, LibraryRepositoryInfo>>();
            if (libMgr == null) return list;

            IList<object> repos = null;
            try { repos = libMgr.repositories; } catch { }
            if (repos == null) return list;

            foreach (var obj in repos)
            {
                var r = obj as ILibRepository;
                if (r == null) continue;
                list.Add(Tuple.Create(r, new LibraryRepositoryInfo
                {
                    name = r.name,
                    rootFolder = r.root_folder,
                    editable = r.editable
                }));
            }
            return list;
        }

        private static ManagedLibraryInfo ToManagedLibraryInfo(IManagedLib lib)
        {
            if (lib == null) return null;
            return new ManagedLibraryInfo
            {
                displayName = lib.displayname,
                title = lib.title,
                company = lib.company,
                version = lib.version?.ToString(),
                defaultNamespace = lib.default_namespace
            };
        }

        public static InstallLibraryResult InstallLibrary(
            string filePath = null,
            string repository = null,
            bool overwrite = true,
            bool compiled = true,
            bool checkBeforeExport = true,
            string libdocPath = null)
        {
            string explicitPath = string.IsNullOrWhiteSpace(filePath) ? null : filePath.Trim();
            if (explicitPath != null)
            {
                bool validExt = explicitPath.EndsWith(".library", StringComparison.OrdinalIgnoreCase) ||
                                explicitPath.EndsWith(".compiled-library", StringComparison.OrdinalIgnoreCase);
                if (!validExt)
                    throw new ArgumentException($"Invalid library file extension for '{explicitPath}'. Expected '.library' or '.compiled-library'.");
                if (!File.Exists(explicitPath))
                    throw new FileNotFoundException($"Library file not found: '{explicitPath}'.");
            }

            string explicitLibDoc = string.IsNullOrWhiteSpace(libdocPath) ? null : libdocPath.Trim();
            if (explicitLibDoc != null)
            {
                ValidateLibDocSource(explicitLibDoc);
            }

            return CodesysContext.RunOnPrimaryThread(() =>
            {
                string targetFile = explicitPath;
                bool compiledExported = false;

                if (targetFile == null)
                {
                    var proj = CodesysContext.PrimaryProject;
                    if (proj == null)
                    {
                        return new InstallLibraryResult
                        {
                            success = false,
                            overwrite = overwrite,
                            message = "No 'file_path' provided and no active library project is open.",
                            hints = McpFeedbackHelper.TrimHints(new List<string>
                            {
                                "Open a .library project first or pass file_path=\"...\" to install an existing library file."
                            }).ToList()
                        };
                    }

                    bool isLib = IsLibraryProject(proj);
                    if (!isLib)
                    {
                        return new InstallLibraryResult
                        {
                            success = false,
                            overwrite = overwrite,
                            message = "The active project is not a .library project. Pass an explicit file_path or open a .library project."
                        };
                    }

                    if (compiled)
                    {
                        var exportRes = SaveCompiledLibrary(null, checkBeforeExport, saveSourceLibrary: true);
                        if (!exportRes.success)
                        {
                            return new InstallLibraryResult
                            {
                                success = false,
                                overwrite = overwrite,
                                message = exportRes.message,
                                hints = exportRes.hints
                            };
                        }
                        targetFile = exportRes.outputPath;
                        compiledExported = true;
                    }
                    else
                    {
                        proj.save();
                        targetFile = proj.path;
                    }
                }

                var libMgr = CodesysContext.ResolveLibraryManager();
                if (libMgr == null)
                {
                    return new InstallLibraryResult
                    {
                        success = false,
                        filePath = targetFile,
                        overwrite = overwrite,
                        compiledExported = compiledExported,
                        message = "ILibManager is unavailable in the current CODESYS session.",
                        hints = McpFeedbackHelper.TrimHints(new List<string>
                        {
                            "Ensure ScriptDriverLibManObject.plugin.dll is loaded or restart CODESYS via run_codesys_mcp.py."
                        }).ToList()
                    };
                }

                var repoPairs = ReadRepositories(libMgr);
                var repoInfos = repoPairs.Select(p => p.Item2).ToList();
                if (!SelectTargetRepository(repoInfos, repository, out var selectedInfo, out string repoErr))
                {
                    return new InstallLibraryResult
                    {
                        success = false,
                        filePath = targetFile,
                        overwrite = overwrite,
                        compiledExported = compiledExported,
                        repositories = repoInfos,
                        message = repoErr
                    };
                }

                var selectedPair = repoPairs.First(p =>
                    string.Equals(p.Item2.name, selectedInfo.name, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(p.Item2.rootFolder, selectedInfo.rootFolder, StringComparison.OrdinalIgnoreCase));

                IManagedLib installed;
                using (new DeviceLogonWatchdog(DeviceLogonWatchdog.GetCurrentThreadId(), null, null, confirmGenericPrompts: true))
                {
                    installed = libMgr.install_library(targetFile, selectedPair.Item1, overwrite);
                }

                var info = ToManagedLibraryInfo(installed);
                bool overallSuccess = installed != null;
                LibDocInstallInfo libDocInfo = null;
                var hints = new List<string>();
                string message = installed != null
                    ? $"Installed '{info?.displayName ?? targetFile}' into repository '{selectedInfo.name}'."
                    : $"install_library returned null for '{targetFile}'.";

                if (installed != null && explicitLibDoc != null)
                {
                    try
                    {
                        libDocInfo = InstallLibDocArtifact(
                            explicitLibDoc,
                            info?.company,
                            info?.title,
                            info?.version,
                            overwrite);

                        if (libDocInfo.installed)
                        {
                            message += $" {libDocInfo.message}";
                        }
                        else if (libDocInfo.skipped)
                        {
                            message += $" {libDocInfo.message}";
                        }
                        else
                        {
                            overallSuccess = false;
                            message += $" LibDoc installation failed: {libDocInfo.message}";
                        }
                    }
                    catch (UnauthorizedAccessException uaEx)
                    {
                        overallSuccess = false;
                        libDocInfo = new LibDocInstallInfo
                        {
                            installed = false,
                            skipped = false,
                            sourcePath = explicitLibDoc,
                            message = $"Access denied while installing LibDoc: {uaEx.Message}"
                        };
                        message += $" Library installed, but LibDoc installation failed: {uaEx.Message}";
                        hints.Add("Ensure the current user has write permission to C:\\ProgramData\\CODESYS\\LibDoc.");
                    }
                    catch (Exception ldEx)
                    {
                        overallSuccess = false;
                        libDocInfo = new LibDocInstallInfo
                        {
                            installed = false,
                            skipped = false,
                            sourcePath = explicitLibDoc,
                            message = ldEx.Message
                        };
                        message += $" Library installed, but LibDoc installation failed: {ldEx.Message}";
                    }
                }

                return new InstallLibraryResult
                {
                    success = overallSuccess,
                    filePath = targetFile,
                    repositoryName = selectedInfo.name,
                    repositoryFolder = selectedInfo.rootFolder,
                    displayName = info?.displayName,
                    title = info?.title,
                    company = info?.company,
                    version = info?.version,
                    defaultNamespace = info?.defaultNamespace,
                    overwrite = overwrite,
                    compiledExported = compiledExported,
                    libDoc = libDocInfo,
                    repositories = repoInfos,
                    message = message,
                    hints = McpFeedbackHelper.TrimHints(hints).ToList()
                };
            }, 120000);
        }

        public static UninstallLibraryResult UninstallLibrary(
            string name,
            string version = null,
            string company = null,
            string repository = null)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("Parameter 'name' is required.");

            if (!string.IsNullOrWhiteSpace(version) && !string.Equals(version.Trim(), "*", StringComparison.Ordinal))
            {
                if (!TryParseLibraryVersion(version, out _, out string verErr))
                    throw new ArgumentException(verErr);
            }

            return CodesysContext.RunOnPrimaryThread(() =>
            {
                var libMgr = CodesysContext.ResolveLibraryManager();
                if (libMgr == null)
                {
                    return new UninstallLibraryResult
                    {
                        success = false,
                        uninstalled = false,
                        message = "ILibManager is unavailable in the current CODESYS session."
                    };
                }

                var repoPairs = ReadRepositories(libMgr);
                var repoInfos = repoPairs.Select(p => p.Item2).ToList();

                List<Tuple<ILibRepository, LibraryRepositoryInfo>> candidateRepos;
                if (!string.IsNullOrWhiteSpace(repository))
                {
                    if (!SelectTargetRepository(repoInfos, repository, out var selectedInfo, out string repoErr))
                    {
                        return new UninstallLibraryResult
                        {
                            success = false,
                            uninstalled = false,
                            repositories = repoInfos,
                            message = repoErr
                        };
                    }
                    candidateRepos = repoPairs
                        .Where(p => string.Equals(p.Item2.name, selectedInfo.name, StringComparison.OrdinalIgnoreCase) &&
                                    string.Equals(p.Item2.rootFolder, selectedInfo.rootFolder, StringComparison.OrdinalIgnoreCase))
                        .ToList();
                }
                else
                {
                    candidateRepos = repoPairs
                        .OrderByDescending(p => p.Item2.editable && string.Equals(p.Item2.name, "User", StringComparison.OrdinalIgnoreCase))
                        .ThenByDescending(p => p.Item2.editable)
                        .ThenByDescending(p => string.Equals(p.Item2.name, "System", StringComparison.OrdinalIgnoreCase))
                        .ToList();
                }

                var candidates = new List<Tuple<ILibRepository, LibraryRepositoryInfo, IManagedLib, ManagedLibraryInfo>>();
                foreach (var rp in candidateRepos)
                {
                    IList<object> libs = null;
                    try { libs = libMgr.get_all_libraries(rp.Item1); } catch { }
                    if (libs == null) continue;

                    var infoMap = new List<Tuple<IManagedLib, ManagedLibraryInfo>>();
                    foreach (var obj in libs)
                    {
                        var l = obj as IManagedLib;
                        if (l == null) continue;
                        var mi = ToManagedLibraryInfo(l);
                        if (mi != null) infoMap.Add(Tuple.Create(l, mi));
                    }

                    var matchedInfos = FilterManagedLibraries(infoMap.Select(x => x.Item2), name, version, company);
                    foreach (var mi in matchedInfos)
                    {
                        var pair = infoMap.FirstOrDefault(x => ReferenceEquals(x.Item2, mi));
                        if (pair != null)
                        {
                            candidates.Add(Tuple.Create(rp.Item1, rp.Item2, pair.Item1, mi));
                        }
                    }
                }

                if (candidates.Count == 0)
                {
                    return new UninstallLibraryResult
                    {
                        success = false,
                        uninstalled = false,
                        repositories = repoInfos,
                        message = $"Library '{name}' (version={version ?? "*"}, company={company ?? "*"}) not found in library repository(ies)."
                    };
                }

                if (candidates.Count > 1)
                {
                    return new UninstallLibraryResult
                    {
                        success = false,
                        uninstalled = false,
                        matches = candidates.Select(c => c.Item4).ToList(),
                        repositories = repoInfos,
                        message = $"Multiple matching libraries ({candidates.Count}) found for '{name}'. Specify 'version' and/or 'company' (and optionally 'repository') to uninstall unambiguously."
                    };
                }

                var target = candidates[0];
                using (new DeviceLogonWatchdog(DeviceLogonWatchdog.GetCurrentThreadId(), null, null, confirmGenericPrompts: true))
                {
                    libMgr.uninstall_library(target.Item1, target.Item3);
                }

                return new UninstallLibraryResult
                {
                    success = true,
                    uninstalled = true,
                    repositoryName = target.Item2.name,
                    repositoryFolder = target.Item2.rootFolder,
                    displayName = target.Item4.displayName,
                    title = target.Item4.title,
                    company = target.Item4.company,
                    version = target.Item4.version,
                    defaultNamespace = target.Item4.defaultNamespace,
                    repositories = repoInfos,
                    message = $"Uninstalled '{target.Item4.displayName}' from repository '{target.Item2.name}'."
                };
            }, 60000);
        }

        private static IManagedLib ResolveManagedLibraryForAdd(ILibManager libMgr, string name, string version, string company)
        {
            if (libMgr == null || string.IsNullOrWhiteSpace(name)) return null;
            try
            {
                var rawList = new List<IManagedLib>();
                try
                {
                    var found = libMgr.find_library(name);
                    if (found != null)
                    {
                        foreach (var obj in found)
                        {
                            if (obj is IManagedLib ml) rawList.Add(ml);
                        }
                    }
                }
                catch { }

                if (rawList.Count == 0)
                {
                    try
                    {
                        var all = libMgr.get_all_libraries(true);
                        if (all != null)
                        {
                            foreach (var obj in all)
                            {
                                if (obj is IManagedLib ml) rawList.Add(ml);
                            }
                        }
                    }
                    catch { }
                }

                var infoMap = new List<Tuple<IManagedLib, ManagedLibraryInfo>>();
                foreach (var l in rawList)
                {
                    var mi = ToManagedLibraryInfo(l);
                    if (mi != null) infoMap.Add(Tuple.Create(l, mi));
                }

                var best = FilterManagedLibraries(infoMap.Select(x => x.Item2), name, version, company).FirstOrDefault();
                if (best != null)
                {
                    return infoMap.FirstOrDefault(x => ReferenceEquals(x.Item2, best))?.Item1;
                }
            }
            catch { }
            return null;
        }

        private static bool IsLoggedInToPlc()
        {
            try
            {
                var online = CodesysOnlineHelper.GetOnlineStatus();
                return online != null && online.isLoggedIn;
            }
            catch
            {
                return false;
            }
        }

        public static AddLibraryResult AddLibrary(
            string name,
            string version = null,
            string company = null,
            bool asPlaceholder = false,
            string defaultResolution = null,
            string scope = "auto",
            string appName = null)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("Parameter 'name' is required.");

            string cleanName = name.Trim();
            if (!string.IsNullOrWhiteSpace(version) && !string.Equals(version.Trim(), "*", StringComparison.Ordinal))
            {
                if (!TryParseLibraryVersion(version, out _, out string verErr))
                    throw new ArgumentException(verErr);
            }

            return CodesysContext.RunOnPrimaryThread(() =>
            {
                var proj = CodesysContext.PrimaryProject;
                if (proj == null)
                {
                    return new AddLibraryResult
                    {
                        success = false,
                        scope = string.IsNullOrWhiteSpace(scope) ? "auto" : scope.Trim().ToLowerInvariant(),
                        message = "No active CODESYS project or library is currently open.",
                        hints = McpFeedbackHelper.TrimHints(new List<string>
                        {
                            "Open a project first with open_project(path=\"...\")."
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
                        out string err,
                        createIfMissing: true))
                {
                    return new AddLibraryResult
                    {
                        success = false,
                        scope = resolvedScope ?? scope,
                        applicationName = resolvedAppName,
                        message = err
                    };
                }

                if (string.Equals(resolvedScope, "application", StringComparison.OrdinalIgnoreCase) && IsLoggedInToPlc())
                {
                    return new AddLibraryResult
                    {
                        success = false,
                        scope = resolvedScope,
                        applicationName = resolvedAppName,
                        message = "Cannot modify Application Library Manager while logged into the PLC.",
                        hints = McpFeedbackHelper.TrimHints(new List<string>
                        {
                            "Call plc_logout() first, then retry add_library(...)."
                        }).ToList()
                    };
                }

                string libManName = CodesysOnlineHelper.TryExtractScriptObjectName(libManNode) ?? "Library Manager";
                var existingRefs = ReadLibraryReferencesFromLibMan(libManExt, false);
                var existing = FindMatchingLibraryReference(existingRefs, cleanName, version, company);
                if (existing != null)
                {
                    return new AddLibraryResult
                    {
                        success = true,
                        added = false,
                        alreadyReferenced = true,
                        scope = resolvedScope,
                        applicationName = resolvedAppName,
                        libraryManagerName = libManName,
                        library = existing,
                        message = $"Library '{existing.name ?? cleanName}' is already referenced in '{libManName}' (no-op)."
                    };
                }

                var libMgr = CodesysContext.ResolveLibraryManager();
                var scriptLibMan = libManExt as IScriptLibManObject;
                var scriptLibMan2 = libManExt as IScriptLibManObject2;

                if (asPlaceholder)
                {
                    string resSpec = string.IsNullOrWhiteSpace(defaultResolution)
                        ? FormatLibraryDisplayName(cleanName, version, company)
                        : defaultResolution.Trim();
                    var managed = ResolveManagedLibraryForAdd(libMgr, resSpec, version, company)
                               ?? ResolveManagedLibraryForAdd(libMgr, cleanName, version, company);

                    if (managed != null && scriptLibMan2 != null)
                    {
                        scriptLibMan2.add_placeholder(cleanName, managed);
                    }
                    else if (scriptLibMan != null)
                    {
                        scriptLibMan.add_placeholder(cleanName, resSpec);
                    }
                    else
                    {
                        var m = libManExt.GetType().GetMethod("add_placeholder", new[] { typeof(string), typeof(string) });
                        if (m == null) throw new InvalidOperationException("Library Manager does not expose add_placeholder.");
                        m.Invoke(libManExt, new object[] { cleanName, resSpec });
                    }
                }
                else
                {
                    var managed = ResolveManagedLibraryForAdd(libMgr, cleanName, version, company);
                    string displaySpec = FormatLibraryDisplayName(cleanName, version, company);

                    if (managed != null && scriptLibMan2 != null)
                    {
                        scriptLibMan2.add_library(managed);
                    }
                    else if (scriptLibMan != null)
                    {
                        scriptLibMan.add_library(managed != null ? managed.displayname : displaySpec);
                    }
                    else
                    {
                        var m = libManExt.GetType().GetMethod("add_library", new[] { typeof(string) });
                        if (m == null) throw new InvalidOperationException("Library Manager does not expose add_library.");
                        m.Invoke(libManExt, new object[] { managed != null ? managed.displayname : displaySpec });
                    }
                }

                var afterRefs = ReadLibraryReferencesFromLibMan(libManExt, false);
                var confirmed = FindMatchingLibraryReference(afterRefs, cleanName, version, company)
                             ?? FindMatchingLibraryReference(afterRefs, cleanName, null, null);

                return new AddLibraryResult
                {
                    success = confirmed != null,
                    added = confirmed != null,
                    alreadyReferenced = false,
                    scope = resolvedScope,
                    applicationName = resolvedAppName,
                    libraryManagerName = libManName,
                    library = confirmed,
                    message = confirmed != null
                        ? $"Added library '{confirmed.name ?? cleanName}' (namespace='{confirmed.namespaceName}') to '{libManName}' (scope={resolvedScope})."
                        : $"add_library invoked for '{cleanName}', but the reference was not found when re-reading '{libManName}'."
                };
            }, 60000);
        }

        public static RemoveLibraryResult RemoveLibrary(
            string name,
            string scope = "auto",
            string appName = null)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("Parameter 'name' is required.");

            string cleanName = name.Trim();

            return CodesysContext.RunOnPrimaryThread(() =>
            {
                var proj = CodesysContext.PrimaryProject;
                if (proj == null)
                {
                    return new RemoveLibraryResult
                    {
                        success = false,
                        removed = false,
                        scope = string.IsNullOrWhiteSpace(scope) ? "auto" : scope.Trim().ToLowerInvariant(),
                        message = "No active CODESYS project or library is currently open."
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
                    return new RemoveLibraryResult
                    {
                        success = false,
                        removed = false,
                        scope = resolvedScope ?? scope,
                        applicationName = resolvedAppName,
                        message = err
                    };
                }

                if (string.Equals(resolvedScope, "application", StringComparison.OrdinalIgnoreCase) && IsLoggedInToPlc())
                {
                    return new RemoveLibraryResult
                    {
                        success = false,
                        removed = false,
                        scope = resolvedScope,
                        applicationName = resolvedAppName,
                        message = "Cannot modify Application Library Manager while logged into the PLC.",
                        hints = McpFeedbackHelper.TrimHints(new List<string>
                        {
                            "Call plc_logout() first, then retry remove_library(...)."
                        }).ToList()
                    };
                }

                string libManName = CodesysOnlineHelper.TryExtractScriptObjectName(libManNode) ?? "Library Manager";
                var existingRefs = ReadLibraryReferencesFromLibMan(libManExt, false);
                var matched = FindMatchingLibraryReference(existingRefs, cleanName);
                if (matched == null)
                {
                    string available = existingRefs.Count > 0
                        ? string.Join(", ", existingRefs.Select(r => r.name ?? r.title ?? r.placeholderName).Where(s => !string.IsNullOrEmpty(s)).Take(15))
                        : "(none)";
                    return new RemoveLibraryResult
                    {
                        success = false,
                        removed = false,
                        scope = resolvedScope,
                        applicationName = resolvedAppName,
                        libraryManagerName = libManName,
                        message = $"Library '{cleanName}' is not referenced in '{libManName}'. Referenced libraries: {available}."
                    };
                }

                var candidatesToRemove = new List<string>();
                foreach (var c in new[] { matched.name, matched.placeholderName, matched.title, cleanName })
                {
                    if (!string.IsNullOrWhiteSpace(c) && !candidatesToRemove.Contains(c, StringComparer.OrdinalIgnoreCase))
                    {
                        candidatesToRemove.Add(c);
                    }
                }

                var scriptLibMan = libManExt as IScriptLibManObject;
                var remMethod = scriptLibMan == null ? libManExt.GetType().GetMethod("remove_library", new[] { typeof(string) }) : null;
                if (scriptLibMan == null && remMethod == null)
                    throw new InvalidOperationException("Library Manager does not expose remove_library(string).");

                bool removed = false;
                Exception lastErr = null;
                foreach (var key in candidatesToRemove)
                {
                    try
                    {
                        if (scriptLibMan != null) scriptLibMan.remove_library(key);
                        else remMethod.Invoke(libManExt, new object[] { key });
                    }
                    catch (Exception ex)
                    {
                        lastErr = (ex is TargetInvocationException tie && tie.InnerException != null) ? tie.InnerException : ex;
                    }

                    var afterRefs = ReadLibraryReferencesFromLibMan(libManExt, false);
                    var stillThere = FindMatchingLibraryReference(afterRefs, matched.name ?? cleanName);
                    if (stillThere == null)
                    {
                        removed = true;
                        break;
                    }
                }

                return new RemoveLibraryResult
                {
                    success = removed,
                    removed = removed,
                    scope = resolvedScope,
                    applicationName = resolvedAppName,
                    libraryManagerName = libManName,
                    removedLibrary = removed ? matched : null,
                    message = removed
                        ? $"Removed library '{matched.name ?? cleanName}' from '{libManName}' (scope={resolvedScope})."
                        : $"Failed to remove library '{matched.name ?? cleanName}' from '{libManName}'" + (lastErr != null ? $": {lastErr.Message}" : ".")
                };
            }, 60000);
        }
    }
}
