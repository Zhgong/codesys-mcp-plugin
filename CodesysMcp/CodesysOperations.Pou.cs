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
    public class PouEditOperation
    {
        public string section { get; set; } = "implementation";
        public string target { get; set; }
        public string replacement { get; set; }
        public bool allowMultiple { get; set; }
    }

    public class EditPouResult
    {
        public bool success { get; set; }
        public string name { get; set; }
        public int appliedEdits { get; set; }
        public bool declarationModified { get; set; }
        public bool implementationModified { get; set; }
        public string diff { get; set; }
        public string message { get; set; }
    }

    public static partial class CodesysOperations
    {
        private static PouContentResult ReadPouFromObject(object extObj, string fallbackName, bool includeLiveEditorOverlay)
        {
            var obj = GetExtension<IScriptObject>(extObj) ?? extObj as IScriptObject;
            if (obj == null) throw new InvalidOperationException("Could not resolve IScriptObject for POU: " + fallbackName);
            var marker = GetExtension<IScriptTextualObjectMarker>(extObj);
            bool hasDecl = marker != null && marker.has_textual_declaration;
            bool hasImpl = marker != null && marker.has_textual_implementation;
            string declText = string.Empty;
            string implText = string.Empty;

            if (hasDecl)
            {
                var declExt = GetExtension<IScriptObjectWithTextualDeclaration>(extObj);
                var doc = declExt?.textual_declaration;
                if (doc != null) declText = doc.text ?? string.Empty;
            }

            if (hasImpl)
            {
                var implExt = GetExtension<IScriptObjectWithTextualImplementation>(extObj);
                var doc = implExt?.textual_implementation;
                if (doc != null) implText = doc.text ?? string.Empty;
            }

            if (includeLiveEditorOverlay)
            {
                var liveBuffers = CodesysEditorBufferHelper.CollectLiveEditorSnapshots();
                CodesysEditorBufferHelper.TryApplyLiveSnapshot(
                    liveBuffers,
                    obj.guid,
                    obj.get_name(),
                    hasDecl,
                    hasImpl,
                    ref declText,
                    ref implText);
            }

            return new PouContentResult
            {
                name = obj.get_name(),
                guid = obj.guid.ToString(),
                type = obj.type.ToString(),
                declaration = declText,
                implementation = implText,
                hasDeclaration = hasDecl,
                hasImplementation = hasImpl
            };
        }

        public static PouContentResult ReadPou(string name, bool includeLiveEditorOverlay = true)
        {
            return CodesysContext.RunOnPrimaryThread(() =>
            {
                var extObj = FindObjectByName(name);
                if (extObj == null)
                {
                    throw new FileNotFoundException("POU/Object not found: " + name);
                }

                return ReadPouFromObject(extObj, name, includeLiveEditorOverlay);
            });
        }

        public static PouContentResult WritePou(string name, string declaration, string implementation, string pouTypeStr = "Program")
        {
            return CodesysContext.RunOnPrimaryThread(() =>
            {
                var extObj = FindObjectByName(name);

                // Capture baseline snapshot before first modification in session
                if (!_snapshots.ContainsKey(name))
                {
                    if (extObj != null)
                    {
                        var current = ReadPou(name);
                        _snapshots[name] = new PouSnapshot
                        {
                            Name = name,
                            PouType = current.type,
                            OriginalDeclaration = current.declaration,
                            OriginalImplementation = current.implementation,
                            ExistedBefore = true,
                            IsDeleted = false,
                            CreatedAt = DateTime.UtcNow
                        };
                    }
                    else
                    {
                        _snapshots[name] = new PouSnapshot
                        {
                            Name = name,
                            PouType = pouTypeStr,
                            OriginalDeclaration = string.Empty,
                            OriginalImplementation = string.Empty,
                            ExistedBefore = false,
                            IsDeleted = false,
                            CreatedAt = DateTime.UtcNow
                        };
                    }
                }

                if (extObj == null)
                {
                    var projExt = CodesysContext.PrimaryProjectExtended;
                    if (projExt == null) throw new InvalidOperationException("No active project open.");
                    var appExt = GetActiveApplicationObject(projExt.BaseObject);
                    object targetContainerObj = appExt ?? (object)projExt;
                    string leafName = name;
                    bool isPouPoolTarget = false;
                    if (name.Contains("/") || name.Contains("\\") || name.Contains("."))
                    {
                        char sep = name.Contains("/") ? '/' : (name.Contains("\\") ? '\\' : '.');
                        int lastSep = name.LastIndexOf(sep);
                        string parentPath = name.Substring(0, lastSep);
                        leafName = name.Substring(lastSep + 1);
                        isPouPoolTarget = IsPouPoolRootPath(parentPath, out _);
                        if (string.Equals(pouTypeStr, "Method", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(pouTypeStr, "Property", StringComparison.OrdinalIgnoreCase))
                        {
                            targetContainerObj = FindObjectByName(parentPath);
                            if (targetContainerObj == null)
                            {
                                throw new InvalidOperationException($"Parent POU/Interface '{parentPath}' not found for {pouTypeStr} '{leafName}'.");
                            }
                        }
                        else
                        {
                            targetContainerObj = EnsureFolderPath(parentPath);
                        }
                    }
                    if (string.Equals(pouTypeStr, "Folder", StringComparison.OrdinalIgnoreCase))
                    {
                        extObj = CreateFolderUnderContainer(targetContainerObj, leafName);
                    }
                    else if (string.Equals(pouTypeStr, "Method", StringComparison.OrdinalIgnoreCase))
                    {
                        var memberContainer = targetContainerObj as IScriptIecLanguageMemberContainer
                                           ?? GetExtension<IScriptIecLanguageMemberContainer>(targetContainerObj);
                        if (memberContainer == null) throw new InvalidOperationException($"Parent '{targetContainerObj}' does not support creating methods.");
                        string returnType = ExtractReturnTypeFromDeclaration(declaration);
                        extObj = memberContainer.create_method(leafName, returnType, null);
                    }
                    else if (string.Equals(pouTypeStr, "Property", StringComparison.OrdinalIgnoreCase))
                    {
                        var memberContainer = targetContainerObj as IScriptIecLanguageMemberContainer
                                           ?? GetExtension<IScriptIecLanguageMemberContainer>(targetContainerObj);
                        if (memberContainer == null) throw new InvalidOperationException($"Parent '{targetContainerObj}' does not support creating properties.");
                        string returnType = ExtractReturnTypeFromDeclaration(declaration);
                        extObj = memberContainer.create_property(leafName, returnType, null);
                    }
                    else
                    {
                        var container = targetContainerObj as IScriptIecLanguageObjectContainer
                                     ?? GetExtension<IScriptIecLanguageObjectContainer>(targetContainerObj);
                        if (container == null && !isPouPoolTarget)
                        {
                            container = GetExtension<IScriptIecLanguageObjectContainer>(appExt)
                                     ?? GetExtension<IScriptIecLanguageObjectContainer>(projExt);
                        }
                        if (container == null)
                        {
                            throw new InvalidOperationException("Could not resolve IScriptIecLanguageObjectContainer on target container, active application or project.");
                        }
                        if (string.Equals(pouTypeStr, "Interface", StringComparison.OrdinalIgnoreCase))
                        {
                            extObj = container.create_interface(leafName, null);
                        }
                        else if (string.Equals(pouTypeStr, "DUT", StringComparison.OrdinalIgnoreCase) ||
                                 string.Equals(pouTypeStr, "Structure", StringComparison.OrdinalIgnoreCase))
                        {
                            extObj = container.create_dut(leafName, DutType.Structure, null);
                        }
                        else if (string.Equals(pouTypeStr, "Enumeration", StringComparison.OrdinalIgnoreCase))
                        {
                            extObj = container.create_dut(leafName, DutType.Enumeration, null);
                        }
                        else if (string.Equals(pouTypeStr, "GVL", StringComparison.OrdinalIgnoreCase))
                        {
                            extObj = container.create_gvl(leafName);
                        }
                        else
                        {
                            PouType pouType = PouType.Program;
                            string returnType = null;
                            if (string.Equals(pouTypeStr, "FunctionBlock", StringComparison.OrdinalIgnoreCase))
                            {
                                pouType = PouType.FunctionBlock;
                            }
                            else if (string.Equals(pouTypeStr, "Function", StringComparison.OrdinalIgnoreCase))
                            {
                                pouType = PouType.Function;
                                returnType = ExtractReturnTypeFromDeclaration(declaration) ?? "BOOL";
                            }
                            extObj = container.create_pou(leafName, pouType, null, returnType, null, null);
                        }
                    }
                }

                if (extObj == null) throw new Exception("Failed to find or create POU: " + name);

                if (declaration != null)
                {
                    var declExt = GetExtension<IScriptObjectWithTextualDeclaration>(extObj);
                    declExt?.textual_declaration?.replace(declaration);
                }

                if (implementation != null)
                {
                    var implExt = GetExtension<IScriptObjectWithTextualImplementation>(extObj);
                    implExt?.textual_implementation?.replace(implementation);
                }

                CodesysOnlineHelper.ClearDutMembersCache();
                var written = ReadPou(name, includeLiveEditorOverlay: false);
                TryMirrorWrittenObject(extObj, written);
                return written;
            });
        }

        public static bool IsPouPoolRootPath(string path, out string subPath)
        {
            subPath = null;
            if (string.IsNullOrWhiteSpace(path)) return false;

            string normalized = path.Trim().Replace('\\', '/').Trim('/');
            if (string.Equals(normalized, "POUs", StringComparison.OrdinalIgnoreCase))
            {
                subPath = string.Empty;
                return true;
            }
            if (normalized.StartsWith("POUs/", StringComparison.OrdinalIgnoreCase) ||
                normalized.StartsWith("POUs.", StringComparison.OrdinalIgnoreCase))
            {
                subPath = normalized.Substring(5).Trim('/', '.');
                return true;
            }
            return false;
        }

        public static string NormalizeApplicationSubPath(string path, string activeAppName)
        {
            if (string.IsNullOrWhiteSpace(path)) return string.Empty;

            string normalized = path.Trim().Replace('\\', '/').Trim('/');
            var prefixes = new List<string> { "Application" };
            if (!string.IsNullOrWhiteSpace(activeAppName))
            {
                string trimmedApp = activeAppName.Trim();
                if (!prefixes.Contains(trimmedApp, StringComparer.OrdinalIgnoreCase))
                {
                    prefixes.Add(trimmedApp);
                }
            }

            foreach (var appPrefix in prefixes)
            {
                if (string.Equals(normalized, appPrefix, StringComparison.OrdinalIgnoreCase))
                    return string.Empty;
                if (normalized.StartsWith(appPrefix + "/", StringComparison.OrdinalIgnoreCase))
                    return normalized.Substring(appPrefix.Length + 1).Trim('/');
                if (normalized.StartsWith(appPrefix + ".", StringComparison.OrdinalIgnoreCase))
                    return normalized.Substring(appPrefix.Length + 1).Trim('.', '/');
            }

            return normalized;
        }

        private static object FindDirectChild(object container, string childName, bool foldersOnly, bool preferTextual = false)
        {
            if (container == null || string.IsNullOrWhiteSpace(childName)) return null;
            var tree = container as IScriptTreeObject ?? GetExtension<IScriptTreeObject>(container);
            if (tree == null) return null;

            var matches = tree.find(childName, false);
            if (matches == null || matches.Count == 0) return null;

            if (foldersOnly)
            {
                foreach (var match in matches)
                {
                    var sObj = GetExtension<IScriptObject>(match) ?? match as IScriptObject;
                    if (sObj != null && sObj.is_folder)
                    {
                        return match;
                    }
                }
                return null;
            }

            if (preferTextual)
            {
                foreach (var match in matches)
                {
                    var marker = GetExtension<IScriptTextualObjectMarker>(match);
                    if (marker != null && (marker.has_textual_declaration || marker.has_textual_implementation))
                    {
                        return match;
                    }
                }
            }

            return matches[0];
        }

        internal static object FindObjectInPouPool(string subPath, bool foldersOnly = false)
        {
            var projExt = CodesysContext.PrimaryProjectExtended;
            if (projExt == null || string.IsNullOrWhiteSpace(subPath)) return null;

            var parts = subPath.Split(new[] { '/', '\\', '.' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return null;

            object current = projExt;
            for (int i = 0; i < parts.Length; i++)
            {
                bool isLast = (i == parts.Length - 1);
                object next;
                if (!isLast)
                {
                    next = FindDirectChild(current, parts[i], foldersOnly: true)
                        ?? FindDirectChild(current, parts[i], foldersOnly: false, preferTextual: true);
                }
                else
                {
                    next = FindDirectChild(current, parts[i], foldersOnly: foldersOnly, preferTextual: !foldersOnly);
                }

                if (next == null) return null;
                current = next;
            }

            return current;
        }

        private static object CreateFolderUnderContainer(object targetParent, string folderName)
        {
            if (targetParent == null)
                throw new InvalidOperationException("Target container for folder creation is null.");
            if (string.IsNullOrWhiteSpace(folderName))
                throw new ArgumentException("Parameter 'name' is required.");

            string cleanName = folderName.Trim();
            if (targetParent is IExtendedObject<IScriptProject> || targetParent is IScriptProject)
            {
                var proj6 = targetParent as IScriptProject6 ?? GetExtension<IScriptProject6>(targetParent);
                if (proj6 == null)
                {
                    throw new InvalidOperationException($"Cannot create POUs-pool folder '{cleanName}': IScriptProject6 not available on project.");
                }
                proj6.create_folder(cleanName);
                return FindDirectChild(targetParent, cleanName, foldersOnly: true);
            }

            var folderCreator = targetParent as IScriptObject3 ?? GetExtension<IScriptObject3>(targetParent);
            if (folderCreator == null)
            {
                throw new InvalidOperationException($"Cannot create folder '{cleanName}' under '{targetParent}'.");
            }
            folderCreator.create_folder(cleanName);
            return FindDirectChild(targetParent, cleanName, foldersOnly: true)
                ?? FindDirectChild(targetParent, cleanName, foldersOnly: false);
        }

        public static object EnsureFolderPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return null;
            var projExt = CodesysContext.PrimaryProjectExtended;
            if (projExt == null) throw new InvalidOperationException("No active project open.");

            if (IsPouPoolRootPath(path, out string pouSubPath))
            {
                if (string.IsNullOrEmpty(pouSubPath)) return projExt;

                var pouParts = pouSubPath.Split(new[] { '/', '\\', '.' }, StringSplitOptions.RemoveEmptyEntries);
                object pouCurrent = projExt;
                foreach (var part in pouParts)
                {
                    var next = FindDirectChild(pouCurrent, part, foldersOnly: true);
                    if (next == null)
                    {
                        next = CreateFolderUnderContainer(pouCurrent, part);
                    }
                    if (next == null)
                    {
                        throw new InvalidOperationException($"Failed to resolve or create folder '{part}' in POUs pool path '{path}'.");
                    }
                    pouCurrent = next;
                }
                return pouCurrent;
            }

            var appObj = GetActiveApplicationObject(projExt.BaseObject);
            string appName = (GetExtension<IScriptObject>(appObj) ?? appObj as IScriptObject)?.get_name();
            string normalizedSub = NormalizeApplicationSubPath(path, appName);
            object current = appObj ?? (object)projExt;
            if (string.IsNullOrEmpty(normalizedSub)) return current;

            var parts = normalizedSub.Split(new[] { '/', '\\', '.' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var part in parts)
            {
                var next = FindDirectChild(current, part, foldersOnly: true)
                        ?? FindDirectChild(current, part, foldersOnly: false);
                if (next == null)
                {
                    next = CreateFolderUnderContainer(current, part);
                }
                if (next == null)
                {
                    throw new InvalidOperationException($"Failed to resolve or create folder '{part}' in path '{path}'.");
                }
                current = next;
            }
            return current;
        }

        private static string ExtractReturnTypeFromDeclaration(string declaration)
        {
            if (string.IsNullOrWhiteSpace(declaration)) return null;
            var match = System.Text.RegularExpressions.Regex.Match(
                declaration,
                @"(?:METHOD|FUNCTION|PROPERTY)\s+(?:PRIVATE\s+|PROTECTED\s+|INTERNAL\s+|PUBLIC\s+)?(?:\w+)\s*:\s*([A-Za-z0-9_()]+)",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase
            );
            return match.Success ? match.Groups[1].Value : null;
        }

        public static object CreateFolder(string name, string parentPath = null)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("Parameter 'name' is required.");

            return CodesysContext.RunOnPrimaryThread(() =>
            {
                var projExt = CodesysContext.PrimaryProjectExtended;
                if (projExt == null) throw new InvalidOperationException("No active project open.");

                var targetParent = string.IsNullOrWhiteSpace(parentPath)
                    ? (GetActiveApplicationObject(projExt.BaseObject) ?? (object)projExt)
                    : EnsureFolderPath(parentPath);
                return CreateFolderUnderContainer(targetParent, name.Trim());
            });
        }

        private static readonly HashSet<string> _protectedRootObjectNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Device",
            "Plc Logic",
            "Application",
            "POUs",
            "Task Configuration",
            "Taskkonfiguration",
            "Visualization Manager",
            "Library Manager",
            "PLC Settings",
            "Project Settings"
        };

        public static bool IsValidIecIdentifier(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return false;
            return System.Text.RegularExpressions.Regex.IsMatch(name.Trim(), @"^[A-Za-z_][A-Za-z0-9_]*$");
        }

        public static bool IsProtectedRootObjectName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return false;
            return _protectedRootObjectNames.Contains(name.Trim());
        }

        public static bool IsCyclicMovePath(string sourcePath, string targetFolderPath)
        {
            if (string.IsNullOrWhiteSpace(sourcePath) || string.IsNullOrWhiteSpace(targetFolderPath)) return false;
            string src = sourcePath.Replace('\\', '/').Trim().Trim('/');
            string dst = targetFolderPath.Replace('\\', '/').Trim().Trim('/');
            if (src.Length == 0 || dst.Length == 0) return false;
            return string.Equals(dst, src, StringComparison.OrdinalIgnoreCase) ||
                   dst.StartsWith(src + "/", StringComparison.OrdinalIgnoreCase);
        }

        private static void DeleteMirrorPathIfExists(string relPath)
        {
            if (!SourceMirrorHelper.HasActiveMirror || string.IsNullOrWhiteSpace(relPath)) return;
            try
            {
                string mirrorDir = SourceMirrorHelper.ActiveMirrorDirectory;
                if (string.IsNullOrWhiteSpace(mirrorDir)) return;
                string safeSt = SourceMirrorHelper.ResolveSafeStPath(mirrorDir, relPath);
                if (File.Exists(safeSt))
                {
                    File.Delete(safeSt);
                }
                string dirCandidate = Path.GetFullPath(Path.Combine(mirrorDir, relPath.Replace('/', Path.DirectorySeparatorChar)));
                string normalizedRoot = Path.GetFullPath(mirrorDir);
                if (dirCandidate.StartsWith(normalizedRoot, StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(dirCandidate, normalizedRoot, StringComparison.OrdinalIgnoreCase) &&
                    Directory.Exists(dirCandidate))
                {
                    Directory.Delete(dirCandidate, true);
                }
                SourceMirrorHelper.RemoveIdeContentHash(relPath);
            }
            catch { }
        }

        public static MovePouResult MovePou(List<string> names, string targetFolder, bool createFolderIfMissing = true, int index = -1)
        {
            if (names == null || names.Count == 0)
                throw new ArgumentException("At least one POU/object name ('name' or 'names') is required.");
            if (string.IsNullOrWhiteSpace(targetFolder))
                throw new ArgumentException("Parameter 'target_folder' is required.");

            var cleanNames = names.Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => n.Trim()).ToList();
            if (cleanNames.Count == 0)
                throw new ArgumentException("At least one non-empty POU/object name is required.");

            foreach (var n in cleanNames)
            {
                if (IsProtectedRootObjectName(n))
                    throw new ArgumentException($"Refusing to move protected root object '{n}'.");
            }

            return CodesysContext.RunOnPrimaryThread(() =>
            {
                var projExt = CodesysContext.PrimaryProjectExtended;
                var proj = CodesysContext.PrimaryProject;
                if (proj == null || projExt == null) throw new InvalidOperationException("No active project open.");

                string cleanTarget = targetFolder.Trim();
                bool moveToPouPoolRoot = false;
                object targetObj = null;
                if (IsPouPoolRootPath(cleanTarget, out string pouSubPath))
                {
                    if (string.IsNullOrEmpty(pouSubPath))
                    {
                        moveToPouPoolRoot = true;
                    }
                    else if (createFolderIfMissing)
                    {
                        targetObj = EnsureFolderPath(cleanTarget);
                    }
                    else
                    {
                        targetObj = FindObjectInPouPool(pouSubPath, foldersOnly: true);
                        if (targetObj == null) throw new InvalidOperationException($"Target folder '{cleanTarget}' not found in POUs pool.");
                    }
                }
                else if (string.Equals(cleanTarget, "Application", StringComparison.OrdinalIgnoreCase))
                {
                    targetObj = GetActiveApplicationObject(proj);
                    if (targetObj == null) throw new InvalidOperationException("No active application found in project.");
                }
                else if (createFolderIfMissing)
                {
                    targetObj = EnsureFolderPath(cleanTarget);
                }
                else
                {
                    targetObj = FindObjectByName(cleanTarget);
                    if (targetObj == null) throw new InvalidOperationException($"Target folder '{cleanTarget}' not found.");
                }

                IExtendedObject<IScriptObject> targetExt = null;
                if (!moveToPouPoolRoot)
                {
                    targetExt = targetObj as IExtendedObject<IScriptObject>;
                    var targetScriptObj = GetExtension<IScriptObject>(targetObj) ?? targetObj as IScriptObject;
                    if (targetExt == null || targetScriptObj == null)
                        throw new InvalidOperationException($"Target '{cleanTarget}' cannot accept moved objects.");
                }

                string targetRelPath = moveToPouPoolRoot ? "POUs" : (GetObjectRelativePath(targetObj) ?? cleanTarget);
                var result = new MovePouResult { targetFolder = targetRelPath };

                foreach (var srcName in cleanNames)
                {
                    var item = new MovePouItemResult { name = srcName };
                    result.items.Add(item);
                    try
                    {
                        var srcObj = FindObjectByName(srcName);
                        if (srcObj == null)
                        {
                            item.error = $"Object '{srcName}' not found.";
                            result.failedCount++;
                            continue;
                        }

                        var srcScriptObj = GetExtension<IScriptObject>(srcObj) ?? srcObj as IScriptObject;
                        if (srcScriptObj == null)
                        {
                            item.error = $"Object '{srcName}' does not implement IScriptObject.";
                            result.failedCount++;
                            continue;
                        }

                        string oldRelPath = GetObjectRelativePath(srcObj);
                        item.oldPath = oldRelPath;

                        bool isCyclic = false;
                        if (!moveToPouPoolRoot)
                        {
                            isCyclic = IsCyclicMovePath(oldRelPath, targetRelPath);
                            if (!isCyclic)
                            {
                                object cur = targetObj;
                                int guard = 0;
                                while (cur != null && guard++ < 64)
                                {
                                    var curScript = GetExtension<IScriptObject>(cur) ?? cur as IScriptObject;
                                    if (curScript == null) break;
                                    if (curScript.guid == srcScriptObj.guid)
                                    {
                                        isCyclic = true;
                                        break;
                                    }
                                    cur = curScript.parent;
                                }
                            }
                        }

                        if (isCyclic)
                        {
                            item.error = $"Cannot move '{srcName}' into itself or its descendant '{targetRelPath}'.";
                            result.failedCount++;
                            continue;
                        }

                        if (moveToPouPoolRoot)
                        {
                            srcScriptObj.move(projExt, index);
                        }
                        else
                        {
                            srcScriptObj.move(targetExt, index);
                        }

                        string newRelPath = GetObjectRelativePath(srcObj);
                        item.newPath = newRelPath;

                        if (SourceMirrorHelper.HasActiveMirror && !string.Equals(oldRelPath, newRelPath, StringComparison.OrdinalIgnoreCase))
                        {
                            if (srcScriptObj.is_folder)
                            {
                                DeleteMirrorPathIfExists(oldRelPath);
                                SyncSourcesToDisk(SourceMirrorHelper.ActiveMirrorDirectory);
                            }
                            else
                            {
                                DeleteMirrorPathIfExists(oldRelPath);
                                TryMirrorWrittenObject(srcObj, null);
                            }
                        }

                        item.success = true;
                        result.movedCount++;
                    }
                    catch (Exception ex)
                    {
                        item.error = ex.InnerException?.Message ?? ex.Message;
                        result.failedCount++;
                    }
                }

                result.success = (result.failedCount == 0 && result.movedCount > 0);
                result.message = $"Moved {result.movedCount}/{cleanNames.Count} object(s) to '{targetRelPath}'" +
                                 (result.failedCount > 0 ? $" ({result.failedCount} failed)." : ".");
                return result;
            });
        }

        public static RenamePouResult RenamePou(string name, string newName)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("Parameter 'name' is required.");
            if (string.IsNullOrWhiteSpace(newName))
                throw new ArgumentException("Parameter 'new_name' is required.");

            string srcName = name.Trim();
            string dstName = newName.Trim();

            if (IsProtectedRootObjectName(srcName))
                throw new ArgumentException($"Refusing to rename protected root object '{srcName}'.");
            if (!IsValidIecIdentifier(dstName))
                throw new ArgumentException($"'{dstName}' is not a valid IEC 61131-3 identifier.");
            if (IsProtectedRootObjectName(dstName))
                throw new ArgumentException($"Refusing to rename object to protected root name '{dstName}'.");

            return CodesysContext.RunOnPrimaryThread(() =>
            {
                var proj = CodesysContext.PrimaryProject;
                if (proj == null) throw new InvalidOperationException("No active project open.");

                var srcObj = FindObjectByName(srcName);
                if (srcObj == null)
                    throw new InvalidOperationException($"Object '{srcName}' not found.");

                if (FindObjectByName(dstName) != null)
                    throw new InvalidOperationException($"An object named '{dstName}' already exists in the project.");

                var srcScriptObj = GetExtension<IScriptObject>(srcObj) ?? srcObj as IScriptObject;
                if (srcScriptObj == null)
                    throw new InvalidOperationException($"Object '{srcName}' does not implement IScriptObject.");

                string oldRelPath = GetObjectRelativePath(srcObj);
                srcScriptObj.rename(dstName);
                string newRelPath = GetObjectRelativePath(srcObj);

                if (SourceMirrorHelper.HasActiveMirror && !string.Equals(oldRelPath, newRelPath, StringComparison.OrdinalIgnoreCase))
                {
                    if (srcScriptObj.is_folder)
                    {
                        DeleteMirrorPathIfExists(oldRelPath);
                        SyncSourcesToDisk(SourceMirrorHelper.ActiveMirrorDirectory);
                    }
                    else
                    {
                        DeleteMirrorPathIfExists(oldRelPath);
                        TryMirrorWrittenObject(srcObj, null);
                    }
                }

                if (_snapshots.TryGetValue(srcName, out var snap))
                {
                    _snapshots.Remove(srcName);
                    _snapshots[dstName] = snap;
                }
                if (_projectBaselines.TryGetValue(srcName, out var baseSnap))
                {
                    _projectBaselines.Remove(srcName);
                    _projectBaselines[dstName] = baseSnap;
                }

                return new RenamePouResult
                {
                    success = true,
                    oldName = srcName,
                    newName = dstName,
                    oldPath = oldRelPath,
                    newPath = newRelPath,
                    message = $"Renamed '{srcName}' to '{dstName}'."
                };
            });
        }

        public static object CreateInterface(string name, string parentPath = null, string baseInterfaces = null)
        {
            return CodesysContext.RunOnPrimaryThread(() =>
            {
                var projExt = CodesysContext.PrimaryProjectExtended;
                if (projExt == null) throw new InvalidOperationException("No active project open.");
                var targetParent = string.IsNullOrEmpty(parentPath)
                    ? (GetActiveApplicationObject(projExt.BaseObject) ?? (object)projExt)
                    : EnsureFolderPath(parentPath);
                var container = targetParent as IScriptIecLanguageObjectContainer
                             ?? GetExtension<IScriptIecLanguageObjectContainer>(targetParent);
                if (container == null)
                    throw new InvalidOperationException($"Cannot resolve IScriptIecLanguageObjectContainer under '{targetParent}'.");
                var created = container.create_interface(name, baseInterfaces);
                TryMirrorWrittenObject(created, null);
                return created;
            });
        }

        public static PouContentResult CreateMethod(string parentPou, string name, string returnType = null, string declaration = null, string implementation = null)
        {
            return CodesysContext.RunOnPrimaryThread(() =>
            {
                var parent = FindObjectByName(parentPou);
                if (parent == null) throw new InvalidOperationException($"Parent POU/Interface '{parentPou}' not found.");
                var memberContainer = parent as IScriptIecLanguageMemberContainer
                                   ?? GetExtension<IScriptIecLanguageMemberContainer>(parent);
                if (memberContainer == null) throw new InvalidOperationException($"Parent '{parentPou}' does not support creating methods.");
                var extObj = memberContainer.create_method(name, returnType, null);
                if (declaration != null)
                {
                    var declExt = GetExtension<IScriptObjectWithTextualDeclaration>(extObj);
                    declExt?.textual_declaration?.replace(declaration);
                }
                if (implementation != null)
                {
                    var implExt = GetExtension<IScriptObjectWithTextualImplementation>(extObj);
                    implExt?.textual_implementation?.replace(implementation);
                }
                var createdMethod = ReadPouFromObject(extObj, $"{parentPou}.{name}", includeLiveEditorOverlay: false);
                TryMirrorWrittenObject(extObj, createdMethod);
                return createdMethod;
            });
        }

        public static object CreateProperty(string parentPou, string name, string returnType = null)
        {
            return CodesysContext.RunOnPrimaryThread(() =>
            {
                var parent = FindObjectByName(parentPou);
                if (parent == null) throw new InvalidOperationException($"Parent POU/Interface '{parentPou}' not found.");
                var memberContainer = parent as IScriptIecLanguageMemberContainer
                                   ?? GetExtension<IScriptIecLanguageMemberContainer>(parent);
                if (memberContainer == null) throw new InvalidOperationException($"Parent '{parentPou}' does not support creating properties.");
                var createdProp = memberContainer.create_property(name, returnType, null);
                TryMirrorWrittenObject(createdProp, null);
                return createdProp;
            });
        }

        public static bool DeletePou(string name)
        {
            return CodesysContext.RunOnPrimaryThread(() =>
            {
                var extObj = FindObjectByName(name);
                if (extObj == null) return false;

                // Capture baseline snapshot before deletion
                if (!_snapshots.ContainsKey(name))
                {
                    var current = ReadPou(name);
                    _snapshots[name] = new PouSnapshot
                    {
                        Name = name,
                        PouType = current.type,
                        OriginalDeclaration = current.declaration,
                        OriginalImplementation = current.implementation,
                        ExistedBefore = true,
                        IsDeleted = true,
                        CreatedAt = DateTime.UtcNow
                    };
                }

                string relPath = SourceMirrorHelper.HasActiveMirror ? GetObjectRelativePath(extObj) : null;
                var obj = GetExtension<IScriptObject>(extObj) ?? extObj as IScriptObject;
                obj?.remove();
                CodesysOnlineHelper.ClearDutMembersCache();
                if (!string.IsNullOrWhiteSpace(relPath) && SourceMirrorHelper.HasActiveMirror)
                {
                    try
                    {
                        if (SourceMirrorHelper.DeleteSingleNode(SourceMirrorHelper.ActiveMirrorDirectory, relPath))
                        {
                            SourceMirrorHelper.RemoveIdeContentHash(relPath);
                            CodesysContext.LogToIde($"[Mirror → Disk] Deleted: {relPath}");
                        }
                    }
                    catch (Exception ex)
                    {
                        CodesysContext.LogToIde($"[Mirror → Disk] Delete failed for '{relPath}': {ex.Message}");
                    }
                }
                return true;
            });
        }

        private static string NormalizeToLf(string text)
        {
            return (text ?? string.Empty).Replace("\r\n", "\n").Replace("\r", "\n");
        }

        private static int CountLineNumber(string lfText, int charIndex)
        {
            int line = 1;
            int limit = Math.Min(charIndex, lfText.Length);
            for (int i = 0; i < limit; i++)
            {
                if (lfText[i] == '\n') line++;
            }
            return line;
        }

        private static List<int> FindExactOccurrences(string haystack, string needle)
        {
            var indices = new List<int>();
            int pos = 0;
            while (pos <= haystack.Length - needle.Length)
            {
                int found = haystack.IndexOf(needle, pos, StringComparison.Ordinal);
                if (found < 0) break;
                indices.Add(found);
                pos = found + Math.Max(1, needle.Length);
            }
            return indices;
        }

        /// <summary>
        /// Applies a targeted search-and-replace block edit with LF normalization and trailing-whitespace fallback.
        /// Enforces uniqueness unless allowMultiple is true.
        /// </summary>
        public static string ApplyTextBlockEdit(
            string sourceText,
            string target,
            string replacement,
            bool allowMultiple,
            string sectionLabel,
            out int matchCount)
        {
            if (string.IsNullOrEmpty(target))
            {
                throw new ArgumentException($"Parameter 'target' cannot be empty for {sectionLabel}.");
            }

            string lfSource = NormalizeToLf(sourceText);
            string lfTarget = NormalizeToLf(target);
            string lfReplacement = NormalizeToLf(replacement ?? string.Empty);

            var matches = FindExactOccurrences(lfSource, lfTarget);
            if (matches.Count > 0)
            {
                if (matches.Count > 1 && !allowMultiple)
                {
                    var lineNums = matches.Select(idx => CountLineNumber(lfSource, idx).ToString());
                    throw new InvalidOperationException(
                        $"Target matched {matches.Count} locations (lines {string.Join(", ", lineNums)}) in {sectionLabel}. Include more surrounding context lines or set allow_multiple=true.");
                }

                matchCount = matches.Count;
                var sb = new StringBuilder(lfSource.Length);
                int cursor = 0;
                foreach (int idx in matches)
                {
                    sb.Append(lfSource, cursor, idx - cursor);
                    sb.Append(lfReplacement);
                    cursor = idx + lfTarget.Length;
                }
                sb.Append(lfSource, cursor, lfSource.Length - cursor);
                return sb.ToString().Replace("\n", "\r\n");
            }

            // Fallback: line-by-line matching ignoring trailing spaces/tabs
            string[] srcLines = lfSource.Split('\n');
            string[] tgtLines = lfTarget.Split('\n');
            var lineMatchStarts = new List<int>();
            for (int i = 0; i <= srcLines.Length - tgtLines.Length; i++)
            {
                bool allMatch = true;
                for (int j = 0; j < tgtLines.Length; j++)
                {
                    if (!string.Equals(srcLines[i + j].TrimEnd(' ', '\t'), tgtLines[j].TrimEnd(' ', '\t'), StringComparison.Ordinal))
                    {
                        allMatch = false;
                        break;
                    }
                }
                if (allMatch)
                {
                    lineMatchStarts.Add(i);
                    i += Math.Max(0, tgtLines.Length - 1);
                }
            }

            if (lineMatchStarts.Count == 0)
            {
                throw new ArgumentException($"Target block was not found in {sectionLabel}. Call read_pou first to verify exact text.");
            }

            if (lineMatchStarts.Count > 1 && !allowMultiple)
            {
                var lineNums = lineMatchStarts.Select(idx => (idx + 1).ToString());
                throw new InvalidOperationException(
                    $"Target matched {lineMatchStarts.Count} locations (lines {string.Join(", ", lineNums)}) in {sectionLabel}. Include more surrounding context lines or set allow_multiple=true.");
            }

            matchCount = lineMatchStarts.Count;
            string[] repLines = lfReplacement.Split('\n');
            var resultLines = new List<string>(srcLines.Length);
            int lineCursor = 0;
            foreach (int startLine in lineMatchStarts)
            {
                while (lineCursor < startLine)
                {
                    resultLines.Add(srcLines[lineCursor++]);
                }
                resultLines.AddRange(repLines);
                lineCursor += tgtLines.Length;
            }
            while (lineCursor < srcLines.Length)
            {
                resultLines.Add(srcLines[lineCursor++]);
            }

            return string.Join("\r\n", resultLines);
        }

        public static EditPouResult EditPou(string name, List<PouEditOperation> edits)
        {
            if (string.IsNullOrEmpty(name))
                throw new ArgumentException("Parameter 'name' is required.");
            if (edits == null || edits.Count == 0)
                throw new ArgumentException("At least one edit operation ('target'/'replacement' or 'edits') is required.");

            return CodesysContext.RunOnPrimaryThread(() =>
            {
                var current = ReadPou(name, includeLiveEditorOverlay: true);
                string origDecl = current.declaration ?? string.Empty;
                string origImpl = current.implementation ?? string.Empty;
                string newDecl = origDecl;
                string newImpl = origImpl;
                bool declModified = false;
                bool implModified = false;
                int applied = 0;

                foreach (var op in edits)
                {
                    if (op == null) continue;
                    string sec = (op.section ?? "implementation").Trim().ToLowerInvariant();
                    if (sec == "declaration" || sec == "decl")
                    {
                        newDecl = ApplyTextBlockEdit(newDecl, op.target, op.replacement, op.allowMultiple, "declaration", out _);
                        declModified = true;
                        applied++;
                    }
                    else if (sec == "implementation" || sec == "impl")
                    {
                        newImpl = ApplyTextBlockEdit(newImpl, op.target, op.replacement, op.allowMultiple, "implementation", out _);
                        implModified = true;
                        applied++;
                    }
                    else
                    {
                        throw new ArgumentException($"Invalid section '{op.section}'. Expected 'declaration' or 'implementation'.");
                    }
                }

                WritePou(
                    name,
                    declModified ? newDecl : null,
                    implModified ? newImpl : null,
                    current.type ?? "Program");

                var diffParts = new List<string>();
                if (declModified)
                {
                    string d = DiffHelper.GenerateUnifiedDiff(origDecl, newDecl, $"{name} (declaration)", $"{name} (declaration)");
                    if (!string.IsNullOrEmpty(d)) diffParts.Add(d);
                }
                if (implModified)
                {
                    string d = DiffHelper.GenerateUnifiedDiff(origImpl, newImpl, $"{name} (implementation)", $"{name} (implementation)");
                    if (!string.IsNullOrEmpty(d)) diffParts.Add(d);
                }

                return new EditPouResult
                {
                    success = true,
                    name = name,
                    appliedEdits = applied,
                    declarationModified = declModified,
                    implementationModified = implModified,
                    diff = string.Join("\n\n", diffParts),
                    message = $"Applied {applied} targeted edit(s) to '{name}'."
                };
            });
        }
    }
}
