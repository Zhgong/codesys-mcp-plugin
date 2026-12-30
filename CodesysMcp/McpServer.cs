using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Web.Script.Serialization;

namespace CodesysMcp
{
    public partial class McpServer
    {
        public const string DefaultPipeName = "codesys_mcp_pipe";
        public const int DefaultListenerConcurrency = 3;
        public const string ReadOnlyEnvVar = "CODESYS_MCP_READONLY";

        private static readonly HashSet<string> HiddenNonReadOnlyTools = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "diag_online",
            "hot_reload_dll",
            "sync_disk_to_project",
            "open_diff_viewer"
        };

        private static HashSet<string> _cachedRegisteredTools;

        public static bool ParseReadOnlyFlag(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return false;
            string norm = value.Trim();
            return string.Equals(norm, "1", StringComparison.OrdinalIgnoreCase)
                || string.Equals(norm, "true", StringComparison.OrdinalIgnoreCase)
                || string.Equals(norm, "yes", StringComparison.OrdinalIgnoreCase)
                || string.Equals(norm, "on", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsReadOnlyMode()
        {
            return ParseReadOnlyFlag(Environment.GetEnvironmentVariable(ReadOnlyEnvVar));
        }

        private static bool IsKnownToolName(string toolName)
        {
            if (string.IsNullOrWhiteSpace(toolName)) return false;
            if (HiddenNonReadOnlyTools.Contains(toolName)) return true;

            var set = _cachedRegisteredTools;
            if (set == null)
            {
                var names = GetRegisteredToolNames();
                set = new HashSet<string>(names, StringComparer.OrdinalIgnoreCase);
                _cachedRegisteredTools = set;
            }
            return set.Contains(toolName);
        }

        private static Dictionary<string, Dictionary<string, string>> ParseFrameReferenceParameters(object raw)
        {
            if (!(raw is Dictionary<string, object> outer) || outer.Count == 0)
                return null;

            var result = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            foreach (var kv in outer)
            {
                if (string.IsNullOrWhiteSpace(kv.Key)) continue;
                if (kv.Value is Dictionary<string, object> inner)
                {
                    var paramMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var pkv in inner)
                    {
                        if (string.IsNullOrWhiteSpace(pkv.Key)) continue;
                        paramMap[pkv.Key.Trim()] = pkv.Value != null ? pkv.Value.ToString() : string.Empty;
                    }
                    result[kv.Key.Trim()] = paramMap;
                }
            }
            return result.Count > 0 ? result : null;
        }

        public static bool IsToolAllowedInReadOnlyMode(
            string toolName,
            Dictionary<string, object> args,
            out string reason,
            out List<string> hints)
        {
            reason = null;
            hints = new List<string>();

            var ann = GetToolAnnotation(toolName);
            if (ann != null && ann.readOnlyHint)
            {
                if (string.Equals(toolName, "read_plc_logs", StringComparison.OrdinalIgnoreCase)
                    && args != null
                    && args.ContainsKey("clear_after_read")
                    && args["clear_after_read"] != null)
                {
                    bool clearAfterRead = false;
                    try { clearAfterRead = Convert.ToBoolean(args["clear_after_read"]); } catch { clearAfterRead = true; }
                    if (clearAfterRead)
                    {
                        reason = "Tool 'read_plc_logs' with 'clear_after_read=true' is blocked because CODESYS MCP Server is running in read-only mode (CODESYS_MCP_READONLY=1).";
                        hints.Add("Call read_plc_logs with clear_after_read=false to inspect PLC logs without clearing the PLC ring buffer.");
                        hints.Add("To allow mutating operations, unset CODESYS_MCP_READONLY or set CODESYS_MCP_READONLY=0 in the CODESYS IDE process environment and restart CODESYS.");
                        return false;
                    }
                }
                return true;
            }

            if (string.Equals(toolName, "configure_softmotion", StringComparison.OrdinalIgnoreCase))
            {
                string smAction = (args != null && args.ContainsKey("action") && args["action"] != null)
                    ? args["action"].ToString().Trim()
                    : "status";
                if (string.IsNullOrEmpty(smAction) || string.Equals(smAction, "status", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
                reason = $"Tool 'configure_softmotion' with action='{smAction}' is blocked because CODESYS MCP Server is running in read-only mode (CODESYS_MCP_READONLY=1).";
                hints.Add("Call configure_softmotion with action='status' to inspect SoftMotion state without modifying the project.");
                hints.Add("To allow mutating operations, unset CODESYS_MCP_READONLY or set CODESYS_MCP_READONLY=0 in the CODESYS IDE process environment and restart CODESYS.");
                return false;
            }

            if (string.Equals(toolName, "manage_softplc", StringComparison.OrdinalIgnoreCase))
            {
                string plcAction = (args != null && args.ContainsKey("action") && args["action"] != null)
                    ? args["action"].ToString().Trim()
                    : "status";
                if (string.IsNullOrEmpty(plcAction) || string.Equals(plcAction, "status", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
                reason = $"Tool 'manage_softplc' with action='{plcAction}' is blocked because CODESYS MCP Server is running in read-only mode (CODESYS_MCP_READONLY=1).";
                hints.Add("Call manage_softplc with action='status' to inspect local SoftPLC state without starting or stopping processes.");
                hints.Add("To allow mutating operations, unset CODESYS_MCP_READONLY or set CODESYS_MCP_READONLY=0 in the CODESYS IDE process environment and restart CODESYS.");
                return false;
            }

            if (string.Equals(toolName, "manage_library_download_servers", StringComparison.OrdinalIgnoreCase))
            {
                string dlAction = (args != null && args.ContainsKey("action") && args["action"] != null)
                    ? args["action"].ToString().Trim()
                    : "list";
                if (string.IsNullOrEmpty(dlAction) || string.Equals(dlAction, "list", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
                reason = $"Tool 'manage_library_download_servers' with action='{dlAction}' is blocked because CODESYS MCP Server is running in read-only mode (CODESYS_MCP_READONLY=1).";
                hints.Add("Call manage_library_download_servers with action='list' to inspect configured servers without modifying IDE options.");
                return false;
            }

            if (string.Equals(toolName, "download_missing_libraries", StringComparison.OrdinalIgnoreCase))
            {
                bool dryRun = false;
                if (args != null && args.ContainsKey("dry_run") && args["dry_run"] != null)
                {
                    try { dryRun = Convert.ToBoolean(args["dry_run"]); } catch { dryRun = false; }
                }
                if (dryRun)
                {
                    return true;
                }
                reason = "Tool 'download_missing_libraries' without 'dry_run=true' is blocked because CODESYS MCP Server is running in read-only mode (CODESYS_MCP_READONLY=1).";
                hints.Add("Call download_missing_libraries with dry_run=true to list missing libraries without downloading or installing them.");
                return false;
            }

            string safeName = string.IsNullOrWhiteSpace(toolName) ? "<unknown>" : toolName;
            reason = $"Tool '{safeName}' is blocked because CODESYS MCP Server is running in read-only mode (CODESYS_MCP_READONLY=1).";
            hints.Add("Only tools annotated with readOnlyHint=true (e.g. get_project_info, get_project_tree, read_pou, search_code, read_variables) are permitted while read-only mode is active.");
            hints.Add("To allow mutating operations, unset CODESYS_MCP_READONLY or set CODESYS_MCP_READONLY=0 in the CODESYS IDE process environment and restart CODESYS.");
            return false;
        }
        private readonly string _pipeName;
        private readonly JavaScriptSerializer _json;
        private readonly object _lifecycleLock = new object();
        private readonly List<Thread> _listenerThreads = new List<Thread>();
        private ManualResetEventSlim _firstPipeReady;
        private volatile bool _isRunning;

        public McpServer(string pipeName = DefaultPipeName)
        {
            _pipeName = pipeName;
            _json = new JavaScriptSerializer();
            _json.MaxJsonLength = int.MaxValue;
        }

        public void Start()
        {
            ManualResetEventSlim readyEvent = null;
            lock (_lifecycleLock)
            {
                if (_isRunning) return;

                _isRunning = true;
                _listenerThreads.Clear();
                readyEvent = new ManualResetEventSlim(false);
                _firstPipeReady = readyEvent;

                for (int i = 0; i < DefaultListenerConcurrency; i++)
                {
                    var t = new Thread(PipeListenLoop)
                    {
                        IsBackground = true,
                        Name = "CodesysMcpPipeListener-" + i
                    };
                    _listenerThreads.Add(t);
                    t.Start();
                }
            }

            try
            {
                readyEvent?.Wait(150);
            }
            catch { }
            Console.WriteLine($"[CodesysMcp] Pure Stdio/Named-Pipe Server started on pipe: {_pipeName} (listeners={DefaultListenerConcurrency})");
        }

        public void Stop()
        {
            lock (_lifecycleLock)
            {
                if (!_isRunning) return;
                _isRunning = false;
                _listenerThreads.Clear();
            }

            for (int i = 0; i < DefaultListenerConcurrency + 1; i++)
            {
                try
                {
                    using (var wake = new NamedPipeClientStream(".", _pipeName, PipeDirection.InOut))
                    {
                        wake.Connect(40);
                    }
                }
                catch { }
            }
            Console.WriteLine("[CodesysMcp] Pipe Server stopped.");
        }

        private void PipeListenLoop()
        {
            while (_isRunning)
            {
                NamedPipeServerStream server = null;
                try
                {
                    PipeSecurity pipeSecurity = null;
                    try
                    {
                        pipeSecurity = new PipeSecurity();
                        pipeSecurity.AddAccessRule(new PipeAccessRule(
                            new SecurityIdentifier(WellKnownSidType.WorldSid, null),
                            PipeAccessRights.ReadWrite,
                            AccessControlType.Allow));
                        var currentUser = WindowsIdentity.GetCurrent()?.User;
                        if (currentUser != null)
                        {
                            pipeSecurity.AddAccessRule(new PipeAccessRule(
                                currentUser,
                                PipeAccessRights.FullControl,
                                AccessControlType.Allow));
                        }
                    }
                    catch { }
                    if (pipeSecurity != null)
                    {
                        server = new NamedPipeServerStream(
                            _pipeName,
                            PipeDirection.InOut,
                            NamedPipeServerStream.MaxAllowedServerInstances,
                            PipeTransmissionMode.Byte,
                            PipeOptions.None,
                            4096,
                            4096,
                            pipeSecurity);
                    }
                    else
                    {
                        server = new NamedPipeServerStream(
                            _pipeName,
                            PipeDirection.InOut,
                            NamedPipeServerStream.MaxAllowedServerInstances,
                            PipeTransmissionMode.Byte,
                            PipeOptions.None);
                    }

                    _firstPipeReady?.Set();
                    server.WaitForConnection();
                    if (!_isRunning)
                    {
                        try { server.Dispose(); } catch { }
                        break;
                    }

                    var clientThread = new Thread(ProcessClientConnection)
                    {
                        IsBackground = true
                    };
                    clientThread.Start(server);
                }
                catch (Exception ex)
                {
                    if (!_isRunning) break;
                    Console.WriteLine("[CodesysMcp] Pipe listener error: " + ex.Message);
                    Thread.Sleep(200);
                }
            }
        }

        public static string ReadLineFromPipe(Stream stream)
        {
            var bytes = new List<byte>();
            int b;
            while ((b = stream.ReadByte()) != -1)
            {
                if (b == '\n') break;
                if (b != '\r') bytes.Add((byte)b);
            }
            if (b == -1 && bytes.Count == 0) return null;
            return Encoding.UTF8.GetString(bytes.ToArray());
        }

        public static void WriteLineToPipe(Stream stream, string text)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(text + "\n");
            stream.Write(bytes, 0, bytes.Length);
            stream.Flush();
        }

        private void ProcessClientConnection(object state)
        {
            var server = (NamedPipeServerStream)state;
            try
            {
                using (server)

                {
                    string line;
                    while (_isRunning && (line = ReadLineFromPipe(server)) != null)
                    {
                        if (string.IsNullOrWhiteSpace(line)) continue;

                        object resultObj = ProcessJsonRpc(line);
                        if (resultObj != null)
                        {
                            string responseJson = _json.Serialize(resultObj);
                            WriteLineToPipe(server, responseJson);
                        }
                    }
                }
            }
            catch
            {
                // Client disconnected
            }
        }

        public object ProcessJsonRpc(string requestJson)
        {
            Dictionary<string, object> req;
            try
            {
                req = _json.Deserialize<Dictionary<string, object>>(requestJson);
            }
            catch (Exception ex)
            {
                return new
                {
                    jsonrpc = "2.0",
                    id = (object)null,
                    error = new { code = -32700, message = "Parse error: " + ex.Message }
                };
            }

            if (req == null) return null;

            bool hasId = req.ContainsKey("id");
            object id = hasId ? req["id"] : null;
            string method = req.ContainsKey("method") ? req["method"]?.ToString() : null;
            var parameters = req.ContainsKey("params") ? req["params"] as Dictionary<string, object> : null;

            if (string.IsNullOrEmpty(method))
            {
                return new
                {
                    jsonrpc = "2.0",
                    id,
                    error = new { code = -32600, message = "Invalid Request" }
                };
            }

            bool isNotification = !hasId || (id == null && method.StartsWith("notifications/", StringComparison.Ordinal));
            if (method == "notifications/initialized")
            {
                return null;
            }

            if (method == "ping")
            {
                return new { jsonrpc = "2.0", id, result = new object() };
            }

            if (method == "initialize")
            {
                var env = CodesysIdeUiHelper.GetIdeEnvironmentInfo();
                bool readOnly = IsReadOnlyMode();
                string readOnlyBanner = readOnly
                    ? "[READ-ONLY MODE ACTIVE (CODESYS_MCP_READONLY=1): Mutating tools are blocked; only readOnlyHint=true inspection tools are permitted.]\n"
                    : string.Empty;
                return new
                {
                    jsonrpc = "2.0",
                    id,
                    result = new
                    {
                        protocolVersion = "2024-11-05",
                        capabilities = new
                        {
                            tools = new { listChanged = false }
                        },
                        serverInfo = new
                        {
                            name = "codesys-native-mcp",
                            version = CodesysIdeUiHelper.GetServerVersion(),
                            ideVersion = env.ideVersion,
                            ideProfile = env.ideProfile,
                            uiMode = env.uiMode,
                            readOnlyMode = readOnly
                        },
                        instructions =
                            readOnlyBanner +
                            "CODESYS Native MCP Server (73 tools). Key capability groups & workflows:\n" +
                            "1. Project, Libraries & Instances: get_project_info, list_codesys_instances, switch_codesys_instance, create_project, create_library_project, set_project_info, open_project, save_project, close_project, get_project_tree, get_task_configuration, configure_task, list_libraries, check_all_pool_objects, save_compiled_library, install_library, uninstall_library, add_library, remove_library.\n" +
                            "2. Code & Refactoring: read_pou, edit_pou (preferred for surgical block edits), write_pou (full replacement), create_pou, create_method, rename_pou, move_pou, delete_pou, search_code.\n" +
                            "3. Build & Diagnostics: compile_project, get_compiler_messages, get_ide_messages, get_ui_indicator_status, get_diagnostics_summary, export_log_snapshot.\n" +
                            "4. Online PLC & Testing: plc_login (mode=try_online_change|download, ensure_running=true), plc_logout, plc_control, get_online_status, read_variables, write_variable, write_struct, pulse_variable, wait_for_variable, force_variable.\n" +
                            "5. Trace & Waveforms: get_trace_info, add_trace_variable, control_trace, read_trace_data, analyze_trace.\n" +
                            "6. Visualization (HMI): create_visualization (native controls: button, label, textfield, lamp, switches, bar_display, progress_bar, slider, meter/potentiometer/spin_control/combo_box/radio_button/frame/table/trend, vertex shapes line/polygon/polyline/bezier_curve via points=[[x,y],...], or raw VisuFb* names; auto-routes Colors/Color variables; supports interface_declaration, frame_references + frame_reference_parameters, .library POUs/ pools & change_visu/open_dialog/close_dialog), edit_visualization (call without operations first for read-only id inventory, then add/update/delete or update interface_declaration; call plc_logout before editing Visu; emits non-blocking preventive warnings/hints for duplicate State variables.Invisible, empty VisuFbGroup, and unconfigured VisuFbWebBrowser), configure_webvisu (read/update WebVisu StartVisu/HtmFileName/LoginVisu; list_visualizations also exposes startVisualization read-only), capture_webvisu_screenshot (optional read-only headless Edge/Chrome CDP screenshot), inspect_visu_bindings.\n" +
                            "7. Mirror, Diff & Hot-Reload: Open projects are auto-mirrored one-way (CODESYS -> .st) into <project_dir>/.cds_mcp/src with git auto-commit on save (call get_project_info for mirrorDir; always edit via MCP tools, not .st files directly). Use get_diff, preview_diff, rollback_pou for safety, and reload_plugin for zero-restart DLL hot-reload."
                    }
                };
            }

            if (method == "tools/list")
            {
                return new
                {
                    jsonrpc = "2.0",
                    id,
                    result = new
                    {
                        tools = GetToolDefinitions()
                    }
                };
            }

            if (method == "tools/call")
            {
                string toolName = parameters != null && parameters.ContainsKey("name") ? parameters["name"]?.ToString() : null;
                var arguments = parameters != null && parameters.ContainsKey("arguments") ? parameters["arguments"] as Dictionary<string, object> : new Dictionary<string, object>();
                var safeArgs = arguments ?? new Dictionary<string, object>();

                if (IsReadOnlyMode())
                {
                    if (string.IsNullOrWhiteSpace(toolName) || !IsKnownToolName(toolName))
                    {
                        string toolHint = McpFeedbackHelper.SuggestClosestTool(toolName, GetRegisteredToolNames());
                        CodesysIdeUiHelper.UpdateStatus(McpServerStatus.Online);
                        return new
                        {
                            jsonrpc = "2.0",
                            id,
                            result = new
                            {
                                content = new[]
                                {
                                    new { type = "text", text = $"Tool '{toolName}' is not recognized. Hint: {toolHint}" }
                                },
                                isError = true
                            }
                        };
                    }

                    if (!IsToolAllowedInReadOnlyMode(toolName, safeArgs, out string blockReason, out List<string> blockHints))
                    {
                        CodesysContext.LogToIde($"[BLOCKED] MCP Tool '{toolName}' rejected by CODESYS_MCP_READONLY mode");
                        CodesysIdeUiHelper.UpdateStatus(McpServerStatus.Online);
                        var blockedPayload = new
                        {
                            error = "read_only_mode",
                            blocked = true,
                            readOnlyMode = true,
                            tool = toolName,
                            message = blockReason,
                            hints = McpFeedbackHelper.TrimHints(blockHints)
                        };
                        return new
                        {
                            jsonrpc = "2.0",
                            id,
                            result = new
                            {
                                content = new[]
                                {
                                    new { type = "text", text = _json.Serialize(blockedPayload) }
                                },
                                isError = true
                            }
                        };
                    }
                }

                try
                {
                    CodesysIdeUiHelper.UpdateStatus(McpServerStatus.Busy, toolName);
                    var toolOutput = ExecuteTool(toolName, safeArgs);
                    CodesysIdeUiHelper.UpdateStatus(McpServerStatus.Online);
                    return new
                    {
                        jsonrpc = "2.0",
                        id,
                        result = new
                        {
                            content = new[]
                            {
                                new { type = "text", text = _json.Serialize(toolOutput) }
                            },
                            isError = false
                        }
                    };
                }
                catch (Exception ex)
                {
                    CodesysIdeUiHelper.UpdateStatus(McpServerStatus.Error, toolName, ex.Message);
                    while (ex is TargetInvocationException && ex.InnerException != null)
                    {
                        ex = ex.InnerException;
                    }
                    string stackDiag = CodesysOnlineHelper.EnsureExecutionStack();
                    string paramHint = null;
                    if (ex is ArgumentException && !string.IsNullOrEmpty(toolName))
                    {
                        var expectedProps = GetToolSchemaPropertyNames(toolName);
                        paramHint = McpFeedbackHelper.SuggestClosestParameter(toolName, arguments, expectedProps);
                    }
                    string hintSuffix = !string.IsNullOrEmpty(paramHint) ? $" [Hint: {paramHint}]" : string.Empty;
                    CodesysContext.LogToIde($"[ERROR] MCP Tool '{toolName}' failed: {ex.Message} | StackDiag: {stackDiag} | Trace: {ex.StackTrace}");
                    return new
                    {
                        jsonrpc = "2.0",
                        id,
                        result = new
                        {
                            content = new[]
                            {
                                new { type = "text", text = $"Error executing tool: {ex.Message}{hintSuffix} [Diag: {stackDiag}] [StackTrace: {ex.StackTrace}]" }
                            },
                            isError = true
                        }
                    };
                }
            }

            if (isNotification)
            {
                return null;
            }

            return new
            {
                jsonrpc = "2.0",
                id,
                error = new { code = -32601, message = $"Method not found: {method}" }
            };
        }

        private object ExecuteTool(string name, Dictionary<string, object> args)
        {
            CodesysContext.LogToIde($"[REQUEST] MCP Tool '{name}' invoked");

            switch (name)
            {
                case "open_project":
                    if (!args.ContainsKey("path")) throw new ArgumentException("Parameter 'path' is required.");
                    bool openIgnoreLock = args.ContainsKey("ignore_lock") && args["ignore_lock"] != null && Convert.ToBoolean(args["ignore_lock"]);
                    return CodesysOperations.OpenProject(args["path"].ToString(), openIgnoreLock);

                case "create_project":
                    if (!args.ContainsKey("path") || string.IsNullOrWhiteSpace(args["path"]?.ToString()))
                        throw new ArgumentException("Parameter 'path' is required.");
                    string cpPath = args["path"].ToString();
                    string cpPreset = args.ContainsKey("device_preset") ? args["device_preset"]?.ToString() : "control_win_x64";
                    int? cpType = (args.ContainsKey("device_type") && args["device_type"] != null) ? (int?)Convert.ToInt32(args["device_type"]) : null;
                    string cpDevId = args.ContainsKey("device_id") ? args["device_id"]?.ToString() : null;
                    string cpDevVer = args.ContainsKey("device_version") ? args["device_version"]?.ToString() : null;
                    bool cpClose = !args.ContainsKey("close_existing") || Convert.ToBoolean(args["close_existing"]);
                    bool? cpCfgGw = (args.ContainsKey("configure_local_gateway") && args["configure_local_gateway"] != null)
                        ? (bool?)Convert.ToBoolean(args["configure_local_gateway"])
                        : null;
                    return CodesysOperations.CreateProject(cpPath, cpPreset, cpType, cpDevId, cpDevVer, cpClose, cpCfgGw);

                case "close_project":
                    return new { closed = CodesysOperations.CloseProject() };

                case "get_project_info":
                    return CodesysOperations.GetProjectInfo();

                case "get_project_tree":
                    bool full = args.ContainsKey("full") && Convert.ToBoolean(args["full"]);
                    return CodesysOperations.GetProjectTree(full);

                case "read_pou":
                    if (!args.ContainsKey("name")) throw new ArgumentException("Parameter 'name' is required.");
                    return CodesysOperations.ReadPou(args["name"].ToString());

                case "write_pou":
                    if (!args.ContainsKey("name")) throw new ArgumentException("Parameter 'name' is required.");
                    string pouName = args["name"].ToString();
                    string decl = args.ContainsKey("declaration") ? args["declaration"]?.ToString() : null;
                    string impl = args.ContainsKey("implementation") ? args["implementation"]?.ToString() : null;
                    string type = args.ContainsKey("type") ? args["type"]?.ToString() : "Program";
                    return CodesysOperations.WritePou(pouName, decl, impl, type);

                case "edit_pou":
                    if (!args.ContainsKey("name") || string.IsNullOrWhiteSpace(args["name"]?.ToString()))
                        throw new ArgumentException("Parameter 'name' is required.");
                    string editPouName = args["name"].ToString();
                    var editOps = new List<PouEditOperation>();
                    if (args.ContainsKey("edits") && args["edits"] is System.Collections.IEnumerable editsEnum)
                    {
                        foreach (var item in editsEnum)
                        {
                            if (item is Dictionary<string, object> dict)
                            {
                                editOps.Add(new PouEditOperation
                                {
                                    section = dict.ContainsKey("section") && dict["section"] != null ? dict["section"].ToString() : "implementation",
                                    target = dict.ContainsKey("target") ? dict["target"]?.ToString() : null,
                                    replacement = dict.ContainsKey("replacement") ? dict["replacement"]?.ToString() : "",
                                    allowMultiple = dict.ContainsKey("allow_multiple") && Convert.ToBoolean(dict["allow_multiple"])
                                });
                            }
                        }
                    }
                    else if (args.ContainsKey("target"))
                    {
                        editOps.Add(new PouEditOperation
                        {
                            section = args.ContainsKey("section") && args["section"] != null ? args["section"].ToString() : "implementation",
                            target = args["target"]?.ToString(),
                            replacement = args.ContainsKey("replacement") ? args["replacement"]?.ToString() : "",
                            allowMultiple = args.ContainsKey("allow_multiple") && Convert.ToBoolean(args["allow_multiple"])
                        });
                    }
                    return CodesysOperations.EditPou(editPouName, editOps);

                case "delete_pou":
                    if (!args.ContainsKey("name")) throw new ArgumentException("Parameter 'name' is required.");
                    return new { deleted = CodesysOperations.DeletePou(args["name"].ToString()) };

                case "compile_project":
                    bool clean = args.ContainsKey("clean") && Convert.ToBoolean(args["clean"]);
                    bool rebuild = args.ContainsKey("rebuild") && Convert.ToBoolean(args["rebuild"]);
                    return CodesysOperations.CompileProject(clean, rebuild);

                case "get_compiler_messages":
                    string compCat = "Build";
                    if (args.ContainsKey("category") && args["category"] != null)
                        compCat = args["category"].ToString();
                    string minSev = "Warning";
                    if (args.ContainsKey("min_severity") && args["min_severity"] != null)
                        minSev = args["min_severity"].ToString();
                    return CodesysOperations.CollectCompilerMessages(compCat, minSev);

                case "get_message_categories":
                    return CodesysOperations.GetMessageCategories();

                case "save_project":
                    return new { saved = CodesysOperations.SaveProject() };

                case "sync_sources_to_disk":
                    string mirrorDirArg = args.ContainsKey("mirror_dir") ? args["mirror_dir"]?.ToString() : null;
                    bool persistSession = !args.ContainsKey("persist_for_session") || Convert.ToBoolean(args["persist_for_session"]);
                    bool disableMirror = args.ContainsKey("disable") && Convert.ToBoolean(args["disable"]);
                    string rootNodeArg = args.ContainsKey("root_node") ? args["root_node"]?.ToString() : null;
                    bool watchMirror = !args.ContainsKey("watch") || Convert.ToBoolean(args["watch"]);
                    return CodesysOperations.SyncSourcesToDisk(mirrorDirArg, persistSession, disableMirror, rootNodeArg, watchMirror);

                case "sync_disk_to_project":
                    return new
                    {
                        disabled = true,
                        message = "Disk-to-project sync is temporarily disabled. The .st mirror is one-way (CODESYS -> .cds_mcp/src) for agent change tracking."
                    };

                case "search_code":
                    if (!args.ContainsKey("query") || string.IsNullOrEmpty(args["query"]?.ToString()))
                        throw new ArgumentException("Parameter 'query' is required.");
                    string searchQuery = args["query"].ToString();
                    bool isRegex = args.ContainsKey("is_regex") && Convert.ToBoolean(args["is_regex"]);
                    bool caseSensitive = args.ContainsKey("case_sensitive") && Convert.ToBoolean(args["case_sensitive"]);
                    string searchScope = args.ContainsKey("scope") ? args["scope"]?.ToString() : "all";
                    int maxResults = args.ContainsKey("max_results") ? Convert.ToInt32(args["max_results"]) : 100;
                    return CodesysOperations.SearchCode(searchQuery, isRegex, caseSensitive, searchScope, maxResults);

                case "get_diff":
                    string diffTarget = args.ContainsKey("name") ? args["name"]?.ToString() : null;
                    string diffSection = args.ContainsKey("section") ? args["section"]?.ToString() : "all";
                    return CodesysOperations.GetDiff(diffTarget, diffSection);

                case "rollback_pou":
                    if (!args.ContainsKey("name") || string.IsNullOrEmpty(args["name"]?.ToString()))
                        throw new ArgumentException("Parameter 'name' is required.");
                    return CodesysOperations.RollbackPou(args["name"].ToString());

                case "get_ide_messages":
                    string catParam = args.ContainsKey("category") ? args["category"]?.ToString() : null;
                    return new { messages = CodesysOperations.GetIdeMessages(catParam) };

                case "preview_diff":
                case "open_diff_viewer":
                    string pTarget = args.ContainsKey("name") ? args["name"]?.ToString() : null;
                    string pViewer = args.ContainsKey("viewer") ? args["viewer"]?.ToString() : "vscode";
                    string pOutDir = args.ContainsKey("output_dir") ? args["output_dir"]?.ToString() : null;
                    return CodesysOperations.PreviewDiff(pTarget, pViewer, pOutDir);
                case "create_folder":
                    string fName = args.ContainsKey("name") ? args["name"]?.ToString() : null;
                    string fParent = args.ContainsKey("parent") ? args["parent"]?.ToString() : null;
                    var createdFolder = CodesysOperations.CreateFolder(fName, fParent);
                    return new { success = createdFolder != null, name = fName, parent = fParent };
                case "move_pou":
                    var mvNames = new List<string>();
                    if (args.ContainsKey("name") && !string.IsNullOrWhiteSpace(args["name"]?.ToString()))
                    {
                        mvNames.Add(args["name"].ToString().Trim());
                    }
                    if (args.ContainsKey("names") && args["names"] is System.Collections.IEnumerable mvEnum && !(args["names"] is string))
                    {
                        foreach (var elem in mvEnum)
                        {
                            string s = elem?.ToString();
                            if (!string.IsNullOrWhiteSpace(s)) mvNames.Add(s.Trim());
                        }
                    }
                    string mvTarget = args.ContainsKey("target_folder") ? args["target_folder"]?.ToString() : null;
                    bool mvCreate = !args.ContainsKey("create_folder_if_missing") || Convert.ToBoolean(args["create_folder_if_missing"]);
                    int mvIndex = args.ContainsKey("index") ? Convert.ToInt32(args["index"]) : -1;
                    return CodesysOperations.MovePou(mvNames, mvTarget, mvCreate, mvIndex);
                case "rename_pou":
                    string rnOld = args.ContainsKey("name") ? args["name"]?.ToString() : null;
                    string rnNew = args.ContainsKey("new_name") ? args["new_name"]?.ToString() : null;
                    return CodesysOperations.RenamePou(rnOld, rnNew);
                case "create_interface":
                    string itfName = args.ContainsKey("name") ? args["name"]?.ToString() : null;
                    string itfParent = args.ContainsKey("parent") ? args["parent"]?.ToString() : null;
                    string itfBase = args.ContainsKey("base_interfaces") ? args["base_interfaces"]?.ToString() : null;
                    var createdItf = CodesysOperations.CreateInterface(itfName, itfParent, itfBase);
                    return new { success = createdItf != null, name = itfName };
                case "create_method":
                    string mParent = args.ContainsKey("parent") ? args["parent"]?.ToString() : null;
                    string mName = args.ContainsKey("name") ? args["name"]?.ToString() : null;
                    string mRet = args.ContainsKey("return_type") ? args["return_type"]?.ToString() : null;
                    string mDecl = args.ContainsKey("declaration") ? args["declaration"]?.ToString() : null;
                    string mImpl = args.ContainsKey("implementation") ? args["implementation"]?.ToString() : null;
                    return CodesysOperations.CreateMethod(mParent, mName, mRet, mDecl, mImpl);
                case "create_property":
                    string propParent = args.ContainsKey("parent") ? args["parent"]?.ToString() : null;
                    string propName = args.ContainsKey("name") ? args["name"]?.ToString() : null;
                    string propRet = args.ContainsKey("return_type") ? args["return_type"]?.ToString() : null;
                    var createdProp = CodesysOperations.CreateProperty(propParent, propName, propRet);
                    return new { success = createdProp != null, name = propName, parent = propParent };
                case "create_boot_application":
                    string bootApp = args.ContainsKey("app_name") ? args["app_name"]?.ToString() : null;
                    string bootMode = args.ContainsKey("mode") ? args["mode"]?.ToString() : null;
                    string bootOutputPath = args.ContainsKey("output_path") ? args["output_path"]?.ToString() : null;
                    return CodesysOperations.CreateBootApplication(bootApp, bootMode, bootOutputPath);

                case "get_online_status":
                    return CodesysOperations.GetOnlineStatus();

                case "plc_login":
                    string loginMode = args.ContainsKey("mode") ? args["mode"]?.ToString() : "try_online_change";
                    string loginApp = args.ContainsKey("app_name") ? args["app_name"]?.ToString() : null;
                    bool delForeign = !args.ContainsKey("delete_foreign_apps") || Convert.ToBoolean(args["delete_foreign_apps"]);
                    string devUser = args.ContainsKey("username") ? args["username"]?.ToString() : null;
                    string devPass = args.ContainsKey("password") ? args["password"]?.ToString() : null;
                    bool ensureRun = args.ContainsKey("ensure_running") && Convert.ToBoolean(args["ensure_running"]);
                    bool autoRecover = args.ContainsKey("auto_recover_exception") && Convert.ToBoolean(args["auto_recover_exception"]);
                    return CodesysOperations.PlcLogin(loginMode, delForeign, loginApp, devUser, devPass, ensureRun, autoRecover);
                case "inspect_online":
                    string inspectTarget = args.ContainsKey("target") ? args["target"]?.ToString() : "Device";
                    return CodesysOperations.InspectOnline(inspectTarget);
                case "plc_logout":
                    return CodesysOperations.PlcLogout();

                case "plc_control":
                    if (!args.ContainsKey("action") || string.IsNullOrEmpty(args["action"]?.ToString()))
                        throw new ArgumentException("Parameter 'action' is required ('start', 'stop', 'reset').");
                    return CodesysOperations.PlcControl(args["action"].ToString());

                case "read_variables":
                    var exprList = new List<string>();
                    if (args.ContainsKey("expressions"))
                    {
                        var arr = args["expressions"] as System.Collections.IEnumerable;
                        if (arr != null)
                        {
                            foreach (var item in arr) if (item != null) exprList.Add(item.ToString());
                        }
                    }
                    else if (args.ContainsKey("expression"))
                    {
                        exprList.Add(args["expression"].ToString());
                    }
                    return CodesysOperations.ReadVariables(exprList);

                case "write_variable":
                    if (!args.ContainsKey("name") || string.IsNullOrEmpty(args["name"]?.ToString()))
                        throw new ArgumentException("Parameter 'name' is required.");
                    string varName = args["name"].ToString();
                    string varVal = args.ContainsKey("value") ? args["value"]?.ToString() : "";
                    bool isForce = args.ContainsKey("force") && Convert.ToBoolean(args["force"]);
                    return CodesysOperations.WriteVariable(varName, varVal, isForce);

                case "pulse_variable":
                    if (!args.ContainsKey("name") || string.IsNullOrEmpty(args["name"]?.ToString()))
                        throw new ArgumentException("Parameter 'name' is required.");
                    string pVarName = args["name"].ToString();
                    int pMs = args.ContainsKey("pulse_ms") && args["pulse_ms"] != null ? Convert.ToInt32(args["pulse_ms"]) : 100;
                    string pAct = args.ContainsKey("active_value") && args["active_value"] != null ? args["active_value"].ToString() : "TRUE";
                    string pInact = args.ContainsKey("inactive_value") && args["inactive_value"] != null ? args["inactive_value"].ToString() : "FALSE";
                    bool pPreClear = args.ContainsKey("pre_clear") && Convert.ToBoolean(args["pre_clear"]);
                    bool pForce = args.ContainsKey("force") && Convert.ToBoolean(args["force"]);
                    return CodesysOperations.PulseVariable(pVarName, pMs, pAct, pInact, pPreClear, pForce);

                case "wait_for_variable":
                    if (!args.ContainsKey("name") || string.IsNullOrEmpty(args["name"]?.ToString()))
                        throw new ArgumentException("Parameter 'name' is required.");
                    if (!args.ContainsKey("target_value") || args["target_value"] == null)
                        throw new ArgumentException("Parameter 'target_value' is required.");
                    string wVarName = args["name"].ToString();
                    string wTarget = args["target_value"].ToString();
                    string wOp = args.ContainsKey("operator") && args["operator"] != null ? args["operator"].ToString() : "==";
                    int wTimeout = args.ContainsKey("timeout_ms") && args["timeout_ms"] != null ? Convert.ToInt32(args["timeout_ms"]) : 5000;
                    int wPoll = args.ContainsKey("poll_ms") && args["poll_ms"] != null ? Convert.ToInt32(args["poll_ms"]) : 50;
                    return CodesysOperations.WaitForVariable(wVarName, wTarget, wOp, wTimeout, wPoll);

                case "unforce_variables":
                    var unforceList = new List<string>();
                    if (args.ContainsKey("expressions"))
                    {
                        var arr = args["expressions"] as System.Collections.IEnumerable;
                        if (arr != null)
                        {
                            foreach (var item in arr) if (item != null) unforceList.Add(item.ToString());
                        }
                    }
                    return CodesysOperations.UnforceVariables(unforceList);

                case "add_trace_variable":
                    if (!args.ContainsKey("variable_name") || string.IsNullOrEmpty(args["variable_name"]?.ToString()))
                        throw new ArgumentException("Parameter 'variable_name' is required.");
                    string tVarName = args["variable_name"].ToString();
                    string tTraceName = args.ContainsKey("trace_name") ? args["trace_name"]?.ToString() : "Trace";
                    return CodesysOperations.AddTraceVariable(tVarName, tTraceName);

                case "get_trace_info":
                    string getTraceName = args.ContainsKey("trace_name") ? args["trace_name"]?.ToString() : "Trace";
                    return CodesysOperations.GetTraceInfo(getTraceName);

                case "batch_write_variables":
                    if (!args.ContainsKey("variables") || args["variables"] == null)
                        throw new ArgumentException("Parameter 'variables' (Dictionary/Object) is required.");
                    var varMap = new Dictionary<string, string>();
                    CodesysOnlineHelper.FlattenObject("", args["variables"], varMap);
                    bool bVerify = !args.ContainsKey("verify") || Convert.ToBoolean(args["verify"]);
                    bool bForce = args.ContainsKey("force") && Convert.ToBoolean(args["force"]);
                    return CodesysOperations.BatchWriteVariables(varMap, bVerify, bForce);

                case "write_struct":
                    if (!args.ContainsKey("struct_name") || string.IsNullOrEmpty(args["struct_name"]?.ToString()))
                        throw new ArgumentException("Parameter 'struct_name' is required.");
                    if (!args.ContainsKey("values") || args["values"] == null)
                        throw new ArgumentException("Parameter 'values' is required.");
                    string wsStructName = args["struct_name"].ToString();
                    bool wsVerify = !args.ContainsKey("verify") || Convert.ToBoolean(args["verify"]);
                    bool wsForce = args.ContainsKey("force") && Convert.ToBoolean(args["force"]);
                    return CodesysOperations.WriteStruct(wsStructName, args["values"], wsVerify, wsForce);

                case "read_struct":
                    if (!args.ContainsKey("struct_name") || string.IsNullOrEmpty(args["struct_name"]?.ToString()))
                        throw new ArgumentException("Parameter 'struct_name' is required.");
                    string rsStructName = args["struct_name"].ToString();
                    var rsMembers = new List<string>();
                    if (args.ContainsKey("members"))
                    {
                        var arr = args["members"] as System.Collections.IEnumerable;
                        if (arr != null)
                        {
                            foreach (var item in arr) if (item != null) rsMembers.Add(item.ToString());
                        }
                    }
                    bool rsRecursive = !args.ContainsKey("recursive") || args["recursive"] == null || Convert.ToBoolean(args["recursive"]);
                    int rsMaxDepth = args.ContainsKey("max_depth") && args["max_depth"] != null ? Convert.ToInt32(args["max_depth"]) : 6;
                    int rsMaxElements = args.ContainsKey("max_elements") && args["max_elements"] != null ? Convert.ToInt32(args["max_elements"]) : 500;
                    int rsMaxArrayLen = args.ContainsKey("max_array_length") && args["max_array_length"] != null ? Convert.ToInt32(args["max_array_length"]) : 64;
                    return CodesysOperations.ReadStruct(
                        rsStructName,
                        rsMembers.Count > 0 ? rsMembers : null,
                        rsRecursive,
                        rsMaxDepth,
                        rsMaxElements,
                        rsMaxArrayLen);

                case "read_array":
                    if (!args.ContainsKey("variable_name") || string.IsNullOrEmpty(args["variable_name"]?.ToString()))
                        throw new ArgumentException("Parameter 'variable_name' is required.");
                    string raVarName = args["variable_name"].ToString();
                    int raStart = args.ContainsKey("start_index") ? Convert.ToInt32(args["start_index"]) : 0;
                    int raCount = args.ContainsKey("count") ? Convert.ToInt32(args["count"]) : 50;
                    return CodesysOperations.ReadArray(raVarName, raStart, raCount);

                case "get_ui_indicator_status":
                    return CodesysOperations.GetUiIndicatorStatus();

                case "list_codesys_instances":
                    if (CodesysContext.IsInitialized)
                    {
                        try { CodesysOnlineHelper.GetOnlineStatus(); } catch { }
                    }
                    var liveInstances = InstanceRegistry.ListLiveInstances(ServerBootstrap.ActivePipeName, includePipeScan: true);
                    var discoveredPipes = InstanceRegistry.EnumerateActiveMcpPipes();
                    return new
                    {
                        activePipe = ServerBootstrap.ActivePipeName,
                        count = liveInstances.Count,
                        discoveredPipes = discoveredPipes,
                        instances = liveInstances
                    };

                case "switch_codesys_instance":
                    return new
                    {
                        switched = false,
                        activePipe = ServerBootstrap.ActivePipeName,
                        message = "Instance switching is handled directly by CodesysMcpCli.exe Stdio bridge. Connect through CodesysMcpCli.exe or target the desired Named Pipe directly."
                    };

                case "list_visualizations":
                    return CodesysOperations.ListVisualizations();

                case "export_visu_xml":
                    string evName = args.ContainsKey("visu_name") ? args["visu_name"]?.ToString() : null;
                    string evOut = args.ContainsKey("output_path") ? args["output_path"]?.ToString() : null;
                    bool? evRec = (args.ContainsKey("recursive") && args["recursive"] != null)
                        ? (bool?)Convert.ToBoolean(args["recursive"])
                        : null;
                    return CodesysOperations.ExportVisuXml(evName, evOut, evRec);

                case "inspect_visu_bindings":
                    string ivName = args.ContainsKey("visu_name") ? args["visu_name"]?.ToString() : null;
                    string ivPath = args.ContainsKey("xml_path") ? args["xml_path"]?.ToString() : null;
                    return CodesysOperations.InspectVisuBindings(ivName, ivPath, ParseVisuLayoutLintOptions(args));

                case "import_visu_xml":
                    string imPath = args.ContainsKey("xml_path") ? args["xml_path"]?.ToString() : null;
                    string imParent = args.ContainsKey("parent") ? args["parent"]?.ToString() : null;
                    bool imOverwrite = !args.ContainsKey("overwrite") || Convert.ToBoolean(args["overwrite"]);
                    return CodesysOperations.ImportVisuXml(imPath, imParent, imOverwrite);

                case "create_visualization":
                    string cvName = args.ContainsKey("visu_name") ? args["visu_name"]?.ToString() : null;
                    int cvWidth = (args.ContainsKey("width") && args["width"] != null) ? Convert.ToInt32(args["width"]) : 800;
                    int cvHeight = (args.ContainsKey("height") && args["height"] != null) ? Convert.ToInt32(args["height"]) : 600;
                    string cvParent = args.ContainsKey("parent") ? args["parent"]?.ToString() : null;
                    bool cvOverwrite = !args.ContainsKey("overwrite") || Convert.ToBoolean(args["overwrite"]);
                    string cvInterfaceDecl = (args.ContainsKey("interface_declaration") && args["interface_declaration"] != null)
                        ? args["interface_declaration"].ToString()
                        : null;
                    var cvControls = new List<VisuControlSpec>();
                    if (args.ContainsKey("controls") && args["controls"] is System.Collections.IEnumerable cvEnum)
                    {
                        foreach (var item in cvEnum)
                        {
                            if (item is Dictionary<string, object> cd)
                            {
                                Dictionary<string, object> ctrlProps = null;
                                if (cd.ContainsKey("properties") && cd["properties"] is Dictionary<string, object> pd)
                                {
                                    ctrlProps = pd;
                                }
                                List<string> ctrlFrameRefs = null;
                                if (cd.ContainsKey("frame_references") && cd["frame_references"] is System.Collections.IEnumerable frEnum)
                                {
                                    ctrlFrameRefs = new List<string>();
                                    foreach (var fr in frEnum)
                                    {
                                        if (fr != null && !string.IsNullOrWhiteSpace(fr.ToString())) ctrlFrameRefs.Add(fr.ToString());
                                    }
                                }
                                List<int[]> ctrlPoints = null;
                                if (cd.ContainsKey("points") && cd["points"] is System.Collections.IEnumerable ptEnum)
                                {
                                    ctrlPoints = new List<int[]>();
                                    foreach (var pt in ptEnum)
                                    {
                                        if (pt is System.Collections.IEnumerable coords)
                                        {
                                            var cList = new List<int>();
                                            foreach (var cVal in coords) { if (cVal != null) cList.Add(Convert.ToInt32(cVal)); }
                                            if (cList.Count >= 2) ctrlPoints.Add(new[] { cList[0], cList[1] });
                                        }
                                    }
                                }
                                List<VisuXyCurveSpec> ctrlCurves = null;
                                if (cd.ContainsKey("curves") && cd["curves"] is System.Collections.IEnumerable crvEnum)
                                {
                                    ctrlCurves = new List<VisuXyCurveSpec>();
                                    foreach (var cv in crvEnum)
                                    {
                                        if (cv is Dictionary<string, object> cvd)
                                        {
                                            ctrlCurves.Add(new VisuXyCurveSpec
                                            {
                                                name = cvd.ContainsKey("name") && cvd["name"] != null ? cvd["name"].ToString() : string.Empty,
                                                xVariable = cvd.ContainsKey("x_variable") && cvd["x_variable"] != null ? cvd["x_variable"].ToString() : string.Empty,
                                                yVariable = cvd.ContainsKey("y_variable") && cvd["y_variable"] != null ? cvd["y_variable"].ToString() : string.Empty,
                                                axis = cvd.ContainsKey("axis") && cvd["axis"] != null ? cvd["axis"].ToString() : string.Empty,
                                                baseType = cvd.ContainsKey("base_type") && cvd["base_type"] != null ? cvd["base_type"].ToString() : "REAL",
                                                lowerBound = cvd.ContainsKey("lower_bound") && cvd["lower_bound"] != null ? (int?)Convert.ToInt32(cvd["lower_bound"]) : null,
                                                upperBound = cvd.ContainsKey("upper_bound") && cvd["upper_bound"] != null ? (int?)Convert.ToInt32(cvd["upper_bound"]) : null
                                            });
                                        }
                                    }
                                }
                                List<string> ctrlTraceVars = null;
                                if (cd.ContainsKey("trace_variables") && cd["trace_variables"] is System.Collections.IEnumerable tvEnum)
                                {
                                    ctrlTraceVars = new List<string>();
                                    foreach (var tv in tvEnum)
                                    {
                                        if (tv != null && !string.IsNullOrWhiteSpace(tv.ToString())) ctrlTraceVars.Add(tv.ToString());
                                    }
                                }
                                cvControls.Add(new VisuControlSpec
                                {
                                    type = cd.ContainsKey("type") && cd["type"] != null ? cd["type"].ToString() : "label",
                                    text = cd.ContainsKey("text") && cd["text"] != null ? cd["text"].ToString() : string.Empty,
                                    variable = cd.ContainsKey("variable") && cd["variable"] != null ? cd["variable"].ToString() : string.Empty,
                                    dataArray = cd.ContainsKey("data_array") && cd["data_array"] != null ? cd["data_array"].ToString() : string.Empty,
                                    xVariable = cd.ContainsKey("x_variable") && cd["x_variable"] != null ? cd["x_variable"].ToString() : string.Empty,
                                    yVariable = cd.ContainsKey("y_variable") && cd["y_variable"] != null ? cd["y_variable"].ToString() : string.Empty,
                                    curves = ctrlCurves,
                                    taskName = cd.ContainsKey("task_name") && cd["task_name"] != null ? cd["task_name"].ToString() : string.Empty,
                                    traceVariables = ctrlTraceVars,
                                    alarmExpression = cd.ContainsKey("alarm_expression") && cd["alarm_expression"] != null
                                        ? cd["alarm_expression"].ToString()
                                        : (cd.ContainsKey("alarm_variable") && cd["alarm_variable"] != null ? cd["alarm_variable"].ToString() : string.Empty),
                                    alarmMessage = cd.ContainsKey("alarm_message") && cd["alarm_message"] != null ? cd["alarm_message"].ToString() : string.Empty,
                                    action = cd.ContainsKey("action") && cd["action"] != null ? cd["action"].ToString() : string.Empty,
                                    stCode = cd.ContainsKey("st_code") && cd["st_code"] != null ? cd["st_code"].ToString() : string.Empty,
                                    targetVisu = cd.ContainsKey("target_visu") && cd["target_visu"] != null
                                        ? cd["target_visu"].ToString()
                                        : (cd.ContainsKey("dialog") && cd["dialog"] != null ? cd["dialog"].ToString() : string.Empty),
                                    dialogResult = cd.ContainsKey("dialog_result") && cd["dialog_result"] != null ? cd["dialog_result"].ToString() : string.Empty,
                                    dialogModal = (cd.ContainsKey("dialog_modal") && cd["dialog_modal"] != null) ? (bool?)Convert.ToBoolean(cd["dialog_modal"]) : null,
                                    dialogCentered = (cd.ContainsKey("dialog_centered") && cd["dialog_centered"] != null) ? (bool?)Convert.ToBoolean(cd["dialog_centered"]) : null,
                                    frameReferences = ctrlFrameRefs,
                                    frameReferenceParameters = cd.ContainsKey("frame_reference_parameters") ? ParseFrameReferenceParameters(cd["frame_reference_parameters"]) : null,
                                    points = ctrlPoints,
                                    toggleColorVariable = cd.ContainsKey("toggle_color_variable") && cd["toggle_color_variable"] != null ? cd["toggle_color_variable"].ToString() : string.Empty,
                                    fillColor = cd.ContainsKey("fill_color") && cd["fill_color"] != null ? cd["fill_color"].ToString() : string.Empty,
                                    frameColor = cd.ContainsKey("frame_color") && cd["frame_color"] != null ? cd["frame_color"].ToString() : string.Empty,
                                    alarmFillColor = cd.ContainsKey("alarm_fill_color") && cd["alarm_fill_color"] != null ? cd["alarm_fill_color"].ToString() : string.Empty,
                                    alarmFrameColor = cd.ContainsKey("alarm_frame_color") && cd["alarm_frame_color"] != null ? cd["alarm_frame_color"].ToString() : string.Empty,
                                    properties = ctrlProps,
                                    x = cd.ContainsKey("x") && cd["x"] != null ? Convert.ToInt32(cd["x"]) : 20,
                                    y = cd.ContainsKey("y") && cd["y"] != null ? Convert.ToInt32(cd["y"]) : 20,
                                    width = cd.ContainsKey("width") && cd["width"] != null ? Convert.ToInt32(cd["width"]) : 180,
                                    height = cd.ContainsKey("height") && cd["height"] != null ? Convert.ToInt32(cd["height"]) : 40,
                                    fontSize = cd.ContainsKey("font_size") && cd["font_size"] != null ? Convert.ToInt32(cd["font_size"]) : 12
                                });
                            }
                        }
                    }
                    return CodesysOperations.CreateVisualization(cvName, cvWidth, cvHeight, cvControls, cvParent, cvOverwrite, cvInterfaceDecl, ParseVisuLayoutLintOptions(args));

                case "edit_visualization":
                    string edvName = args.ContainsKey("visu_name") ? args["visu_name"]?.ToString() : null;
                    string edvInterfaceDecl = (args.ContainsKey("interface_declaration") && args["interface_declaration"] != null)
                        ? args["interface_declaration"].ToString()
                        : null;
                    var edvOps = new List<VisuElementPatch>();
                    if (args.ContainsKey("operations") && args["operations"] is System.Collections.IEnumerable edvEnum)
                    {
                        foreach (var item in edvEnum)
                        {
                            if (item is Dictionary<string, object> od)
                            {
                                Dictionary<string, object> opProps = null;
                                if (od.ContainsKey("properties") && od["properties"] is Dictionary<string, object> opd)
                                {
                                    opProps = opd;
                                }
                                List<string> opFrameRefs = null;
                                if (od.ContainsKey("frame_references") && od["frame_references"] is System.Collections.IEnumerable ofrEnum)
                                {
                                    opFrameRefs = new List<string>();
                                    foreach (var fr in ofrEnum)
                                    {
                                        if (fr != null && !string.IsNullOrWhiteSpace(fr.ToString())) opFrameRefs.Add(fr.ToString());
                                    }
                                }
                                List<int[]> opPoints = null;
                                if (od.ContainsKey("points") && od["points"] is System.Collections.IEnumerable optEnum)
                                {
                                    opPoints = new List<int[]>();
                                    foreach (var pt in optEnum)
                                    {
                                        if (pt is System.Collections.IEnumerable coords)
                                        {
                                            var cList = new List<int>();
                                            foreach (var cVal in coords) { if (cVal != null) cList.Add(Convert.ToInt32(cVal)); }
                                            if (cList.Count >= 2) opPoints.Add(new[] { cList[0], cList[1] });
                                        }
                                    }
                                }
                                List<VisuXyCurveSpec> opCurves = null;
                                if (od.ContainsKey("curves") && od["curves"] is System.Collections.IEnumerable ocrvEnum)
                                {
                                    opCurves = new List<VisuXyCurveSpec>();
                                    foreach (var cv in ocrvEnum)
                                    {
                                        if (cv is Dictionary<string, object> cvd)
                                        {
                                            opCurves.Add(new VisuXyCurveSpec
                                            {
                                                name = cvd.ContainsKey("name") && cvd["name"] != null ? cvd["name"].ToString() : string.Empty,
                                                xVariable = cvd.ContainsKey("x_variable") && cvd["x_variable"] != null ? cvd["x_variable"].ToString() : string.Empty,
                                                yVariable = cvd.ContainsKey("y_variable") && cvd["y_variable"] != null ? cvd["y_variable"].ToString() : string.Empty,
                                                axis = cvd.ContainsKey("axis") && cvd["axis"] != null ? cvd["axis"].ToString() : string.Empty,
                                                baseType = cvd.ContainsKey("base_type") && cvd["base_type"] != null ? cvd["base_type"].ToString() : "REAL",
                                                lowerBound = cvd.ContainsKey("lower_bound") && cvd["lower_bound"] != null ? (int?)Convert.ToInt32(cvd["lower_bound"]) : null,
                                                upperBound = cvd.ContainsKey("upper_bound") && cvd["upper_bound"] != null ? (int?)Convert.ToInt32(cvd["upper_bound"]) : null
                                            });
                                        }
                                    }
                                }
                                List<string> opTraceVars = null;
                                if (od.ContainsKey("trace_variables") && od["trace_variables"] is System.Collections.IEnumerable otvEnum)
                                {
                                    opTraceVars = new List<string>();
                                    foreach (var tv in otvEnum)
                                    {
                                        if (tv != null && !string.IsNullOrWhiteSpace(tv.ToString())) opTraceVars.Add(tv.ToString());
                                    }
                                }
                                edvOps.Add(new VisuElementPatch
                                {
                                    op = od.ContainsKey("op") && od["op"] != null ? od["op"].ToString() : string.Empty,
                                    id = (od.ContainsKey("id") && od["id"] != null) ? (int?)Convert.ToInt32(od["id"]) : null,
                                    name = (od.ContainsKey("name") && od["name"] != null) ? od["name"].ToString() : null,
                                    index = (od.ContainsKey("index") && od["index"] != null) ? (int?)Convert.ToInt32(od["index"]) : null,
                                    type = (od.ContainsKey("type") && od["type"] != null) ? od["type"].ToString() : null,
                                    text = (od.ContainsKey("text") && od["text"] != null) ? od["text"].ToString() : null,
                                    variable = (od.ContainsKey("variable") && od["variable"] != null) ? od["variable"].ToString() : null,
                                    dataArray = (od.ContainsKey("data_array") && od["data_array"] != null) ? od["data_array"].ToString() : null,
                                    xVariable = (od.ContainsKey("x_variable") && od["x_variable"] != null) ? od["x_variable"].ToString() : null,
                                    yVariable = (od.ContainsKey("y_variable") && od["y_variable"] != null) ? od["y_variable"].ToString() : null,
                                    curves = opCurves,
                                    taskName = (od.ContainsKey("task_name") && od["task_name"] != null) ? od["task_name"].ToString() : null,
                                    traceVariables = opTraceVars,
                                    alarmExpression = (od.ContainsKey("alarm_expression") && od["alarm_expression"] != null)
                                        ? od["alarm_expression"].ToString()
                                        : ((od.ContainsKey("alarm_variable") && od["alarm_variable"] != null) ? od["alarm_variable"].ToString() : null),
                                    alarmMessage = (od.ContainsKey("alarm_message") && od["alarm_message"] != null) ? od["alarm_message"].ToString() : null,
                                    action = (od.ContainsKey("action") && od["action"] != null) ? od["action"].ToString() : null,
                                    stCode = (od.ContainsKey("st_code") && od["st_code"] != null) ? od["st_code"].ToString() : null,
                                    targetVisu = (od.ContainsKey("target_visu") && od["target_visu"] != null)
                                        ? od["target_visu"].ToString()
                                        : ((od.ContainsKey("dialog") && od["dialog"] != null) ? od["dialog"].ToString() : null),
                                    dialogResult = (od.ContainsKey("dialog_result") && od["dialog_result"] != null) ? od["dialog_result"].ToString() : null,
                                    dialogModal = (od.ContainsKey("dialog_modal") && od["dialog_modal"] != null) ? (bool?)Convert.ToBoolean(od["dialog_modal"]) : null,
                                    dialogCentered = (od.ContainsKey("dialog_centered") && od["dialog_centered"] != null) ? (bool?)Convert.ToBoolean(od["dialog_centered"]) : null,
                                    frameReferences = opFrameRefs,
                                    frameReferenceParameters = od.ContainsKey("frame_reference_parameters") ? ParseFrameReferenceParameters(od["frame_reference_parameters"]) : null,
                                    points = opPoints,
                                    toggleColorVariable = (od.ContainsKey("toggle_color_variable") && od["toggle_color_variable"] != null) ? od["toggle_color_variable"].ToString() : null,
                                    fillColor = (od.ContainsKey("fill_color") && od["fill_color"] != null) ? od["fill_color"].ToString() : null,
                                    frameColor = (od.ContainsKey("frame_color") && od["frame_color"] != null) ? od["frame_color"].ToString() : null,
                                    alarmFillColor = (od.ContainsKey("alarm_fill_color") && od["alarm_fill_color"] != null) ? od["alarm_fill_color"].ToString() : null,
                                    alarmFrameColor = (od.ContainsKey("alarm_frame_color") && od["alarm_frame_color"] != null) ? od["alarm_frame_color"].ToString() : null,
                                    properties = opProps,
                                    x = (od.ContainsKey("x") && od["x"] != null) ? (int?)Convert.ToInt32(od["x"]) : null,
                                    y = (od.ContainsKey("y") && od["y"] != null) ? (int?)Convert.ToInt32(od["y"]) : null,
                                    width = (od.ContainsKey("width") && od["width"] != null) ? (int?)Convert.ToInt32(od["width"]) : null,
                                    height = (od.ContainsKey("height") && od["height"] != null) ? (int?)Convert.ToInt32(od["height"]) : null,
                                    fontSize = (od.ContainsKey("font_size") && od["font_size"] != null) ? (int?)Convert.ToInt32(od["font_size"]) : null
                                });
                            }
                        }
                    }
                    return CodesysOperations.EditVisualization(edvName, edvOps, edvInterfaceDecl, ParseVisuLayoutLintOptions(args));

                case "capture_ide_screenshot":
                    string capPath = args.ContainsKey("output_path") ? args["output_path"]?.ToString() : null;
                    int capMaxW = args.ContainsKey("max_width") && args["max_width"] != null ? Convert.ToInt32(args["max_width"]) : 0;
                    return CodesysOperations.CaptureIdeScreenshot(capPath, capMaxW);

                case "capture_webvisu_screenshot":
                    string wvUrl = args.ContainsKey("url") ? args["url"]?.ToString() : null;
                    string wvOut = args.ContainsKey("output_path") ? args["output_path"]?.ToString() : null;
                    int wvWidth = args.ContainsKey("width") && args["width"] != null ? Convert.ToInt32(args["width"]) : WebVisuScreenshotHelper.DefaultWidth;
                    int wvHeight = args.ContainsKey("height") && args["height"] != null ? Convert.ToInt32(args["height"]) : WebVisuScreenshotHelper.DefaultHeight;
                    int wvTimeout = args.ContainsKey("timeout_ms") && args["timeout_ms"] != null ? Convert.ToInt32(args["timeout_ms"]) : WebVisuScreenshotHelper.DefaultTimeoutMs;
                    int wvSettle = args.ContainsKey("settle_ms") && args["settle_ms"] != null ? Convert.ToInt32(args["settle_ms"]) : WebVisuScreenshotHelper.DefaultSettleMs;
                    bool wvClipRoot = args.ContainsKey("clip_root") && args["clip_root"] != null && Convert.ToBoolean(args["clip_root"]);
                    string wvBrowser = args.ContainsKey("browser_path") ? args["browser_path"]?.ToString() : null;
                    return CodesysOperations.CaptureWebVisuScreenshot(wvUrl, wvOut, wvWidth, wvHeight, wvTimeout, wvSettle, wvClipRoot, wvBrowser);

                case "interact_webvisu":
                    string iwUrl = args.ContainsKey("url") ? args["url"]?.ToString() : null;
                    string iwVisuName = args.ContainsKey("visu_name") ? args["visu_name"]?.ToString() : null;
                    int? iwLogW = args.ContainsKey("logical_width") && args["logical_width"] != null ? (int?)Convert.ToInt32(args["logical_width"]) : null;
                    int? iwLogH = args.ContainsKey("logical_height") && args["logical_height"] != null ? (int?)Convert.ToInt32(args["logical_height"]) : null;
                    int iwWidth = args.ContainsKey("width") && args["width"] != null ? Convert.ToInt32(args["width"]) : WebVisuScreenshotHelper.DefaultWidth;
                    int iwHeight = args.ContainsKey("height") && args["height"] != null ? Convert.ToInt32(args["height"]) : WebVisuScreenshotHelper.DefaultHeight;
                    int iwTimeout = args.ContainsKey("timeout_ms") && args["timeout_ms"] != null ? Convert.ToInt32(args["timeout_ms"]) : WebVisuScreenshotHelper.DefaultTimeoutMs;
                    int iwSettle = args.ContainsKey("settle_ms") && args["settle_ms"] != null ? Convert.ToInt32(args["settle_ms"]) : WebVisuScreenshotHelper.DefaultSettleMs;
                    string iwBrowser = args.ContainsKey("browser_path") ? args["browser_path"]?.ToString() : null;
                    var iwActions = new List<WebVisuActionSpec>();
                    if (args.ContainsKey("actions") && args["actions"] is System.Collections.IEnumerable iwEnum)
                    {
                        foreach (var item in iwEnum)
                        {
                            if (item is Dictionary<string, object> ad)
                            {
                                iwActions.Add(new WebVisuActionSpec
                                {
                                    type = ad.ContainsKey("type") && ad["type"] != null ? ad["type"].ToString() : string.Empty,
                                    x = ad.ContainsKey("x") && ad["x"] != null ? (double?)Convert.ToDouble(ad["x"]) : null,
                                    y = ad.ContainsKey("y") && ad["y"] != null ? (double?)Convert.ToDouble(ad["y"]) : null,
                                    logicalWidth = ad.ContainsKey("logical_width") && ad["logical_width"] != null ? (int?)Convert.ToInt32(ad["logical_width"]) : null,
                                    logicalHeight = ad.ContainsKey("logical_height") && ad["logical_height"] != null ? (int?)Convert.ToInt32(ad["logical_height"]) : null,
                                    visuName = ad.ContainsKey("visu_name") && ad["visu_name"] != null ? ad["visu_name"].ToString() : null,
                                    xmlPath = ad.ContainsKey("xml_path") && ad["xml_path"] != null ? ad["xml_path"].ToString() : null,
                                    elementId = ad.ContainsKey("element_id") && ad["element_id"] != null ? (int?)Convert.ToInt32(ad["element_id"]) : null,
                                    elementName = ad.ContainsKey("element_name") && ad["element_name"] != null ? ad["element_name"].ToString() : null,
                                    elementText = ad.ContainsKey("element_text") && ad["element_text"] != null ? ad["element_text"].ToString() : null,
                                    offsetX = ad.ContainsKey("offset_x") && ad["offset_x"] != null ? Convert.ToDouble(ad["offset_x"]) : 0,
                                    offsetY = ad.ContainsKey("offset_y") && ad["offset_y"] != null ? Convert.ToDouble(ad["offset_y"]) : 0,
                                    holdMs = ad.ContainsKey("hold_ms") && ad["hold_ms"] != null ? Convert.ToInt32(ad["hold_ms"]) : 80,
                                    button = ad.ContainsKey("button") && ad["button"] != null ? ad["button"].ToString() : "left",
                                    ms = ad.ContainsKey("ms") && ad["ms"] != null ? Convert.ToInt32(ad["ms"]) : 300,
                                    outputPath = ad.ContainsKey("output_path") && ad["output_path"] != null ? ad["output_path"].ToString() : null,
                                    clipRoot = ad.ContainsKey("clip_root") && ad["clip_root"] != null && Convert.ToBoolean(ad["clip_root"])
                                });
                            }
                        }
                    }
                    return CodesysOperations.InteractWebVisu(iwUrl, iwActions, iwVisuName, iwLogW, iwLogH, iwWidth, iwHeight, iwTimeout, iwSettle, iwBrowser);

                case "get_task_configuration":
                    string tcApp = args.ContainsKey("app_name") ? args["app_name"]?.ToString() : null;
                    string tcTask = args.ContainsKey("task_name") ? args["task_name"]?.ToString() : null;
                    return CodesysOperations.GetTaskConfiguration(tcApp, tcTask);

                case "configure_task":
                    string cfgTaskName = args.ContainsKey("task_name") ? args["task_name"]?.ToString() : null;
                    string cfgTaskApp = args.ContainsKey("app_name") ? args["app_name"]?.ToString() : null;
                    bool cfgCreate = args.ContainsKey("create_if_missing") && args["create_if_missing"] != null && Convert.ToBoolean(args["create_if_missing"]);
                    string cfgInterval = args.ContainsKey("interval") ? args["interval"]?.ToString() : null;
                    string cfgUnit = args.ContainsKey("interval_unit") ? args["interval_unit"]?.ToString() : null;
                    string cfgPrio = args.ContainsKey("priority") ? args["priority"]?.ToString() : null;
                    string cfgKind = args.ContainsKey("kind") ? args["kind"]?.ToString() : null;
                    string cfgAddPou = args.ContainsKey("add_pou") ? args["add_pou"]?.ToString() : null;
                    string cfgPouComment = args.ContainsKey("pou_comment") ? args["pou_comment"]?.ToString() : null;
                    string cfgRemovePou = args.ContainsKey("remove_pou") ? args["remove_pou"]?.ToString() : null;
                    bool cfgValidatePou = !args.ContainsKey("validate_pou") || args["validate_pou"] == null || Convert.ToBoolean(args["validate_pou"]);
                    return CodesysOperations.ConfigureTask(cfgTaskName, cfgTaskApp, cfgCreate, cfgInterval, cfgUnit, cfgPrio, cfgKind, cfgAddPou, cfgPouComment, cfgRemovePou, cfgValidatePou);

                case "list_libraries":
                    string libApp = args.ContainsKey("app_name") ? args["app_name"]?.ToString() : null;
                    bool libRec = args.ContainsKey("recursive") && args["recursive"] != null && Convert.ToBoolean(args["recursive"]);
                    bool libSys = !args.ContainsKey("include_system") || args["include_system"] == null || Convert.ToBoolean(args["include_system"]);
                    string libFilter = args.ContainsKey("filter") ? args["filter"]?.ToString() : null;
                    string libScope = args.ContainsKey("scope") ? args["scope"]?.ToString() : "auto";
                    return CodesysOperations.ListLibraries(libApp, libRec, libSys, libFilter, libScope);

                case "create_library_project":
                    string clPath = args.ContainsKey("path") ? args["path"]?.ToString() : null;
                    string clCompany = args.ContainsKey("company") ? args["company"]?.ToString() : null;
                    string clTitle = args.ContainsKey("title") ? args["title"]?.ToString() : null;
                    string clVersion = args.ContainsKey("version") ? args["version"]?.ToString() : null;
                    string clNs = args.ContainsKey("default_namespace") ? args["default_namespace"]?.ToString() : null;
                    string clAuthor = args.ContainsKey("author") ? args["author"]?.ToString() : null;
                    string clDesc = args.ContainsKey("description") ? args["description"]?.ToString() : null;
                    bool? clReleased = (args.ContainsKey("released") && args["released"] != null) ? (bool?)Convert.ToBoolean(args["released"]) : null;
                    string clTpl = args.ContainsKey("template") ? args["template"]?.ToString() : "empty";
                    bool clClose = !args.ContainsKey("close_existing") || args["close_existing"] == null || Convert.ToBoolean(args["close_existing"]);
                    var clProps = ParseOptionalObjectMap(args, "properties");
                    return CodesysOperations.CreateLibraryProject(clPath, clCompany, clTitle, clVersion, clNs, clAuthor, clDesc, clReleased, clTpl, clClose, clProps);

                case "set_project_info":
                    string spiCompany = args.ContainsKey("company") ? args["company"]?.ToString() : null;
                    string spiTitle = args.ContainsKey("title") ? args["title"]?.ToString() : null;
                    string spiVersion = args.ContainsKey("version") ? args["version"]?.ToString() : null;
                    string spiNs = args.ContainsKey("default_namespace") ? args["default_namespace"]?.ToString() : null;
                    string spiAuthor = args.ContainsKey("author") ? args["author"]?.ToString() : null;
                    string spiDesc = args.ContainsKey("description") ? args["description"]?.ToString() : null;
                    bool? spiReleased = (args.ContainsKey("released") && args["released"] != null) ? (bool?)Convert.ToBoolean(args["released"]) : null;
                    var spiProps = ParseOptionalObjectMap(args, "properties");
                    return CodesysOperations.SetProjectInfo(spiCompany, spiTitle, spiVersion, spiNs, spiAuthor, spiDesc, spiReleased, spiProps);

                case "check_all_pool_objects":
                    string capoMinSev = (args.ContainsKey("min_severity") && args["min_severity"] != null) ? args["min_severity"].ToString() : "Warning";
                    return CodesysOperations.CheckAllPoolObjects(capoMinSev);

                case "save_compiled_library":
                    string sclOut = args.ContainsKey("output_path") ? args["output_path"]?.ToString() : null;
                    bool sclCheck = !args.ContainsKey("check_before_export") || args["check_before_export"] == null || Convert.ToBoolean(args["check_before_export"]);
                    bool sclSave = !args.ContainsKey("save_source_library") || args["save_source_library"] == null || Convert.ToBoolean(args["save_source_library"]);
                    return CodesysOperations.SaveCompiledLibrary(sclOut, sclCheck, sclSave);

                case "install_library":
                    string ilPath = args.ContainsKey("file_path") ? args["file_path"]?.ToString() : null;
                    string ilRepo = args.ContainsKey("repository") ? args["repository"]?.ToString() : null;
                    bool ilOverwrite = !args.ContainsKey("overwrite") || args["overwrite"] == null || Convert.ToBoolean(args["overwrite"]);
                    bool ilCompiled = !args.ContainsKey("compiled") || args["compiled"] == null || Convert.ToBoolean(args["compiled"]);
                    bool ilCheck = !args.ContainsKey("check_before_export") || args["check_before_export"] == null || Convert.ToBoolean(args["check_before_export"]);
                    string ilLibDoc = args.ContainsKey("libdoc_path") ? args["libdoc_path"]?.ToString() : null;
                    return CodesysOperations.InstallLibrary(ilPath, ilRepo, ilOverwrite, ilCompiled, ilCheck, ilLibDoc);

                case "uninstall_library":
                    string ulName = args.ContainsKey("name") ? args["name"]?.ToString() : null;
                    string ulVer = args.ContainsKey("version") ? args["version"]?.ToString() : null;
                    string ulComp = args.ContainsKey("company") ? args["company"]?.ToString() : null;
                    string ulRepo = args.ContainsKey("repository") ? args["repository"]?.ToString() : null;
                    return CodesysOperations.UninstallLibrary(ulName, ulVer, ulComp, ulRepo);

                case "add_library":
                    string alName = args.ContainsKey("name") ? args["name"]?.ToString() : null;
                    string alVer = args.ContainsKey("version") ? args["version"]?.ToString() : null;
                    string alComp = args.ContainsKey("company") ? args["company"]?.ToString() : null;
                    bool alPlaceholder = args.ContainsKey("as_placeholder") && args["as_placeholder"] != null && Convert.ToBoolean(args["as_placeholder"]);
                    string alDefRes = args.ContainsKey("default_resolution") ? args["default_resolution"]?.ToString() : null;
                    string alScope = args.ContainsKey("scope") ? args["scope"]?.ToString() : "auto";
                    string alApp = args.ContainsKey("app_name") ? args["app_name"]?.ToString() : null;
                    return CodesysOperations.AddLibrary(alName, alVer, alComp, alPlaceholder, alDefRes, alScope, alApp);

                case "remove_library":
                    string rlName = args.ContainsKey("name") ? args["name"]?.ToString() : null;
                    string rlScope = args.ContainsKey("scope") ? args["scope"]?.ToString() : "auto";
                    string rlApp = args.ContainsKey("app_name") ? args["app_name"]?.ToString() : null;
                    return CodesysOperations.RemoveLibrary(rlName, rlScope, rlApp);

                case "control_trace":
                    string ctName = args.ContainsKey("trace_name") && !string.IsNullOrEmpty(args["trace_name"]?.ToString())
                        ? args["trace_name"].ToString()
                        : "Trace";
                    string ctAction = args.ContainsKey("action") ? args["action"]?.ToString() : "status";
                    var ctOpts = new TraceTriggerConfigOptions
                    {
                        triggerEnabled = args.ContainsKey("trigger_enabled") && args["trigger_enabled"] != null ? (bool?)Convert.ToBoolean(args["trigger_enabled"]) : null,
                        triggerVariable = args.ContainsKey("trigger_variable") ? args["trigger_variable"]?.ToString() : null,
                        triggerEdge = args.ContainsKey("trigger_edge") ? args["trigger_edge"]?.ToString() : null,
                        triggerLevel = args.ContainsKey("trigger_level") ? args["trigger_level"] : null,
                        postTriggerSamples = args.ContainsKey("post_trigger_samples") && args["post_trigger_samples"] != null ? (int?)Convert.ToInt32(args["post_trigger_samples"]) : null,
                        recordCondition = args.ContainsKey("record_condition") ? args["record_condition"]?.ToString() : null,
                        everyNCycles = args.ContainsKey("every_n_cycles") && args["every_n_cycles"] != null ? (int?)Convert.ToInt32(args["every_n_cycles"]) : null,
                        taskName = args.ContainsKey("task_name") ? args["task_name"]?.ToString() : null,
                        autoStart = args.ContainsKey("auto_start") && args["auto_start"] != null ? (bool?)Convert.ToBoolean(args["auto_start"]) : null
                    };
                    return CodesysOperations.ControlTrace(ctName, ctAction, ctOpts.HasAnyValue ? ctOpts : null);

                case "analyze_trace":
                    string atPath = args.ContainsKey("file_path") ? args["file_path"]?.ToString() : null;
                    string atCond = args.ContainsKey("filter_condition") ? args["filter_condition"]?.ToString() : null;
                    double atDeadband = args.ContainsKey("deadband") ? Convert.ToDouble(args["deadband"]) : 0.01;
                    bool atIncludeSeries = args.ContainsKey("include_series") && Convert.ToBoolean(args["include_series"]);
                    double? atStartMs = (args.ContainsKey("start_ms") && args["start_ms"] != null) ? (double?)Convert.ToDouble(args["start_ms"]) : null;
                    double? atEndMs = (args.ContainsKey("end_ms") && args["end_ms"] != null) ? (double?)Convert.ToDouble(args["end_ms"]) : null;
                    int atMaxPoints = args.ContainsKey("max_points") ? Convert.ToInt32(args["max_points"]) : 0;
                    string atTraceName = args.ContainsKey("trace_name") ? args["trace_name"]?.ToString() : null;
                    return CodesysOperations.AnalyzeTrace(atPath, atDeadband, atCond, atIncludeSeries, atStartMs, atEndMs, atMaxPoints, atTraceName);

                case "setup_plc_logger":
                    int slBuf = args.ContainsKey("buffer_size") ? Convert.ToInt32(args["buffer_size"]) : 64;
                    string slPou = args.ContainsKey("auto_inject_pou") ? args["auto_inject_pou"]?.ToString() : null;
                    return CodesysOperations.SetupPlcLogger(slBuf, slPou);

                case "read_plc_logs":
                    string rlTag = args.ContainsKey("tag_filter") ? args["tag_filter"]?.ToString() : null;
                    int rlLastN = args.ContainsKey("last_n") ? Convert.ToInt32(args["last_n"]) : 32;
                    bool rlClear = args.ContainsKey("clear_after_read") && Convert.ToBoolean(args["clear_after_read"]);
                    return CodesysOperations.ReadPlcLogs(rlTag, rlLastN, rlClear);
                case "setup_device_logger":
                    return CodesysOperations.SetupDeviceLogger();
                case "inject_code_log":
                    string icPou = args.ContainsKey("pou_name") ? args["pou_name"]?.ToString() : null;
                    string icPattern = args.ContainsKey("target_pattern") ? args["target_pattern"]?.ToString() : null;
                    string icMsg = args.ContainsKey("log_message") ? args["log_message"]?.ToString() : null;
                    int icLevel = args.ContainsKey("level") ? Convert.ToInt32(args["level"]) : 1;
                    bool icAfter = !args.ContainsKey("insert_after") || Convert.ToBoolean(args["insert_after"]);
                    return CodesysOperations.InjectCodeLog(icPou, icPattern, icMsg, icLevel, icAfter);
                case "read_device_log":
                    string rdFile = args.ContainsKey("file_path") ? args["file_path"]?.ToString() : null;
                    string rdSev = args.ContainsKey("severity") ? args["severity"]?.ToString() : null;
                    string rdKey = args.ContainsKey("keyword") ? args["keyword"]?.ToString() : null;
                    string rdComp = args.ContainsKey("component") ? args["component"]?.ToString() : null;
                    int rdMax = args.ContainsKey("max_entries") ? Convert.ToInt32(args["max_entries"]) : 50;
                    string rdSave = args.ContainsKey("save_to_path") ? args["save_to_path"]?.ToString() : null;
                    return CodesysOperations.ReadDeviceLog(rdFile, rdSev, rdKey, rdComp, rdMax, rdSave);

                case "diag_online":
                    var formsInfo = new List<string>();
                    try
                    {
                        foreach (System.Windows.Forms.Form f in System.Windows.Forms.Application.OpenForms)
                        {
                            var childTexts = new List<string>();
                            void WalkControls(System.Windows.Forms.Control parent)
                            {
                                foreach (System.Windows.Forms.Control c in parent.Controls)
                                {
                                    childTexts.Add($"{c.GetType().Name}(Name='{c.Name}', Text='{c.Text}')");
                                    if (c.HasChildren) WalkControls(c);
                                }
                            }
                            if (f.GetType().Name != "MainForm")
                            {
                                try { WalkControls(f); } catch { }
                                if (args.ContainsKey("cancel_dialog") && Convert.ToBoolean(args["cancel_dialog"]))
                                {
                                    f.BeginInvoke(new Action(() =>
                                    {
                                        try { f.DialogResult = System.Windows.Forms.DialogResult.Cancel; f.Close(); } catch { }
                                    }));
                                }
                            }
                            formsInfo.Add($"{f.GetType().FullName} (Text='{f.Text}', Visible={f.Visible}, Handle={f.IsHandleCreated}, InvokeReq={f.InvokeRequired}, Children=[{string.Join("; ", childTexts)}])");
                        }
                    }
                    catch (Exception ex) { formsInfo.Add("OpenForms error: " + ex.Message); }

                    var onlineMethods = new List<string>();
                    if (CodesysContext.Online != null)
                    {
                        foreach (var m in CodesysContext.Online.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                        {
                            var ps = new List<string>();
                            foreach (var p in m.GetParameters()) ps.Add($"{p.ParameterType.Name} {p.Name}");
                            onlineMethods.Add($"{m.Name}({string.Join(", ", ps)})");
                        }
                    }

                    string ffInfo = "null";
                    try
                    {
                        var ff = _3S.CoDeSys.Core.SystemInstances.FrameForm;
                        if (ff != null)
                        {
                            var props = new List<string>();
                            foreach (var p in ff.GetType().GetProperties(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
                            {
                                try { props.Add($"{p.Name}={p.GetValue(ff, null)}"); } catch { }
                            }
                            ffInfo = $"{ff.GetType().FullName} [{string.Join(", ", props)}]";
                        }
                    }
                    catch (Exception ex) { ffInfo = "FrameForm error: " + ex.Message; }

                    var traceDiag = new List<string>();
                    try
                    {
                        var tObj = CodesysOperations.FindObjectByName("Trace");
                        if (tObj != null)
                        {
                            traceDiag.Add("TraceObj Type: " + tObj.GetType().FullName);
                            foreach (var p in tObj.GetType().GetProperties())
                            {
                                try { traceDiag.Add($"Prop {p.Name} = {p.GetValue(tObj, null)}"); } catch { }
                            }
                        }
                        else
                        {
                            traceDiag.Add("Trace object not found");
                        }
                    }
                    catch (Exception ex) { traceDiag.Add("TraceDiag Error: " + ex.Message); }

                    var devDiag = new List<string>();
                    try
                    {
                        var dev = CodesysOperations.FindObjectByName("Device");
                        if (dev != null && CodesysContext.Online != null)
                        {
                            var createOnlineDev = CodesysContext.Online.GetType().GetMethod("create_online_device");
                            if (createOnlineDev != null)
                            {
                                var oDev = createOnlineDev.Invoke(CodesysContext.Online, new object[] { dev });
                                if (oDev != null)
                                {
                                    devDiag.Add("oDev Type: " + oDev.GetType().FullName);
                                    try {
                                        var getConn = oDev.GetType().GetMethod("get_connected");
                                        devDiag.Add("oDev.get_connected() = " + getConn?.Invoke(oDev, null));
                                        var conn = oDev.GetType().GetMethod("connect");
                                        conn?.Invoke(oDev, null);
                                        devDiag.Add("oDev.connect() invoked -> now get_connected() = " + getConn?.Invoke(oDev, null));
                                    } catch (Exception ex) { devDiag.Add("connect err: " + (ex.InnerException?.Message ?? ex.Message)); }
                                    foreach (var m in oDev.GetType().GetMethods())
                                    {
                                        if (m.DeclaringType != typeof(object))
                                        {
                                            var pList = new List<string>();
                                            foreach (var p in m.GetParameters()) pList.Add(p.ParameterType.Name + " " + p.Name);
                                            devDiag.Add($"Method: {m.Name}({string.Join(", ", pList)})");
                                        }
                                    }

                                    if (args.ContainsKey("set_initial_user") && Convert.ToBoolean(args["set_initial_user"]))
                                    {
                                        try
                                        {
                                            var setInitUser = oDev.GetType().GetMethod("set_credentials_for_initial_user");
                                            setInitUser?.Invoke(oDev, new object[] { "admin", "Admin123", true, false });
                                            devDiag.Add("set_credentials_for_initial_user SUCCESS!");
                                        }
                                        catch (Exception uex)
                                        {
                                            devDiag.Add("set_credentials_for_initial_user ERR: " + uex.Message);
                                        }
                                    }
                                }
                            }

                            foreach (var m in dev.GetType().GetMethods())
                            {
                                if (m.Name.Contains("communication"))
                                {
                                    devDiag.Add($"DevCommMethod: {m.Name}");
                                    try
                                    {
                                        var comm = m.Invoke(dev, null);
                                        if (comm != null)
                                        {
                                            foreach (var p in comm.GetType().GetProperties())
                                            {
                                                try { devDiag.Add($"CommProp: {p.Name} = {p.GetValue(comm, null)}"); } catch { }
                                            }
                                        }
                                    }
                                    catch (Exception cex) { devDiag.Add($"DevCommCallErr: {cex.Message}"); }
                                }
                            }
                        }
                    }
                    catch (Exception ex) { devDiag.Add("DevDiag Error: " + ex.Message); }

                    var appDiag = new List<string>();
                    try
                    {
                        var onlineApp = CodesysOnlineHelper.GetCachedOnlineApp();
                        if (onlineApp != null)
                        {
                            appDiag.Add("onlineApp Type: " + onlineApp.GetType().FullName);
                            foreach (var p in onlineApp.GetType().GetProperties())
                            {
                                try { appDiag.Add($"Prop {p.Name} = {p.GetValue(onlineApp, null)}"); } catch (Exception pex) { appDiag.Add($"Prop {p.Name} Err = {pex.Message}"); }
                            }
                            foreach (var f in onlineApp.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public))
                            {
                                try { appDiag.Add($"Field {f.Name} = {f.GetValue(onlineApp)}"); } catch (Exception fex) { appDiag.Add($"Field {f.Name} Err = {fex.Message}"); }
                            }
                        }
                    }
                    catch (Exception aex) { appDiag.Add("AppDiag Err: " + aex.Message); }

                    return new
                    {
                        pipeThreadId = Thread.CurrentThread.ManagedThreadId,
                        pipeApartment = Thread.CurrentThread.GetApartmentState().ToString(),
                        uiPresent = CodesysContext.System?.ui_present,
                        openFormsCount = System.Windows.Forms.Application.OpenForms.Count,
                        openForms = formsInfo,
                        onlineMethods,
                        traceDiag,
                        devDiag,
                        appDiag,
                        frameForm = ffInfo,
                        stackDiag = CodesysOnlineHelper.EnsureExecutionStack()
                    };

                case "configure_webvisu":
                    string cwName = args.ContainsKey("webvisu_name") ? args["webvisu_name"]?.ToString() : null;
                    string cwStart = args.ContainsKey("start_visualization") ? args["start_visualization"]?.ToString() : null;
                    string cwHtm = args.ContainsKey("htm_file_name") ? args["htm_file_name"]?.ToString() : null;
                    string cwLogin = args.ContainsKey("login_visualization") ? args["login_visualization"]?.ToString() : null;
                    bool cwValidate = !args.ContainsKey("validate_target") || args["validate_target"] == null || Convert.ToBoolean(args["validate_target"]);
                    return CodesysOperations.ConfigureWebVisu(cwName, cwStart, cwHtm, cwLogin, cwValidate);

                case "configure_softmotion":
                    string smActionArg = args.ContainsKey("action") ? args["action"]?.ToString() : "status";
                    string smDeviceArg = args.ContainsKey("device_name") ? args["device_name"]?.ToString() : "Device";
                    return CodesysOperations.ConfigureSoftMotion(smActionArg, smDeviceArg);

                case "manage_softplc":
                    string spAction = args.ContainsKey("action") ? args["action"]?.ToString() : "status";
                    string spVersion = args.ContainsKey("version") ? args["version"]?.ToString() : "auto";
                    string spExePath = args.ContainsKey("exe_path") ? args["exe_path"]?.ToString() : null;
                    int spWaitReady = (args.ContainsKey("wait_ready_ms") && args["wait_ready_ms"] != null)
                        ? Convert.ToInt32(args["wait_ready_ms"], System.Globalization.CultureInfo.InvariantCulture)
                        : 8000;
                    return SoftPlcManager.ManageSoftPlc(spAction, spVersion, spExePath, spWaitReady);

                case "add_device":
                    string adParent = args.ContainsKey("parent") ? args["parent"]?.ToString() : null;
                    string adName = args.ContainsKey("name") ? args["name"]?.ToString() : null;
                    if (!args.ContainsKey("type") || args["type"] == null)
                        throw new ArgumentException("Parameter 'type' is required.");
                    int adType = Convert.ToInt32(args["type"], System.Globalization.CultureInfo.InvariantCulture);
                    string adId = args.ContainsKey("id") ? args["id"]?.ToString() : null;
                    string adVersion = args.ContainsKey("version") ? args["version"]?.ToString() : null;
                    string adModule = args.ContainsKey("module") ? args["module"]?.ToString() : null;
                    bool adOverwrite = args.ContainsKey("overwrite") && args["overwrite"] != null && Convert.ToBoolean(args["overwrite"]);
                    return CodesysOperations.AddDevice(adParent, adName, adType, adId, adVersion, adModule, adOverwrite);

                case "remove_device":
                    string rmDevName = args.ContainsKey("name") ? args["name"]?.ToString() : null;
                    bool rmConfirmRoot = args.ContainsKey("confirm_root") && args["confirm_root"] != null && Convert.ToBoolean(args["confirm_root"]);
                    return CodesysOperations.RemoveDevice(rmDevName, rmConfirmRoot);

                case "get_device_parameters":
                    string gpDevName = args.ContainsKey("device_name") ? args["device_name"]?.ToString() : null;
                    string gpFilter = args.ContainsKey("filter") ? args["filter"]?.ToString() : null;
                    bool gpIncludeSubs = !args.ContainsKey("include_sub_elements") || args["include_sub_elements"] == null || Convert.ToBoolean(args["include_sub_elements"]);
                    return CodesysOperations.GetDeviceParameters(gpDevName, gpFilter, gpIncludeSubs);

                case "set_device_parameters":
                    string spDevName = args.ContainsKey("device_name") ? args["device_name"]?.ToString() : null;
                    if (!args.ContainsKey("parameters") || !(args["parameters"] is Dictionary<string, object> spDict))
                        throw new ArgumentException("Parameter 'parameters' must be an object mapping parameter path/name/ID to value.");
                    return CodesysOperations.SetDeviceParameters(spDevName, spDict);

                case "compare_project_summary":
                    string cpsBaseline = args.ContainsKey("baseline_path") ? args["baseline_path"]?.ToString() : null;
                    bool cpsIgnoreWs = args.ContainsKey("ignore_whitespace") && args["ignore_whitespace"] != null && Convert.ToBoolean(args["ignore_whitespace"]);
                    bool cpsIgnoreComments = args.ContainsKey("ignore_comments") && args["ignore_comments"] != null && Convert.ToBoolean(args["ignore_comments"]);
                    bool cpsIgnoreProps = args.ContainsKey("ignore_properties") && args["ignore_properties"] != null && Convert.ToBoolean(args["ignore_properties"]);
                    return CodesysOperations.CompareProjectSummary(cpsBaseline, cpsIgnoreWs, cpsIgnoreComments, cpsIgnoreProps);

                case "compare_project_in_ide":
                    string cpiAction = args.ContainsKey("action") ? args["action"]?.ToString() : "open";
                    string cpiBaseline = args.ContainsKey("baseline_path") ? args["baseline_path"]?.ToString() : null;
                    bool cpiIgnoreWs = args.ContainsKey("ignore_whitespace") && args["ignore_whitespace"] != null && Convert.ToBoolean(args["ignore_whitespace"]);
                    bool cpiIgnoreComments = args.ContainsKey("ignore_comments") && args["ignore_comments"] != null && Convert.ToBoolean(args["ignore_comments"]);
                    bool cpiIgnoreProps = args.ContainsKey("ignore_properties") && args["ignore_properties"] != null && Convert.ToBoolean(args["ignore_properties"]);
                    return CodesysOperations.CompareProjectInIde(cpiBaseline, cpiIgnoreWs, cpiIgnoreComments, cpiIgnoreProps, cpiAction);

                case "get_project_changes":
                    string gpcScope = args.ContainsKey("scope") ? args["scope"]?.ToString() : "working_tree";
                    string gpcBaseRef = args.ContainsKey("base_ref") ? args["base_ref"]?.ToString() : null;
                    bool gpcIncludeDiff = !args.ContainsKey("include_diff") || args["include_diff"] == null || Convert.ToBoolean(args["include_diff"]);
                    int gpcMaxLines = (args.ContainsKey("max_diff_lines") && args["max_diff_lines"] != null)
                        ? Convert.ToInt32(args["max_diff_lines"], System.Globalization.CultureInfo.InvariantCulture)
                        : 400;
                    return CodesysOperations.GetProjectChanges(gpcScope, gpcBaseRef, gpcIncludeDiff, gpcMaxLines);

                case "get_device_gateway":
                    string ggDevName = args.ContainsKey("device_name") ? args["device_name"]?.ToString() : null;
                    bool ggScan = args.ContainsKey("scan_network") && args["scan_network"] != null && Convert.ToBoolean(args["scan_network"]);
                    string ggFilter = args.ContainsKey("gateway") ? args["gateway"]?.ToString() : null;
                    return CodesysOnlineHelper.GetDeviceGateway(ggDevName, ggScan, ggFilter);

                case "set_device_gateway":
                    string sgDevName = args.ContainsKey("device_name") ? args["device_name"]?.ToString() : null;
                    string sgGateway = args.ContainsKey("gateway") ? args["gateway"]?.ToString() : null;
                    string sgIp = args.ContainsKey("ip_address") ? args["ip_address"]?.ToString() : null;
                    int? sgPort = (args.ContainsKey("port") && args["port"] != null)
                        ? (int?)Convert.ToInt32(args["port"], System.Globalization.CultureInfo.InvariantCulture)
                        : null;
                    string sgAddress = args.ContainsKey("address") ? args["address"]?.ToString() : null;
                    string sgTargetDevName = args.ContainsKey("target_device_name") ? args["target_device_name"]?.ToString() : null;
                    bool sgCreateIfMissing = !args.ContainsKey("create_gateway_if_missing") || args["create_gateway_if_missing"] == null || Convert.ToBoolean(args["create_gateway_if_missing"]);
                    bool sgSave = args.ContainsKey("save") && args["save"] != null && Convert.ToBoolean(args["save"]);
                    return CodesysOnlineHelper.SetDeviceGateway(sgDevName, sgGateway, sgIp, sgPort, sgAddress, sgTargetDevName, sgCreateIfMissing, sgSave);

                case "save_project_archive":
                    if (!args.ContainsKey("output_path") || string.IsNullOrWhiteSpace(args["output_path"]?.ToString()))
                        throw new ArgumentException("Parameter 'output_path' is required.");
                    string spaPath = args["output_path"].ToString();
                    string spaComment = args.ContainsKey("comment") ? args["comment"]?.ToString() : null;
                    List<string> spaAddFiles = null;
                    if (args.ContainsKey("additional_files") && args["additional_files"] is System.Collections.IEnumerable spaAfEnum)
                    {
                        spaAddFiles = new List<string>();
                        foreach (var item in spaAfEnum)
                        {
                            if (item != null && !string.IsNullOrWhiteSpace(item.ToString())) spaAddFiles.Add(item.ToString());
                        }
                    }
                    List<string> spaInclude = null;
                    if (args.ContainsKey("include_categories") && args["include_categories"] is System.Collections.IEnumerable spaIncEnum)
                    {
                        spaInclude = new List<string>();
                        foreach (var item in spaIncEnum)
                        {
                            if (item != null && !string.IsNullOrWhiteSpace(item.ToString())) spaInclude.Add(item.ToString());
                        }
                    }
                    List<string> spaExclude = null;
                    if (args.ContainsKey("exclude_categories") && args["exclude_categories"] is System.Collections.IEnumerable spaExcEnum)
                    {
                        spaExclude = new List<string>();
                        foreach (var item in spaExcEnum)
                        {
                            if (item != null && !string.IsNullOrWhiteSpace(item.ToString())) spaExclude.Add(item.ToString());
                        }
                    }
                    bool spaSaveBefore = args.ContainsKey("save_before_archive") && args["save_before_archive"] != null && Convert.ToBoolean(args["save_before_archive"]);
                    return CodesysOperations.SaveProjectArchive(spaPath, spaComment, spaAddFiles, spaInclude, spaExclude, spaSaveBefore);

                case "extract_project_archive":
                    if (!args.ContainsKey("archive_path") || string.IsNullOrWhiteSpace(args["archive_path"]?.ToString()))
                        throw new ArgumentException("Parameter 'archive_path' is required.");
                    if (!args.ContainsKey("target_dir") || string.IsNullOrWhiteSpace(args["target_dir"]?.ToString()))
                        throw new ArgumentException("Parameter 'target_dir' is required.");
                    string epaPath = args["archive_path"].ToString();
                    string epaTargetDir = args["target_dir"].ToString();
                    bool epaOverwrite = !args.ContainsKey("overwrite") || args["overwrite"] == null || Convert.ToBoolean(args["overwrite"]);
                    bool epaCloseExisting = !args.ContainsKey("close_existing") || args["close_existing"] == null || Convert.ToBoolean(args["close_existing"]);
                    bool epaOpenProject = !args.ContainsKey("open_project") || args["open_project"] == null || Convert.ToBoolean(args["open_project"]);
                    bool epaInstallBundled = args.ContainsKey("install_bundled_items") && args["install_bundled_items"] != null && Convert.ToBoolean(args["install_bundled_items"]);
                    string epaPassword = args.ContainsKey("password") ? args["password"]?.ToString() : null;
                    return CodesysOperations.ExtractProjectArchive(epaPath, epaTargetDir, epaOverwrite, epaCloseExisting, epaPassword, epaOpenProject, epaInstallBundled);

                case "manage_library_download_servers":
                    string mldsAction = (args.ContainsKey("action") && args["action"] != null) ? args["action"].ToString() : "list";
                    string mldsUrl = (args.ContainsKey("url") && args["url"] != null) ? args["url"].ToString() : null;
                    return CodesysOperations.ManageLibraryDownloadServers(mldsAction, mldsUrl);

                case "download_missing_libraries":
                    string dmlScope = (args.ContainsKey("scope") && args["scope"] != null) ? args["scope"].ToString() : "all";
                    bool dmlDryRun = args.ContainsKey("dry_run") && args["dry_run"] != null && Convert.ToBoolean(args["dry_run"]);
                    string dmlAppName = (args.ContainsKey("application_name") && args["application_name"] != null) ? args["application_name"].ToString() : null;
                    return CodesysOperations.DownloadMissingLibraries(dmlScope, dmlDryRun, dmlAppName);

                case "reload_plugin":
                case "hot_reload_dll":
                    string reloadDllPath = args.ContainsKey("dll_path") ? args["dll_path"]?.ToString() : null;
                    int reloadDelayMs = (args.ContainsKey("delay_ms") && args["delay_ms"] != null) ? Convert.ToInt32(args["delay_ms"]) : 150;
                    return ServerBootstrap.ScheduleHotReload(reloadDllPath, reloadDelayMs);

                default:
                    string toolHint = McpFeedbackHelper.SuggestClosestTool(name, GetRegisteredToolNames());
                    throw new NotSupportedException($"Tool '{name}' is not recognized. Hint: {toolHint}");
            }
        }

        private static IDictionary<string, object> ParseOptionalObjectMap(Dictionary<string, object> args, string paramName)
        {
            if (args == null || !args.ContainsKey(paramName) || args[paramName] == null)
            {
                return null;
            }
            if (args[paramName] is IDictionary<string, object> typed)
            {
                return typed;
            }
            if (args[paramName] is System.Collections.IDictionary rawDict)
            {
                var result = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
                foreach (System.Collections.DictionaryEntry entry in rawDict)
                {
                    if (entry.Key == null) continue;
                    result[entry.Key.ToString()] = entry.Value;
                }
                return result;
            }
            throw new ArgumentException($"Parameter '{paramName}' must be a JSON object.");
        }

        private static VisuLayoutLintOptions ParseVisuLayoutLintOptions(Dictionary<string, object> args)
        {
            if (args == null) return null;
            bool enabled = args.ContainsKey("lint") && args["lint"] != null && Convert.ToBoolean(args["lint"]);
            if (!enabled) return null;

            var opts = new VisuLayoutLintOptions
            {
                enabled = true,
                canvasWidth = (args.ContainsKey("canvas_width") && args["canvas_width"] != null) ? (int?)Convert.ToInt32(args["canvas_width"]) : null,
                canvasHeight = (args.ContainsKey("canvas_height") && args["canvas_height"] != null) ? (int?)Convert.ToInt32(args["canvas_height"]) : null,
                includeDemoWatermarkZone = args.ContainsKey("include_demo_watermark_zone") && args["include_demo_watermark_zone"] != null && Convert.ToBoolean(args["include_demo_watermark_zone"])
            };

            if (args.ContainsKey("reserved_zones") && args["reserved_zones"] is System.Collections.IEnumerable zonesEnum)
            {
                foreach (var item in zonesEnum)
                {
                    if (item is string preset && string.Equals(preset.Trim(), CodesysOperations.DemoWatermarkZoneName, StringComparison.OrdinalIgnoreCase))
                    {
                        opts.includeDemoWatermarkZone = true;
                        continue;
                    }
                    if (item is Dictionary<string, object> zd)
                    {
                        opts.reservedZones.Add(new VisuReservedZone
                        {
                            name = zd.ContainsKey("name") && zd["name"] != null ? zd["name"].ToString() : "reserved_zone",
                            x = zd.ContainsKey("x") && zd["x"] != null ? Convert.ToInt32(zd["x"]) : 0,
                            y = zd.ContainsKey("y") && zd["y"] != null ? Convert.ToInt32(zd["y"]) : 0,
                            width = zd.ContainsKey("width") && zd["width"] != null ? Convert.ToInt32(zd["width"]) : 0,
                            height = zd.ContainsKey("height") && zd["height"] != null ? Convert.ToInt32(zd["height"]) : 0
                        });
                    }
                }
            }

            return opts;
        }
    }
}
