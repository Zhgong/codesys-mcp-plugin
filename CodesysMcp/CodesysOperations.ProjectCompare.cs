using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using _3S.CoDeSys.Core;
using _3S.CoDeSys.ScriptEngine;
using _3S.CoDeSys.ScriptEngine.BasicFunctionality;

namespace CodesysMcp
{
    public class ProjectCompareObjectDiff
    {
        public string name { get; set; }
        public string path { get; set; }
        public string objectType { get; set; }
        public string guid { get; set; }
        public List<string> differences { get; set; } = new List<string>();
        public bool leftExists { get; set; }
        public bool rightExists { get; set; }
    }

    public class ProjectCompareSummaryResult
    {
        public bool success { get; set; }
        public string projectPath { get; set; }
        public string baselinePath { get; set; }
        public bool baselineAutoSeeded { get; set; }
        public bool isEqual { get; set; }
        public int changedCount { get; set; }
        public Dictionary<string, int> summaryByChangeType { get; set; } = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public List<ProjectCompareObjectDiff> objects { get; set; } = new List<ProjectCompareObjectDiff>();
        public string message { get; set; }
        public List<string> hints { get; set; } = new List<string>();
    }

    public class CompareProjectInIdeResult
    {
        public bool success { get; set; }
        public bool opened { get; set; }
        public bool projectsEqual { get; set; }
        public int changedCount { get; set; }
        public string projectPath { get; set; }
        public string baselinePath { get; set; }
        public string compareCopyPath { get; set; }
        public string commandUsed { get; set; }
        public string message { get; set; }
        public List<string> hints { get; set; } = new List<string>();
    }

    public static partial class CodesysOperations
    {
        public static readonly Guid ProjectCompareCommandGuid = new Guid("2ACA1CFD-C5B0-420f-904E-96EE3754D8F4");
        public static readonly string[] ProjectCompareBatchTokens = new[] { "project", "compare" };

        private const string SnapshotsFolderName = "snapshots";
        private const string BaselineFileName = "baseline.project";
        private const string CompareCopyFileName = "compare_baseline.project";

        public static string GetBaselineSnapshotPath(string projectPath)
        {
            if (string.IsNullOrWhiteSpace(projectPath))
                throw new ArgumentException("Project path cannot be empty.", nameof(projectPath));

            string fullPath = Path.GetFullPath(projectPath.Trim());
            string dir = Path.GetDirectoryName(fullPath);
            if (string.IsNullOrEmpty(dir))
                throw new ArgumentException("Project path must include a directory.", nameof(projectPath));

            return Path.Combine(dir, ".cds_mcp", SnapshotsFolderName, BaselineFileName);
        }

        public static bool TryCaptureBaselineSnapshot(string projectPath, out string snapshotPath, out string error)
        {
            snapshotPath = null;
            error = null;
            try
            {
                if (string.IsNullOrWhiteSpace(projectPath))
                {
                    error = "Project path is empty.";
                    return false;
                }

                string fullProjectPath = Path.GetFullPath(projectPath.Trim());
                if (!File.Exists(fullProjectPath))
                {
                    error = $"Project file not found on disk: {fullProjectPath}";
                    return false;
                }

                snapshotPath = GetBaselineSnapshotPath(fullProjectPath);
                string snapshotDir = Path.GetDirectoryName(snapshotPath);
                if (!string.IsNullOrEmpty(snapshotDir) && !Directory.Exists(snapshotDir))
                {
                    Directory.CreateDirectory(snapshotDir);
                }

                string tempFile = Path.Combine(
                    snapshotDir ?? Path.GetTempPath(),
                    $"{BaselineFileName}.tmp.{Guid.NewGuid():N}");
                try
                {
                    File.Copy(fullProjectPath, tempFile, true);
                    File.Copy(tempFile, snapshotPath, true);
                    return true;
                }
                finally
                {
                    try
                    {
                        if (File.Exists(tempFile)) File.Delete(tempFile);
                    }
                    catch { }
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
            {
                error = ex.Message;
                return false;
            }
        }

        public static string ResolveBaselineProjectPath(string activeProjectPath, string explicitBaselinePath, out bool autoSeeded)
        {
            autoSeeded = false;
            if (!string.IsNullOrWhiteSpace(explicitBaselinePath))
            {
                string fullExplicit = Path.GetFullPath(explicitBaselinePath.Trim());
                if (!File.Exists(fullExplicit))
                    throw new FileNotFoundException($"Baseline project file not found: {fullExplicit}", fullExplicit);
                return fullExplicit;
            }

            if (string.IsNullOrWhiteSpace(activeProjectPath))
                throw new InvalidOperationException("Active project has not been saved to disk yet; pass 'baseline_path' explicitly or save the project first.");

            string baselinePath = GetBaselineSnapshotPath(activeProjectPath);
            if (File.Exists(baselinePath))
                return baselinePath;

            if (TryCaptureBaselineSnapshot(activeProjectPath, out string seededPath, out string seedError) && File.Exists(seededPath))
            {
                autoSeeded = true;
                return seededPath;
            }

            throw new FileNotFoundException(
                $"Baseline snapshot not found at '{baselinePath}' and automatic seeding failed: {seedError ?? "unknown error"}",
                baselinePath);
        }

        public static ComparisonFlags BuildComparisonFlags(
            bool ignoreWhitespace,
            bool ignoreComments,
            bool ignoreProperties,
            bool splitRenames = false)
        {
            ComparisonFlags flags = ComparisonFlags.NONE;
            if (ignoreWhitespace) flags |= ComparisonFlags.IGNORE_WHITESPACE;
            if (ignoreComments) flags |= ComparisonFlags.IGNORE_COMMENTS;
            if (ignoreProperties) flags |= ComparisonFlags.IGNORE_PROPERTIES;
            if (splitRenames) flags |= ComparisonFlags.SPLIT_RENAMES;
            return flags;
        }

        public static List<string> DescribeObjectDifferences(ObjectDifferences diffs)
        {
            var result = new List<string>();
            if (diffs == ObjectDifferences.EQUAL)
                return result;

            if ((diffs & ObjectDifferences.ADDED) != 0) result.Add("added");
            if ((diffs & ObjectDifferences.DELETED) != 0) result.Add("deleted");
            if ((diffs & ObjectDifferences.CONTENT_CHANGED) != 0) result.Add("content_changed");
            if ((diffs & ObjectDifferences.FOLDER_CHANGED) != 0) result.Add("folder_changed");
            if ((diffs & ObjectDifferences.ACCESS_RIGHTS_CHANGED) != 0) result.Add("access_rights_changed");
            if ((diffs & ObjectDifferences.PROPERTIES_CHANGED) != 0) result.Add("properties_changed");
            if ((diffs & ObjectDifferences.RENAMED) != 0) result.Add("renamed");

            if (result.Count == 0)
                result.Add(diffs.ToString());

            return result;
        }

        public static string[] BuildProjectCompareBatchArguments(
            string rightProjectPath,
            bool ignoreWhitespace,
            bool ignoreComments,
            bool ignoreProperties)
        {
            if (string.IsNullOrWhiteSpace(rightProjectPath))
                throw new ArgumentException("Right project path cannot be empty.", nameof(rightProjectPath));

            return new[]
            {
                "FILE",
                Path.GetFullPath(rightProjectPath.Trim()),
                ignoreWhitespace ? "true" : "false",
                ignoreComments ? "true" : "false",
                ignoreProperties ? "true" : "false"
            };
        }

        private static string StageTempBaselineCopy(string baselinePath, string prefix)
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "codesys_mcp_compare");
            Directory.CreateDirectory(tempDir);
            string fileName = $"{prefix}_{DateTime.UtcNow:yyyyMMddHHmmssfff}_{Guid.NewGuid().ToString("N").Substring(0, 8)}.project";
            string destPath = Path.Combine(tempDir, fileName);
            File.Copy(baselinePath, destPath, true);
            return destPath;
        }

        private static string StageIdeCompareBaselineCopy(string activeProjectPath, string baselinePath)
        {
            string dir = null;
            if (!string.IsNullOrWhiteSpace(activeProjectPath))
            {
                try
                {
                    string snapshotPath = GetBaselineSnapshotPath(activeProjectPath);
                    dir = Path.GetDirectoryName(snapshotPath);
                }
                catch { }
            }

            if (string.IsNullOrEmpty(dir))
            {
                dir = Path.Combine(Path.GetTempPath(), "codesys_mcp_compare");
            }
            Directory.CreateDirectory(dir);

            string primaryCopy = Path.Combine(dir, CompareCopyFileName);
            try
            {
                File.Copy(baselinePath, primaryCopy, true);
                return primaryCopy;
            }
            catch (IOException)
            {
                string fallbackCopy = Path.Combine(dir, $"compare_baseline_{DateTime.UtcNow:yyyyMMddHHmmss}_{Guid.NewGuid().ToString("N").Substring(0, 6)}.project");
                File.Copy(baselinePath, fallbackCopy, true);
                return fallbackCopy;
            }
        }

        private static string BuildObjectHierarchyPath(IScriptObject scriptObj)
        {
            if (scriptObj == null) return string.Empty;
            var parts = new List<string>();
            IScriptObject current = scriptObj;
            int depth = 0;
            while (current != null && depth < 32)
            {
                string name = null;
                try { name = current.get_name(); } catch { }
                if (!string.IsNullOrEmpty(name))
                    parts.Add(name);

                IScriptObject parent = null;
                try
                {
                    object parentObj = current.parent;
                    if (parentObj is IExtendedObject<IScriptObject> parentExt)
                    {
                        parent = parentExt.BaseObject;
                    }
                    else
                    {
                        parent = parentObj as IScriptObject;
                    }
                }
                catch { break; }

                if (parent == null || ReferenceEquals(parent, current))
                    break;
                current = parent;
                depth++;
            }

            parts.Reverse();
            return string.Join("/", parts);
        }

        private static ProjectCompareSummaryResult CompareProjectSummaryInternal(
            IScriptProject proj,
            string baselinePath,
            bool ignoreWhitespace,
            bool ignoreComments,
            bool ignoreProperties)
        {
            string activePath = proj.path;
            string resolvedBaseline = ResolveBaselineProjectPath(activePath, baselinePath, out bool autoSeeded);
            ComparisonFlags flags = BuildComparisonFlags(ignoreWhitespace, ignoreComments, ignoreProperties);

            string tempCopy = StageTempBaselineCopy(resolvedBaseline, "summary");
            IExtendedObject<IScriptProject> rightProjExt = null;
            var result = new ProjectCompareSummaryResult
            {
                success = true,
                projectPath = activePath,
                baselinePath = resolvedBaseline,
                baselineAutoSeeded = autoSeeded
            };

            try
            {
                using (new DeviceLogonWatchdog(
                    DeviceLogonWatchdog.GetCurrentThreadId(),
                    null,
                    null,
                    confirmGenericPrompts: true,
                    confirmTextFilter: DeviceLogonWatchdog.IsSafeOpenProjectPromptText))
                {
                    rightProjExt = CodesysContext.Projects.open(tempCopy, null, false);
                }

                if (rightProjExt == null)
                    throw new InvalidOperationException($"Failed to open baseline project copy for comparison: {tempCopy}");

                IScriptComparisonResult cmp = InvokeProjectCompareTo(proj, rightProjExt, flags);
                if (cmp == null)
                    throw new InvalidOperationException("ScriptProject.compare_to returned null.");

                var changed = cmp.get_changed_objects(ObjectDifferences.ANY_CHANGES);
                if (changed != null)
                {
                    foreach (var item in changed)
                    {
                        if (item == null || item.differences == ObjectDifferences.EQUAL)
                            continue;

                        var leftObj = item.left_object?.BaseObject;
                        var rightObj = item.right_object?.BaseObject;
                        var displayObj = leftObj ?? rightObj;

                        var diffLabels = DescribeObjectDifferences(item.differences);
                        foreach (var lbl in diffLabels)
                        {
                            result.summaryByChangeType.TryGetValue(lbl, out int prev);
                            result.summaryByChangeType[lbl] = prev + 1;
                        }

                        string name = string.Empty;
                        string guid = string.Empty;
                        string objType = string.Empty;
                        try { name = displayObj?.get_name() ?? string.Empty; } catch { }
                        try { guid = displayObj != null ? displayObj.guid.ToString() : string.Empty; } catch { }
                        try { objType = displayObj != null ? DetermineFriendlyType(displayObj) : "Unknown"; } catch { }

                        result.objects.Add(new ProjectCompareObjectDiff
                        {
                            name = name,
                            path = BuildObjectHierarchyPath(displayObj),
                            objectType = objType,
                            guid = guid,
                            differences = diffLabels,
                            leftExists = leftObj != null,
                            rightExists = rightObj != null
                        });
                    }
                }

                result.objects = result.objects
                    .OrderBy(o => o.path ?? o.name ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                    .ToList();
                result.changedCount = result.objects.Count;
                result.isEqual = result.changedCount == 0;

                if (autoSeeded)
                {
                    result.hints.Add("Baseline snapshot was auto-seeded from the on-disk .project file because '.cds_mcp/snapshots/baseline.project' did not exist yet.");
                }

                if (result.isEqual)
                {
                    result.message = "No differences found between the active project and baseline.";
                    if (!proj.dirty)
                    {
                        result.hints.Add("Unsaved keystrokes inside an open ST text editor may not appear in compare_to until committed or saved.");
                    }
                }
                else
                {
                    result.message = $"Found {result.changedCount} changed object(s) compared against baseline.";
                }

                return result;
            }
            finally
            {
                try
                {
                    rightProjExt?.BaseObject?.close();
                }
                catch { }
                try
                {
                    if (File.Exists(tempCopy)) File.Delete(tempCopy);
                }
                catch { }
            }
        }

        public static ProjectCompareSummaryResult CompareProjectSummary(
            string baselinePath = null,
            bool ignoreWhitespace = false,
            bool ignoreComments = false,
            bool ignoreProperties = false)
        {
            return CodesysContext.RunOnPrimaryThread(() =>
            {
                var proj = CodesysContext.PrimaryProject;
                if (proj == null)
                    throw new InvalidOperationException("No primary project is currently open.");

                return CompareProjectSummaryInternal(proj, baselinePath, ignoreWhitespace, ignoreComments, ignoreProperties);
            }, 120000);
        }

        private static IScriptComparisonResult InvokeProjectCompareTo(
            IScriptProject proj,
            IExtendedObject<IScriptProject> rightProjExt,
            ComparisonFlags flags)
        {
            if (proj == null)
                throw new ArgumentNullException(nameof(proj));

            object target = proj;
            var methods = target.GetType()
                .GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .Where(m => string.Equals(m.Name, "compare_to", StringComparison.Ordinal))
                .ToList();

            MethodInfo chosen = methods.FirstOrDefault(m => m.GetParameters().Length == 2);
            if (chosen == null)
            {
                // Fallback: unwrap PrimaryProjectExtended if needed
                var ext = CodesysContext.PrimaryProjectExtended;
                if (ext != null && ext.BaseObject != null)
                {
                    target = ext.BaseObject;
                    chosen = target.GetType()
                        .GetMethods(BindingFlags.Public | BindingFlags.Instance)
                        .FirstOrDefault(m => string.Equals(m.Name, "compare_to", StringComparison.Ordinal) && m.GetParameters().Length == 2);
                }
            }

            if (chosen == null)
                throw new NotSupportedException("Active CODESYS ScriptProject does not expose compare_to(right_project, ComparisonFlags).");

            try
            {
                object res = chosen.Invoke(target, new object[] { rightProjExt, flags });
                return res as IScriptComparisonResult;
            }
            catch (TargetInvocationException tie) when (tie.InnerException != null)
            {
                throw tie.InnerException;
            }
        }

        public static string NormalizeCompareAction(string action)
        {
            if (string.IsNullOrWhiteSpace(action))
                return "open";

            string norm = action.Trim().ToLowerInvariant();
            if (norm == "open" || norm == "close")
                return norm;

            throw new ArgumentException($"Invalid action '{action}'. Supported values: 'open', 'close'.", nameof(action));
        }

        private static int CloseProjectCompareViewsInternal()
        {
            object engine = SystemInstances.Engine;
            object frame = engine?.GetType().GetProperty("Frame", BindingFlags.Public | BindingFlags.Instance)?.GetValue(engine, null);
            if (frame == null)
                return 0;

            var getViewsMethod = frame.GetType().GetMethod("GetViews", Type.EmptyTypes);
            var closeViewMethod = frame.GetType()
                .GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .FirstOrDefault(m => string.Equals(m.Name, "CloseView", StringComparison.Ordinal) && m.GetParameters().Length == 1);
            if (getViewsMethod == null || closeViewMethod == null)
                return 0;

            var views = getViewsMethod.Invoke(frame, null) as Array;
            if (views == null || views.Length == 0)
                return 0;

            int closed = 0;
            foreach (var view in views)
            {
                if (view == null) continue;
                string typeName = view.GetType().FullName ?? string.Empty;
                if (typeName.IndexOf("ProjectCompare", StringComparison.OrdinalIgnoreCase) < 0)
                    continue;

                try
                {
                    closeViewMethod.Invoke(frame, new object[] { view });
                    closed++;
                }
                catch { }
            }
            return closed;
        }

        public static CompareProjectInIdeResult CompareProjectInIde(
            string baselinePath = null,
            bool ignoreWhitespace = false,
            bool ignoreComments = false,
            bool ignoreProperties = false,
            string action = "open")
        {
            string normalizedAction = NormalizeCompareAction(action);
            return CodesysContext.RunOnPrimaryThread(() =>
            {
                if (normalizedAction == "close")
                {
                    int closed = CloseProjectCompareViewsInternal();
                    return new CompareProjectInIdeResult
                    {
                        success = true,
                        opened = false,
                        projectsEqual = false,
                        changedCount = 0,
                        commandUsed = "IFrame.CloseView",
                        message = closed > 0
                            ? $"Closed {closed} native Project Compare view(s)."
                            : "No native Project Compare view is currently open."
                    };
                }

                var proj = CodesysContext.PrimaryProject;
                if (proj == null)
                    throw new InvalidOperationException("No primary project is currently open.");

                var summary = CompareProjectSummaryInternal(proj, baselinePath, ignoreWhitespace, ignoreComments, ignoreProperties);
                if (summary.isEqual)
                {
                    return new CompareProjectInIdeResult
                    {
                        success = true,
                        opened = false,
                        projectsEqual = true,
                        changedCount = 0,
                        projectPath = summary.projectPath,
                        baselinePath = summary.baselinePath,
                        message = "No differences found between the active project and baseline; skipped opening native Compare view to avoid modal 'projects are equal' dialog.",
                        hints = summary.hints
                    };
                }

                CloseProjectCompareViewsInternal();

                string stagedCopy = StageIdeCompareBaselineCopy(summary.projectPath, summary.baselinePath);
                object engine = SystemInstances.Engine;
                object cmdMgr = engine?.GetType().GetProperty("CommandManager", BindingFlags.Public | BindingFlags.Instance)?.GetValue(engine, null);
                if (cmdMgr == null)
                    throw new InvalidOperationException("SystemInstances.Engine.CommandManager is not available.");

                var getCommandMethod = cmdMgr.GetType().GetMethod("GetCommand", new[] { typeof(Guid) });
                object cmd = getCommandMethod?.Invoke(cmdMgr, new object[] { ProjectCompareCommandGuid });
                string commandUsed = $"GetCommand({ProjectCompareCommandGuid})";
                if (cmd == null)
                {
                    var getBatchMethod = cmdMgr.GetType().GetMethod("GetBatchCommand", new[] { typeof(string[]) });
                    cmd = getBatchMethod?.Invoke(cmdMgr, new object[] { ProjectCompareBatchTokens });
                    commandUsed = "GetBatchCommand(project, compare)";
                }
                if (cmd == null)
                    throw new InvalidOperationException("CODESYS native Project Compare command is not available in this IDE profile.");

                var executeBatchMethod = cmd.GetType().GetMethod("ExecuteBatch", new[] { typeof(string[]) });
                if (executeBatchMethod == null)
                    throw new InvalidOperationException("ProjectCompareCommand.ExecuteBatch(string[]) was not found.");

                string[] batchArgs = BuildProjectCompareBatchArguments(stagedCopy, ignoreWhitespace, ignoreComments, ignoreProperties);
                using (new DeviceLogonWatchdog(
                    DeviceLogonWatchdog.GetCurrentThreadId(),
                    null,
                    null,
                    confirmGenericPrompts: true,
                    confirmTextFilter: DeviceLogonWatchdog.IsSafeOpenProjectPromptText))
                {
                    try
                    {
                        executeBatchMethod.Invoke(cmd, new object[] { batchArgs });
                    }
                    catch (TargetInvocationException tie) when (tie.InnerException != null)
                    {
                        throw tie.InnerException;
                    }
                }

                var resultHints = new List<string>(summary.hints);
                resultHints.Add("CODESYS locks project edits while the Project Compare view is open. Call compare_project_in_ide(action='close') or close the tab in IDE before editing POUs.");

                return new CompareProjectInIdeResult
                {
                    success = true,
                    opened = true,
                    projectsEqual = false,
                    changedCount = summary.changedCount,
                    projectPath = summary.projectPath,
                    baselinePath = summary.baselinePath,
                    compareCopyPath = stagedCopy,
                    commandUsed = commandUsed,
                    message = $"Opened native CODESYS Project Compare view ({summary.changedCount} changed object(s)).",
                    hints = resultHints
                };
            }, 120000);
        }
    }
}
