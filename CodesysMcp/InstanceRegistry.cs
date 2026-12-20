using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace CodesysMcp
{
    public class CodesysInstanceRecord
    {
        public int pid { get; set; }
        public string pipeName { get; set; }
        public string ideVersion { get; set; }
        public string ideProfile { get; set; }
        public string uiMode { get; set; }
        public string projectName { get; set; }
        public string projectPath { get; set; }
        public string startedAtUtc { get; set; }
        public string updatedAtUtc { get; set; }
        public bool isCurrent { get; set; }
    }

    public static class InstanceRegistry
    {
        private const string RegistryMutexName = "Local\\CodesysMcp_InstanceRegistry";
        private static readonly object _inProcessLock = new object();
        private static readonly JavaScriptSerializer _json = new JavaScriptSerializer();

        public static Func<int, bool> ProcessAliveCheckerForTesting { get; set; }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool WaitNamedPipeW(string lpNamedPipeName, uint nTimeOut);

        public static string ResolveRegistryPath()
        {
            string envPath = Environment.GetEnvironmentVariable("CODESYS_MCP_INSTANCES_FILE");
            if (!string.IsNullOrWhiteSpace(envPath))
            {
                return envPath.Trim();
            }

            string userHome = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrWhiteSpace(userHome))
            {
                return Path.Combine(userHome, ".codesys-mcp-plugin", "instances.json");
            }

            return Path.Combine(Path.GetTempPath(), "codesys-mcp-plugin", "instances.json");
        }

        public static bool IsProcessAlive(int pid)
        {
            if (pid <= 0) return false;
            var checker = ProcessAliveCheckerForTesting;
            if (checker != null) return checker(pid);

            try
            {
                using (var proc = Process.GetProcessById(pid))
                {
                    return proc != null && !proc.HasExited;
                }
            }
            catch
            {
                return false;
            }
        }

        public static bool IsNamedPipeOccupied(string pipeName)
        {
            if (string.IsNullOrWhiteSpace(pipeName)) return false;
            try
            {
                return WaitNamedPipeW(@"\\.\pipe\" + pipeName.Trim(), 50);
            }
            catch
            {
                return false;
            }
        }

        public static string ResolveEffectivePipeName(string requestedPipe, int currentPid, Func<string, bool> isPipeOccupied = null)
        {
            string trimmed = (requestedPipe ?? string.Empty).Trim();
            if (string.Equals(trimmed, "auto", StringComparison.OrdinalIgnoreCase))
            {
                return $"{McpServer.DefaultPipeName}_{currentPid}";
            }

            if (trimmed.Length == 0 || string.Equals(trimmed, McpServer.DefaultPipeName, StringComparison.OrdinalIgnoreCase))
            {
                var live = ListLiveInstances();
                bool takenByOtherRecord = false;
                foreach (var rec in live)
                {
                    if (rec != null && rec.pid != currentPid &&
                        string.Equals(rec.pipeName, McpServer.DefaultPipeName, StringComparison.OrdinalIgnoreCase))
                    {
                        takenByOtherRecord = true;
                        break;
                    }
                }

                bool occupied = takenByOtherRecord || (isPipeOccupied ?? IsNamedPipeOccupied)(McpServer.DefaultPipeName);
                if (occupied)
                {
                    return $"{McpServer.DefaultPipeName}_{currentPid}";
                }
                return McpServer.DefaultPipeName;
            }

            return trimmed;
        }

        public static void RegisterInstance(CodesysInstanceRecord record)
        {
            if (record == null || record.pid <= 0 || string.IsNullOrWhiteSpace(record.pipeName)) return;
            string nowUtc = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");
            if (string.IsNullOrEmpty(record.startedAtUtc)) record.startedAtUtc = nowUtc;
            record.updatedAtUtc = nowUtc;
            record.isCurrent = false;

            WithRegistryLock(() =>
            {
                string path = ResolveRegistryPath();
                var list = ReadAndPruneUnlocked(path, out _);
                list.RemoveAll(r => r == null || r.pid == record.pid || string.Equals(r.pipeName, record.pipeName, StringComparison.OrdinalIgnoreCase));
                list.Add(record);
                WriteUnlocked(path, list);
            });
        }

        public static void UpdateProject(int pid, string projectName, string projectPath)
        {
            if (pid <= 0) return;
            WithRegistryLock(() =>
            {
                string path = ResolveRegistryPath();
                var list = ReadAndPruneUnlocked(path, out bool dirty);
                foreach (var rec in list)
                {
                    if (rec != null && rec.pid == pid)
                    {
                        rec.projectName = projectName ?? string.Empty;
                        rec.projectPath = projectPath ?? string.Empty;
                        rec.updatedAtUtc = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");
                        dirty = true;
                        break;
                    }
                }
                if (dirty) WriteUnlocked(path, list);
            });
        }

        public static void UnregisterInstance(int pid)
        {
            if (pid <= 0) return;
            WithRegistryLock(() =>
            {
                string path = ResolveRegistryPath();
                if (!File.Exists(path)) return;
                var list = ReadAndPruneUnlocked(path, out bool dirty);
                int removed = list.RemoveAll(r => r == null || r.pid == pid);
                if (dirty || removed > 0) WriteUnlocked(path, list);
            });
        }

        public static List<CodesysInstanceRecord> ListLiveInstances(string currentPipeName = null)
        {
            List<CodesysInstanceRecord> result = new List<CodesysInstanceRecord>();
            WithRegistryLock(() =>
            {
                string path = ResolveRegistryPath();
                var list = ReadAndPruneUnlocked(path, out bool dirty);
                if (dirty && File.Exists(path))
                {
                    WriteUnlocked(path, list);
                }
                foreach (var rec in list)
                {
                    rec.isCurrent = !string.IsNullOrEmpty(currentPipeName) &&
                                    string.Equals(rec.pipeName, currentPipeName, StringComparison.OrdinalIgnoreCase);
                    result.Add(rec);
                }
            });
            return result;
        }

        private static void WithRegistryLock(Action action)
        {
            lock (_inProcessLock)
            {
                Mutex mutex = null;
                bool acquired = false;
                try
                {
                    mutex = new Mutex(false, RegistryMutexName);
                    try
                    {
                        acquired = mutex.WaitOne(3000);
                    }
                    catch (AbandonedMutexException)
                    {
                        acquired = true;
                    }
                    action();
                }
                catch
                {
                }
                finally
                {
                    if (acquired && mutex != null)
                    {
                        try { mutex.ReleaseMutex(); } catch { }
                    }
                    if (mutex != null)
                    {
                        try { mutex.Dispose(); } catch { }
                    }
                }
            }
        }

        private static List<CodesysInstanceRecord> ReadAndPruneUnlocked(string path, out bool dirty)
        {
            dirty = false;
            var live = new List<CodesysInstanceRecord>();
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return live;

            try
            {
                string raw = File.ReadAllText(path, new UTF8Encoding(false));
                if (string.IsNullOrWhiteSpace(raw)) return live;
                var parsed = _json.Deserialize<List<CodesysInstanceRecord>>(raw);
                if (parsed == null) return live;

                foreach (var rec in parsed)
                {
                    if (rec == null || string.IsNullOrWhiteSpace(rec.pipeName) || !IsProcessAlive(rec.pid))
                    {
                        dirty = true;
                        continue;
                    }
                    live.Add(rec);
                }
            }
            catch
            {
                dirty = true;
            }
            return live;
        }

        private static void WriteUnlocked(string path, List<CodesysInstanceRecord> records)
        {
            try
            {
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                string json = _json.Serialize(records ?? new List<CodesysInstanceRecord>());
                string tmpPath = path + ".tmp." + Guid.NewGuid().ToString("N");
                File.WriteAllText(tmpPath, json, new UTF8Encoding(false));
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
                File.Move(tmpPath, path);
            }
            catch
            {
            }
        }
    }
}
