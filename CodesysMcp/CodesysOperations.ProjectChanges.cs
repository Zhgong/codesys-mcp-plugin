using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using _3S.CoDeSys.ScriptEngine;
using _3S.CoDeSys.ScriptEngine.BasicFunctionality;

namespace CodesysMcp
{
    public static partial class CodesysOperations
    {
        private static void CollectDeviceMetaNodes(
            IScriptTreeObject treeObj,
            string parentPath,
            List<Dictionary<string, object>> devices)
        {
            if (treeObj == null) return;
            var children = treeObj.get_children(false);
            if (children == null) return;

            foreach (var child in children)
            {
                var baseObj = child?.BaseObject;
                if (baseObj == null) continue;

                string name = string.Empty;
                try { name = baseObj.get_name() ?? string.Empty; } catch { }
                string currentPath = string.IsNullOrEmpty(parentPath) ? name : parentPath + "/" + name;

                var devExt = child as IScriptDeviceObject ?? GetExtension<IScriptDeviceObject>(child);
                if (devExt != null)
                {
                    int devType = 0;
                    string devId = string.Empty;
                    string devVersion = string.Empty;
                    try
                    {
                        var ident = devExt.get_device_identification();
                        if (ident != null)
                        {
                            devType = ident.type;
                            devId = ident.id ?? string.Empty;
                            devVersion = ident.version ?? string.Empty;
                        }
                    }
                    catch { }

                    devices.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        { "deviceId", devId },
                        { "deviceType", devType },
                        { "deviceVersion", devVersion },
                        { "name", name },
                        { "path", currentPath }
                    });
                }

                var childTree = baseObj as IScriptTreeObject ?? GetExtension<IScriptTreeObject>(child);
                if (childTree != null)
                {
                    CollectDeviceMetaNodes(childTree, currentPath, devices);
                }
            }
        }

        private static Dictionary<string, string> CollectProjectMetadataFilesInternal()
        {
            var metaFiles = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            // 1. Tasks
            try
            {
                var taskCfg = GetTaskConfiguration();
                var tasksList = new List<object>();
                if (taskCfg != null && taskCfg.tasks != null)
                {
                    foreach (var t in taskCfg.tasks.OrderBy(x => x?.name ?? string.Empty, StringComparer.OrdinalIgnoreCase))
                    {
                        if (t == null) continue;
                        var pous = (t.pous ?? new List<TaskPouCallInfo>())
                            .OrderBy(p => p?.name ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                            .Select(p => (object)new Dictionary<string, object>(StringComparer.Ordinal)
                            {
                                { "comment", p.comment ?? string.Empty },
                                { "name", p.name ?? string.Empty }
                            })
                            .ToList();

                        object wd = null;
                        if (t.watchdog != null)
                        {
                            wd = new Dictionary<string, object>(StringComparer.Ordinal)
                            {
                                { "enabled", t.watchdog.enabled },
                                { "sensitivity", t.watchdog.sensitivity ?? string.Empty },
                                { "time", t.watchdog.time ?? string.Empty },
                                { "timeUnit", t.watchdog.timeUnit ?? string.Empty }
                            };
                        }

                        tasksList.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            { "coreBinding", t.coreBinding },
                            { "eventName", t.eventName ?? string.Empty },
                            { "externalEvent", t.externalEvent ?? string.Empty },
                            { "formattedInterval", t.formattedInterval ?? string.Empty },
                            { "interval", t.interval ?? string.Empty },
                            { "intervalUnit", t.intervalUnit ?? string.Empty },
                            { "kind", t.kind ?? string.Empty },
                            { "name", t.name ?? string.Empty },
                            { "parentSynchronTask", t.parentSynchronTask ?? string.Empty },
                            { "pous", pous },
                            { "priority", t.priority ?? string.Empty },
                            { "watchdog", wd }
                        });
                    }
                }

                var tasksDoc = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    { "applicationName", taskCfg?.applicationName ?? string.Empty },
                    { "taskConfigName", taskCfg?.taskConfigName ?? string.Empty },
                    { "tasks", tasksList }
                };
                metaFiles["_meta/tasks.json"] = ProjectMetadataHelper.SerializeDeterministicJson(tasksDoc);
            }
            catch (Exception ex)
            {
                CodesysContext.LogToIde($"[Meta] tasks.json collection skipped: {ex.Message}");
            }

            // 2. Libraries
            try
            {
                var libRes = ListLibraries();
                var libsList = new List<object>();
                if (libRes != null && libRes.libraries != null)
                {
                    foreach (var l in libRes.libraries
                        .OrderBy(x => x?.name ?? x?.placeholderName ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                        .ThenBy(x => x?.placeholderName ?? string.Empty, StringComparer.OrdinalIgnoreCase))
                    {
                        if (l == null) continue;
                        libsList.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            { "company", l.company ?? string.Empty },
                            { "defaultResolution", l.defaultResolution ?? string.Empty },
                            { "effectiveResolution", l.effectiveResolution ?? string.Empty },
                            { "isPlaceholder", l.isPlaceholder },
                            { "kind", l.kind ?? string.Empty },
                            { "name", l.name ?? string.Empty },
                            { "namespaceName", l.namespaceName ?? string.Empty },
                            { "placeholderName", l.placeholderName ?? string.Empty },
                            { "title", l.title ?? string.Empty },
                            { "version", l.version ?? string.Empty }
                        });
                    }
                }

                var libsDoc = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    { "applicationName", libRes?.applicationName ?? string.Empty },
                    { "libraries", libsList },
                    { "libraryManagerName", libRes?.libraryManagerName ?? string.Empty }
                };
                metaFiles["_meta/libraries.json"] = ProjectMetadataHelper.SerializeDeterministicJson(libsDoc);
            }
            catch (Exception ex)
            {
                CodesysContext.LogToIde($"[Meta] libraries.json collection skipped: {ex.Message}");
            }

            // 3. Devices (lightweight structural summary)
            try
            {
                var devices = new List<Dictionary<string, object>>();
                var rootTree = CodesysContext.PrimaryProject as IScriptTreeObject
                    ?? GetExtension<IScriptTreeObject>(CodesysContext.PrimaryProjectExtended);
                CollectDeviceMetaNodes(rootTree, string.Empty, devices);
                var sortedDevices = devices
                    .OrderBy(d => d["path"]?.ToString() ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                    .Cast<object>()
                    .ToList();

                var devDoc = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    { "devices", sortedDevices }
                };
                metaFiles["_meta/devices.json"] = ProjectMetadataHelper.SerializeDeterministicJson(devDoc);
            }
            catch (Exception ex)
            {
                CodesysContext.LogToIde($"[Meta] devices.json collection skipped: {ex.Message}");
            }

            // 4. Visualizations (summary & bindings)
            try
            {
                var visuList = ListVisualizations();
                if (visuList != null && visuList.visualizations != null)
                {
                    foreach (var v in visuList.visualizations.OrderBy(x => x?.name ?? string.Empty, StringComparer.OrdinalIgnoreCase))
                    {
                        if (v == null || string.IsNullOrWhiteSpace(v.name)) continue;
                        if (!string.Equals(v.kind, "Visualization", StringComparison.OrdinalIgnoreCase))
                            continue;

                        try
                        {
                            var inspect = InspectVisuBindings(v.name);
                            var bindings = (inspect?.bindings ?? new List<VisuBindingItem>())
                                .OrderBy(b => b?.elementHint ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                                .ThenBy(b => b?.propertyName ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                                .ThenBy(b => b?.expression ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                                .Select(b => (object)new Dictionary<string, object>(StringComparer.Ordinal)
                                {
                                    { "elementHint", b.elementHint ?? string.Empty },
                                    { "expression", b.expression ?? string.Empty },
                                    { "propertyName", b.propertyName ?? string.Empty }
                                })
                                .ToList();

                            var vars = (inspect?.uniqueVariables ?? new List<string>())
                                .OrderBy(x => x ?? string.Empty, StringComparer.OrdinalIgnoreCase)
                                .ToList();

                            var visuDoc = new Dictionary<string, object>(StringComparer.Ordinal)
                            {
                                { "bindingCount", inspect?.bindingCount ?? 0 },
                                { "bindings", bindings },
                                { "elementCount", inspect?.elementCount ?? 0 },
                                { "interfaceDeclaration", inspect?.interfaceDeclaration ?? string.Empty },
                                { "name", v.name },
                                { "path", v.path ?? string.Empty },
                                { "uniqueVariables", vars }
                            };

                            string safeFile = ProjectMetadataHelper.SanitizeMetaFileName(v.name);
                            metaFiles[$"_meta/visu/{safeFile}.json"] = ProjectMetadataHelper.SerializeDeterministicJson(visuDoc);
                        }
                        catch (Exception vex)
                        {
                            CodesysContext.LogToIde($"[Meta] visu/{v.name}.json skipped: {vex.Message}");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                CodesysContext.LogToIde($"[Meta] visu/*.json collection skipped: {ex.Message}");
            }

            return metaFiles;
        }

        private static void TrySyncProjectMetadataToMirrorInternal(string targetDir)
        {
            if (string.IsNullOrWhiteSpace(targetDir)) return;
            try
            {
                var metaFiles = CollectProjectMetadataFilesInternal();
                var res = ProjectMetadataHelper.SyncMetadataFiles(targetDir, metaFiles);
                if (res.created > 0 || res.updated > 0 || res.deleted > 0)
                {
                    CodesysContext.LogToIde($"[Meta → Disk] Sync completed: created={res.created}, updated={res.updated}, deleted={res.deleted}, unchanged={res.unchanged}");
                }
            }
            catch (Exception ex)
            {
                CodesysContext.LogToIde($"[Meta → Disk] Metadata sync failed: {ex.Message}");
            }
        }

        public static ProjectChangesResult GetProjectChanges(
            string scope = "working_tree",
            string baseRef = null,
            bool includeDiff = true,
            int maxDiffLines = 400)
        {
            string normalizedScope = ProjectMetadataHelper.NormalizeChangesScope(scope);

            string mirrorDir = SourceMirrorHelper.ActiveMirrorDirectory;
            if (string.IsNullOrWhiteSpace(mirrorDir))
            {
                string projPath = CodesysContext.RunOnPrimaryThread(() => CodesysContext.PrimaryProject?.path);
                if (!string.IsNullOrWhiteSpace(projPath))
                {
                    mirrorDir = SourceMirrorHelper.GetDefaultProjectMirrorDirectory(projPath);
                }
            }

            if (string.IsNullOrWhiteSpace(mirrorDir) || !Directory.Exists(Path.Combine(mirrorDir, ".git")))
            {
                return new ProjectChangesResult
                {
                    success = true,
                    scope = normalizedScope,
                    baseRef = string.IsNullOrWhiteSpace(baseRef) ? (normalizedScope == "commit" ? "HEAD~1" : "HEAD") : baseRef.Trim(),
                    mirrorDir = mirrorDir,
                    hasChanges = false,
                    totalChanged = 0,
                    message = "No .cds_mcp/src Git mirror repository is initialized yet for this project.",
                    hints = new List<string> { "Call sync_sources_to_disk or save_project to initialize the .cds_mcp/src Git mirror history." }
                };
            }

            if (normalizedScope == "commit")
            {
                return ProjectMetadataHelper.ComputeCommitRangeChanges(mirrorDir, baseRef, "HEAD", includeDiff, maxDiffLines);
            }

            string refToCompare = string.IsNullOrWhiteSpace(baseRef) ? "HEAD" : baseRef.Trim();
            ProjectMetadataHelper.TryGetGitHeadHash(mirrorDir, out string headHash);
            if (!ProjectMetadataHelper.TryReadGitTreeSnapshot(mirrorDir, refToCompare, out var baselineFiles, out string gitErr))
            {
                return new ProjectChangesResult
                {
                    success = true,
                    scope = normalizedScope,
                    baseRef = refToCompare,
                    headCommit = headHash,
                    mirrorDir = mirrorDir,
                    hasChanges = false,
                    totalChanged = 0,
                    message = $"Could not read baseline git snapshot for '{refToCompare}': {gitErr}",
                    hints = new List<string> { "Save the project once (save_project) to create the initial HEAD commit." }
                };
            }

            var liveFiles = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var liveBufferPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            CodesysContext.RunOnPrimaryThread(() =>
            {
                var treeObj = ResolveMirrorRootTreeObject(null);
                if (treeObj == null)
                    throw new InvalidOperationException("No active project open or could not resolve project tree.");

                var liveBuffers = CodesysEditorBufferHelper.CollectLiveEditorSnapshots();
                var items = new List<MirrorSourceItem>();
                CollectMirrorItems(treeObj, string.Empty, items, liveBuffers);

                // Collect baseline (persisted) names so we can accurately tag live_buffer sources
                var persistedByPath = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                if (liveBuffers != null && liveBuffers.Count > 0)
                {
                    var persistedItems = new List<MirrorSourceItem>();
                    CollectMirrorItems(treeObj, string.Empty, persistedItems, null);
                    foreach (var pi in persistedItems)
                    {
                        string rel = ProjectMetadataHelper.NormalizeRelativePath(pi.RelativePath + ".st");
                        persistedByPath[rel] = ProjectMetadataHelper.NormalizeLineEndings(SourceMirrorHelper.FormatStContent(pi));
                    }
                }

                foreach (var item in items)
                {
                    string rel = ProjectMetadataHelper.NormalizeRelativePath(item.RelativePath + ".st");
                    string formatted = ProjectMetadataHelper.NormalizeLineEndings(SourceMirrorHelper.FormatStContent(item));
                    liveFiles[rel] = formatted;
                    if (persistedByPath.TryGetValue(rel, out string persisted) &&
                        !string.Equals(persisted, formatted, StringComparison.Ordinal))
                    {
                        liveBufferPaths.Add(rel);
                    }
                }

                var metaFiles = CollectProjectMetadataFilesInternal();
                foreach (var kv in metaFiles)
                {
                    liveFiles[ProjectMetadataHelper.NormalizeRelativePath(kv.Key)] = ProjectMetadataHelper.NormalizeLineEndings(kv.Value);
                }
            }, 120000);

            return ProjectMetadataHelper.ComputeWorkingTreeChanges(
                baselineFiles,
                liveFiles,
                liveBufferPaths,
                includeDiff,
                maxDiffLines,
                normalizedScope,
                refToCompare,
                headHash,
                mirrorDir);
        }
    }
}
