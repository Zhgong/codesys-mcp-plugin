using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;

namespace CodesysMcp
{
    public class PluginReloadResult
    {
        public bool success { get; set; }
        public string dllPath { get; set; }
        public string previousVersion { get; set; }
        public string newVersion { get; set; }
        public long dllSizeBytes { get; set; }
        public string pipeName { get; set; }
        public int reloadGeneration { get; set; }
        public string message { get; set; }
    }

    public static class ServerBootstrap
    {
        private static McpServer _server;
        private static bool _processExitHooked;

        public static string ActivePipeName { get; private set; } = McpServer.DefaultPipeName;

        public static int ReloadGeneration
        {
            get
            {
                object val = AppDomain.CurrentDomain.GetData("CodesysMcp_ReloadCount");
                return val is int i ? i : 0;
            }
        }

        public static string ResolveReloadDllPath(string explicitPath = null, string currentAssemblyLocation = null)
        {
            if (!string.IsNullOrWhiteSpace(explicitPath))
            {
                return explicitPath.Trim();
            }

            string fromAppDomain = AppDomain.CurrentDomain.GetData("CodesysMcp_SourceDllPath") as string;
            if (!string.IsNullOrWhiteSpace(fromAppDomain) && File.Exists(fromAppDomain))
            {
                return fromAppDomain;
            }

            string fromEnv = Environment.GetEnvironmentVariable("CODESYS_MCP_DLL_PATH");
            if (!string.IsNullOrWhiteSpace(fromEnv) && File.Exists(fromEnv))
            {
                return fromEnv;
            }

            string asmLoc = currentAssemblyLocation;
            if (string.IsNullOrWhiteSpace(asmLoc))
            {
                try { asmLoc = Assembly.GetExecutingAssembly().Location; } catch { asmLoc = null; }
            }

            if (!string.IsNullOrWhiteSpace(asmLoc))
            {
                string dir = Path.GetDirectoryName(asmLoc);
                if (!string.IsNullOrWhiteSpace(dir))
                {
                    if (string.Equals(Path.GetFileName(dir), "shadow", StringComparison.OrdinalIgnoreCase))
                    {
                        string parent = Path.GetDirectoryName(dir);
                        if (!string.IsNullOrWhiteSpace(parent))
                        {
                            string candidateParent = Path.Combine(parent, "CodesysMcp.dll");
                            if (File.Exists(candidateParent)) return candidateParent;
                        }
                    }

                    string candidate = Path.Combine(dir, "CodesysMcp.dll");
                    if (File.Exists(candidate)) return candidate;
                }
            }

            return null;
        }

        public static PluginReloadResult ScheduleHotReload(string explicitDllPath = null, int delayMs = 150)
        {
            string dllPath = ResolveReloadDllPath(explicitDllPath);
            if (string.IsNullOrWhiteSpace(dllPath) || !File.Exists(dllPath))
            {
                throw new FileNotFoundException($"CodesysMcp.dll not found for hot-reload: '{dllPath ?? "(unresolved)"}'");
            }

            byte[] rawBytes = File.ReadAllBytes(dllPath);
            string prevVersion = CodesysIdeUiHelper.GetServerVersion();
            string newVersion = prevVersion;
            try
            {
                var an = AssemblyName.GetAssemblyName(dllPath);
                if (an?.Version != null)
                {
                    newVersion = an.Version.Revision > 0 ? an.Version.ToString(4) : an.Version.ToString(3);
                }
            }
            catch { }

            string pipe = ActivePipeName ?? McpServer.DefaultPipeName;
            if (!CodesysContext.IsInitialized)
            {
                return new PluginReloadResult
                {
                    success = false,
                    dllPath = dllPath,
                    previousVersion = prevVersion,
                    newVersion = newVersion,
                    dllSizeBytes = rawBytes.Length,
                    pipeName = pipe,
                    reloadGeneration = ReloadGeneration,
                    message = "Cannot hot-reload: CODESYS context is not initialized (offline/unit-test mode)."
                };
            }

            int clampedDelay = Math.Max(50, Math.Min(2000, delayMs));
            int nextGen = ReloadGeneration + 1;
            var projs = CodesysContext.Projects;
            var sys = CodesysContext.RawSystem ?? CodesysContext.System;
            var onl = CodesysContext.Online;
            if (CodesysContext.LibraryManager != null)
            {
                AppDomain.CurrentDomain.SetData("CodesysMcp_LibraryManager", CodesysContext.LibraryManager);
            }

            var reloadThread = new Thread(() =>
            {
                Thread.Sleep(clampedDelay);
                try
                {
                    Stop();
                    Thread.Sleep(150);

                    var newAsm = Assembly.Load(rawBytes);
                    var bootstrapType = newAsm.GetType("CodesysMcp.ServerBootstrap");
                    if (bootstrapType == null)
                        throw new InvalidOperationException("CodesysMcp.ServerBootstrap not found in reloaded assembly.");

                    var startMethod = bootstrapType.GetMethod("Start", new[] { typeof(object), typeof(object), typeof(object), typeof(string) });
                    if (startMethod == null)
                        throw new InvalidOperationException("ServerBootstrap.Start(projects, system, online, pipeName) not found in reloaded assembly.");

                    AppDomain.CurrentDomain.SetData("CodesysMcp_SourceDllPath", dllPath);
                    AppDomain.CurrentDomain.SetData("CodesysMcp_ReloadCount", nextGen);

                    try
                    {
                        CodesysContext.RunOnPrimaryThread(() =>
                        {
                            startMethod.Invoke(null, new object[] { projs, sys, onl, pipe });
                        });
                    }
                    catch
                    {
                        startMethod.Invoke(null, new object[] { projs, sys, onl, pipe });
                    }
                }
                catch (Exception ex)
                {
                    string msg = $"[CodesysMcp] Hot-reload (gen {nextGen}) failed: {ex}";
                    Console.WriteLine(msg);
                    try { CodesysContext.LogToIde(msg); } catch { }
                }
            })
            {
                IsBackground = true,
                Name = $"CodesysMcp_HotReload_{nextGen}"
            };
            reloadThread.Start();

            return new PluginReloadResult
            {
                success = true,
                dllPath = dllPath,
                previousVersion = prevVersion,
                newVersion = newVersion,
                dllSizeBytes = rawBytes.Length,
                pipeName = pipe,
                reloadGeneration = nextGen,
                message = $"Hot-reload scheduled (gen {nextGen}, {prevVersion} -> {newVersion}, {rawBytes.Length} bytes) on pipe '{pipe}' in {clampedDelay}ms."
            };
        }

        public static string BuildStartupBanner(string pipeName = null)
        {
            string ver = CodesysIdeUiHelper.GetServerVersion();
            int toolCount = McpServer.RegisteredToolCount;
            string readOnlyTag = McpServer.IsReadOnlyMode() ? " [READ-ONLY]" : string.Empty;
            return $"[CODESYS MCP] Native Stdio/Pipe MCP Server v{ver} ready on \\\\.\\pipe\\{pipeName ?? ActivePipeName ?? McpServer.DefaultPipeName} ({toolCount} Tools Available){readOnlyTag}";
        }

        public static void Start(object projects, object system, string pipeName = McpServer.DefaultPipeName)
        {
            Start(projects, system, null, pipeName);
        }

        public static void Start(object projects, object system, object online, string pipeName = McpServer.DefaultPipeName)
        {
            try
            {
                var prevStop = AppDomain.CurrentDomain.GetData("CodesysMcp_ActiveServerStopAction") as Action;
                if (prevStop != null)
                {
                    try { prevStop(); } catch { }
                }

                Console.WriteLine("[CodesysMcp] Initializing context with projects, system, and online...");
                CodesysContext.Initialize(projects, system, online);

                if (_server != null)
                {
                    _server.Stop();
                }

                int currentPid = Process.GetCurrentProcess().Id;
                string effectivePipe = InstanceRegistry.ResolveEffectivePipeName(pipeName, currentPid);
                ActivePipeName = effectivePipe;

                _server = new McpServer(effectivePipe);
                _server.Start();
                AppDomain.CurrentDomain.SetData("CodesysMcp_ActiveServerStopAction", new Action(() => Stop()));

                if (!_processExitHooked)
                {
                    _processExitHooked = true;
                    AppDomain.CurrentDomain.ProcessExit += (s, e) =>
                    {
                        try { InstanceRegistry.UnregisterInstance(currentPid); } catch { }
                    };
                }

                try
                {
                    var env = CodesysIdeUiHelper.GetIdeEnvironmentInfo();
                    string projName = string.Empty;
                    string projPath = string.Empty;
                    try
                    {
                        var pinfo = CodesysOperations.GetProjectInfo();
                        if (pinfo != null && pinfo.isOpen)
                        {
                            projName = pinfo.name;
                            projPath = pinfo.path;
                        }
                    }
                    catch { }

                    InstanceRegistry.RegisterInstance(new CodesysInstanceRecord
                    {
                        pid = currentPid,
                        pipeName = effectivePipe,
                        ideVersion = env.ideVersion,
                        ideProfile = env.ideProfile,
                        uiMode = env.uiMode,
                        projectName = projName,
                        projectPath = projPath,
                        isLoggedIn = false,
                        plcApplicationState = "Offline"
                    });
                }
                catch { }

                string banner = BuildStartupBanner(effectivePipe);
                Console.WriteLine(banner);
                CodesysContext.LogToIde(banner);

                try
                {
                    CodesysIdeUiHelper.InstallStatusIndicator(effectivePipe);
                }
                catch { }

                try
                {
                    CodesysOperations.StartIdeToDiskPolling();
                    CodesysOperations.EnsureDefaultMirrorForOpenProject();
                }
                catch { }

                try
                {
                    UpdateCheckHelper.StartBackgroundCheckAsync(
                        CodesysIdeUiHelper.GetServerVersion(),
                        state =>
                        {
                            if (state != null && state.updateAvailable)
                            {
                                CodesysIdeUiHelper.RefreshMirrorIndicator();
                            }
                        });
                }
                catch { }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[CodesysMcp] Failed to start Pipe MCP Server: {ex}");
                throw;
            }
        }

        public static void Stop()
        {
            try
            {
                InstanceRegistry.UnregisterInstance(Process.GetCurrentProcess().Id);
            }
            catch { }

            try
            {
                CodesysOperations.StopIdeToDiskPolling();
                SourceMirrorHelper.StopWatching();
            }
            catch { }

            try
            {
                CodesysIdeUiHelper.RemoveStatusIndicator();
            }
            catch { }

            if (_server != null)
            {
                _server.Stop();
                _server = null;
            }
        }
    }
}
