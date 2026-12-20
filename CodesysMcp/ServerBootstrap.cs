using System;
using System.Diagnostics;
using System.Threading;

namespace CodesysMcp
{
    public static class ServerBootstrap
    {
        private static McpServer _server;
        private static bool _processExitHooked;

        public static string ActivePipeName { get; private set; } = McpServer.DefaultPipeName;

        public static string BuildStartupBanner(string pipeName = null)
        {
            string ver = CodesysIdeUiHelper.GetServerVersion();
            int toolCount = McpServer.RegisteredToolCount;
            return $"[CODESYS MCP] Native Stdio/Pipe MCP Server v{ver} ready on \\\\.\\pipe\\{pipeName ?? ActivePipeName ?? McpServer.DefaultPipeName} ({toolCount} Tools Available)";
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
                        projectPath = projPath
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
