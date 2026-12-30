using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;

namespace CodesysMcp
{
    public class LibDocInstallInfo
    {
        public bool installed { get; set; }
        public bool skipped { get; set; }
        public string sourcePath { get; set; }
        public string sourceMode { get; set; }
        public string layoutMode { get; set; }
        public string targetPath { get; set; }
        public int fileCount { get; set; }
        public string message { get; set; }
    }

    public static partial class CodesysOperations
    {
        public const string DefaultLibDocCulture = "Default";
        public const string LibDocManifestFileName = "manifest.json";

        private static readonly HashSet<string> SupportedLibDocArchiveExtensions =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".lmd", ".zip" };

        private sealed class ValidatedLibDocSource
        {
            public string SourcePath { get; set; }
            public string SourceMode { get; set; } // "folder" or "archive"
            public string LayoutMode { get; set; } // "default_culture" or "multi_culture"
        }

        public static void ValidateLibDocSource(string sourcePath)
        {
            InspectLibDocSource(sourcePath);
        }

        private static ValidatedLibDocSource InspectLibDocSource(string sourcePath)
        {
            if (string.IsNullOrWhiteSpace(sourcePath))
                throw new ArgumentException("libdoc_path cannot be empty or whitespace.");

            string trimmed = sourcePath.Trim();

            if (Directory.Exists(trimmed))
            {
                string layout = DetectFolderLibDocLayout(trimmed);
                return new ValidatedLibDocSource
                {
                    SourcePath = trimmed,
                    SourceMode = "folder",
                    LayoutMode = layout
                };
            }

            if (File.Exists(trimmed))
            {
                string ext = Path.GetExtension(trimmed);
                if (!SupportedLibDocArchiveExtensions.Contains(ext))
                {
                    throw new ArgumentException(
                        $"Invalid libdoc_path archive extension '{ext}' for '{trimmed}'. Expected a LibDoc directory or a '.lmd'/'.zip' archive.");
                }

                string layout = ValidateAndDetectArchiveLibDocLayout(trimmed);
                return new ValidatedLibDocSource
                {
                    SourcePath = trimmed,
                    SourceMode = "archive",
                    LayoutMode = layout
                };
            }

            throw new FileNotFoundException($"LibDoc source path not found: '{trimmed}'.");
        }

        private static string DetectFolderLibDocLayout(string folderPath)
        {
            bool rootHasDoc = HasLibDocMarkers(folderPath);
            string defaultDir = Path.Combine(folderPath, DefaultLibDocCulture);
            bool defaultSubHasDoc = Directory.Exists(defaultDir) && HasLibDocMarkers(defaultDir);

            if (defaultSubHasDoc && !rootHasDoc)
                return "multi_culture";

            if (rootHasDoc)
                return "default_culture";

            if (defaultSubHasDoc)
                return "multi_culture";

            throw new ArgumentException(
                $"LibDoc folder '{folderPath}' does not contain '{LibDocManifestFileName}', 'index.html', or any '*.html' file (nor a '{DefaultLibDocCulture}' subfolder with them).");
        }

        private static bool HasLibDocMarkers(string dir)
        {
            if (File.Exists(Path.Combine(dir, LibDocManifestFileName)))
                return true;
            if (File.Exists(Path.Combine(dir, "index.html")))
                return true;
            return Directory.EnumerateFiles(dir, "*.html", SearchOption.TopDirectoryOnly).Any();
        }

        private static string ValidateAndDetectArchiveLibDocLayout(string archivePath)
        {
            using (var zip = ZipFile.OpenRead(archivePath))
            {
                int fileEntries = 0;
                bool hasRootManifest = false;
                bool hasDefaultPrefix = false;
                string fakeRoot = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "__cds_libdoc_validate__"));
                string fakeRootWithSep = fakeRoot.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal)
                    ? fakeRoot
                    : fakeRoot + Path.DirectorySeparatorChar;

                foreach (var entry in zip.Entries)
                {
                    string rawName = entry.FullName ?? string.Empty;
                    ValidateZipEntryPathSafety(rawName, fakeRoot, fakeRootWithSep);

                    if (IsDirectoryEntry(entry))
                        continue;

                    fileEntries++;
                    string normalized = rawName.Replace('\\', '/').TrimStart('/');
                    if (string.Equals(normalized, LibDocManifestFileName, StringComparison.OrdinalIgnoreCase))
                        hasRootManifest = true;

                    if (normalized.StartsWith(DefaultLibDocCulture + "/", StringComparison.OrdinalIgnoreCase))
                        hasDefaultPrefix = true;
                }

                if (fileEntries == 0)
                    throw new ArgumentException($"LibDoc archive '{archivePath}' contains no files.");

                return (!hasRootManifest && hasDefaultPrefix) ? "multi_culture" : "default_culture";
            }
        }

        private static bool IsDirectoryEntry(ZipArchiveEntry entry)
        {
            string name = entry.FullName ?? string.Empty;
            return name.EndsWith("/", StringComparison.Ordinal) ||
                   name.EndsWith("\\", StringComparison.Ordinal) ||
                   string.IsNullOrEmpty(entry.Name);
        }

        private static string ValidateZipEntryPathSafety(string rawEntryName, string targetRootFull, string targetRootWithSep)
        {
            if (string.IsNullOrEmpty(rawEntryName))
                throw new InvalidOperationException("Archive contains an empty entry path.");

            string normalized = rawEntryName.Replace('\\', '/');
            if (Path.IsPathRooted(rawEntryName) ||
                normalized.StartsWith("/", StringComparison.Ordinal) ||
                (normalized.Length >= 2 && normalized[1] == ':'))
            {
                throw new InvalidOperationException($"Unsafe archive entry path (rooted path rejected): '{rawEntryName}'.");
            }

            var segments = normalized.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var seg in segments)
            {
                if (seg == "..")
                    throw new InvalidOperationException($"Unsafe archive entry path (Zip Slip rejected): '{rawEntryName}'.");
            }

            string combined = Path.GetFullPath(Path.Combine(targetRootFull, normalized.Replace('/', Path.DirectorySeparatorChar)));
            if (!combined.StartsWith(targetRootWithSep, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(combined, targetRootFull, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"Unsafe archive entry path escapes destination directory: '{rawEntryName}'.");
            }

            return combined;
        }

        private static void ValidatePathSegment(string value, string label)
        {
            if (string.IsNullOrWhiteSpace(value))
                throw new ArgumentException($"Cannot determine LibDoc target path: library '{label}' is empty.");

            if (value == "." || value == ".." || value.Contains("..") ||
                value.IndexOf('/') >= 0 || value.IndexOf('\\') >= 0)
            {
                throw new ArgumentException($"Invalid library '{label}' segment for LibDoc path: '{value}'.");
            }

            char[] invalid = Path.GetInvalidFileNameChars();
            if (value.IndexOfAny(invalid) >= 0)
            {
                throw new ArgumentException($"Invalid characters in library '{label}' segment for LibDoc path: '{value}'.");
            }
        }

        public static string ResolveLibDocRepositoryRoot(string libDocRootOverride = null)
        {
            if (!string.IsNullOrWhiteSpace(libDocRootOverride))
                return libDocRootOverride.Trim();

            try
            {
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    Type dpType = null;
                    try
                    {
                        dpType = asm.GetType("_3S.CoDeSys.LibManObject.DocumentationProvider", false);
                    }
                    catch
                    {
                        continue;
                    }

                    if (dpType == null)
                        continue;

                    var prop = dpType.GetProperty("RepositoryLocation", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                    if (prop == null)
                        continue;

                    var loc = prop.GetValue(null, null) as string;
                    if (!string.IsNullOrWhiteSpace(loc))
                        return loc.Trim();
                }
            }
            catch
            {
                // Fall back to standard ProgramData path.
            }

            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                "CODESYS",
                "LibDoc");
        }

        public static LibDocInstallInfo InstallLibDocArtifact(
            string sourcePath,
            string company,
            string title,
            string version,
            bool overwrite,
            string libDocRootOverride = null)
        {
            var src = InspectLibDocSource(sourcePath);

            ValidatePathSegment(company, "company");
            ValidatePathSegment(title, "title");
            ValidatePathSegment(version, "version");

            string root = ResolveLibDocRepositoryRoot(libDocRootOverride);
            string versionDir = Path.Combine(root, company, title, version);
            string targetDir = string.Equals(src.LayoutMode, "multi_culture", StringComparison.Ordinal)
                ? versionDir
                : Path.Combine(versionDir, DefaultLibDocCulture);

            if (!overwrite && Directory.Exists(targetDir))
            {
                bool hasExisting = File.Exists(Path.Combine(targetDir, LibDocManifestFileName)) ||
                                   Directory.EnumerateFiles(targetDir, "*", SearchOption.AllDirectories).Any();
                if (hasExisting)
                {
                    return new LibDocInstallInfo
                    {
                        installed = false,
                        skipped = true,
                        sourcePath = src.SourcePath,
                        sourceMode = src.SourceMode,
                        layoutMode = src.LayoutMode,
                        targetPath = targetDir,
                        fileCount = 0,
                        message = $"Existing LibDoc found at '{targetDir}' and overwrite=false; skipped."
                    };
                }
            }

            string parentDir = Path.GetDirectoryName(targetDir);
            if (!string.IsNullOrEmpty(parentDir))
                Directory.CreateDirectory(parentDir);

            string stagingDir = targetDir + ".staging_" + Guid.NewGuid().ToString("N").Substring(0, 8);
            Directory.CreateDirectory(stagingDir);

            try
            {
                int fileCount;
                if (string.Equals(src.SourceMode, "folder", StringComparison.Ordinal))
                {
                    fileCount = CopyDirectoryRecursive(src.SourcePath, stagingDir);
                }
                else
                {
                    fileCount = ExtractZipToDirectorySafe(src.SourcePath, stagingDir);
                }

                if (Directory.Exists(targetDir))
                    Directory.Delete(targetDir, recursive: true);

                Directory.Move(stagingDir, targetDir);

                return new LibDocInstallInfo
                {
                    installed = true,
                    skipped = false,
                    sourcePath = src.SourcePath,
                    sourceMode = src.SourceMode,
                    layoutMode = src.LayoutMode,
                    targetPath = targetDir,
                    fileCount = fileCount,
                    message = $"Installed LibDoc ({src.SourceMode}, {fileCount} file(s), {src.LayoutMode}) to '{targetDir}'."
                };
            }
            finally
            {
                try
                {
                    if (Directory.Exists(stagingDir))
                        Directory.Delete(stagingDir, recursive: true);
                }
                catch
                {
                    // Best-effort staging cleanup.
                }
            }
        }

        private static int CopyDirectoryRecursive(string sourceDir, string destinationDir)
        {
            int count = 0;
            foreach (var dir in Directory.GetDirectories(sourceDir, "*", SearchOption.AllDirectories))
            {
                string rel = dir.Substring(sourceDir.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                Directory.CreateDirectory(Path.Combine(destinationDir, rel));
            }

            foreach (var file in Directory.GetFiles(sourceDir, "*", SearchOption.AllDirectories))
            {
                string rel = file.Substring(sourceDir.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                string destFile = Path.Combine(destinationDir, rel);
                string destParent = Path.GetDirectoryName(destFile);
                if (!string.IsNullOrEmpty(destParent))
                    Directory.CreateDirectory(destParent);
                File.Copy(file, destFile, overwrite: true);
                count++;
            }

            return count;
        }

        private static int ExtractZipToDirectorySafe(string archivePath, string destinationDir)
        {
            string fullDestRoot = Path.GetFullPath(destinationDir);
            string fullDestRootWithSep = fullDestRoot.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal)
                ? fullDestRoot
                : fullDestRoot + Path.DirectorySeparatorChar;

            int count = 0;
            using (var zip = ZipFile.OpenRead(archivePath))
            {
                foreach (var entry in zip.Entries)
                {
                    string safePath = ValidateZipEntryPathSafety(entry.FullName ?? string.Empty, fullDestRoot, fullDestRootWithSep);
                    if (IsDirectoryEntry(entry))
                    {
                        Directory.CreateDirectory(safePath);
                        continue;
                    }

                    string parent = Path.GetDirectoryName(safePath);
                    if (!string.IsNullOrEmpty(parent))
                        Directory.CreateDirectory(parent);

                    entry.ExtractToFile(safePath, overwrite: true);
                    count++;
                }
            }

            return count;
        }
    }
}
