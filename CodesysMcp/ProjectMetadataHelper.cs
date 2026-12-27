using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace CodesysMcp
{
    public class ProjectChangeItem
    {
        public string path { get; set; }
        public string category { get; set; } // "pou" | "task" | "library" | "device" | "visu" | "other"
        public string name { get; set; }
        public string status { get; set; } // "added" | "modified" | "deleted"
        public string source { get; set; } // "live_buffer" | "project_model" | "git"
        public int addedLines { get; set; }
        public int removedLines { get; set; }
        public string unifiedDiff { get; set; }
    }

    public class ProjectChangesResult
    {
        public bool success { get; set; }
        public string scope { get; set; }
        public string baseRef { get; set; }
        public string headCommit { get; set; }
        public string mirrorDir { get; set; }
        public bool hasChanges { get; set; }
        public int totalChanged { get; set; }
        public Dictionary<string, int> summaryByCategory { get; set; } = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public List<ProjectChangeItem> changes { get; set; } = new List<ProjectChangeItem>();
        public bool truncated { get; set; }
        public string message { get; set; }
        public List<string> hints { get; set; } = new List<string>();
    }

    /// <summary>
    /// Pure C# deterministic JSON serializer, incremental _meta/ mirror sync,
    /// and read-only Git diff aggregator for project-wide change tracking (#60).
    /// </summary>
    public static class ProjectMetadataHelper
    {
        public const string MetaFolderName = "_meta";
        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);

        public static string NormalizeRelativePath(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return string.Empty;
            return path.Trim().Replace('\\', '/').TrimStart('/');
        }

        public static string NormalizeLineEndings(string text)
        {
            return (text ?? string.Empty).Replace("\r\n", "\n").Replace("\r", "\n");
        }

        public static string SanitizeMetaFileName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "unnamed";
            var invalid = Path.GetInvalidFileNameChars();
            var sb = new StringBuilder(name.Length);
            foreach (char c in name.Trim())
            {
                if (c == '/' || c == '\\' || invalid.Contains(c))
                    sb.Append('_');
                else
                    sb.Append(c);
            }
            string cleaned = sb.ToString().Trim();
            return string.IsNullOrEmpty(cleaned) ? "unnamed" : cleaned;
        }

        public static string NormalizeChangesScope(string scope)
        {
            if (string.IsNullOrWhiteSpace(scope))
                return "working_tree";

            string norm = scope.Trim().ToLowerInvariant();
            if (norm == "working_tree" || norm == "since_last_save" || norm == "commit")
                return norm;

            throw new ArgumentException($"Invalid scope '{scope}'. Supported values: 'working_tree', 'since_last_save', 'commit'.", nameof(scope));
        }

        public static void ClassifyMirrorPath(string relativePath, out string category, out string objectName)
        {
            string norm = NormalizeRelativePath(relativePath);
            if (string.Equals(norm, "_meta/tasks.json", StringComparison.OrdinalIgnoreCase))
            {
                category = "task";
                objectName = "TaskConfiguration";
                return;
            }
            if (string.Equals(norm, "_meta/libraries.json", StringComparison.OrdinalIgnoreCase))
            {
                category = "library";
                objectName = "LibraryManager";
                return;
            }
            if (string.Equals(norm, "_meta/devices.json", StringComparison.OrdinalIgnoreCase))
            {
                category = "device";
                objectName = "DeviceTree";
                return;
            }
            if (norm.StartsWith("_meta/visu/", StringComparison.OrdinalIgnoreCase) &&
                norm.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            {
                category = "visu";
                objectName = Path.GetFileNameWithoutExtension(norm);
                return;
            }
            if (norm.EndsWith(".st", StringComparison.OrdinalIgnoreCase))
            {
                category = "pou";
                objectName = Path.GetFileNameWithoutExtension(norm);
                return;
            }

            category = "other";
            objectName = Path.GetFileName(norm);
        }

        public static string SerializeDeterministicJson(object value)
        {
            var sb = new StringBuilder();
            WriteJsonValue(sb, value, 0);
            sb.Append('\n');
            return sb.ToString();
        }

        private static void WriteJsonValue(StringBuilder sb, object value, int indent)
        {
            if (value == null)
            {
                sb.Append("null");
                return;
            }

            if (value is bool b)
            {
                sb.Append(b ? "true" : "false");
                return;
            }

            if (value is string s)
            {
                WriteJsonString(sb, s);
                return;
            }

            if (value is byte || value is sbyte || value is short || value is ushort ||
                value is int || value is uint || value is long || value is ulong)
            {
                sb.Append(Convert.ToString(value, CultureInfo.InvariantCulture));
                return;
            }

            if (value is float f)
            {
                sb.Append(float.IsNaN(f) || float.IsInfinity(f) ? "null" : f.ToString("R", CultureInfo.InvariantCulture));
                return;
            }

            if (value is double d)
            {
                sb.Append(double.IsNaN(d) || double.IsInfinity(d) ? "null" : d.ToString("R", CultureInfo.InvariantCulture));
                return;
            }

            if (value is decimal dec)
            {
                sb.Append(dec.ToString(CultureInfo.InvariantCulture));
                return;
            }

            if (value is IDictionary dict)
            {
                var keys = new List<string>();
                foreach (var k in dict.Keys)
                {
                    if (k != null) keys.Add(k.ToString());
                }
                keys.Sort(StringComparer.Ordinal);

                if (keys.Count == 0)
                {
                    sb.Append("{}");
                    return;
                }

                sb.Append("{\n");
                for (int i = 0; i < keys.Count; i++)
                {
                    string key = keys[i];
                    AppendIndent(sb, indent + 1);
                    WriteJsonString(sb, key);
                    sb.Append(": ");
                    WriteJsonValue(sb, dict[key], indent + 1);
                    if (i < keys.Count - 1) sb.Append(',');
                    sb.Append('\n');
                }
                AppendIndent(sb, indent);
                sb.Append('}');
                return;
            }

            if (value is IEnumerable enumerable)
            {
                var items = new List<object>();
                foreach (var item in enumerable) items.Add(item);

                if (items.Count == 0)
                {
                    sb.Append("[]");
                    return;
                }

                sb.Append("[\n");
                for (int i = 0; i < items.Count; i++)
                {
                    AppendIndent(sb, indent + 1);
                    WriteJsonValue(sb, items[i], indent + 1);
                    if (i < items.Count - 1) sb.Append(',');
                    sb.Append('\n');
                }
                AppendIndent(sb, indent);
                sb.Append(']');
                return;
            }

            WriteJsonString(sb, Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty);
        }

        private static void AppendIndent(StringBuilder sb, int level)
        {
            for (int i = 0; i < level; i++) sb.Append("  ");
        }

        private static void WriteJsonString(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20)
                            sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else
                            sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }

        public static MirrorSyncResult SyncMetadataFiles(string mirrorRoot, Dictionary<string, string> relativeMetaFiles)
        {
            if (string.IsNullOrWhiteSpace(mirrorRoot))
                throw new ArgumentException("Mirror root cannot be empty.", nameof(mirrorRoot));

            string fullRoot = Path.GetFullPath(mirrorRoot.Trim());
            string metaDir = Path.Combine(fullRoot, MetaFolderName);
            Directory.CreateDirectory(metaDir);

            var result = new MirrorSyncResult { mirrorDir = metaDir };
            var expectedFullPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (relativeMetaFiles != null)
            {
                foreach (var kv in relativeMetaFiles.OrderBy(x => x.Key, StringComparer.OrdinalIgnoreCase))
                {
                    string normRel = NormalizeRelativePath(kv.Key);
                    if (string.IsNullOrEmpty(normRel)) continue;

                    string fullPath = Path.GetFullPath(Path.Combine(fullRoot, normRel.Replace('/', Path.DirectorySeparatorChar)));
                    if (!fullPath.StartsWith(metaDir + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                        continue;

                    expectedFullPaths.Add(fullPath);
                    string dir = Path.GetDirectoryName(fullPath);
                    if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                        Directory.CreateDirectory(dir);

                    string normalizedContent = NormalizeLineEndings(kv.Value);
                    if (!File.Exists(fullPath))
                    {
                        File.WriteAllText(fullPath, normalizedContent, Utf8NoBom);
                        result.created++;
                        result.changedFiles.Add(normRel);
                    }
                    else
                    {
                        string existing = NormalizeLineEndings(File.ReadAllText(fullPath, Utf8NoBom));
                        if (!string.Equals(existing, normalizedContent, StringComparison.Ordinal))
                        {
                            File.WriteAllText(fullPath, normalizedContent, Utf8NoBom);
                            result.updated++;
                            result.changedFiles.Add(normRel);
                        }
                        else
                        {
                            result.unchanged++;
                        }
                    }
                }
            }

            // Prune stale .json files under _meta/ only (never touch .st files)
            foreach (string existingFile in Directory.GetFiles(metaDir, "*.json", SearchOption.AllDirectories))
            {
                string fullExisting = Path.GetFullPath(existingFile);
                if (!expectedFullPaths.Contains(fullExisting))
                {
                    try
                    {
                        File.Delete(fullExisting);
                        result.deleted++;
                        string rel = NormalizeRelativePath(fullExisting.Substring(fullRoot.Length));
                        result.changedFiles.Add(rel);
                    }
                    catch { }
                }
            }

            return result;
        }

        public static bool TryGetGitHeadHash(string repoDir, out string headHash)
        {
            return TryResolveGitRef(repoDir, "HEAD", out headHash);
        }

        public static bool TryResolveGitRef(string repoDir, string gitRef, out string resolvedHash)
        {
            resolvedHash = null;
            if (string.IsNullOrWhiteSpace(repoDir) || string.IsNullOrWhiteSpace(gitRef)) return false;
            if (!RunGitReadOnly(repoDir, $"rev-parse --short \"{gitRef.Trim()}\"", out string stdout, out _))
                return false;
            resolvedHash = (stdout ?? string.Empty).Trim();
            return !string.IsNullOrEmpty(resolvedHash);
        }

        public static bool TryReadGitTreeSnapshot(
            string repoDir,
            string gitRef,
            out Dictionary<string, string> files,
            out string error)
        {
            files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            error = null;
            if (string.IsNullOrWhiteSpace(repoDir) || !Directory.Exists(repoDir))
            {
                error = "Mirror repository directory does not exist.";
                return false;
            }

            string refName = string.IsNullOrWhiteSpace(gitRef) ? "HEAD" : gitRef.Trim();
            if (!RunGitReadOnly(repoDir, $"ls-tree -r --name-only \"{refName}\"", out string listOut, out string listErr))
            {
                error = string.IsNullOrWhiteSpace(listErr) ? $"git ls-tree failed for '{refName}'." : listErr.Trim();
                return false;
            }

            var paths = (listOut ?? string.Empty)
                .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(NormalizeRelativePath)
                .Where(p => p.EndsWith(".st", StringComparison.OrdinalIgnoreCase) ||
                            (p.StartsWith("_meta/", StringComparison.OrdinalIgnoreCase) && p.EndsWith(".json", StringComparison.OrdinalIgnoreCase)))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            foreach (var relPath in paths)
            {
                if (RunGitReadOnly(repoDir, $"show \"{refName}:{relPath}\"", out string content, out _))
                {
                    files[relPath] = NormalizeLineEndings(content);
                }
            }
            return true;
        }

        public static ProjectChangesResult ComputeWorkingTreeChanges(
            Dictionary<string, string> baselineFiles,
            Dictionary<string, string> liveFiles,
            HashSet<string> liveBufferPaths,
            bool includeDiff,
            int maxDiffLines,
            string scope = "working_tree",
            string baseRef = "HEAD",
            string headCommit = null,
            string mirrorDir = null)
        {
            int budget = ClampMaxDiffLines(maxDiffLines);
            int usedLines = 0;
            bool truncated = false;

            var baseMap = NormalizeMapKeys(baselineFiles);
            var liveMap = NormalizeMapKeys(liveFiles);
            var bufferSet = new HashSet<string>(
                (liveBufferPaths ?? Enumerable.Empty<string>()).Select(NormalizeRelativePath),
                StringComparer.OrdinalIgnoreCase);

            var allKeys = new HashSet<string>(baseMap.Keys, StringComparer.OrdinalIgnoreCase);
            allKeys.UnionWith(liveMap.Keys);

            var changes = new List<ProjectChangeItem>();
            var summary = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            foreach (string key in allKeys)
            {
                bool inBase = baseMap.TryGetValue(key, out string oldText);
                bool inLive = liveMap.TryGetValue(key, out string newText);
                oldText = NormalizeLineEndings(oldText);
                newText = NormalizeLineEndings(newText);

                string status;
                if (!inBase && inLive) status = "added";
                else if (inBase && !inLive) status = "deleted";
                else if (!string.Equals(oldText, newText, StringComparison.Ordinal)) status = "modified";
                else continue;

                ClassifyMirrorPath(key, out string category, out string objName);
                summary.TryGetValue(category, out int prev);
                summary[category] = prev + 1;

                string source = (inLive && bufferSet.Contains(key)) ? "live_buffer" : "project_model";
                string unified = DiffHelper.GenerateUnifiedDiff(oldText, newText, "a/" + key, "b/" + key);
                CountDiffLines(unified, out int added, out int removed);

                string diffOut = null;
                if (includeDiff && !string.IsNullOrEmpty(unified))
                {
                    if (!truncated)
                    {
                        diffOut = ApplyDiffLineBudget(unified, budget, ref usedLines, ref truncated);
                    }
                }

                changes.Add(new ProjectChangeItem
                {
                    path = key,
                    category = category,
                    name = objName,
                    status = status,
                    source = source,
                    addedLines = added,
                    removedLines = removed,
                    unifiedDiff = diffOut
                });
            }

            changes = changes
                .OrderBy(c => c.category, StringComparer.OrdinalIgnoreCase)
                .ThenBy(c => c.path, StringComparer.OrdinalIgnoreCase)
                .ToList();

            return new ProjectChangesResult
            {
                success = true,
                scope = scope,
                baseRef = baseRef,
                headCommit = headCommit,
                mirrorDir = mirrorDir,
                hasChanges = changes.Count > 0,
                totalChanged = changes.Count,
                summaryByCategory = summary,
                changes = changes,
                truncated = truncated,
                message = changes.Count == 0
                    ? $"No project changes detected relative to '{baseRef}'."
                    : $"Detected {changes.Count} changed item(s) relative to '{baseRef}'."
            };
        }

        public static ProjectChangesResult ComputeCommitRangeChanges(
            string repoDir,
            string baseRef,
            string targetRef,
            bool includeDiff,
            int maxDiffLines)
        {
            int budget = ClampMaxDiffLines(maxDiffLines);
            int usedLines = 0;
            bool truncated = false;

            string effectiveBase = string.IsNullOrWhiteSpace(baseRef) ? "HEAD~1" : baseRef.Trim();
            string effectiveTarget = string.IsNullOrWhiteSpace(targetRef) ? "HEAD" : targetRef.Trim();

            TryGetGitHeadHash(repoDir, out string headHash);
            if (!TryResolveGitRef(repoDir, effectiveBase, out _))
            {
                return new ProjectChangesResult
                {
                    success = true,
                    scope = "commit",
                    baseRef = effectiveBase,
                    headCommit = headHash,
                    mirrorDir = repoDir,
                    hasChanges = false,
                    totalChanged = 0,
                    message = $"Base git ref '{effectiveBase}' was not found in repository history.",
                    hints = new List<string> { "Create at least two saves/commits or pass an existing commit hash via 'base_ref'." }
                };
            }

            if (!RunGitReadOnly(repoDir, $"diff --name-status \"{effectiveBase}\" \"{effectiveTarget}\"", out string statusOut, out string statusErr))
            {
                throw new InvalidOperationException($"git diff --name-status failed: {statusErr}");
            }

            var changes = new List<ProjectChangeItem>();
            var summary = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            var lines = (statusOut ?? string.Empty).Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var rawLine in lines)
            {
                var parts = rawLine.Split('\t');
                if (parts.Length < 2) continue;

                string code = parts[0].Trim();
                string relPath = NormalizeRelativePath(parts.Length >= 3 ? parts[2] : parts[1]);
                if (!relPath.EndsWith(".st", StringComparison.OrdinalIgnoreCase) &&
                    !(relPath.StartsWith("_meta/", StringComparison.OrdinalIgnoreCase) && relPath.EndsWith(".json", StringComparison.OrdinalIgnoreCase)))
                    continue;

                string status = code.StartsWith("A", StringComparison.OrdinalIgnoreCase) ? "added"
                    : code.StartsWith("D", StringComparison.OrdinalIgnoreCase) ? "deleted"
                    : "modified";

                ClassifyMirrorPath(relPath, out string category, out string objName);
                summary.TryGetValue(category, out int prev);
                summary[category] = prev + 1;

                int added = 0;
                int removed = 0;
                string diffOut = null;

                if (RunGitReadOnly(repoDir, $"diff --unified=3 \"{effectiveBase}\" \"{effectiveTarget}\" -- \"{relPath}\"", out string rawDiff, out _))
                {
                    string normDiff = NormalizeLineEndings(rawDiff);
                    CountDiffLines(normDiff, out added, out removed);
                    if (includeDiff && !truncated && !string.IsNullOrEmpty(normDiff))
                    {
                        diffOut = ApplyDiffLineBudget(normDiff, budget, ref usedLines, ref truncated);
                    }
                }

                changes.Add(new ProjectChangeItem
                {
                    path = relPath,
                    category = category,
                    name = objName,
                    status = status,
                    source = "git",
                    addedLines = added,
                    removedLines = removed,
                    unifiedDiff = diffOut
                });
            }

            changes = changes
                .OrderBy(c => c.category, StringComparer.OrdinalIgnoreCase)
                .ThenBy(c => c.path, StringComparer.OrdinalIgnoreCase)
                .ToList();

            return new ProjectChangesResult
            {
                success = true,
                scope = "commit",
                baseRef = effectiveBase,
                headCommit = headHash,
                mirrorDir = repoDir,
                hasChanges = changes.Count > 0,
                totalChanged = changes.Count,
                summaryByCategory = summary,
                changes = changes,
                truncated = truncated,
                message = changes.Count == 0
                    ? $"No changes between '{effectiveBase}' and '{effectiveTarget}'."
                    : $"Found {changes.Count} changed item(s) between '{effectiveBase}' and '{effectiveTarget}'."
            };
        }

        private static Dictionary<string, string> NormalizeMapKeys(Dictionary<string, string> input)
        {
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (input == null) return result;
            foreach (var kv in input)
            {
                string key = NormalizeRelativePath(kv.Key);
                if (!string.IsNullOrEmpty(key)) result[key] = kv.Value;
            }
            return result;
        }

        private static int ClampMaxDiffLines(int maxDiffLines)
        {
            if (maxDiffLines <= 0) return 400;
            if (maxDiffLines < 20) return 20;
            if (maxDiffLines > 5000) return 5000;
            return maxDiffLines;
        }

        private static void CountDiffLines(string unifiedDiff, out int added, out int removed)
        {
            added = 0;
            removed = 0;
            if (string.IsNullOrEmpty(unifiedDiff)) return;

            using (var reader = new StringReader(unifiedDiff))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (line.StartsWith("+", StringComparison.Ordinal) && !line.StartsWith("+++", StringComparison.Ordinal))
                        added++;
                    else if (line.StartsWith("-", StringComparison.Ordinal) && !line.StartsWith("---", StringComparison.Ordinal))
                        removed++;
                }
            }
        }

        private static string ApplyDiffLineBudget(string unifiedDiff, int budget, ref int usedLines, ref bool truncated)
        {
            var lines = NormalizeLineEndings(unifiedDiff).Split('\n');
            int remaining = budget - usedLines;
            if (remaining <= 0)
            {
                truncated = true;
                return null;
            }

            if (lines.Length <= remaining)
            {
                usedLines += lines.Length;
                return string.Join("\n", lines);
            }

            truncated = true;
            usedLines = budget;
            return string.Join("\n", lines.Take(remaining)) + "\n... (truncated)";
        }

        private static bool RunGitReadOnly(string workingDir, string arguments, out string stdout, out string stderr, int timeoutMs = 10000)
        {
            stdout = string.Empty;
            stderr = string.Empty;
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "git",
                    Arguments = arguments,
                    WorkingDirectory = workingDir,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardOutputEncoding = Utf8NoBom,
                    StandardErrorEncoding = Utf8NoBom
                };

                using (var proc = Process.Start(psi))
                {
                    if (proc == null) return false;
                    var errSb = new StringBuilder();
                    proc.ErrorDataReceived += (s, e) => { if (e.Data != null) errSb.AppendLine(e.Data); };
                    proc.BeginErrorReadLine();
                    stdout = proc.StandardOutput.ReadToEnd();
                    if (!proc.WaitForExit(timeoutMs))
                    {
                        try { proc.Kill(); } catch { }
                        stderr = "git timed out";
                        return false;
                    }
                    stderr = errSb.ToString();
                    return proc.ExitCode == 0;
                }
            }
            catch (Exception ex)
            {
                stderr = ex.Message;
                return false;
            }
        }
    }
}
