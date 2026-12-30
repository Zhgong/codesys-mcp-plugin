using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using _3S.CoDeSys.ScriptEngine;
using _3S.CoDeSys.ScriptEngine.BasicFunctionality;

namespace CodesysMcp
{
    public class SearchMatchItem
    {
        public string objectName { get; set; }
        public string objectType { get; set; }
        public string section { get; set; } // "declaration" or "implementation"
        public int lineNumber { get; set; }
        public string lineContent { get; set; }
        public string matchedText { get; set; }
    }

    public class SearchCodeResult
    {
        public string query { get; set; }
        public bool isRegex { get; set; }
        public bool caseSensitive { get; set; }
        public string scope { get; set; }
        public int totalMatches { get; set; }
        public bool truncated { get; set; }
        public List<SearchMatchItem> matches { get; set; } = new List<SearchMatchItem>();
    }

    public class ProjectInfoResult
    {
        public bool isOpen { get; set; }
        public bool isLibrary { get; set; }
        public string path { get; set; }
        public string name { get; set; }
        public bool isDirty { get; set; }
        public string activeApplication { get; set; }
        public ProjectMetadataInfo projectMetadata { get; set; }
        public bool mirrorEnabled { get; set; }
        public string mirrorDir { get; set; }
        public string mirrorMode { get; set; }
        public bool mirrorGitEnabled { get; set; }
        public string ideVersion { get; set; }
        public string ideProfile { get; set; }
        public string ideExePath { get; set; }
        public string uiMode { get; set; }
        public string mcpServerVersion { get; set; }
        public bool isLoggedIn { get; set; }
        public string plcApplicationState { get; set; }
        public bool plcIsException { get; set; }
        public int? lastCompileErrors { get; set; }
        public int? lastCompileWarnings { get; set; }
        public string activePipeName { get; set; }
        public bool readOnlyMode { get; set; }
        public bool updateAvailable { get; set; }
        public string latestVersion { get; set; }
        public string releaseUrl { get; set; }
        public List<string> hints { get; set; } = new List<string>();
    }

    public class TreeNodeResult
    {
        public string name { get; set; }
        public string guid { get; set; }
        public string type { get; set; }
        public bool hasDeclaration { get; set; }
        public bool hasImplementation { get; set; }
        public List<TreeNodeResult> children { get; set; } = new List<TreeNodeResult>();
    }

    public class PouContentResult
    {
        public string name { get; set; }
        public string guid { get; set; }
        public string type { get; set; }
        public string declaration { get; set; }
        public string implementation { get; set; }
        public bool hasDeclaration { get; set; }
        public bool hasImplementation { get; set; }
    }

    public class PouSnapshot
    {
        public string Name { get; set; }
        public string PouType { get; set; }
        public string OriginalDeclaration { get; set; }
        public string OriginalImplementation { get; set; }
        public bool ExistedBefore { get; set; }
        public bool IsNew => !ExistedBefore;
        public bool IsDeleted { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class CreateProjectResult
    {
        public bool success { get; set; }
        public string path { get; set; }
        public string name { get; set; }
        public string deviceName { get; set; }
        public int deviceType { get; set; }
        public string deviceId { get; set; }
        public string deviceVersion { get; set; }
        public string activeApplication { get; set; }
        public bool gatewayConfigured { get; set; }
        public string gatewayName { get; set; }
        public string gatewayAddress { get; set; }
        public string gatewayWarning { get; set; }
        public string message { get; set; }
    }

    public class PouDiffItem
    {
        public string name { get; set; }
        public string status { get; set; } // "modified", "created", "deleted", "unchanged"
        public string declarationDiff { get; set; }
        public string implementationDiff { get; set; }
        public string unifiedDiff { get; set; }
    }

    public class ProjectDiffResult
    {
        public int modifiedCount { get; set; }
        public List<PouDiffItem> diffs { get; set; } = new List<PouDiffItem>();
        public string fullUnifiedDiff { get; set; } = string.Empty;
    }

    public class RollbackResult
    {
        public string name { get; set; }
        public bool success { get; set; }
        public string action { get; set; } // "reverted", "deleted", "restored", "none"
        public string message { get; set; }
    }

    public class PreviewDiffResult
    {
        public bool success { get; set; }
        public int modifiedCount { get; set; }
        public string viewer { get; set; }
        public string exportDir { get; set; }
        public string reportHtml { get; set; }
        public List<string> exportedPous { get; set; } = new List<string>();
        public string launchedCommand { get; set; }
        public string message { get; set; }
    }

    public class CompilerMessageResult
    {
        public string category { get; set; }
        public string text { get; set; }
        public string severity { get; set; }
        public int number { get; set; }
        public string prefix { get; set; }
        public string objectName { get; set; }
        public string positionText { get; set; }
        public int line { get; set; }
        public int column { get; set; }
    }

    public class MessageCategoryInfo
    {
        public string name { get; set; }
        public string guid { get; set; }
        public int totalMessages { get; set; }
        public int errors { get; set; }
        public int warnings { get; set; }
    }

    public class MessageCategoriesResult
    {
        public List<MessageCategoryInfo> categories { get; set; } = new List<MessageCategoryInfo>();
    }

    public class CompileResult
    {
        public bool success { get; set; }
        public int errorCount { get; set; }
        public int warningCount { get; set; }
        public List<CompilerMessageResult> messages { get; set; } = new List<CompilerMessageResult>();
    }

    public class MovePouItemResult
    {
        public string name { get; set; }
        public bool success { get; set; }
        public string oldPath { get; set; }
        public string newPath { get; set; }
        public string error { get; set; }
    }

    public class MovePouResult
    {
        public bool success { get; set; }
        public string targetFolder { get; set; }
        public int movedCount { get; set; }
        public int failedCount { get; set; }
        public List<MovePouItemResult> items { get; set; } = new List<MovePouItemResult>();
        public string message { get; set; }
    }

    public class RenamePouResult
    {
        public bool success { get; set; }
        public string oldName { get; set; }
        public string newName { get; set; }
        public string oldPath { get; set; }
        public string newPath { get; set; }
        public string message { get; set; }
    }

    public static partial class CodesysOperations
    {
        public static TExt GetExtension<TExt>(object obj) where TExt : class
        {
            if (obj == null) return null;
            if (obj is TExt direct) return direct;

            if (obj is IExtendedObject<IScriptObject> extObj)
            {
                if (extObj.BaseObject is TExt b1) return b1;
                if (extObj.Extensions != null)
                {
                    foreach (var ext in extObj.Extensions)
                    {
                        if (ext is TExt match) return match;
                    }
                }
            }

            if (obj is IExtendedObject<IScriptProject> extProj)
            {
                if (extProj.BaseObject is TExt b2) return b2;
                if (extProj.Extensions != null)
                {
                    foreach (var ext in extProj.Extensions)
                    {
                        if (ext is TExt match) return match;
                    }
                }
            }

            try
            {
                var baseProp = obj.GetType().GetProperty("BaseObject");
                if (baseProp != null)
                {
                    var baseVal = baseProp.GetValue(obj, null);
                    if (baseVal is TExt baseMatch) return baseMatch;
                }

                var extsProp = obj.GetType().GetProperty("Extensions");
                if (extsProp != null)
                {
                    var exts = extsProp.GetValue(obj, null) as System.Collections.IEnumerable;
                    if (exts != null)
                    {
                        foreach (var ext in exts)
                        {
                            if (ext is TExt match) return match;
                        }
                    }
                }
            }
            catch { }

            return null;
        }

        private static readonly Dictionary<string, PouSnapshot> _snapshots = new Dictionary<string, PouSnapshot>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, PouSnapshot> _projectBaselines = new Dictionary<string, PouSnapshot>(StringComparer.OrdinalIgnoreCase);

        public static void ClearSnapshotsForTesting()
        {
            _snapshots.Clear();
            _projectBaselines.Clear();
            CodesysOnlineHelper.ClearDutMembersCache();
        }

        private static int? _lastCompileErrors;
        private static int? _lastCompileWarnings;

        public static void RecordLastCompileStats(int errors, int warnings)
        {
            _lastCompileErrors = errors;
            _lastCompileWarnings = warnings;
        }

        internal static IExtendedObject<IScriptObject> SafeGetActiveApplication(IScriptProject proj)
        {
            if (proj == null) return null;
            try { return proj.active_application; }
            catch { return null; }
        }

        public static ProjectInfoResult GetProjectInfo()
        {
            return CodesysContext.RunOnPrimaryThread(() =>
            {
                var env = CodesysIdeUiHelper.GetIdeEnvironmentInfo();
                bool isLoggedIn = false;
                string plcState = "Offline";
                bool plcIsException = false;
                try
                {
                    var online = CodesysOnlineHelper.GetOnlineStatus();
                    if (online != null)
                    {
                        isLoggedIn = online.isLoggedIn;
                        plcState = string.IsNullOrWhiteSpace(online.applicationState) ? "Offline" : online.applicationState;
                        plcIsException = online.isException;
                    }
                }
                catch { }

                string pipeName = ServerBootstrap.ActivePipeName ?? McpServer.DefaultPipeName;
                var upd = UpdateCheckHelper.GetCachedStatus(env.mcpServerVersion);
                var infoHints = new List<string>();
                if (upd != null && upd.updateAvailable && !string.IsNullOrEmpty(upd.latestVersion))
                {
                    infoHints.Add($"A newer codesys-mcp-plugin release (v{upd.latestVersion}) is available (current: v{env.mcpServerVersion}). Download: {upd.releaseUrl}");
                }
                var proj = CodesysContext.PrimaryProject;
                if (proj == null)
                {
                    return new ProjectInfoResult
                    {
                        isOpen = false,
                        ideVersion = env.ideVersion,
                        ideProfile = env.ideProfile,
                        ideExePath = env.ideExePath,
                        uiMode = env.uiMode,
                        mcpServerVersion = env.mcpServerVersion,
                        isLoggedIn = isLoggedIn,
                        plcApplicationState = plcState,
                        plcIsException = plcIsException,
                        lastCompileErrors = _lastCompileErrors,
                        lastCompileWarnings = _lastCompileWarnings,
                        activePipeName = pipeName,
                        readOnlyMode = McpServer.IsReadOnlyMode(),
                        updateAvailable = upd != null && upd.updateAvailable,
                        latestVersion = upd?.latestVersion,
                        releaseUrl = upd?.releaseUrl,
                        hints = infoHints
                    };
                }

                string path = proj.path ?? string.Empty;
                string name = !string.IsNullOrEmpty(path) ? Path.GetFileName(path) : "Untitled";
                var activeAppExt = SafeGetActiveApplication(proj);
                string appName = null;
                if (activeAppExt != null)
                {
                    var scriptObj = activeAppExt.BaseObject;
                    appName = scriptObj.get_name();
                }

                bool mirrorActive = SourceMirrorHelper.HasActiveMirror;
                string activeMirrorDir = mirrorActive ? SourceMirrorHelper.ActiveMirrorDirectory : null;
                bool mirrorGit = mirrorActive && !string.IsNullOrWhiteSpace(activeMirrorDir) && Directory.Exists(Path.Combine(activeMirrorDir, ".git"));
                bool isLib = IsLibraryProject(proj);
                ProjectMetadataInfo metadata = ReadProjectMetadataSafe(proj);
                return new ProjectInfoResult
                {
                    isOpen = true,
                    isLibrary = isLib,
                    path = path,
                    name = name,
                    isDirty = proj.dirty,
                    activeApplication = appName,
                    projectMetadata = metadata,
                    mirrorEnabled = mirrorActive,
                    mirrorDir = activeMirrorDir,
                    mirrorMode = mirrorActive ? "one-way (CODESYS -> .st)" : "disabled",
                    mirrorGitEnabled = mirrorGit,
                    ideVersion = env.ideVersion,
                    ideProfile = env.ideProfile,
                    ideExePath = env.ideExePath,
                    uiMode = env.uiMode,
                    mcpServerVersion = env.mcpServerVersion,
                    isLoggedIn = isLoggedIn,
                    plcApplicationState = plcState,
                    plcIsException = plcIsException,
                    lastCompileErrors = _lastCompileErrors,
                    lastCompileWarnings = _lastCompileWarnings,
                    activePipeName = pipeName,
                    readOnlyMode = McpServer.IsReadOnlyMode(),
                    updateAvailable = upd != null && upd.updateAvailable,
                    latestVersion = upd?.latestVersion,
                    releaseUrl = upd?.releaseUrl,
                    hints = infoHints
                };
            });
        }

        public static (int deviceType, string deviceId, string deviceVersion, string label) ResolveDevicePreset(
            string preset,
            int? deviceType,
            string deviceId,
            string deviceVersion,
            string ideVersion)
        {
            string fallbackVer = !string.IsNullOrWhiteSpace(ideVersion) ? ideVersion.Trim() : "3.5.22.20";
            string effectiveVer = !string.IsNullOrWhiteSpace(deviceVersion) ? deviceVersion.Trim() : fallbackVer;

            if (deviceType.HasValue && !string.IsNullOrWhiteSpace(deviceId))
            {
                return (deviceType.Value, deviceId.Trim(), effectiveVer, $"Custom ({deviceType.Value} / {deviceId.Trim()})");
            }

            string p = string.IsNullOrWhiteSpace(preset) ? "control_win_x64" : preset.Trim().ToLowerInvariant();
            switch (p)
            {
                case "control_win_x64":
                case "win_x64":
                case "codesys_control_win_v3_x64":
                    return (4096, "0000 0004", effectiveVer, "CODESYS Control Win V3 x64");
                case "control_win_x86":
                case "control_win":
                case "win_x86":
                    return (4096, "0000 0002", effectiveVer, "CODESYS Control Win V3");
                default:
                    throw new ArgumentException($"Unknown device_preset '{preset}'. Supported: 'control_win_x64', 'control_win_x86', or pass explicit device_type + device_id.");
            }
        }

        private const string DeviceObjectTypeGuid = "225bfe47-7336-4dbc-9419-4105a7c831fa";

        internal static object FindRootDeviceObject()
        {
            var proj = CodesysContext.PrimaryProject;
            if (proj == null) return null;

            var treeObj = proj as IScriptTreeObject ?? GetExtension<IScriptTreeObject>(CodesysContext.PrimaryProjectExtended);
            if (treeObj != null)
            {
                var children = treeObj.get_children(false);
                if (children != null)
                {
                    foreach (var child in children)
                    {
                        if (child?.BaseObject == null) continue;
                        if (string.Equals(child.BaseObject.type.ToString(), DeviceObjectTypeGuid, StringComparison.OrdinalIgnoreCase))
                        {
                            return child;
                        }
                    }
                }
            }

            return FindObjectByName("Device");
        }

        public static bool IsSameDeviceIdentification(
            int currentType,
            string currentId,
            string currentVersion,
            int targetType,
            string targetId,
            string targetVersion)
        {
            return currentType == targetType
                && string.Equals((currentId ?? string.Empty).Trim(), (targetId ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase)
                && string.Equals((currentVersion ?? string.Empty).Trim(), (targetVersion ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase);
        }

        public static CreateProjectResult CreateProject(
            string projectPath,
            string devicePreset = "control_win_x64",
            int? deviceType = null,
            string deviceId = null,
            string deviceVersion = null,
            bool closeExisting = true,
            bool? configureLocalGateway = null)
        {
            if (string.IsNullOrWhiteSpace(projectPath))
                throw new ArgumentException("Parameter 'path' is required.");

            string targetPath = projectPath.Trim();
            if (!targetPath.EndsWith(".project", StringComparison.OrdinalIgnoreCase))
                targetPath += ".project";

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
                string templatePath = null;
                if (!string.IsNullOrWhiteSpace(env.ideExePath))
                {
                    string exeDir = Path.GetDirectoryName(env.ideExePath);
                    string cand1 = Path.GetFullPath(Path.Combine(exeDir, "..", "Templates", "Standard.project"));
                    string cand2 = Path.Combine(exeDir, "Templates", "Standard.project");
                    if (File.Exists(cand1)) templatePath = cand1;
                    else if (File.Exists(cand2)) templatePath = cand2;
                }

                CodesysContext.LogToIde($"[CreateProject] Opening template ({templatePath ?? "Projects.create"}) -> {targetPath}");
                var target = ResolveDevicePreset(devicePreset, deviceType, deviceId, deviceVersion, env.ideVersion);
                bool gatewayConfigured = false;
                string gatewayName = null;
                string gatewayAddress = null;
                string gatewayWarning = null;
                string normalizedPreset = (devicePreset ?? "control_win_x64").Trim().ToLowerInvariant();
                bool shouldConfigureGateway = configureLocalGateway ??
                    (!deviceType.HasValue && string.IsNullOrWhiteSpace(deviceId) &&
                     (normalizedPreset == "control_win_x64" || normalizedPreset == "control_win_x86"));

                using (new DeviceLogonWatchdog(DeviceLogonWatchdog.GetCurrentThreadId(), null, null, confirmGenericPrompts: true))
                {
                    if (templatePath != null)
                    {
                        File.Copy(templatePath, targetPath, true);
                        CodesysContext.Projects.open(targetPath);
                    }
                    else
                    {
                        CodesysContext.Projects.create(targetPath, true);
                    }
                    CodesysContext.LogToIde("[CreateProject] Project opened.");

                    var devObj = FindRootDeviceObject();
                    if (devObj != null)
                    {
                        var devExt = devObj as IScriptDeviceObject ?? GetExtension<IScriptDeviceObject>(devObj);
                        if (devExt == null)
                            throw new InvalidOperationException("Found root PLC device node but it does not implement IScriptDeviceObject.");
                        var devBase = (devObj as IExtendedObject<IScriptObject>)?.BaseObject ?? devObj as IScriptObject;
                        string existingName = devBase != null ? devBase.get_name() : string.Empty;
                        var currentId = devExt.get_device_identification();
                        if (currentId != null && IsSameDeviceIdentification(
                                currentId.type, currentId.id, currentId.version,
                                target.deviceType, target.deviceId, target.deviceVersion))
                        {
                            CodesysContext.LogToIde($"[CreateProject] Device '{existingName}' already matches target ({target.deviceType}, '{target.deviceId}', '{target.deviceVersion}'); skipping redundant update.");
                        }
                        else
                        {
                            CodesysContext.LogToIde($"[CreateProject] Updating device '{existingName}' -> ({target.deviceType}, '{target.deviceId}', '{target.deviceVersion}')");
                            devExt.update(target.deviceType, target.deviceId, target.deviceVersion, null);
                            CodesysContext.LogToIde("[CreateProject] Device updated.");
                        }
                        if (devBase != null && !string.Equals(existingName, "Device", StringComparison.OrdinalIgnoreCase))
                        {
                            try
                            {
                                devBase.rename("Device");
                                CodesysContext.LogToIde($"[CreateProject] Renamed device '{existingName}' -> 'Device'.");
                            }
                            catch (Exception rex)
                            {
                                CodesysContext.LogToIde($"[CreateProject] Device rename skipped: {rex.Message}");
                            }
                        }
                    }
                    else
                    {
                        var projDevExt = GetExtension<IScriptProjectDeviceExtension>(CodesysContext.PrimaryProjectExtended);
                        if (projDevExt != null)
                        {
                            CodesysContext.LogToIde($"[CreateProject] No root device found; adding 'Device' ({target.deviceType}, '{target.deviceId}', '{target.deviceVersion}')");
                            projDevExt.add("Device", target.deviceType, target.deviceId, target.deviceVersion, null);
                        }
                    }

                    if (shouldConfigureGateway)
                    {
                        var gwDevObj = devObj ?? FindRootDeviceObject();
                        gatewayConfigured = CodesysOnlineHelper.TryConfigureLocalGatewayOnDevice(
                            gwDevObj,
                            out gatewayName,
                            out gatewayAddress,
                            out gatewayWarning);
                        if (gatewayConfigured)
                        {
                            CodesysContext.LogToIde($"[CreateProject] Bound local gateway '{gatewayName}' (address='{gatewayAddress}').");
                        }
                        else if (!string.IsNullOrWhiteSpace(gatewayWarning))
                        {
                            CodesysContext.LogToIde($"[CreateProject] Local gateway auto-binding skipped: {gatewayWarning}");
                        }
                    }

                    var proj = CodesysContext.PrimaryProject;
                    if (proj != null)
                    {
                        CodesysContext.LogToIde("[CreateProject] Saving project...");
                        proj.save();
                        CodesysContext.LogToIde("[CreateProject] Project saved.");
                    }
                }

                _snapshots.Clear();
                _projectBaselines.Clear();
                CodesysOnlineHelper.ClearDutMembersCache();
                _autoBoundProjectPath = null;

                var info = GetProjectInfo();
                try
                {
                    if (!TryCaptureBaselineSnapshot(info?.path ?? targetPath, out _, out string snapErr) && !string.IsNullOrEmpty(snapErr))
                    {
                        CodesysContext.LogToIde($"[CodesysMcp] Baseline snapshot on create skipped: {snapErr}");
                    }
                }
                catch (Exception ex)
                {
                    CodesysContext.LogToIde($"[CodesysMcp] Baseline snapshot on create failed: {ex.Message}");
                }
                try
                {
                    EnsureDefaultMirrorForOpenProjectInternal();
                }
                catch (Exception ex)
                {
                    CodesysContext.LogToIde($"[CodesysMcp] Auto-mirror on create failed: {ex.Message}");
                }
                try
                {
                    InstanceRegistry.UpdateProject(System.Diagnostics.Process.GetCurrentProcess().Id, info?.name, info?.path);
                }
                catch { }
                CodesysIdeUiHelper.EnsureIndicatorVisible();
                CodesysContext.LogToIde("[CreateProject] Done.");

                return new CreateProjectResult
                {
                    success = true,
                    path = info?.path ?? targetPath,
                    name = info?.name ?? Path.GetFileName(targetPath),
                    deviceName = target.label,
                    deviceType = target.deviceType,
                    deviceId = target.deviceId,
                    deviceVersion = target.deviceVersion,
                    activeApplication = info?.activeApplication,
                    gatewayConfigured = gatewayConfigured,
                    gatewayName = gatewayName,
                    gatewayAddress = gatewayAddress,
                    gatewayWarning = gatewayWarning,
                    message = $"Created project '{targetPath}' with device '{target.label}' (type={target.deviceType}, id='{target.deviceId}', version='{target.deviceVersion}')" +
                              (gatewayConfigured ? $", gateway='{gatewayName}' (address='{gatewayAddress}')." : ".")
                };
            }, 120000);
        }

        public static ProjectInfoResult OpenProject(string projectPath, bool ignoreLock = false)
        {
            return CodesysContext.RunOnPrimaryThread(() =>
            {
                if (string.IsNullOrEmpty(projectPath))
                    throw new ArgumentException("Parameter 'projectPath' cannot be empty.");

                if (!File.Exists(projectPath))
                    throw new FileNotFoundException("Project file not found: " + projectPath);

                if (CodesysContext.Projects == null)
                    throw new InvalidOperationException("CodesysContext.Projects is not initialized.");

                var lockInfo = ProjectLockHelper.InspectProjectLock(
                    projectPath,
                    currentOpenProjectPath: CodesysContext.PrimaryProject?.path);
                if (lockInfo.lockedByCurrentInstance)
                {
                    var curInfo = GetProjectInfo();
                    if (curInfo != null)
                    {
                        curInfo.hints.Add("Project is already open in this CODESYS instance; skipped redundant Projects.open() to avoid self-lock modal dialog.");
                    }
                    return curInfo;
                }
                if (!ignoreLock && lockInfo.isLocked)
                {
                    throw new InvalidOperationException(ProjectLockHelper.FormatLockErrorMessage(lockInfo));
                }

                using (new DeviceLogonWatchdog(
                    DeviceLogonWatchdog.GetCurrentThreadId(),
                    null,
                    null,
                    confirmGenericPrompts: true,
                    confirmTextFilter: DeviceLogonWatchdog.IsSafeOpenProjectPromptText))
                {
                    CodesysContext.Projects.open(projectPath);
                }
                _snapshots.Clear();
                _projectBaselines.Clear();
                CodesysOnlineHelper.ClearDutMembersCache();
                _autoBoundProjectPath = null;
                var info = GetProjectInfo();
                try
                {
                    if (!TryCaptureBaselineSnapshot(info?.path ?? projectPath, out _, out string snapErr) && !string.IsNullOrEmpty(snapErr))
                    {
                        CodesysContext.LogToIde($"[CodesysMcp] Baseline snapshot on open skipped: {snapErr}");
                    }
                }
                catch (Exception ex)
                {
                    CodesysContext.LogToIde($"[CodesysMcp] Baseline snapshot on open failed: {ex.Message}");
                }
                try
                {
                    EnsureDefaultMirrorForOpenProjectInternal();
                }
                catch (Exception ex)
                {
                    CodesysContext.LogToIde($"[CodesysMcp] Auto-mirror on open failed: {ex.Message}");
                }
                try
                {
                    InstanceRegistry.UpdateProject(System.Diagnostics.Process.GetCurrentProcess().Id, info?.name, info?.path);
                }
                catch { }
                CodesysIdeUiHelper.EnsureIndicatorVisible();
                return info;
            }, 120000);
        }

        public static bool CloseProject()
        {
            return CodesysContext.RunOnPrimaryThread(() =>
            {
                var proj = CodesysContext.PrimaryProject;
                if (proj == null) return false;
                proj.close();
                _snapshots.Clear();
                _projectBaselines.Clear();
                CodesysOnlineHelper.ClearDutMembersCache();
                _autoBoundProjectPath = null;
                _lastProjectDirty = false;
                _lastProjectFileWriteUtc = DateTime.MinValue;
                SourceMirrorHelper.ClearIdeContentHashes();
                SourceMirrorHelper.ClearMirrorDirectory();
                try
                {
                    InstanceRegistry.UpdateProject(System.Diagnostics.Process.GetCurrentProcess().Id, string.Empty, string.Empty);
                }
                catch { }
                CodesysIdeUiHelper.RefreshMirrorIndicator();
                CodesysIdeUiHelper.EnsureIndicatorVisible();
                return true;
            });
        }

        public static List<TreeNodeResult> GetProjectTree(bool full = false)
        {
            return CodesysContext.RunOnPrimaryThread(() =>
            {
                var proj = CodesysContext.PrimaryProject;
                if (proj == null) return new List<TreeNodeResult>();

                var treeObj = proj as IScriptTreeObject ?? GetExtension<IScriptTreeObject>(CodesysContext.PrimaryProjectExtended);
                if (treeObj == null) return new List<TreeNodeResult>();

                var children = treeObj.get_children(false);
                var result = new List<TreeNodeResult>();
                if (children != null)
                {
                    foreach (var child in children)
                    {
                        result.Add(BuildTreeNode(child, full));
                    }
                }
                return result;
            });
        }

        private static TreeNodeResult BuildTreeNode(IExtendedObject<IScriptObject> extObj, bool full)
        {
            var obj = extObj.BaseObject;
            string name = obj.get_name();
            string guid = obj.guid.ToString();
            string type = obj.type.ToString();

            var marker = GetExtension<IScriptTextualObjectMarker>(extObj);
            bool hasDecl = marker != null && marker.has_textual_declaration;
            bool hasImpl = marker != null && marker.has_textual_implementation;

            var node = new TreeNodeResult
            {
                name = name,
                guid = guid,
                type = type,
                hasDeclaration = hasDecl,
                hasImplementation = hasImpl
            };

            var treeObj = obj as IScriptTreeObject ?? GetExtension<IScriptTreeObject>(extObj);
            if (treeObj != null)
            {
                var children = treeObj.get_children(false);
                if (children != null)
                {
                    foreach (var child in children)
                    {
                        node.children.Add(BuildTreeNode(child, full));
                    }
                }
            }

            return node;
        }

        public static object FindObjectByName(string name)
        {
            var proj = CodesysContext.PrimaryProject;
            if (proj == null) return null;
            var treeObj = proj as IScriptTreeObject ?? GetExtension<IScriptTreeObject>(CodesysContext.PrimaryProjectExtended);
            if (treeObj == null) return null;
            if (string.IsNullOrEmpty(name)) return null;
            if (IsPouPoolRootPath(name, out string pouSubPath))
            {
                if (string.IsNullOrEmpty(pouSubPath)) return null;
                return FindObjectInPouPool(pouSubPath, foldersOnly: false);
            }
            // Support dot, slash, or backslash notation: e.g. "FB_Test_ForceSensor.Reset" or "Tests/Framework/FB_TestCase"
            if (name.Contains(".") || name.Contains("/") || name.Contains("\\"))
            {
                var dotIdx = Math.Max(Math.Max(name.LastIndexOf('/'), name.LastIndexOf('\\')), name.LastIndexOf('.'));
                var parentName = name.Substring(0, dotIdx);
                var childName = name.Substring(dotIdx + 1);
                var parent = FindObjectByName(parentName);
                if (parent != null)
                {
                    var parentTree = parent as IScriptTreeObject ?? GetExtension<IScriptTreeObject>(parent);
                    if (parentTree != null)
                    {
                        var childMatches = parentTree.find(childName, true);
                        if (childMatches != null && childMatches.Count > 0)
                        {
                            foreach (var match in childMatches)
                            {
                                var marker = GetExtension<IScriptTextualObjectMarker>(match);
                                if (marker != null && (marker.has_textual_declaration || marker.has_textual_implementation))
                                {
                                    return match;
                                }
                            }
                            return childMatches[0];
                        }
                    }
                }
            }
            var matches = treeObj.find(name, true);
            if (matches != null && matches.Count > 0)
            {
                foreach (var match in matches)
                {
                    var marker = GetExtension<IScriptTextualObjectMarker>(match);
                    if (marker != null && (marker.has_textual_declaration || marker.has_textual_implementation))
                    {
                        return match;
                    }
                }
                return matches[0];
            }
            return null;
        }

        public static object GetActiveApplicationObject(IScriptProject proj)
        {
            if (proj == null) return null;
            var activeAppExt = SafeGetActiveApplication(proj);
            if (activeAppExt != null) return activeAppExt;

            var treeObj = proj as IScriptTreeObject;
            if (treeObj != null)
            {
                var matches = treeObj.find("Application", true);
                if (matches != null && matches.Count > 0)
                {
                    return matches[0];
                }
            }
            return null;
        }

        public static bool SaveProject()
        {
            return CodesysContext.RunOnPrimaryThread(() =>
            {
                var proj = CodesysContext.PrimaryProject;
                if (proj == null) return false;
                proj.save();
                try
                {
                    _lastProjectDirty = proj.dirty;
                    string savedPath = proj.path;
                    _lastProjectFileWriteUtc = (!string.IsNullOrWhiteSpace(savedPath) && File.Exists(savedPath))
                        ? File.GetLastWriteTimeUtc(savedPath)
                        : DateTime.MinValue;
                    if (!TryCaptureBaselineSnapshot(savedPath, out _, out string snapErr) && !string.IsNullOrEmpty(snapErr))
                    {
                        CodesysContext.LogToIde($"[CodesysMcp] Baseline snapshot on save skipped: {snapErr}");
                    }
                    EnsureDefaultMirrorForOpenProjectInternal();
                    if (SourceMirrorHelper.HasActiveMirror)
                    {
                        string mirrorDir = SourceMirrorHelper.ActiveMirrorDirectory;
                        SyncSourcesToDiskInternal(mirrorDir, overwriteBaselines: true);
                        string projName = !string.IsNullOrWhiteSpace(savedPath) ? Path.GetFileName(savedPath) : "project";
                        CommitMirrorWithLog(mirrorDir, $"chore(save): sync .st on project save ({projName})");
                    }
                }
                catch (Exception ex)
                {
                    CodesysContext.LogToIde($"[CodesysMcp] Mirror sync/commit on save failed: {ex.Message}");
                }
                return true;
            });
        }

        public static BootApplicationResult CreateBootApplication(string appName = null, string mode = null, string outputPath = null)
        {
            return CodesysOnlineHelper.CreateBootApplication(appName, mode, outputPath);
        }

        public static OnlineStatusResult GetOnlineStatus()
        {
            return CodesysOnlineHelper.GetOnlineStatus();
        }

        public static OnlineStatusResult PlcLogin(
            string mode = "try_online_change",
            bool deleteForeignApps = true,
            string appName = null,
            string username = null,
            string password = null,
            bool ensureRunning = false,
            bool autoRecoverException = false)
        {
            return CodesysOnlineHelper.PlcLogin(mode, deleteForeignApps, appName, username, password, ensureRunning, autoRecoverException);
        }

        public static object InspectOnline(string targetName = "Device")
        {
            return CodesysOnlineHelper.InspectOnline(targetName);
        }

        public static OnlineStatusResult PlcLogout()
        {
            return CodesysOnlineHelper.PlcLogout();
        }

        public static OnlineStatusResult PlcControl(string action)
        {
            return CodesysOnlineHelper.PlcControl(action);
        }

        public static ReadVariablesResult ReadVariables(List<string> expressions)
        {
            return CodesysOnlineHelper.ReadVariables(expressions);
        }

        public static WriteVariableResult WriteVariable(string name, string value, bool force = false)
        {
            return CodesysOnlineHelper.WriteVariable(name, value, force);
        }

        public static PulseVariableResult PulseVariable(
            string name,
            int pulseMs = 100,
            string activeValue = "TRUE",
            string inactiveValue = "FALSE",
            bool preClear = false,
            bool force = false)
        {
            return CodesysOnlineHelper.PulseVariable(name, pulseMs, activeValue, inactiveValue, preClear, force);
        }

        public static WaitForVariableResult WaitForVariable(
            string name,
            string targetValue,
            string op = "==",
            int timeoutMs = 5000,
            int pollMs = 50)
        {
            return CodesysOnlineHelper.WaitForVariable(name, targetValue, op, timeoutMs, pollMs);
        }

        public static OnlineStatusResult UnforceVariables(List<string> expressions = null)
        {
            return CodesysOnlineHelper.UnforceVariables(expressions);
        }

        public static BatchWriteResult BatchWriteVariables(Dictionary<string, string> vars, bool verify = true, bool force = false)
        {
            return CodesysOnlineHelper.BatchWriteVariables(vars, verify, force);
        }

        public static BatchWriteResult WriteStruct(string structName, object values, bool verify = true, bool force = false)
        {
            return CodesysOnlineHelper.WriteStruct(structName, values, verify, force);
        }

        public static ReadArrayResult ReadArray(string arrayName, int startIndex, int count)
        {
            return CodesysOnlineHelper.ReadArray(arrayName, startIndex, count);
        }

        public static ReadStructResult ReadStruct(
            string structName,
            List<string> memberNames = null,
            bool recursive = true,
            int maxDepth = 6,
            int maxElements = 500,
            int maxArrayLength = 64)
        {
            return CodesysOnlineHelper.ReadStruct(structName, memberNames, recursive, maxDepth, maxElements, maxArrayLength);
        }

        public static List<string> GetDutMembers(string dutName)
        {
            return CodesysOnlineHelper.GetDutMembers(dutName);
        }

        public static object AddTraceVariable(string variableName, string traceName = "Trace")
        {
            return CodesysContext.RunOnPrimaryThread(() =>
            {
                if (string.IsNullOrEmpty(variableName))
                    throw new ArgumentException("Parameter 'variable_name' is required.");

                var tObj = FindObjectByName(traceName ?? "Trace");
                if (tObj == null)
                    throw new FileNotFoundException($"Trace object '{traceName}' not found in active project.");

                object traceExt = null;
                var extProp = tObj.GetType().GetProperty("Extensions");
                if (extProp != null)
                {
                    var exts = extProp.GetValue(tObj, null) as System.Collections.IEnumerable;
                    if (exts != null)
                    {
                        foreach (var item in exts)
                        {
                            if (item != null && item.GetType().Name.Contains("TraceObject"))
                            {
                                traceExt = item;
                                break;
                            }
                        }
                    }
                }

                if (traceExt == null)
                    throw new InvalidOperationException("ScriptTraceObject extension not found on Trace object.");

                var varListProp = traceExt.GetType().GetProperty("variable_list");
                var varList = varListProp?.GetValue(traceExt, null);
                if (varList == null)
                    throw new InvalidOperationException("variable_list property not found on ScriptTraceObject.");

                var getEnumeratorMethod = varList.GetType().GetMethod("GetEnumerator");
                var enumerator = getEnumeratorMethod?.Invoke(varList, null) as System.Collections.IEnumerator;
                object existingVar = null;
                if (enumerator != null)
                {
                    while (enumerator.MoveNext())
                    {
                        var cur = enumerator.Current;
                        if (cur != null)
                        {
                            var nameProp = cur.GetType().GetProperty("variable_name");
                            string curName = nameProp?.GetValue(cur, null)?.ToString();
                            if (string.Equals(curName, variableName, StringComparison.OrdinalIgnoreCase))
                            {
                                existingVar = cur;
                                break;
                            }
                        }
                    }
                }

                object targetVar = existingVar;
                bool addedNew = false;
                if (targetVar == null)
                {
                    var addMethod = varList.GetType().GetMethod("add", Type.EmptyTypes);
                    if (addMethod == null)
                        throw new InvalidOperationException("add() method not found on variable_list.");
                    targetVar = addMethod.Invoke(varList, null);
                    var varNameProp = targetVar.GetType().GetProperty("variable_name");
                    varNameProp?.SetValue(targetVar, variableName, null);
                    addedNew = true;
                }

                var diagramsProp = traceExt.GetType().GetProperty("diagrams");
                var diagrams = diagramsProp?.GetValue(traceExt, null) as System.Collections.IEnumerable;
                int diagCount = 0;
                if (diagrams != null)
                {
                    foreach (var diag in diagrams)
                    {
                        diagCount++;
                        try
                        {
                            var addDiagVar = diag.GetType().GetMethod("add_diagram_variable");
                            if (addDiagVar != null)
                            {
                                addDiagVar.Invoke(diag, new object[] { targetVar, false });
                            }
                        }
                        catch { }
                    }
                }

                CodesysContext.LogToIde($"[SUCCESS] add_trace_variable: Added '{variableName}' to Trace '{traceName}' (Diagrams updated: {diagCount})");
                return new
                {
                    success = true,
                    traceName = traceName ?? "Trace",
                    variableName,
                    addedNew,
                    diagramsUpdated = diagCount,
                    message = $"Successfully added '{variableName}' to Trace '{traceName}'."
                };
            });
        }

        public static object GetTraceInfo(string traceName = "Trace")
        {
            return CodesysContext.RunOnPrimaryThread(() =>
            {
                var tObj = FindObjectByName(traceName ?? "Trace");
                if (tObj == null)
                    throw new FileNotFoundException($"Trace object '{traceName}' not found in active project.");

                object traceExt = null;
                var extProp = tObj.GetType().GetProperty("Extensions");
                if (extProp != null)
                {
                    var exts = extProp.GetValue(tObj, null) as System.Collections.IEnumerable;
                    if (exts != null)
                    {
                        foreach (var item in exts)
                        {
                            if (item != null && item.GetType().Name.Contains("TraceObject"))
                            {
                                traceExt = item;
                                break;
                            }
                        }
                    }
                }

                if (traceExt == null)
                    throw new InvalidOperationException("ScriptTraceObject extension not found on Trace object.");

                var varListProp = traceExt.GetType().GetProperty("variable_list");
                var varList = varListProp?.GetValue(traceExt, null);
                var variables = new List<string>();
                if (varList != null)
                {
                    var getEnumeratorMethod = varList.GetType().GetMethod("GetEnumerator");
                    var enumerator = getEnumeratorMethod?.Invoke(varList, null) as System.Collections.IEnumerator;
                    if (enumerator != null)
                    {
                        while (enumerator.MoveNext())
                        {
                            var cur = enumerator.Current;
                            if (cur != null)
                            {
                                var nameProp = cur.GetType().GetProperty("variable_name");
                                string curName = nameProp?.GetValue(cur, null)?.ToString();
                                if (!string.IsNullOrEmpty(curName))
                                    variables.Add(curName);
                            }
                        }
                    }
                }

                var diagramsProp = traceExt.GetType().GetProperty("diagrams");
                var diagrams = diagramsProp?.GetValue(traceExt, null) as System.Collections.IEnumerable;
                int diagCount = 0;
                if (diagrams != null)
                {
                    foreach (var diag in diagrams) diagCount++;
                }

                var cfg = new TraceControlResult();
                PlcTraceAndLoggerHelper.PopulateTraceConfiguration(traceExt, cfg);

                return new
                {
                    success = true,
                    traceName = traceName ?? "Trace",
                    variableCount = variables.Count,
                    variables,
                    diagramCount = diagCount,
                    cfg.taskName,
                    cfg.triggerEnabled,
                    cfg.triggerVariable,
                    cfg.triggerEdge,
                    cfg.triggerLevel,
                    cfg.postTriggerSamples,
                    cfg.recordCondition,
                    cfg.everyNCycles,
                    cfg.autoStart
                };
            });
        }

        public static UiIndicatorInfo GetUiIndicatorStatus()
        {
            return CodesysIdeUiHelper.GetIndicatorInfo();
        }

        public static IdeScreenshotResult CaptureIdeScreenshot(string outputPath = null, int maxWidth = 0)
        {
            return CodesysIdeUiHelper.CaptureIdeScreenshot(outputPath, maxWidth);
        }

        public static WebVisuScreenshotResult CaptureWebVisuScreenshot(
            string url = null,
            string outputPath = null,
            int width = WebVisuScreenshotHelper.DefaultWidth,
            int height = WebVisuScreenshotHelper.DefaultHeight,
            int timeoutMs = WebVisuScreenshotHelper.DefaultTimeoutMs,
            int settleMs = WebVisuScreenshotHelper.DefaultSettleMs,
            bool clipRoot = false,
            string browserPath = null)
        {
            return WebVisuScreenshotHelper.CaptureWebVisuScreenshot(
                url, outputPath, width, height, timeoutMs, settleMs, clipRoot, browserPath);
        }

        public static WebVisuInteractResult InteractWebVisu(
            string url = null,
            IList<WebVisuActionSpec> actions = null,
            string visuName = null,
            int? logicalWidth = null,
            int? logicalHeight = null,
            int width = WebVisuScreenshotHelper.DefaultWidth,
            int height = WebVisuScreenshotHelper.DefaultHeight,
            int timeoutMs = WebVisuScreenshotHelper.DefaultTimeoutMs,
            int settleMs = WebVisuScreenshotHelper.DefaultSettleMs,
            string browserPath = null)
        {
            return WebVisuInteractionHelper.InteractWebVisu(
                url, actions, visuName, logicalWidth, logicalHeight, width, height, timeoutMs, settleMs, browserPath);
        }

        public static TraceControlResult ControlTrace(
            string traceName = "Trace",
            string action = "status",
            TraceTriggerConfigOptions triggerOptions = null)
        {
            return PlcTraceAndLoggerHelper.ControlTrace(traceName, action, triggerOptions);
        }

        public static TraceAnalysisResult AnalyzeTrace(
            string filePath,
            double deadband = 0.01,
            string filterCondition = null,
            bool includeSeries = false,
            double? startMs = null,
            double? endMs = null,
            int maxPoints = 0,
            string traceName = null)
        {
            return PlcTraceAndLoggerHelper.AnalyzeTraceFile(
                filePath,
                deadband,
                filterCondition,
                includeSeries,
                startMs,
                endMs,
                maxPoints,
                traceName);
        }

        public static PlcLoggerSetupResult SetupPlcLogger(int bufferSize = 64, string autoInjectPou = null)
        {
            return PlcTraceAndLoggerHelper.SetupPlcLogger(bufferSize, autoInjectPou);
        }

        public static PlcLogsResult ReadPlcLogs(string tagFilter = null, int lastN = 32, bool clearAfterRead = false)
        {
            return PlcTraceAndLoggerHelper.ReadPlcLogs(tagFilter, lastN, clearAfterRead);
        }

        public static SetupDeviceLoggerResult SetupDeviceLogger()
        {
            return PlcTraceAndLoggerHelper.SetupDeviceLogger();
        }

        public static PouContentResult InjectCodeLog(string pouName, string targetPattern, string logMessage, int level = 1, bool insertAfter = true)
        {
            return PlcTraceAndLoggerHelper.InjectCodeLog(pouName, targetPattern, logMessage, level, insertAfter);
        }

        public static DeviceLogResult ReadDeviceLog(string filePath = null, string severityFilter = null, string keyword = null, string componentFilter = null, int maxEntries = 50, string saveToPath = null)
        {
            return PlcTraceAndLoggerHelper.ReadDeviceLog(filePath, severityFilter, keyword, componentFilter, maxEntries, saveToPath);
        }
    }
}
