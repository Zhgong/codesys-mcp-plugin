using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using _3S.CoDeSys.ScriptEngine;
using _3S.CoDeSys.ScriptEngine.BasicFunctionality;

namespace CodesysMcp
{
    public class ArchiveCategoryInfo
    {
        public string key { get; set; }
        public string name { get; set; }
        public string description { get; set; }
        public string guid { get; set; }
        public bool selectedByDefault { get; set; }
    }

    public class SaveProjectArchiveResult
    {
        public bool success { get; set; }
        public string outputPath { get; set; }
        public long fileSizeBytes { get; set; }
        public int entryCount { get; set; }
        public List<string> sampleEntries { get; set; } = new List<string>();
        public string comment { get; set; }
        public List<string> selectedCategories { get; set; } = new List<string>();
        public List<ArchiveCategoryInfo> availableCategories { get; set; } = new List<ArchiveCategoryInfo>();
        public int additionalFilesCount { get; set; }
        public string message { get; set; }
        public List<string> hints { get; set; } = new List<string>();
    }

    public class ExtractProjectArchiveResult
    {
        public bool success { get; set; }
        public string archivePath { get; set; }
        public string targetDir { get; set; }
        public string projectPath { get; set; }
        public string projectName { get; set; }
        public string activeApplication { get; set; }
        public int extractedFileCount { get; set; }
        public bool opened { get; set; }
        public bool installedBundledItems { get; set; }
        public string message { get; set; }
        public List<string> hints { get; set; } = new List<string>();
    }

    public static partial class CodesysOperations
    {
        private static readonly string[] KnownArchiveCategoryKeys =
        {
            "libraries",
            "devices",
            "compileinfo",
            "options",
            "fdt",
            "images",
            "bootproject",
            "libraryprofile",
            "visualstyles",
            "visualprofile",
            "visuextensions"
        };

        public static string NormalizeArchiveOutputPath(string outputPath)
        {
            if (string.IsNullOrWhiteSpace(outputPath))
            {
                throw new ArgumentException("Parameter 'output_path' is required.");
            }

            string trimmed = outputPath.Trim();
            if (!trimmed.EndsWith(".projectarchive", StringComparison.OrdinalIgnoreCase))
            {
                trimmed += ".projectarchive";
            }
            return trimmed;
        }

        private static bool CategoryMatchesToken(ArchiveCategoryInfo cat, string token)
        {
            if (cat == null || string.IsNullOrWhiteSpace(token)) return false;
            string t = token.Trim();
            string tGuid = t.Trim('{', '}');

            if (!string.IsNullOrEmpty(cat.key) && string.Equals(cat.key.Trim(), t, StringComparison.OrdinalIgnoreCase))
                return true;
            if (!string.IsNullOrEmpty(cat.name) && string.Equals(cat.name.Trim(), t, StringComparison.OrdinalIgnoreCase))
                return true;
            if (!string.IsNullOrEmpty(cat.guid) && string.Equals(cat.guid.Trim().Trim('{', '}'), tGuid, StringComparison.OrdinalIgnoreCase))
                return true;

            return false;
        }

        public static List<ArchiveCategoryInfo> ResolveArchiveCategorySelection(
            IList<ArchiveCategoryInfo> available,
            IEnumerable<string> includeCategories,
            IEnumerable<string> excludeCategories)
        {
            var avail = available ?? new List<ArchiveCategoryInfo>();
            var includeList = includeCategories?.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim()).ToList();
            var excludeList = excludeCategories?.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim()).ToList();

            if (avail.Count == 0)
            {
                if (includeList != null && includeList.Count > 0 &&
                    !includeList.All(t => string.Equals(t, "none", StringComparison.OrdinalIgnoreCase) ||
                                          string.Equals(t, "default", StringComparison.OrdinalIgnoreCase)))
                {
                    throw new ArgumentException("Archive categories are not available in this CODESYS context.");
                }
                return new List<ArchiveCategoryInfo>();
            }

            var selected = new List<ArchiveCategoryInfo>();
            void AddUnique(ArchiveCategoryInfo item)
            {
                if (item == null) return;
                if (!selected.Any(x => ReferenceEquals(x, item) ||
                    (!string.IsNullOrEmpty(x.guid) && string.Equals(x.guid, item.guid, StringComparison.OrdinalIgnoreCase))))
                {
                    selected.Add(item);
                }
            }

            if (includeList == null)
            {
                foreach (var c in avail)
                {
                    if (c != null && c.selectedByDefault) AddUnique(c);
                }
            }
            else
            {
                foreach (var token in includeList)
                {
                    if (string.Equals(token, "all", StringComparison.OrdinalIgnoreCase))
                    {
                        foreach (var c in avail) AddUnique(c);
                    }
                    else if (string.Equals(token, "default", StringComparison.OrdinalIgnoreCase))
                    {
                        foreach (var c in avail)
                        {
                            if (c != null && c.selectedByDefault) AddUnique(c);
                        }
                    }
                    else if (string.Equals(token, "none", StringComparison.OrdinalIgnoreCase))
                    {
                        // no-op
                    }
                    else
                    {
                        var match = avail.FirstOrDefault(c => CategoryMatchesToken(c, token));
                        if (match == null)
                        {
                            string validKeys = string.Join(", ", avail.Select(c => c.key ?? c.name).Where(s => !string.IsNullOrEmpty(s)));
                            throw new ArgumentException($"Unknown archive category '{token}' in include_categories. Available: [{validKeys}].");
                        }
                        AddUnique(match);
                    }
                }
            }

            if (excludeList != null)
            {
                foreach (var token in excludeList)
                {
                    var match = avail.FirstOrDefault(c => CategoryMatchesToken(c, token));
                    if (match == null)
                    {
                        string validKeys = string.Join(", ", avail.Select(c => c.key ?? c.name).Where(s => !string.IsNullOrEmpty(s)));
                        throw new ArgumentException($"Unknown archive category '{token}' in exclude_categories. Available: [{validKeys}].");
                    }
                    selected.RemoveAll(x => ReferenceEquals(x, match) ||
                        (!string.IsNullOrEmpty(x.guid) && string.Equals(x.guid, match.guid, StringComparison.OrdinalIgnoreCase)));
                }
            }

            return selected;
        }

        public static int CountZipEntriesAndSamples(string archivePath, int maxSamples, out List<string> sampleEntries)
        {
            sampleEntries = new List<string>();
            if (string.IsNullOrWhiteSpace(archivePath) || !File.Exists(archivePath)) return 0;

            try
            {
                using (var zip = ZipFile.OpenRead(archivePath))
                {
                    int count = zip.Entries.Count;
                    int limit = Math.Max(0, maxSamples);
                    for (int i = 0; i < count && i < limit; i++)
                    {
                        sampleEntries.Add(zip.Entries[i].FullName);
                    }
                    return count;
                }
            }
            catch
            {
                return 0;
            }
        }

        private static string TryFindProjectEntryNameInArchive(string archivePath)
        {
            try
            {
                using (var zip = ZipFile.OpenRead(archivePath))
                {
                    foreach (var entry in zip.Entries)
                    {
                        string fn = entry.FullName;
                        if (string.IsNullOrEmpty(fn)) continue;
                        if (fn.IndexOf('/') < 0 && fn.IndexOf('\\') < 0 &&
                            fn.EndsWith(".project", StringComparison.OrdinalIgnoreCase))
                        {
                            return fn;
                        }
                    }
                }
            }
            catch { }
            return null;
        }

        private static void CollectAvailableArchiveCategories(
            IScriptProjectArchiveCategories catsObj,
            out List<ArchiveCategoryInfo> infos,
            out Dictionary<ArchiveCategoryInfo, IScriptProjectArchiveCategory> map)
        {
            var localInfos = new List<ArchiveCategoryInfo>();
            var localMap = new Dictionary<ArchiveCategoryInfo, IScriptProjectArchiveCategory>();
            infos = localInfos;
            map = localMap;
            if (catsObj == null) return;

            var seenGuids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var ct = catsObj.GetType();

            void Register(string key, IScriptProjectArchiveCategory cat)
            {
                if (cat == null) return;
                string guidStr = string.Empty;
                try { guidStr = cat.guid.ToString(); } catch { }
                if (!string.IsNullOrEmpty(guidStr) && seenGuids.Contains(guidStr)) return;
                if (!string.IsNullOrEmpty(guidStr)) seenGuids.Add(guidStr);

                string catName = null;
                string catDesc = null;
                bool selDef = false;
                try { catName = cat.name; } catch { }
                try { catDesc = cat.description; } catch { }
                try { selDef = cat.selected_by_default; } catch { }

                var info = new ArchiveCategoryInfo
                {
                    key = !string.IsNullOrWhiteSpace(key) ? key : (catName ?? guidStr),
                    name = catName,
                    description = catDesc,
                    guid = guidStr,
                    selectedByDefault = selDef
                };
                localInfos.Add(info);
                localMap[info] = cat;
            }

            foreach (string key in KnownArchiveCategoryKeys)
            {
                try
                {
                    var prop = ct.GetProperty(key, BindingFlags.Public | BindingFlags.Instance);
                    if (prop != null)
                    {
                        var cat = prop.GetValue(catsObj, null) as IScriptProjectArchiveCategory;
                        Register(key, cat);
                    }
                }
                catch { }
            }

            try
            {
                if (catsObj is IEnumerable enumerable)
                {
                    foreach (var obj in enumerable)
                    {
                        if (obj is IScriptProjectArchiveCategory cat)
                        {
                            Register(null, cat);
                        }
                    }
                }
            }
            catch { }
        }

        public static SaveProjectArchiveResult SaveProjectArchive(
            string outputPath,
            string comment = null,
            IEnumerable<string> additionalFiles = null,
            IEnumerable<string> includeCategories = null,
            IEnumerable<string> excludeCategories = null,
            bool saveBeforeArchive = false)
        {
            string targetPath = NormalizeArchiveOutputPath(outputPath);
            var addFiles = additionalFiles?
                .Where(f => !string.IsNullOrWhiteSpace(f))
                .Select(f => f.Trim())
                .ToArray() ?? Array.Empty<string>();

            foreach (var f in addFiles)
            {
                if (!File.Exists(f))
                {
                    throw new FileNotFoundException($"Additional archive file not found: '{f}'.", f);
                }
            }

            return CodesysContext.RunOnPrimaryThread(() =>
            {
                var proj = CodesysContext.PrimaryProject;
                if (proj == null)
                {
                    throw new InvalidOperationException("No active CODESYS project is currently open.");
                }

                string dir = Path.GetDirectoryName(targetPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                if (saveBeforeArchive)
                {
                    proj.save();
                }

                var catsObj = CodesysContext.ResolveArchiveCategories();
                CollectAvailableArchiveCategories(catsObj, out var availInfos, out var catMap);
                var selectedInfos = ResolveArchiveCategorySelection(availInfos, includeCategories, excludeCategories);
                var selectedCats = selectedInfos
                    .Where(i => catMap.ContainsKey(i))
                    .Select(i => catMap[i])
                    .ToArray();

                using (new DeviceLogonWatchdog(DeviceLogonWatchdog.GetCurrentThreadId(), null, null, confirmGenericPrompts: true))
                {
                    if (proj is IScriptProject8 proj8 && catsObj != null)
                    {
                        proj8.save_archive(targetPath, comment ?? string.Empty, addFiles, (IEnumerable<IScriptProjectArchiveCategory>)selectedCats);
                    }
                    else if (includeCategories == null && excludeCategories == null &&
                             string.IsNullOrEmpty(comment) && addFiles.Length == 0)
                    {
                        proj.save_archive(targetPath);
                    }
                    else
                    {
                        throw new InvalidOperationException(
                            "Project does not expose IScriptProject8.save_archive or ArchiveCategories could not be resolved for filtered/commented archiving.");
                    }
                }

                if (!File.Exists(targetPath))
                {
                    throw new IOException($"CODESYS save_archive completed but output file was not found at '{targetPath}'.");
                }

                long fileSize = new FileInfo(targetPath).Length;
                int entryCount = CountZipEntriesAndSamples(targetPath, 20, out var sampleEntries);

                var hints = new List<string>
                {
                    "Call extract_project_archive(archive_path=\"...\", target_dir=\"...\") followed by compile_project() to verify round-trip buildability."
                };

                return new SaveProjectArchiveResult
                {
                    success = true,
                    outputPath = targetPath,
                    fileSizeBytes = fileSize,
                    entryCount = entryCount,
                    sampleEntries = sampleEntries,
                    comment = comment ?? string.Empty,
                    selectedCategories = selectedInfos.Select(c => c.key).ToList(),
                    availableCategories = availInfos,
                    additionalFilesCount = addFiles.Length,
                    message = $"Saved project archive '{targetPath}' ({fileSize} bytes, {entryCount} entries, {selectedInfos.Count} categories).",
                    hints = McpFeedbackHelper.TrimHints(hints).ToList()
                };
            }, 180000);
        }

        private static bool IsCodesysGuidCategoryEntry(string normalizedEntryPath)
        {
            if (string.IsNullOrEmpty(normalizedEntryPath)) return false;
            int slashIdx = normalizedEntryPath.IndexOf('/');
            if (slashIdx <= 0) return false;
            string topSegment = normalizedEntryPath.Substring(0, slashIdx);
            return topSegment.Length >= 3 && topSegment.StartsWith("{", StringComparison.Ordinal) && topSegment.EndsWith("}", StringComparison.Ordinal);
        }

        public static string ExtractProjectFilesFromArchiveZip(
            string archivePath,
            string targetDir,
            bool overwrite,
            out int extractedFileCount)
        {
            extractedFileCount = 0;
            if (string.IsNullOrWhiteSpace(archivePath))
                throw new ArgumentException("Parameter 'archive_path' is required.");
            if (string.IsNullOrWhiteSpace(targetDir))
                throw new ArgumentException("Parameter 'target_dir' is required.");

            string fullTargetDir = Path.GetFullPath(targetDir.Trim());
            if (!Directory.Exists(fullTargetDir))
            {
                Directory.CreateDirectory(fullTargetDir);
            }

            string targetPrefix = fullTargetDir.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal)
                ? fullTargetDir
                : fullTargetDir + Path.DirectorySeparatorChar;

            string extractedProjectPath = null;
            using (var zip = ZipFile.OpenRead(archivePath))
            {
                var rootProjectEntry = zip.Entries.FirstOrDefault(e =>
                {
                    string norm = (e.FullName ?? string.Empty).Replace('\\', '/');
                    return !string.IsNullOrEmpty(e.Name) &&
                           norm.IndexOf('/') < 0 &&
                           norm.EndsWith(".project", StringComparison.OrdinalIgnoreCase);
                });

                if (rootProjectEntry == null)
                {
                    throw new InvalidDataException($"Archive '{archivePath}' does not contain a root .project file.");
                }

                foreach (var entry in zip.Entries)
                {
                    if (string.IsNullOrEmpty(entry.Name)) continue; // directory entry
                    string norm = (entry.FullName ?? string.Empty).Replace('\\', '/').TrimStart('/');
                    if (IsCodesysGuidCategoryEntry(norm)) continue; // skip repository payload categories

                    string relPath = norm.Replace('/', Path.DirectorySeparatorChar);
                    string destPath = Path.GetFullPath(Path.Combine(fullTargetDir, relPath));
                    if (!destPath.StartsWith(targetPrefix, StringComparison.OrdinalIgnoreCase))
                    {
                        throw new InvalidDataException($"Unsafe archive entry path rejected: '{entry.FullName}'.");
                    }

                    if (File.Exists(destPath) && !overwrite)
                    {
                        throw new IOException($"Destination file already exists and overwrite=false: '{destPath}'.");
                    }

                    string destDir = Path.GetDirectoryName(destPath);
                    if (!string.IsNullOrEmpty(destDir) && !Directory.Exists(destDir))
                    {
                        Directory.CreateDirectory(destDir);
                    }

                    entry.ExtractToFile(destPath, overwrite);
                    extractedFileCount++;

                    if (ReferenceEquals(entry, rootProjectEntry))
                    {
                        extractedProjectPath = destPath;
                    }
                }
            }

            if (string.IsNullOrEmpty(extractedProjectPath) || !File.Exists(extractedProjectPath))
            {
                throw new IOException($"Failed to extract root .project file from '{archivePath}'.");
            }

            return extractedProjectPath;
        }

        public static ExtractProjectArchiveResult ExtractProjectArchive(
            string archivePath,
            string targetDir,
            bool overwrite = true,
            bool closeExisting = true,
            string password = null,
            bool openProject = true,
            bool installBundledItems = false)
        {
            if (string.IsNullOrWhiteSpace(archivePath))
            {
                throw new ArgumentException("Parameter 'archive_path' is required.");
            }
            string trimmedArchive = archivePath.Trim();
            if (!File.Exists(trimmedArchive))
            {
                throw new FileNotFoundException($"Project archive not found: '{trimmedArchive}'.", trimmedArchive);
            }
            if (string.IsNullOrWhiteSpace(targetDir))
            {
                throw new ArgumentException("Parameter 'target_dir' is required.");
            }
            string trimmedTarget = targetDir.Trim();

            if (!installBundledItems)
            {
                string targetDirOnly = trimmedTarget.EndsWith(".project", StringComparison.OrdinalIgnoreCase)
                    ? (Path.GetDirectoryName(trimmedTarget) ?? ".")
                    : trimmedTarget;

                string extractedProjectPath = ExtractProjectFilesFromArchiveZip(trimmedArchive, targetDirOnly, overwrite, out int extractedCount);
                if (trimmedTarget.EndsWith(".project", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(Path.GetFullPath(extractedProjectPath), Path.GetFullPath(trimmedTarget), StringComparison.OrdinalIgnoreCase))
                {
                    if (File.Exists(trimmedTarget) && !overwrite)
                    {
                        throw new IOException($"Destination file already exists and overwrite=false: '{trimmedTarget}'.");
                    }
                    File.Copy(extractedProjectPath, trimmedTarget, overwrite);
                    extractedProjectPath = trimmedTarget;
                }

                if (!openProject)
                {
                    return new ExtractProjectArchiveResult
                    {
                        success = true,
                        archivePath = trimmedArchive,
                        targetDir = targetDirOnly,
                        projectPath = extractedProjectPath,
                        projectName = Path.GetFileName(extractedProjectPath),
                        extractedFileCount = extractedCount,
                        opened = false,
                        installedBundledItems = false,
                        message = $"Extracted {extractedCount} project file(s) from '{trimmedArchive}' to '{targetDirOnly}' (skipped bundled repository items; project not opened).",
                        hints = McpFeedbackHelper.TrimHints(new List<string>
                        {
                            "Pass install_bundled_items=true on a clean machine to install bundled libraries/devices via CODESYS open_archive."
                        }).ToList()
                    };
                }

                if (closeExisting)
                {
                    CloseProject();
                }

                return CodesysContext.RunOnPrimaryThread(() =>
                {
                    if (CodesysContext.Projects == null)
                    {
                        throw new InvalidOperationException("CodesysContext.Projects is not initialized.");
                    }

                    using (new DeviceLogonWatchdog(DeviceLogonWatchdog.GetCurrentThreadId(), null, null, confirmGenericPrompts: true))
                    {
                        CodesysContext.Projects.open(extractedProjectPath);
                    }

                    _snapshots.Clear();
                    _projectBaselines.Clear();
                    CodesysOnlineHelper.ClearDutMembersCache();
                    _autoBoundProjectPath = null;

                    var info = GetProjectInfo();
                    try { TryCaptureBaselineSnapshot(info?.path ?? extractedProjectPath, out _, out _); } catch { }
                    try { EnsureDefaultMirrorForOpenProjectInternal(); } catch { }
                    try { InstanceRegistry.UpdateProject(System.Diagnostics.Process.GetCurrentProcess().Id, info?.name, info?.path); } catch { }
                    CodesysIdeUiHelper.EnsureIndicatorVisible();

                    string finalProjPath = info?.path ?? extractedProjectPath;
                    return new ExtractProjectArchiveResult
                    {
                        success = true,
                        archivePath = trimmedArchive,
                        targetDir = targetDirOnly,
                        projectPath = finalProjPath,
                        projectName = info?.name ?? Path.GetFileName(finalProjPath),
                        activeApplication = info?.activeApplication,
                        extractedFileCount = extractedCount,
                        opened = true,
                        installedBundledItems = false,
                        message = $"Extracted {extractedCount} project file(s) from '{trimmedArchive}' to '{finalProjPath}' and opened it (fast mode; skipped reinstalling bundled repository items).",
                        hints = McpFeedbackHelper.TrimHints(new List<string>
                        {
                            "Call compile_project() to verify the extracted project compiles cleanly."
                        }).ToList()
                    };
                }, 180000);
            }

            if (closeExisting)
            {
                CloseProject();
            }

            return CodesysContext.RunOnPrimaryThread(() =>
            {
                if (CodesysContext.Projects == null)
                {
                    throw new InvalidOperationException("CodesysContext.Projects is not initialized.");
                }

                string targetProjectPath;
                string resolvedDir;
                if (trimmedTarget.EndsWith(".project", StringComparison.OrdinalIgnoreCase))
                {
                    targetProjectPath = trimmedTarget;
                    resolvedDir = Path.GetDirectoryName(targetProjectPath);
                }
                else
                {
                    resolvedDir = trimmedTarget;
                    string entryProjName = TryFindProjectEntryNameInArchive(trimmedArchive);
                    string projFileName = !string.IsNullOrEmpty(entryProjName)
                        ? entryProjName
                        : (Path.GetFileNameWithoutExtension(trimmedArchive) + ".project");
                    targetProjectPath = Path.Combine(resolvedDir, projFileName);
                }

                if (!string.IsNullOrEmpty(resolvedDir) && !Directory.Exists(resolvedDir))
                {
                    Directory.CreateDirectory(resolvedDir);
                }

                using (new DeviceLogonWatchdog(DeviceLogonWatchdog.GetCurrentThreadId(), null, null, confirmGenericPrompts: true))
                {
                    CodesysContext.Projects.open_archive(
                        trimmedArchive,
                        targetProjectPath,
                        overwrite,
                        password ?? string.Empty);
                }

                _snapshots.Clear();
                _projectBaselines.Clear();
                CodesysOnlineHelper.ClearDutMembersCache();
                _autoBoundProjectPath = null;

                var info = GetProjectInfo();
                try { TryCaptureBaselineSnapshot(info?.path ?? targetProjectPath, out _, out _); } catch { }
                try { EnsureDefaultMirrorForOpenProjectInternal(); } catch { }
                try { InstanceRegistry.UpdateProject(System.Diagnostics.Process.GetCurrentProcess().Id, info?.name, info?.path); } catch { }
                CodesysIdeUiHelper.EnsureIndicatorVisible();

                string finalProjPath = info?.path ?? targetProjectPath;
                return new ExtractProjectArchiveResult
                {
                    success = true,
                    archivePath = trimmedArchive,
                    targetDir = resolvedDir,
                    projectPath = finalProjPath,
                    projectName = info?.name ?? Path.GetFileName(finalProjPath),
                    activeApplication = info?.activeApplication,
                    extractedFileCount = 0,
                    opened = true,
                    installedBundledItems = true,
                    message = $"Extracted archive '{trimmedArchive}' to '{finalProjPath}' (installed bundled repository items) and opened it.",
                    hints = McpFeedbackHelper.TrimHints(new List<string>
                    {
                        "Call compile_project() to verify the extracted project compiles cleanly."
                    }).ToList()
                };
            }, 300000);
        }
    }
}
