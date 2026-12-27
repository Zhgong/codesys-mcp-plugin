using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using System.Threading;

namespace CodesysMcp
{
    public class SoftPlcProcessInfo
    {
        public int pid { get; set; }
        public string processName { get; set; }
        public string exePath { get; set; }
        public string startTimeUtc { get; set; }
        public long uptimeSeconds { get; set; }
    }

    public class SoftPlcServiceInfo
    {
        public string name { get; set; }
        public string state { get; set; }
        public int rawStateCode { get; set; }
    }

    public class SoftPlcManageResult
    {
        public bool success { get; set; }
        public string action { get; set; }
        public bool isRunning { get; set; }
        public string mode { get; set; } = "Stopped";
        public string resolvedExePath { get; set; }
        public string resolvedVersion { get; set; }
        public bool gatewayPortReachable { get; set; }
        public List<SoftPlcProcessInfo> processes { get; set; } = new List<SoftPlcProcessInfo>();
        public List<SoftPlcServiceInfo> services { get; set; } = new List<SoftPlcServiceInfo>();
        public bool restarted { get; set; }
        public string message { get; set; }
        public List<string> hints { get; set; } = new List<string>();
    }

    public static class SoftPlcManager
    {
        private static readonly string[] ControlServiceNames =
        {
            "CODESYS Control Win V3 - x64",
            "CODESYS Control Win V3"
        };

        private static readonly string[] AllServiceNames =
        {
            "CODESYS Control Win V3 - x64",
            "CODESYS Control Win V3",
            "CODESYS Gateway V3",
            "CODESYS ServiceControl"
        };

        private static readonly Regex ScStateRegex = new Regex(@"(?:STATE|状态|ZUSTAND|ÉTAT|ETAT)\s*:\s*(\d+)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex VersionRegex = new Regex(@"3\.5\.\d+(?:\.\d+)?", RegexOptions.Compiled);

        public static string NormalizeAction(string action)
        {
            if (string.IsNullOrWhiteSpace(action)) return "status";
            string normalized = action.Trim().ToLowerInvariant();
            switch (normalized)
            {
                case "status":
                case "start":
                case "stop":
                case "restart":
                    return normalized;
                default:
                    throw new ArgumentException($"Unsupported action '{action}'. Expected one of: status, start, stop, restart.");
            }
        }

        public static string ParseScQueryState(string scOutput, out int stateCode)
        {
            stateCode = 0;
            if (string.IsNullOrWhiteSpace(scOutput)) return "Unknown";

            if (scOutput.IndexOf("1060", StringComparison.Ordinal) >= 0)
            {
                stateCode = 1060;
                return "NotInstalled";
            }

            var match = ScStateRegex.Match(scOutput);
            if (!match.Success || !int.TryParse(match.Groups[1].Value, out stateCode))
            {
                return "Unknown";
            }

            switch (stateCode)
            {
                case 1: return "Stopped";
                case 2: return "StartPending";
                case 3: return "StopPending";
                case 4: return "Running";
                case 5: return "ContinuePending";
                case 6: return "PausePending";
                case 7: return "Paused";
                default: return "Unknown";
            }
        }

        public static string ExtractVersionFromPath(string exePath)
        {
            if (string.IsNullOrWhiteSpace(exePath)) return null;
            var match = VersionRegex.Match(exePath);
            return match.Success ? match.Value : null;
        }

        public static string ResolveSoftPlcExecutable(
            string version,
            string explicitExePath,
            string activeIdeExePath = null,
            Func<string, bool> fileExists = null,
            Func<IEnumerable<string>> candidateRootsProvider = null)
        {
            Func<string, bool> exists = fileExists ?? File.Exists;

            if (!string.IsNullOrWhiteSpace(explicitExePath))
            {
                string trimmed = explicitExePath.Trim();
                if (!exists(trimmed))
                {
                    throw new FileNotFoundException($"Explicit SoftPLC executable not found: '{trimmed}'.", trimmed);
                }
                return trimmed;
            }

            string verNorm = string.IsNullOrWhiteSpace(version) ? "auto" : version.Trim().ToLowerInvariant();
            bool isAuto = verNorm == "auto" || verNorm == "*";

            if (isAuto && !string.IsNullOrWhiteSpace(activeIdeExePath))
            {
                // Typical layout: <InstallRoot>\CODESYS\Common\CODESYS.exe -> <InstallRoot>\GatewayPLC\CODESYSControlService.exe
                try
                {
                    string dir = Path.GetDirectoryName(activeIdeExePath.Trim());
                    for (int i = 0; i < 4 && !string.IsNullOrEmpty(dir); i++)
                    {
                        string candidate = Path.Combine(dir, "GatewayPLC", "CODESYSControlService.exe");
                        if (exists(candidate))
                        {
                            return candidate;
                        }
                        dir = Path.GetDirectoryName(dir);
                    }
                }
                catch { }
            }

            var roots = new List<string>();
            if (candidateRootsProvider != null)
            {
                var supplied = candidateRootsProvider();
                if (supplied != null) roots.AddRange(supplied.Where(r => !string.IsNullOrWhiteSpace(r)));
            }
            else
            {
                foreach (var baseDir in new[] { @"C:\Program Files", @"C:\Program Files (x86)" })
                {
                    try
                    {
                        if (!Directory.Exists(baseDir)) continue;
                        roots.AddRange(Directory.GetDirectories(baseDir, "CODESYS*"));
                    }
                    catch { }
                }
            }

            var candidates = new List<string>();
            foreach (var root in roots)
            {
                string candidate = Path.Combine(root, "GatewayPLC", "CODESYSControlService.exe");
                if (!exists(candidate)) continue;

                if (!isAuto)
                {
                    string extracted = ExtractVersionFromPath(candidate) ?? string.Empty;
                    if (!extracted.StartsWith(verNorm, StringComparison.OrdinalIgnoreCase) &&
                        candidate.IndexOf(verNorm, StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        continue;
                    }
                }
                candidates.Add(candidate);
            }

            if (candidates.Count == 0) return null;

            return candidates
                .OrderByDescending(p =>
                {
                    string vStr = ExtractVersionFromPath(p);
                    if (vStr != null && Version.TryParse(vStr, out var v)) return v;
                    return new Version(0, 0, 0, 0);
                })
                .ThenByDescending(p => p.IndexOf("(x86)", StringComparison.OrdinalIgnoreCase) < 0)
                .FirstOrDefault();
        }

        public static bool IsTcpPortOpen(string host, int port, int timeoutMs = 400)
        {
            if (string.IsNullOrWhiteSpace(host) || port <= 0 || port > 65535) return false;
            try
            {
                using (var client = new TcpClient())
                {
                    var ar = client.BeginConnect(host, port, null, null);
                    if (!ar.AsyncWaitHandle.WaitOne(timeoutMs))
                    {
                        return false;
                    }
                    client.EndConnect(ar);
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        public static SoftPlcServiceInfo QueryWindowsService(string serviceName)
        {
            var info = new SoftPlcServiceInfo { name = serviceName, state = "Unknown", rawStateCode = 0 };
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "sc.exe",
                    Arguments = $"query \"{serviceName}\"",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };
                using (var proc = Process.Start(psi))
                {
                    if (proc == null) return info;
                    string stdout = proc.StandardOutput.ReadToEnd();
                    string stderr = proc.StandardError.ReadToEnd();
                    proc.WaitForExit(3000);
                    string combined = (stdout ?? string.Empty) + "\n" + (stderr ?? string.Empty);
                    info.state = ParseScQueryState(combined, out int code);
                    info.rawStateCode = code;
                }
            }
            catch { }
            return info;
        }

        private static string GetActiveIdeExePathSafe()
        {
            try
            {
                string current = Process.GetCurrentProcess()?.MainModule?.FileName;
                if (!string.IsNullOrWhiteSpace(current) &&
                    current.IndexOf("CODESYS.exe", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return current;
                }
            }
            catch { }
            return null;
        }

        private static SoftPlcManageResult CollectStatus(string action, string resolvedExe)
        {
            var res = new SoftPlcManageResult
            {
                success = true,
                action = action,
                resolvedExePath = resolvedExe,
                resolvedVersion = ExtractVersionFromPath(resolvedExe)
            };

            try
            {
                foreach (var proc in Process.GetProcessesByName("CODESYSControlService"))
                {
                    using (proc)
                    {
                        var pi = new SoftPlcProcessInfo
                        {
                            pid = proc.Id,
                            processName = proc.ProcessName
                        };
                        try { pi.exePath = proc.MainModule?.FileName; } catch { }
                        try
                        {
                            var st = proc.StartTime.ToUniversalTime();
                            pi.startTimeUtc = st.ToString("o");
                            pi.uptimeSeconds = (long)Math.Max(0, (DateTime.UtcNow - st).TotalSeconds);
                        }
                        catch { }

                        if (string.IsNullOrEmpty(res.resolvedExePath) && !string.IsNullOrEmpty(pi.exePath))
                        {
                            res.resolvedExePath = pi.exePath;
                            res.resolvedVersion = ExtractVersionFromPath(pi.exePath);
                        }
                        res.processes.Add(pi);
                    }
                }
            }
            catch { }

            foreach (var svcName in AllServiceNames)
            {
                res.services.Add(QueryWindowsService(svcName));
            }

            bool controlSvcRunning = res.services.Any(s =>
                ControlServiceNames.Any(n => string.Equals(n, s.name, StringComparison.OrdinalIgnoreCase)) &&
                string.Equals(s.state, "Running", StringComparison.OrdinalIgnoreCase));

            res.gatewayPortReachable = IsTcpPortOpen("127.0.0.1", 1217, 400);

            if (controlSvcRunning)
            {
                res.mode = "WindowsService";
                res.isRunning = true;
            }
            else if (res.processes.Count > 0)
            {
                res.mode = "UserProcess";
                res.isRunning = true;
            }
            else
            {
                res.mode = "Stopped";
                res.isRunning = false;
            }

            return res;
        }

        private static bool TryStopUserProcesses(out string errorMessage, out bool accessDenied)
        {
            errorMessage = null;
            accessDenied = false;

            if (CodesysContext.Online != null && CodesysOnlineHelper.GetCachedOnlineApp() != null)
            {
                try { CodesysOnlineHelper.PlcLogout(); } catch { }
            }

            Process[] procs;
            try
            {
                procs = Process.GetProcessesByName("CODESYSControlService");
            }
            catch (Exception ex)
            {
                errorMessage = "Failed to enumerate CODESYSControlService processes: " + ex.Message;
                return false;
            }

            foreach (var proc in procs)
            {
                using (proc)
                {
                    try
                    {
                        if (!proc.HasExited)
                        {
                            proc.Kill();
                            proc.WaitForExit(3000);
                        }
                    }
                    catch (Win32Exception ex)
                    {
                        accessDenied = true;
                        errorMessage = $"Access denied stopping CODESYSControlService (PID {proc.Id}): {ex.Message}";
                        return false;
                    }
                    catch (UnauthorizedAccessException ex)
                    {
                        accessDenied = true;
                        errorMessage = $"Access denied stopping CODESYSControlService (PID {proc.Id}): {ex.Message}";
                        return false;
                    }
                    catch (Exception ex)
                    {
                        errorMessage = $"Failed to stop CODESYSControlService (PID {proc.Id}): {ex.Message}";
                        return false;
                    }
                }
            }

            for (int i = 0; i < 12; i++)
            {
                var remaining = Process.GetProcessesByName("CODESYSControlService");
                if (remaining.Length == 0) return true;
                foreach (var r in remaining) r.Dispose();
                Thread.Sleep(250);
            }

            return Process.GetProcessesByName("CODESYSControlService").Length == 0;
        }

        private static bool TryStartUserProcess(string exePath, int waitReadyMs, out string errorMessage)
        {
            errorMessage = null;
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = exePath,
                    Arguments = "-d",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WorkingDirectory = Path.GetDirectoryName(exePath) ?? string.Empty
                };
                var started = Process.Start(psi);
                if (started == null)
                {
                    errorMessage = $"Process.Start returned null for '{exePath}'.";
                    return false;
                }

                var sw = Stopwatch.StartNew();
                while (sw.ElapsedMilliseconds < waitReadyMs)
                {
                    if (started.HasExited)
                    {
                        errorMessage = $"CODESYSControlService exited prematurely with code {started.ExitCode}.";
                        return false;
                    }

                    bool hasProc = Process.GetProcessesByName("CODESYSControlService").Length > 0;
                    if (hasProc && IsTcpPortOpen("127.0.0.1", 1217, 300))
                    {
                        return true;
                    }
                    Thread.Sleep(250);
                }

                // Process is alive even if port check timed out
                if (!started.HasExited)
                {
                    return true;
                }

                errorMessage = $"CODESYSControlService exited with code {started.ExitCode} before becoming ready.";
                return false;
            }
            catch (Exception ex)
            {
                errorMessage = $"Failed to start '{exePath} -d': {ex.Message}";
                return false;
            }
        }

        public static SoftPlcManageResult ManageSoftPlc(
            string action = "status",
            string version = "auto",
            string exePath = null,
            int waitReadyMs = 8000)
        {
            string act = NormalizeAction(action);
            if (waitReadyMs < 1000) waitReadyMs = 1000;
            if (waitReadyMs > 30000) waitReadyMs = 30000;

            string resolvedExe;
            try
            {
                resolvedExe = ResolveSoftPlcExecutable(version, exePath, GetActiveIdeExePathSafe());
            }
            catch (Exception ex)
            {
                var errRes = CollectStatus(act, null);
                errRes.success = false;
                errRes.message = ex.Message;
                errRes.hints.Add("Verify exe_path points to an installed CODESYSControlService.exe, or omit exe_path and use version='auto'.");
                return errRes;
            }

            if (act == "status")
            {
                var status = CollectStatus(act, resolvedExe);
                status.message = status.isRunning
                    ? $"Local SoftPLC is running (mode={status.mode}, processes={status.processes.Count}, gatewayPort1217={status.gatewayPortReachable})."
                    : $"Local SoftPLC is stopped (gatewayPort1217={status.gatewayPortReachable}).";
                if (!status.isRunning)
                {
                    status.hints.Add("Call manage_softplc(action=\"start\") or manage_softplc(action=\"restart\") to start the local user-mode SoftPLC.");
                }
                return status;
            }

            var current = CollectStatus(act, resolvedExe);

            if (act == "stop")
            {
                if (!current.isRunning)
                {
                    current.message = "Local SoftPLC is already stopped.";
                    return current;
                }

                if (current.mode == "WindowsService" && current.processes.Count == 0)
                {
                    current.success = false;
                    current.message = "Local SoftPLC is running as a Windows Service; stopping it requires elevated Administrator privileges or the CODESYS tray icon.";
                    current.hints.Add("Restart via CODESYS Control Win SysTray or run from an elevated Administrator session.");
                    return current;
                }

                if (!TryStopUserProcesses(out string stopErr, out bool accessDenied))
                {
                    var failStatus = CollectStatus(act, resolvedExe);
                    failStatus.success = false;
                    failStatus.message = stopErr ?? "Failed to stop local SoftPLC.";
                    if (accessDenied)
                    {
                        failStatus.hints.Add("The SoftPLC process may be running as a Windows Service or under another account. Use the CODESYS Control Win SysTray or an elevated Administrator session.");
                    }
                    return failStatus;
                }

                var afterStop = CollectStatus(act, resolvedExe);
                afterStop.success = !afterStop.isRunning;
                afterStop.message = afterStop.success
                    ? "Stopped local user-mode SoftPLC."
                    : "SoftPLC still appears to be running after stop attempt.";
                return afterStop;
            }

            if (act == "start")
            {
                if (current.isRunning)
                {
                    current.message = $"Local SoftPLC is already running (mode={current.mode}, processes={current.processes.Count}, gatewayPort1217={current.gatewayPortReachable}).";
                    return current;
                }

                if (string.IsNullOrEmpty(resolvedExe))
                {
                    current.success = false;
                    current.message = $"Could not locate CODESYSControlService.exe for version='{version ?? "auto"}'.";
                    current.hints.Add("Pass an explicit exe_path pointing to GatewayPLC\\CODESYSControlService.exe.");
                    return current;
                }

                if (!TryStartUserProcess(resolvedExe, waitReadyMs, out string startErr))
                {
                    var failStatus = CollectStatus(act, resolvedExe);
                    failStatus.success = false;
                    failStatus.message = startErr;
                    return failStatus;
                }

                var afterStart = CollectStatus(act, resolvedExe);
                afterStart.success = afterStart.isRunning;
                afterStart.message = afterStart.success
                    ? $"Started local user-mode SoftPLC (version={afterStart.resolvedVersion ?? "unknown"}, gatewayPort1217={afterStart.gatewayPortReachable})."
                    : "SoftPLC process did not remain running after start.";
                if (afterStart.success)
                {
                    afterStart.hints.Add("Call plc_login(mode=\"download\", ensure_running=true) to connect and start the PLC application.");
                }
                return afterStart;
            }

            // restart
            if (current.mode == "WindowsService" && current.processes.Count == 0)
            {
                current.success = false;
                current.message = "Local SoftPLC is running as a Windows Service; restarting it requires elevated Administrator privileges or the CODESYS tray icon.";
                current.hints.Add("Restart via CODESYS Control Win SysTray or run from an elevated Administrator session.");
                return current;
            }

            if (current.processes.Count > 0)
            {
                if (!TryStopUserProcesses(out string stopErr, out bool accessDenied))
                {
                    var failStatus = CollectStatus(act, resolvedExe);
                    failStatus.success = false;
                    failStatus.message = stopErr ?? "Failed to stop existing SoftPLC process before restart.";
                    if (accessDenied)
                    {
                        failStatus.hints.Add("The SoftPLC process may be running as a Windows Service or under another account. Use the CODESYS Control Win SysTray or an elevated Administrator session.");
                    }
                    return failStatus;
                }
                Thread.Sleep(500);
            }

            if (string.IsNullOrEmpty(resolvedExe))
            {
                var failStatus = CollectStatus(act, null);
                failStatus.success = false;
                failStatus.message = $"Could not locate CODESYSControlService.exe for version='{version ?? "auto"}'.";
                failStatus.hints.Add("Pass an explicit exe_path pointing to GatewayPLC\\CODESYSControlService.exe.");
                return failStatus;
            }

            if (!TryStartUserProcess(resolvedExe, waitReadyMs, out string restartErr))
            {
                var failStatus = CollectStatus(act, resolvedExe);
                failStatus.success = false;
                failStatus.message = restartErr;
                return failStatus;
            }

            var afterRestart = CollectStatus(act, resolvedExe);
            afterRestart.success = afterRestart.isRunning;
            afterRestart.restarted = afterRestart.success;
            afterRestart.message = afterRestart.success
                ? $"Restarted local user-mode SoftPLC (version={afterRestart.resolvedVersion ?? "unknown"}, pids=[{string.Join(", ", afterRestart.processes.Select(p => p.pid))}], gatewayPort1217={afterRestart.gatewayPortReachable})."
                : "SoftPLC process did not remain running after restart.";
            if (afterRestart.success)
            {
                afterRestart.hints.Add("Call plc_login(mode=\"download\", ensure_running=true) to connect and start the PLC application.");
            }
            return afterRestart;
        }
    }
}
