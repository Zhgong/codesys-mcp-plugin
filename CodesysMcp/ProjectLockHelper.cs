using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace CodesysMcp
{
    public class ProjectLockInfo
    {
        public bool isLocked { get; set; }
        public bool lockedByCurrentInstance { get; set; }
        public string lockSource { get; set; } = "none";
        public string projectPath { get; set; }
        public string lockFilePath { get; set; }
        public string holderUser { get; set; }
        public string holderMachine { get; set; }
        public int holderPid { get; set; }
        public string holderPipeName { get; set; }
        public string heartbeatUtc { get; set; }
        public bool isStaleLock { get; set; }
        public string message { get; set; }
    }

    public static class ProjectLockHelper
    {
        public static string GetLockFilePath(string projectPath)
        {
            if (string.IsNullOrWhiteSpace(projectPath)) return string.Empty;
            string fullPath = Path.GetFullPath(projectPath.Trim());
            return Path.ChangeExtension(fullPath, ".~u");
        }

        public static bool TryParseCodesysLockFile(
            string lockFilePath,
            out string user,
            out string machine,
            out int pid,
            out DateTime? heartbeatUtc)
        {
            user = null;
            machine = null;
            pid = 0;
            heartbeatUtc = null;

            if (string.IsNullOrWhiteSpace(lockFilePath) || !File.Exists(lockFilePath))
            {
                return false;
            }

            try
            {
                string raw;
                using (var fs = new FileStream(lockFilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var reader = new StreamReader(fs, Encoding.UTF8, detectEncodingFromByteOrderMarks: true))
                {
                    raw = reader.ReadToEnd();
                }

                if (string.IsNullOrWhiteSpace(raw)) return false;

                string[] lines = raw.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
                var nonEmpty = new List<string>(4);
                foreach (string line in lines)
                {
                    string trimmed = line.Trim();
                    if (trimmed.Length > 0)
                    {
                        nonEmpty.Add(trimmed);
                    }
                }

                if (nonEmpty.Count < 3) return false;

                user = nonEmpty[0];
                machine = nonEmpty[1];
                if (!int.TryParse(nonEmpty[2], out pid) || pid <= 0)
                {
                    pid = 0;
                    return false;
                }

                if (nonEmpty.Count >= 4 && long.TryParse(nonEmpty[3], out long ticks))
                {
                    if (ticks >= DateTime.MinValue.Ticks && ticks <= DateTime.MaxValue.Ticks)
                    {
                        heartbeatUtc = new DateTime(ticks, DateTimeKind.Utc);
                    }
                }

                return true;
            }
            catch
            {
                return false;
            }
        }

        public static ProjectLockInfo InspectProjectLock(
            string projectPath,
            string currentOpenProjectPath = null,
            int? currentPidOverride = null,
            string currentMachineOverride = null,
            Func<int, bool> isProcessAlive = null,
            Func<List<CodesysInstanceRecord>> listInstances = null)
        {
            if (string.IsNullOrWhiteSpace(projectPath))
            {
                return new ProjectLockInfo { isLocked = false, lockSource = "none" };
            }

            string fullPath = Path.GetFullPath(projectPath.Trim());
            string lockFilePath = GetLockFilePath(fullPath);
            int curPid = currentPidOverride ?? Process.GetCurrentProcess().Id;
            string curMachine = currentMachineOverride ?? Environment.MachineName;
            Func<int, bool> aliveCheck = isProcessAlive ?? InstanceRegistry.IsProcessAlive;
            Func<List<CodesysInstanceRecord>> instancesProvider =
                listInstances ?? (() => InstanceRegistry.ListLiveInstances(includePipeScan: false));

            var result = new ProjectLockInfo
            {
                isLocked = false,
                lockSource = "none",
                projectPath = fullPath,
                lockFilePath = lockFilePath
            };

            // 1. Same-instance check
            if (!string.IsNullOrWhiteSpace(currentOpenProjectPath))
            {
                try
                {
                    string curFull = Path.GetFullPath(currentOpenProjectPath.Trim());
                    if (string.Equals(curFull, fullPath, StringComparison.OrdinalIgnoreCase))
                    {
                        result.isLocked = true;
                        result.lockedByCurrentInstance = true;
                        result.lockSource = "current_instance";
                        result.holderPid = curPid;
                        result.message = $"Project '{fullPath}' is already open in this CODESYS instance (PID {curPid}).";
                        return result;
                    }
                }
                catch { }
            }

            List<CodesysInstanceRecord> cachedInstances = null;
            List<CodesysInstanceRecord> GetInstances()
            {
                if (cachedInstances == null)
                {
                    try { cachedInstances = instancesProvider() ?? new List<CodesysInstanceRecord>(); }
                    catch { cachedInstances = new List<CodesysInstanceRecord>(); }
                }
                return cachedInstances;
            }

            // 2. CODESYS .~u lock file check
            if (File.Exists(lockFilePath) &&
                TryParseCodesysLockFile(lockFilePath, out string lockUser, out string lockMachine, out int lockPid, out DateTime? hbUtc))
            {
                string hbStr = hbUtc.HasValue ? hbUtc.Value.ToString("yyyy-MM-ddTHH:mm:ssZ") : null;
                if (string.Equals(lockMachine, curMachine, StringComparison.OrdinalIgnoreCase))
                {
                    if (lockPid == curPid)
                    {
                        // Owned by current process; not locked by another instance.
                    }
                    else if (lockPid > 0 && !aliveCheck(lockPid))
                    {
                        result.isStaleLock = true;
                        result.holderUser = lockUser;
                        result.holderMachine = lockMachine;
                        result.holderPid = lockPid;
                        result.heartbeatUtc = hbStr;
                    }
                    else if (lockPid > 0)
                    {
                        string pipe = FindPipeForPid(GetInstances(), lockPid);
                        result.isLocked = true;
                        result.lockSource = "codesys_lock_file";
                        result.holderUser = lockUser;
                        result.holderMachine = lockMachine;
                        result.holderPid = lockPid;
                        result.holderPipeName = pipe;
                        result.heartbeatUtc = hbStr;
                        result.message = FormatLockErrorMessage(result);
                        return result;
                    }
                }
                else if (!string.IsNullOrWhiteSpace(lockMachine))
                {
                    result.isLocked = true;
                    result.lockSource = "codesys_lock_file";
                    result.holderUser = lockUser;
                    result.holderMachine = lockMachine;
                    result.holderPid = lockPid;
                    result.heartbeatUtc = hbStr;
                    result.message = FormatLockErrorMessage(result);
                    return result;
                }
            }

            // 3. InstanceRegistry cross-check
            foreach (var rec in GetInstances())
            {
                if (rec == null || rec.pid == curPid || string.IsNullOrWhiteSpace(rec.projectPath)) continue;
                try
                {
                    string recFull = Path.GetFullPath(rec.projectPath.Trim());
                    if (string.Equals(recFull, fullPath, StringComparison.OrdinalIgnoreCase))
                    {
                        result.isLocked = true;
                        result.lockSource = "instance_registry";
                        result.holderPid = rec.pid;
                        result.holderPipeName = rec.pipeName;
                        result.message = FormatLockErrorMessage(result);
                        return result;
                    }
                }
                catch { }
            }

            // 4. OS file lock check
            if (File.Exists(fullPath))
            {
                try
                {
                    using (new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    {
                        // File is readable without sharing violation.
                    }
                }
                catch (IOException)
                {
                    result.isLocked = true;
                    result.lockSource = "os_file_lock";
                    result.message = FormatLockErrorMessage(result);
                    return result;
                }
                catch { }
            }

            return result;
        }

        public static string FormatLockErrorMessage(ProjectLockInfo info)
        {
            if (info == null) return "Project file is locked.";

            var sb = new StringBuilder();
            sb.Append($"Project file is locked: '{info.projectPath}' (source: {info.lockSource}).");

            var details = new List<string>();
            if (!string.IsNullOrWhiteSpace(info.holderUser) || !string.IsNullOrWhiteSpace(info.holderMachine))
            {
                details.Add($"holder={info.holderUser ?? "?"}@{info.holderMachine ?? "?"}");
            }
            if (info.holderPid > 0)
            {
                details.Add($"PID={info.holderPid}");
            }
            if (!string.IsNullOrWhiteSpace(info.holderPipeName))
            {
                details.Add($"pipe={info.holderPipeName}");
            }
            if (!string.IsNullOrWhiteSpace(info.heartbeatUtc))
            {
                details.Add($"heartbeatUtc={info.heartbeatUtc}");
            }

            if (details.Count > 0)
            {
                sb.Append(" ").Append(string.Join(", ", details)).Append('.');
            }

            if (!string.IsNullOrWhiteSpace(info.holderPipeName))
            {
                sb.Append($" Use switch_codesys_instance(pipe_name=\"{info.holderPipeName}\") instead of double-opening.");
            }
            else
            {
                sb.Append(" Close the project in the holding CODESYS instance or call list_codesys_instances() to locate it. Pass ignore_lock=true only if you are certain the lock is stale.");
            }

            return sb.ToString();
        }

        private static string FindPipeForPid(List<CodesysInstanceRecord> instances, int pid)
        {
            if (instances == null || pid <= 0) return null;
            foreach (var rec in instances)
            {
                if (rec != null && rec.pid == pid && !string.IsNullOrWhiteSpace(rec.pipeName))
                {
                    return rec.pipeName;
                }
            }
            return null;
        }
    }
}
