using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;
using _3S.CoDeSys.ScriptEngine;
using _3S.CoDeSys.ScriptEngine.BasicFunctionality;

namespace CodesysMcp
{
    public class LibraryDownloadServerEntry
    {
        public string url { get; set; }
        public bool enabled { get; set; }
        public bool isDefault { get; set; }
    }

    public class ManageLibraryDownloadServersResult
    {
        public bool success { get; set; }
        public string action { get; set; }
        public bool changed { get; set; }
        public bool downloadSupported { get; set; }
        public string defaultServer { get; set; }
        public List<LibraryDownloadServerEntry> servers { get; set; } = new List<LibraryDownloadServerEntry>();
        public string message { get; set; }
        public List<string> hints { get; set; } = new List<string>();
    }

    public class MissingLibraryDownloadItemResult
    {
        public string title { get; set; }
        public string version { get; set; }
        public string company { get; set; }
        public string downloadState { get; set; }
        public bool installed { get; set; }
        public string repositoryName { get; set; }
        public List<string> downloadUrls { get; set; } = new List<string>();
    }

    public class DownloadMissingLibrariesResult
    {
        public bool success { get; set; }
        public bool dryRun { get; set; }
        public string scope { get; set; }
        public int missingCount { get; set; }
        public int downloadedCount { get; set; }
        public int failedCount { get; set; }
        public List<string> activeServers { get; set; } = new List<string>();
        public List<MissingLibraryDownloadItemResult> items { get; set; } = new List<MissingLibraryDownloadItemResult>();
        public string message { get; set; }
        public List<string> hints { get; set; } = new List<string>();
    }

    public static partial class CodesysOperations
    {
        private static readonly HashSet<string> ValidLibraryDownloadServerActions =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "list", "add", "remove", "enable", "disable" };

        private sealed class NullProgressCallbackProxy : RealProxy
        {
            public NullProgressCallbackProxy(Type interfaceType) : base(interfaceType) { }

            public override IMessage Invoke(IMessage msg)
            {
                var methodCall = (IMethodCallMessage)msg;
                object ret = null;
                if (string.Equals(methodCall.MethodName, "get_Abortable", StringComparison.Ordinal) ||
                    string.Equals(methodCall.MethodName, "get_Aborting", StringComparison.Ordinal))
                {
                    ret = false;
                }
                return new ReturnMessage(ret, null, 0, methodCall.LogicalCallContext, methodCall);
            }
        }

        public static string NormalizeLibraryDownloadServerUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url))
                throw new ArgumentException("Parameter 'url' is required and must be a valid HTTP/HTTPS URL.");

            string trimmed = url.Trim();
            if (!Uri.TryCreate(trimmed, UriKind.Absolute, out Uri uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) ||
                string.IsNullOrWhiteSpace(uri.Host))
            {
                throw new ArgumentException($"Invalid library download server URL '{url}'. Expected an absolute http:// or https:// URL.");
            }

            return trimmed;
        }

        private static bool ServerUrlsMatch(string a, string b)
        {
            string na = (a ?? string.Empty).Trim().TrimEnd('/');
            string nb = (b ?? string.Empty).Trim().TrimEnd('/');
            return string.Equals(na, nb, StringComparison.OrdinalIgnoreCase);
        }

        public static void ComputeLibraryDownloadServerState(
            string action,
            string url,
            string defaultServer,
            IList<string> configuredServers,
            IList<string> disabledServers,
            out List<string> newServers,
            out List<string> newDisabled,
            out List<LibraryDownloadServerEntry> entries,
            out bool changed,
            out string message)
        {
            string normAction = string.IsNullOrWhiteSpace(action) ? "list" : action.Trim().ToLowerInvariant();
            if (!ValidLibraryDownloadServerActions.Contains(normAction))
            {
                throw new ArgumentException($"Invalid action '{action}'. Supported values: list, add, remove, enable, disable.");
            }

            newServers = (configuredServers ?? new List<string>())
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Select(s => s.Trim())
                .ToList();
            newDisabled = (disabledServers ?? new List<string>())
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Select(s => s.Trim())
                .ToList();
            string normDefault = (defaultServer ?? string.Empty).Trim();
            changed = false;

            string normUrl = null;
            if (normAction != "list")
            {
                normUrl = NormalizeLibraryDownloadServerUrl(url);
            }

            bool IsDefault(string u) => !string.IsNullOrEmpty(normDefault) && ServerUrlsMatch(u, normDefault);
            bool ExistsInConfigured(string u, IList<string> list) => list.Any(x => ServerUrlsMatch(x, u));
            bool ExistsInDisabled(string u, IList<string> list) => list.Any(x => ServerUrlsMatch(x, u));

            switch (normAction)
            {
                case "list":
                    message = "Listed configured CODESYS library download servers.";
                    break;

                case "add":
                    if (!IsDefault(normUrl) && !ExistsInConfigured(normUrl, newServers))
                    {
                        newServers.Add(normUrl);
                        changed = true;
                    }
                    int reEnabled = newDisabled.RemoveAll(x => ServerUrlsMatch(x, normUrl));
                    if (reEnabled > 0) changed = true;
                    message = changed
                        ? $"Added/enabled library download server '{normUrl}'."
                        : $"Library download server '{normUrl}' is already configured and enabled.";
                    break;

                case "remove":
                    if (IsDefault(normUrl))
                    {
                        throw new ArgumentException("Cannot remove the built-in default library download server. Use action='disable' instead.");
                    }
                    int removedCfg = newServers.RemoveAll(x => ServerUrlsMatch(x, normUrl));
                    int removedDis = newDisabled.RemoveAll(x => ServerUrlsMatch(x, normUrl));
                    changed = (removedCfg + removedDis) > 0;
                    message = changed
                        ? $"Removed library download server '{normUrl}'."
                        : $"Library download server '{normUrl}' was not present in configured servers.";
                    break;

                case "enable":
                    if (!IsDefault(normUrl) && !ExistsInConfigured(normUrl, newServers))
                    {
                        throw new ArgumentException($"Library download server '{normUrl}' is not configured. Use action='add' first.");
                    }
                    int enCount = newDisabled.RemoveAll(x => ServerUrlsMatch(x, normUrl));
                    changed = enCount > 0;
                    message = changed
                        ? $"Enabled library download server '{normUrl}'."
                        : $"Library download server '{normUrl}' is already enabled.";
                    break;

                case "disable":
                    if (!IsDefault(normUrl) && !ExistsInConfigured(normUrl, newServers))
                    {
                        throw new ArgumentException($"Library download server '{normUrl}' is not configured.");
                    }
                    if (!ExistsInDisabled(normUrl, newDisabled))
                    {
                        newDisabled.Add(normUrl);
                        changed = true;
                    }
                    message = changed
                        ? $"Disabled library download server '{normUrl}'."
                        : $"Library download server '{normUrl}' is already disabled.";
                    break;

                default:
                    throw new ArgumentException($"Unsupported action '{normAction}'.");
            }

            entries = new List<LibraryDownloadServerEntry>();
            if (!string.IsNullOrEmpty(normDefault))
            {
                entries.Add(new LibraryDownloadServerEntry
                {
                    url = normDefault,
                    isDefault = true,
                    enabled = !ExistsInDisabled(normDefault, newDisabled)
                });
            }

            foreach (var srv in newServers)
            {
                if (entries.Any(e => ServerUrlsMatch(e.url, srv))) continue;
                entries.Add(new LibraryDownloadServerEntry
                {
                    url = srv,
                    isDefault = false,
                    enabled = !ExistsInDisabled(srv, newDisabled)
                });
            }
        }

        private static Assembly FindLoadedLibManObjectPluginAssembly()
        {
            return AppDomain.CurrentDomain.GetAssemblies()
                .FirstOrDefault(a =>
                {
                    try { return string.Equals(a.GetName().Name, "LibManObject.plugin", StringComparison.OrdinalIgnoreCase); }
                    catch { return false; }
                });
        }

        private static List<string> ReadStringArrayListProperty(Type helperType, string propName)
        {
            var list = new List<string>();
            var prop = helperType?.GetProperty(propName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            if (prop == null) return list;
            try
            {
                var raw = prop.GetValue(null, null) as IEnumerable;
                if (raw != null)
                {
                    foreach (var item in raw)
                    {
                        if (item != null && !string.IsNullOrWhiteSpace(item.ToString()))
                        {
                            list.Add(item.ToString().Trim());
                        }
                    }
                }
            }
            catch { }
            return list;
        }

        private static Type GetLibraryDownloadOptionsHelperType(out bool downloadSupported, out string defaultServer, out List<string> configuredServers, out List<string> disabledServers)
        {
            downloadSupported = false;
            defaultServer = string.Empty;
            configuredServers = new List<string>();
            disabledServers = new List<string>();

            var pluginAsm = FindLoadedLibManObjectPluginAssembly();
            if (pluginAsm == null) return null;

            var helperType = pluginAsm.GetType("_3S.CoDeSys.LibManObject.LibraryDownloadOptionsHelper", false);
            if (helperType == null) return null;

            const BindingFlags StaticFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
            try
            {
                var notSuppProp = helperType.GetProperty("LibraryDownloadNotSupported", StaticFlags);
                bool notSupp = notSuppProp != null && Convert.ToBoolean(notSuppProp.GetValue(null, null));
                downloadSupported = !notSupp;
            }
            catch { }

            try
            {
                var defProp = helperType.GetProperty("LibraryDownloadDefaultServer", StaticFlags);
                defaultServer = defProp?.GetValue(null, null)?.ToString() ?? string.Empty;
            }
            catch { }

            configuredServers = ReadStringArrayListProperty(helperType, "LibraryDownloadServers");
            disabledServers = ReadStringArrayListProperty(helperType, "LibraryDownloadDisabledServers");
            return helperType;
        }

        public static ManageLibraryDownloadServersResult ManageLibraryDownloadServers(string action = "list", string url = null)
        {
            string normAction = string.IsNullOrWhiteSpace(action) ? "list" : action.Trim().ToLowerInvariant();
            if (!ValidLibraryDownloadServerActions.Contains(normAction))
            {
                throw new ArgumentException($"Invalid action '{action}'. Supported values: list, add, remove, enable, disable.");
            }
            if (normAction != "list")
            {
                NormalizeLibraryDownloadServerUrl(url);
            }

            if (!CodesysContext.IsInitialized)
            {
                return new ManageLibraryDownloadServersResult
                {
                    success = false,
                    action = normAction,
                    message = "CODESYS IDE context is not initialized."
                };
            }

            return CodesysContext.RunOnPrimaryThread(() =>
            {
                var helperType = GetLibraryDownloadOptionsHelperType(
                    out bool downloadSupported,
                    out string defaultServer,
                    out var configuredServers,
                    out var disabledServers);

                if (helperType == null)
                {
                    return new ManageLibraryDownloadServersResult
                    {
                        success = false,
                        action = normAction,
                        message = "LibManObject.plugin LibraryDownloadOptionsHelper is not loaded in this CODESYS instance."
                    };
                }

                ComputeLibraryDownloadServerState(
                    normAction,
                    url,
                    defaultServer,
                    configuredServers,
                    disabledServers,
                    out var newServers,
                    out var newDisabled,
                    out var entries,
                    out bool changed,
                    out string message);

                if (changed)
                {
                    const BindingFlags StaticFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
                    var serversProp = helperType.GetProperty("LibraryDownloadServers", StaticFlags);
                    var disabledProp = helperType.GetProperty("LibraryDownloadDisabledServers", StaticFlags);
                    if (serversProp == null || disabledProp == null)
                    {
                        throw new InvalidOperationException("LibraryDownloadOptionsHelper properties are not writable in this CODESYS version.");
                    }
                    serversProp.SetValue(null, new ArrayList(newServers), null);
                    disabledProp.SetValue(null, new ArrayList(newDisabled), null);
                }

                return new ManageLibraryDownloadServersResult
                {
                    success = true,
                    action = normAction,
                    changed = changed,
                    downloadSupported = downloadSupported,
                    defaultServer = defaultServer,
                    servers = entries,
                    message = message
                };
            });
        }

        private static string GetStringPropSafe(object obj, string propName)
        {
            try
            {
                var p = obj?.GetType().GetProperty(propName, BindingFlags.Public | BindingFlags.Instance);
                return p?.GetValue(obj, null)?.ToString();
            }
            catch { return null; }
        }

        public static DownloadMissingLibrariesResult DownloadMissingLibraries(
            string scope = "all",
            bool dryRun = false,
            string applicationName = null)
        {
            string normScope = string.IsNullOrWhiteSpace(scope) ? "all" : scope.Trim().ToLowerInvariant();
            if (normScope != "all" && normScope != "project" && normScope != "application")
            {
                throw new ArgumentException($"Invalid scope '{scope}'. Supported values: all, project, application.");
            }

            if (!CodesysContext.IsInitialized)
            {
                return new DownloadMissingLibrariesResult
                {
                    success = false,
                    dryRun = dryRun,
                    scope = normScope,
                    message = "CODESYS IDE context is not initialized."
                };
            }

            return CodesysContext.RunOnPrimaryThread(() =>
            {
                var proj = CodesysContext.PrimaryProject;
                if (proj == null)
                {
                    return new DownloadMissingLibrariesResult
                    {
                        success = false,
                        dryRun = dryRun,
                        scope = normScope,
                        message = "No active CODESYS project is currently open.",
                        hints = McpFeedbackHelper.TrimHints(new List<string>
                        {
                            "Open a project first with open_project(path=\"...\")."
                        }).ToList()
                    };
                }

                var pluginAsm = FindLoadedLibManObjectPluginAssembly();
                if (pluginAsm == null)
                {
                    return new DownloadMissingLibrariesResult
                    {
                        success = false,
                        dryRun = dryRun,
                        scope = normScope,
                        message = "LibManObject.plugin assembly is not loaded in this CODESYS instance."
                    };
                }

                // Collect active servers for diagnostics
                var activeServers = new List<string>();
                try
                {
                    GetLibraryDownloadOptionsHelperType(out _, out string defSrv, out var cfgSrvs, out var disSrvs);
                    ComputeLibraryDownloadServerState("list", null, defSrv, cfgSrvs, disSrvs, out _, out _, out var srvEntries, out _, out _);
                    activeServers = srvEntries.Where(e => e.enabled).Select(e => e.url).ToList();
                }
                catch { }

                // Collect target ScriptLibManObject extensions
                var libManExts = new List<object>();
                if (normScope == "all" || normScope == "project")
                {
                    TryGetLibManFromContainer(CodesysContext.PrimaryProjectExtended, out object pExt, createIfMissing: false);
                    if (pExt == null) TryGetLibManFromContainer(proj, out pExt, createIfMissing: false);
                    if (pExt != null) libManExts.Add(pExt);
                }
                if (normScope == "all" || normScope == "application")
                {
                    object appNode = null;
                    if (!string.IsNullOrWhiteSpace(applicationName))
                    {
                        appNode = FindObjectByName(applicationName.Trim());
                    }
                    else
                    {
                        appNode = GetActiveApplicationObject(proj);
                    }
                    if (appNode != null)
                    {
                        TryGetLibManFromContainer(appNode, out object aExt, createIfMissing: false);
                        if (aExt != null && !libManExts.Contains(aExt))
                        {
                            libManExts.Add(aExt);
                        }
                    }
                }

                var missingHelperType = pluginAsm.GetType("_3S.CoDeSys.LibManObject.LibManMissingLibraries", false);
                var missingItems = new List<object>();
                var seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                foreach (var ext in libManExts)
                {
                    try
                    {
                        var getReadable = ext.GetType().GetMethod("GetReadable", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance, null, Type.EmptyTypes, null);
                        object libManObj = getReadable?.Invoke(ext, null);
                        if (libManObj == null) continue;

                        IEnumerable rawMissing = null;
                        var collectMethod = libManObj.GetType().GetMethod("CollectUnavailableLibraries", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance, null, Type.EmptyTypes, null);
                        if (collectMethod != null)
                        {
                            rawMissing = collectMethod.Invoke(libManObj, null) as IEnumerable;
                        }
                        else if (missingHelperType != null)
                        {
                            var staticCollect = missingHelperType.GetMethod("CollectUnavailableLibraries", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static, null, new[] { libManObj.GetType() }, null);
                            if (staticCollect != null)
                            {
                                rawMissing = staticCollect.Invoke(null, new[] { libManObj }) as IEnumerable;
                            }
                        }

                        if (rawMissing != null)
                        {
                            foreach (var item in rawMissing)
                            {
                                if (item == null) continue;
                                string t = GetStringPropSafe(item, "Title") ?? string.Empty;
                                string v = GetStringPropSafe(item, "Version") ?? string.Empty;
                                string c = GetStringPropSafe(item, "Company") ?? string.Empty;
                                string key = $"{t}|{v}|{c}";
                                if (seenKeys.Add(key))
                                {
                                    missingItems.Add(item);
                                }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        CodesysContext.LogToIde($"[CodesysMcp] CollectUnavailableLibraries warning: {ex.Message}");
                    }
                }

                if (missingItems.Count == 0)
                {
                    return new DownloadMissingLibrariesResult
                    {
                        success = true,
                        dryRun = dryRun,
                        scope = normScope,
                        missingCount = 0,
                        downloadedCount = 0,
                        failedCount = 0,
                        activeServers = activeServers,
                        items = new List<MissingLibraryDownloadItemResult>(),
                        message = "No missing libraries detected."
                    };
                }

                if (!dryRun)
                {
                    var dlMgrType = pluginAsm.GetType("_3S.CoDeSys.LibManEditor.LibraryDownloadManager", false);
                    var dlMethod = dlMgrType?.GetMethod("Download", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                    if (dlMgrType == null || dlMethod == null)
                    {
                        return new DownloadMissingLibrariesResult
                        {
                            success = false,
                            dryRun = false,
                            scope = normScope,
                            missingCount = missingItems.Count,
                            activeServers = activeServers,
                            message = "LibraryDownloadManager.Download is not available in this CODESYS instance."
                        };
                    }

                    var dlParams = dlMethod.GetParameters();
                    Type itemType = dlParams[0].ParameterType.GetElementType();
                    Type progressType = dlParams[1].ParameterType;

                    Array typedItems = Array.CreateInstance(itemType, missingItems.Count);
                    for (int i = 0; i < missingItems.Count; i++)
                    {
                        typedItems.SetValue(missingItems[i], i);
                    }

                    object progressProxy = new NullProgressCallbackProxy(progressType).GetTransparentProxy();
                    object mgr = Activator.CreateInstance(dlMgrType);

                    using (new DeviceLogonWatchdog(DeviceLogonWatchdog.GetCurrentThreadId(), null, null, confirmGenericPrompts: true))
                    {
                        dlMethod.Invoke(mgr, new object[] { typedItems, progressProxy });
                    }
                }

                var resultItems = new List<MissingLibraryDownloadItemResult>();
                int downloadedCount = 0;
                int failedCount = 0;

                foreach (var item in missingItems)
                {
                    string state = GetStringPropSafe(item, "DownloadState") ?? "None";
                    object libObj = null;
                    object repoObj = null;
                    try { libObj = item.GetType().GetProperty("Library")?.GetValue(item, null); } catch { }
                    try { repoObj = item.GetType().GetProperty("Repository")?.GetValue(item, null); } catch { }

                    bool installed = libObj != null || string.Equals(state, "InstallationFinished", StringComparison.OrdinalIgnoreCase);
                    if (!dryRun)
                    {
                        if (installed) downloadedCount++;
                        else failedCount++;
                    }

                    var urls = new List<string>();
                    try
                    {
                        var dlInfoArr = item.GetType().GetProperty("DownloadInfo")?.GetValue(item, null) as IEnumerable;
                        if (dlInfoArr != null)
                        {
                            foreach (var info in dlInfoArr)
                            {
                                string u = GetStringPropSafe(info, "DownloadUrl");
                                if (!string.IsNullOrWhiteSpace(u)) urls.Add(u);
                            }
                        }
                    }
                    catch { }

                    resultItems.Add(new MissingLibraryDownloadItemResult
                    {
                        title = GetStringPropSafe(item, "Title"),
                        version = GetStringPropSafe(item, "Version"),
                        company = GetStringPropSafe(item, "Company"),
                        downloadState = state,
                        installed = installed,
                        repositoryName = GetStringPropSafe(repoObj, "Name"),
                        downloadUrls = urls
                    });
                }

                bool overallSuccess = dryRun || failedCount == 0;
                string summaryMsg = dryRun
                    ? $"Detected {missingItems.Count} missing library(ies) (dry_run=true; no downloads performed)."
                    : $"Processed {missingItems.Count} missing library(ies): {downloadedCount} installed, {failedCount} failed.";

                return new DownloadMissingLibrariesResult
                {
                    success = overallSuccess,
                    dryRun = dryRun,
                    scope = normScope,
                    missingCount = missingItems.Count,
                    downloadedCount = downloadedCount,
                    failedCount = failedCount,
                    activeServers = activeServers,
                    items = resultItems,
                    message = summaryMsg
                };
            }, 300000);
        }
    }
}
