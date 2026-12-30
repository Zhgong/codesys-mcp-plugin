using System;
using System.Collections.Generic;
using System.Linq;

namespace CodesysMcp
{
    public class ToolAnnotationInfo
    {
        public bool readOnlyHint { get; set; }
        public bool destructiveHint { get; set; }
        public bool idempotentHint { get; set; }
    }

    public partial class McpServer
    {
        private static readonly HashSet<string> ReadOnlyTools = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "get_project_info",
            "get_project_tree",
            "read_pou",
            "get_compiler_messages",
            "get_message_categories",
            "search_code",
            "get_diff",
            "get_ide_messages",
            "preview_diff",
            "get_online_status",
            "inspect_online",
            "read_variables",
            "wait_for_variable",
            "get_trace_info",
            "read_struct",
            "read_array",
            "get_ui_indicator_status",
            "capture_ide_screenshot",
            "analyze_trace",
            "read_plc_logs",
            "read_device_log",
            "list_codesys_instances",
            "list_visualizations",
            "export_visu_xml",
            "inspect_visu_bindings",
            "capture_webvisu_screenshot",
            "get_task_configuration",
            "list_libraries",
            "get_device_parameters",
            "compare_project_summary",
            "get_project_changes",
            "get_device_gateway"
        };

        private static readonly HashSet<string> DestructiveTools = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "close_project",
            "write_pou",
            "delete_pou",
            "rollback_pou",
            "plc_login",
            "plc_control",
            "write_variable",
            "pulse_variable",
            "unforce_variables",
            "batch_write_variables",
            "write_struct",
            "import_visu_xml",
            "create_visualization",
            "edit_visualization",
            "interact_webvisu",
            "uninstall_library",
            "remove_library",
            "remove_device",
            "reload_plugin"
        };

        private static readonly HashSet<string> IdempotentWriteTools = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "open_project",
            "create_project",
            "create_library_project",
            "set_project_info",
            "check_all_pool_objects",
            "save_compiled_library",
            "install_library",
            "add_library",
            "save_project",
            "compile_project",
            "sync_sources_to_disk",
            "create_boot_application",
            "plc_logout",
            "switch_codesys_instance",
            "setup_plc_logger",
            "setup_device_logger",
            "configure_webvisu",
            "configure_task",
            "configure_softmotion",
            "manage_softplc",
            "add_device",
            "set_device_parameters",
            "compare_project_in_ide",
            "set_device_gateway",
            "save_project_archive",
            "extract_project_archive",
            "manage_library_download_servers",
            "download_missing_libraries"
        };

        public static ToolAnnotationInfo GetToolAnnotation(string toolName)
        {
            if (!string.IsNullOrEmpty(toolName) && ReadOnlyTools.Contains(toolName))
            {
                return new ToolAnnotationInfo
                {
                    readOnlyHint = true,
                    destructiveHint = false,
                    idempotentHint = true
                };
            }

            if (!string.IsNullOrEmpty(toolName) && DestructiveTools.Contains(toolName))
            {
                bool idempotent = string.Equals(toolName, "write_pou", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(toolName, "write_variable", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(toolName, "write_struct", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(toolName, "batch_write_variables", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(toolName, "unforce_variables", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(toolName, "rollback_pou", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(toolName, "close_project", StringComparison.OrdinalIgnoreCase);
                return new ToolAnnotationInfo
                {
                    readOnlyHint = false,
                    destructiveHint = true,
                    idempotentHint = idempotent
                };
            }

            if (!string.IsNullOrEmpty(toolName) && IdempotentWriteTools.Contains(toolName))
            {
                return new ToolAnnotationInfo
                {
                    readOnlyHint = false,
                    destructiveHint = false,
                    idempotentHint = true
                };
            }

            return new ToolAnnotationInfo
            {
                readOnlyHint = false,
                destructiveHint = false,
                idempotentHint = false
            };
        }

        public static bool HasExplicitAnnotation(string toolName)
        {
            if (string.IsNullOrEmpty(toolName)) return false;
            return ReadOnlyTools.Contains(toolName)
                || DestructiveTools.Contains(toolName)
                || IdempotentWriteTools.Contains(toolName)
                || toolName == "edit_pou"
                || toolName == "create_folder"
                || toolName == "move_pou"
                || toolName == "rename_pou"
                || toolName == "create_interface"
                || toolName == "create_method"
                || toolName == "create_property"
                || toolName == "add_trace_variable"
                || toolName == "control_trace"
                || toolName == "inject_code_log";
        }

        public static string[] GetRegisteredToolNames()
        {
            var defs = GetRawToolDefinitions();
            var names = new List<string>(defs.Length);
            foreach (var d in defs)
            {
                var prop = d?.GetType().GetProperty("name");
                var name = prop?.GetValue(d)?.ToString();
                if (!string.IsNullOrEmpty(name)) names.Add(name);
            }
            return names.ToArray();
        }

        public static string[] GetToolSchemaPropertyNames(string toolName)
        {
            if (string.IsNullOrWhiteSpace(toolName)) return new string[0];
            var defs = GetRawToolDefinitions();
            foreach (var d in defs)
            {
                var name = d?.GetType().GetProperty("name")?.GetValue(d)?.ToString();
                if (!string.Equals(name, toolName, StringComparison.OrdinalIgnoreCase)) continue;
                var schema = d.GetType().GetProperty("inputSchema")?.GetValue(d);
                var propsObj = schema?.GetType().GetProperty("properties")?.GetValue(schema);
                if (propsObj == null) return new string[0];
                return propsObj.GetType().GetProperties().Select(p => p.Name).ToArray();
            }
            return new string[0];
        }

        public static int RegisteredToolCount => GetRawToolDefinitions().Length;

        public static object[] GetToolDefinitions()
        {
            var raw = GetRawToolDefinitions();
            var wrapped = new object[raw.Length];
            for (int i = 0; i < raw.Length; i++)
            {
                var item = raw[i];
                var t = item.GetType();
                string name = t.GetProperty("name")?.GetValue(item)?.ToString();
                string desc = t.GetProperty("description")?.GetValue(item)?.ToString();
                object schema = t.GetProperty("inputSchema")?.GetValue(item);
                wrapped[i] = new
                {
                    name,
                    description = desc,
                    inputSchema = schema,
                    annotations = GetToolAnnotation(name)
                };
            }
            return wrapped;
        }

        private static object[] GetRawToolDefinitions()
        {
            return new object[]
            {
                new
                {
                    name = "open_project",
                    description = "Open a CODESYS project file (.project) with lock pre-check (.~u / InstanceRegistry / OS file lock) to avoid modal dialogs.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            path = new { type = "string", description = "Absolute file path to the .project file" },
                            ignore_lock = new { type = "boolean", description = "Skip the .~u / instance / file lock pre-check (default: false). Only set true if you are certain a lock is stale." }
                        },
                        required = new[] { "path" }
                    }
                },
                new
                {
                    name = "create_project",
                    description = "Create a new CODESYS project from the IDE's Standard.project template and optionally switch the PLC device (defaults to 'control_win_x64').",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            path = new { type = "string", description = "Destination .project file path" },
                            device_preset = new { type = "string", description = "Device preset: 'control_win_x64' (default) or 'control_win_x86'" },
                            device_type = new { type = "integer", description = "Optional explicit CODESYS device type (e.g. 4096)" },
                            device_id = new { type = "string", description = "Optional explicit CODESYS device ID (e.g. '0000 0004')" },
                            device_version = new { type = "string", description = "Optional explicit device version (defaults to current IDE version)" },
                            close_existing = new { type = "boolean", description = "Close currently open project before creating (default: true)" },
                            configure_local_gateway = new { type = "boolean", description = "Bind local SoftPLC gateway (Gateway-1 / 127.0.0.1) to Device before saving. Defaults to true for control_win_x64 and control_win_x86 presets." }
                        },
                        required = new[] { "path" }
                    }
                },
                new
                {
                    name = "close_project",
                    description = "Close the currently open CODESYS project.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new { }
                    }
                },
                new
                {
                    name = "get_project_info",
                    description = "Get status and details of current active CODESYS project, host CODESYS IDE version/profile metadata (ideVersion, ideProfile, uiMode, mcpServerVersion), and active .st mirror metadata.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new { }
                    }
                },
                new
                {
                    name = "get_project_tree",
                    description = "Get project tree including all POUs, devices, and tasks.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            full = new { type = "boolean", description = "Whether to fetch full tree details" }
                        }
                    }
                },
                new
                {
                    name = "read_pou",
                    description = "Read declaration and implementation (Structured Text) of a POU.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            name = new { type = "string", description = "Name of the POU to read" }
                        },
                        required = new[] { "name" }
                    }
                },
                new
                {
                    name = "write_pou",
                    description = "Create or update declaration and implementation of a POU in CODESYS.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            name = new { type = "string", description = "Name or path of the POU (e.g. 'FB_Foo', '<Folder>/FB_Foo', 'POUs/FB_Foo', or 'POUs/<Folder>/FB_Foo' for the project-level POUs pool)" },
                            declaration = new { type = "string", description = "Declaration code (VAR...END_VAR)" },
                            implementation = new { type = "string", description = "Implementation code (ST code)" },
                            type = new { type = "string", description = "Type of POU: Program, FunctionBlock, Function, Interface, Method, Property, Folder, DUT, Structure, Enumeration, or GVL" }
                        },
                        required = new[] { "name" }
                    }
                },
                new
                {
                    name = "edit_pou",
                    description = "Targeted search/replace edit on a POU, GVL, DUT, or Method without resending the whole file. Preserves unsaved IDE editor buffers and returns a Unified Diff.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            name = new { type = "string", description = "Name of the POU/object to edit (e.g. 'MOTION_PRG')" },
                            section = new { type = "string", description = "Section for single edit: 'implementation' (default) or 'declaration'", @enum = new[] { "implementation", "declaration" } },
                            target = new { type = "string", description = "Exact text block to find and replace (for single edit)" },
                            replacement = new { type = "string", description = "Replacement text block (for single edit)" },
                            allow_multiple = new { type = "boolean", description = "Allow replacing multiple occurrences (default: false; errors if ambiguous)" },
                            edits = new
                            {
                                type = "array",
                                description = "Optional list of edits ({section, target, replacement, allow_multiple}) to apply in one atomic call",
                                items = new
                                {
                                    type = "object",
                                    properties = new
                                    {
                                        section = new { type = "string", @enum = new[] { "implementation", "declaration" } },
                                        target = new { type = "string" },
                                        replacement = new { type = "string" },
                                        allow_multiple = new { type = "boolean" }
                                    },
                                    required = new[] { "target", "replacement" }
                                }
                            }
                        },
                        required = new[] { "name" }
                    }
                },
                new
                {
                    name = "create_folder",
                    description = "Create a folder under the active application, a target parent folder, or the project-level POUs pool ('POUs' / 'POUs/<Folder>').",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            name = new { type = "string", description = "Folder name" },
                            parent = new { type = "string", description = "Parent folder or root path (optional; supports 'POUs' for project-level POUs pool root, 'POUs/<Folder>', 'Application', or subfolder path)" }
                        },
                        required = new[] { "name" }
                    }
                },
                new
                {
                    name = "move_pou",
                    description = "Move one or more POUs, DUTs, GVLs, or folders into a target folder under the active application or the project-level POUs pool ('POUs' / 'POUs/<Folder>'), with automatic .st mirror sync and cyclic/root move guards.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            name = new { type = "string", description = "Single POU/object name to move (optional if 'names' is provided)" },
                            names = new { type = "array", items = new { type = "string" }, description = "List of POU/object names to move in batch (optional if 'name' is provided)" },
                            target_folder = new { type = "string", description = "Destination folder or root path: 'POUs' (project-level POUs pool root), 'POUs/<Folder>', 'Application', 'Application/<Folder>', or '<Folder>' relative to active application" },
                            create_folder_if_missing = new { type = "boolean", description = "Auto-create target folder path if missing (default: true)" },
                            index = new { type = "integer", description = "Insertion index inside target folder (-1 to append, default: -1)" }
                        },
                        required = new[] { "target_folder" }
                    }
                },
                new
                {
                    name = "rename_pou",
                    description = "Rename a POU, DUT, GVL, or folder in the CODESYS project tree (with IEC identifier validation and automatic .st mirror sync).",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            name = new { type = "string", description = "Current object name" },
                            new_name = new { type = "string", description = "New valid IEC 61131-3 identifier" }
                        },
                        required = new[] { "name", "new_name" }
                    }
                },
                new
                {
                    name = "create_interface",
                    description = "Create an IEC 61131-3 Interface in CODESYS project tree.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            name = new { type = "string", description = "Interface name (e.g. 'ITF_TestCase')" },
                            parent = new { type = "string", description = "Parent folder or root path (optional; supports 'POUs', 'POUs/<Folder>', or active application folder path)" },
                            base_interfaces = new { type = "string", description = "Base interfaces to extend (optional)" }
                        },
                        required = new[] { "name" }
                    }
                },
                new
                {
                    name = "create_method",
                    description = "Create a Method on a POU or Interface in CODESYS.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            parent = new { type = "string", description = "Parent POU or Interface name (e.g. 'FB_TestCase')" },
                            name = new { type = "string", description = "Method name (e.g. 'AssertTrue')" },
                            return_type = new { type = "string", description = "Return type (e.g. 'BOOL', optional)" },
                            declaration = new { type = "string", description = "Declaration header and variables (optional)" },
                            implementation = new { type = "string", description = "Method implementation code (optional)" }
                        },
                        required = new[] { "parent", "name" }
                    }
                },
                new
                {
                    name = "create_property",
                    description = "Create a Property on a POU or Interface in CODESYS.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            parent = new { type = "string", description = "Parent POU or Interface name" },
                            name = new { type = "string", description = "Property name" },
                            return_type = new { type = "string", description = "Property return type (e.g. 'STRING(80)')" }
                        },
                        required = new[] { "parent", "name" }
                    }
                },
                new
                {
                    name = "delete_pou",
                    description = "Delete a POU or object from the project.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            name = new { type = "string", description = "Name of the POU to delete" }
                        },
                        required = new[] { "name" }
                    }
                },
                new
                {
                    name = "compile_project",
                    description = "Compile the active CODESYS application and retrieve compilation errors/warnings.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            clean = new { type = "boolean", description = "Clean before build" },
                            rebuild = new { type = "boolean", description = "Rebuild all components" }
                        }
                    }
                },
                new
                {
                    name = "get_compiler_messages",
                    description = "Get compiler errors, warnings and messages from CODESYS IDE (defaults to 'Build' category).",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            category = new
                            {
                                type = "string",
                                description = "Message category to query: 'Build' (default, compiler/code generator), 'Precompile', 'Script Messages', or 'all'",
                                @default = "Build"
                            },
                            min_severity = new
                            {
                                type = "string",
                                description = "Minimum severity level: 'Error', 'Warning' (default), 'Information', 'Text'",
                                @default = "Warning"
                            }
                        }
                    }
                },
                new
                {
                    name = "get_message_categories",
                    description = "Lists all message categories in CODESYS IDE (Build, Precompile, Script Messages, etc.) with error and warning counts.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new { }
                    }
                },
                new
                {
                    name = "save_project",
                    description = "Save the currently active CODESYS project.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new { }
                    }
                },
                new
                {
                    name = "sync_sources_to_disk",
                    description = "Incrementally mirror all project POUs, DUTs, GVLs, and methods to readable .st files (one-way CODESYS -> .st, default <project_dir>/.cds_mcp/src with auto-git commit on save).",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            mirror_dir = new { type = "string", description = "Target directory for .st mirror files. Optional if CODESYS_MCP_MIRROR_DIR is set or already bound in this session." },
                            persist_for_session = new { type = "boolean", description = "Bind mirror_dir as the active session mirror for write-through auto-refresh (default: true)." },
                            disable = new { type = "boolean", description = "Clear the active session mirror binding and stop watching without deleting existing files (default: false)." },
                            root_node = new { type = "string", description = "Optional tree node name (e.g. 'Application') to mirror relative to that subtree instead of project root." },
                            watch = new { type = "boolean", description = "Watch mirror_dir for external .st file saves and auto-sync changes back into CODESYS (default: true)." }
                        }
                    }
                },
                new
                {
                    name = "search_code",
                    description = "Search for text or regular expressions across all POUs, GVLs, and DUTs in the active CODESYS project.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            query = new { type = "string", description = "Text or regular expression pattern to search for" },
                            is_regex = new { type = "boolean", description = "Whether query is a regex pattern (default: false)" },
                            case_sensitive = new { type = "boolean", description = "Whether search is case-sensitive (default: false)" },
                            scope = new { type = "string", description = "Search scope: all, pou, gvl, or dut (default: all)", @enum = new[] { "all", "pou", "gvl", "dut" } },
                            max_results = new { type = "integer", description = "Maximum number of matched lines to return (default: 100)" }
                        },
                        required = new[] { "query" }
                    }
                },
                new
                {
                    name = "get_diff",
                    description = "Get unified diff (git-like diff) showing modifications made to POUs during the current session.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            name = new { type = "string", description = "Optional POU name to get diff for. If omitted, returns diffs for all modified POUs." },
                            section = new { type = "string", description = "Section to diff: all, declaration, or implementation (default: all)", @enum = new[] { "all", "declaration", "implementation" } }
                        }
                    }
                },
                new
                {
                    name = "rollback_pou",
                    description = "Roll back a POU to its baseline snapshot before session modifications, or delete it if it was newly created.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            name = new { type = "string", description = "Name of the POU to roll back" }
                        },
                        required = new[] { "name" }
                    }
                },
                new
                {
                    name = "get_ide_messages",
                    description = "Get messages from the CODESYS IDE Messages window (e.g. 'script message' category).",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            category = new { type = "string", description = "Optional message category GUID or name (defaults to 'script message' / '{194B48A9-AB51-43ae-B9A9-51D3EDAADDF3}')" }
                        }
                    }
                },
                new
                {
                    name = "preview_diff",
                    description = "Export modified POUs to .diff_preview/ and launch a visual diff viewer (e.g. VS Code 'code --diff' or standalone HTML report).",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            name = new { type = "string", description = "Optional POU name to preview. If omitted, exports all modified POUs in the current session." },
                            viewer = new { type = "string", description = "Diff viewer to launch: 'vscode' (default), 'browser', 'auto', or 'none'", @enum = new[] { "vscode", "browser", "auto", "none" } },
                            output_dir = new { type = "string", description = "Optional custom output directory to export before/after files (defaults to <project>/.diff_preview)" }
                        }
                    }
                },
                new
                {
                    name = "create_boot_application",
                    description = "Create a boot application so the PLC/SoftPLC persists and starts the application automatically on boot/restart. Defaults to mode='online' (writes boot project directly to the currently logged-in PLC via IScriptOnlineApplication.create_boot_application / IOnlineApplication3.CreateBootProject); pass mode='offline' (with optional output_path) to export offline boot project files to disk.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            app_name = new { type = "string", description = "Optional application name. If omitted, uses the active application." },
                            mode = new { type = "string", description = "'online' (default) writes the boot application to the currently logged-in PLC; 'offline' exports boot project files to disk. Inferred as 'offline' if omitted while output_path is set.", @enum = new[] { "online", "offline" } },
                            output_path = new { type = "string", description = "Optional target file path (e.g. 'C:\\temp\\Application.app') for mode='offline'. Not allowed when mode='online'." }
                        }
                    }
                },
                new
                {
                    name = "get_online_status",
                    description = "Get current online connection status to PLC/SoftPLC, including application state (RUN, STOP, HALTED) and forced expressions.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new { }
                    }
                },
                new
                {
                    name = "inspect_online",
                    description = "Inspect live online methods and device communication settings for diagnosis.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            target = new { type = "string", description = "Target name to inspect (default 'Device')" }
                        }
                    }
                },
                new
                {
                    name = "plc_login",
                    description = "Log in to PLC or SoftPLC instance with seamless headless parameter support. Defaults to 'try_online_change' and delete_foreign_apps=true to eliminate modal dialogs.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            mode = new { type = "string", description = "Login mode: 'try_online_change' (default, safe hot-update), 'download' / 'never' (full download/stop), 'force_online_change', or 'login_only' / 'keep' (monitor only)", @enum = new[] { "try_online_change", "download", "force_online_change", "login_only" } },
                            delete_foreign_apps = new { type = "boolean", description = "If true (default), automatically replaces conflicting applications on the PLC without modal confirmation dialogs." },
                            app_name = new { type = "string", description = "Optional target application name." },
                            username = new { type = "string", description = "Optional PLC Device User Logon username (calls online.set_default_credentials to avoid Device User Logon modal popup). Falls back to CODESYS_DEVICE_USER from CLI client or IDE environment when omitted; explicit arguments always override." },
                            password = new { type = "string", description = "Optional PLC Device User Logon password. Falls back to CODESYS_DEVICE_PASSWORD from CLI client or IDE environment when omitted; explicit arguments (including empty string) always override." },
                            ensure_running = new { type = "boolean", description = "If true, automatically starts the PLC application (RUN) if it is stopped after login." },
                            auto_recover_exception = new { type = "boolean", description = "If true, automatically performs a full download recovery if the PLC is in an IEC Exception state." }
                        }
                    }
                },
                new
                {
                    name = "plc_logout",
                    description = "Safely disconnect and log out from the PLC or SoftPLC instance.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new { }
                    }
                },
                new
                {
                    name = "plc_control",
                    description = "Control PLC state: 'start' (RUN), 'stop' (STOP), or 'reset'.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            action = new { type = "string", description = "Control action to execute", @enum = new[] { "start", "stop", "reset" } }
                        },
                        required = new[] { "action" }
                    }
                },
                new
                {
                    name = "read_variables",
                    description = "Batch read real-time variable values from the running PLC/SoftPLC (e.g. 'GVL_Data.rCurrentPressure', 'MOTION_PRG.eDispState').",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            expressions = new
                            {
                                type = "array",
                                items = new { type = "string" },
                                description = "List of variable expressions to read"
                            }
                        },
                        required = new[] { "expressions" }
                    }
                },
                new
                {
                    name = "write_variable",
                    description = "Write a value or force a variable in the running PLC/SoftPLC (supports automatic IEC enum symbol resolution, e.g. 'E_PressProfileId.PROFILE_STEEL_HEAVY').",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            name = new { type = "string", description = "Variable expression/name (e.g. 'GVL_Data.bStartCycle')" },
                            value = new { type = "string", description = "Value to write (e.g. 'TRUE', '12.5', 'E_PressState.STATE_IDLE')" },
                            force = new { type = "boolean", description = "If true, permanently forces the variable; if false, performs a single standard write." }
                        },
                        required = new[] { "name", "value" }
                    }
                },
                new
                {
                    name = "pulse_variable",
                    description = "Send a momentary pulse to a PLC variable (writes active_value, sleeps pulse_ms, then resets to inactive_value and verifies readback).",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            name = new { type = "string", description = "Variable expression/name (e.g. 'MOTION_PRG.bHmiStart')" },
                            pulse_ms = new { type = "integer", description = "Pulse hold duration in milliseconds (default: 100, range: 10..10000)" },
                            active_value = new { type = "string", description = "Active pulse value (default: 'TRUE')" },
                            inactive_value = new { type = "string", description = "Inactive reset value (default: 'FALSE')" },
                            pre_clear = new { type = "boolean", description = "If true, writes inactive_value first to guarantee a rising edge (default: false)" },
                            force = new { type = "boolean", description = "Whether to force instead of normal write (default: false)" }
                        },
                        required = new[] { "name" }
                    }
                },
                new
                {
                    name = "wait_for_variable",
                    description = "Poll a PLC variable inside the CODESYS process until it satisfies a condition or times out, avoiding repeated MCP round-trips.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            name = new { type = "string", description = "Variable expression/name (e.g. 'MOTION_PRG.eDispState')" },
                            target_value = new { type = "string", description = "Target value or enum symbol to wait for (e.g. 'STATE_IDLE', '5000.0', 'TRUE')" },
                            @operator = new { type = "string", description = "Comparison operator: '==', '!=', '>', '>=', '<', '<=', 'contains' (default: '==')", @enum = new[] { "==", "!=", ">", ">=", "<", "<=", "contains" } },
                            timeout_ms = new { type = "integer", description = "Maximum wait time in milliseconds (default: 5000, max: 120000)" },
                            poll_ms = new { type = "integer", description = "Polling interval in milliseconds (default: 50, range: 5..2000)" }
                        },
                        required = new[] { "name", "target_value" }
                    }
                },
                new
                {
                    name = "unforce_variables",
                    description = "Unforce (release) forced variables on the running PLC/SoftPLC.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            expressions = new
                            {
                                type = "array",
                                items = new { type = "string" },
                                description = "Optional list of expressions to unforce. If omitted, unforces all currently forced expressions."
                            }
                        }
                    }
                },
                new
                {
                    name = "add_trace_variable",
                    description = "Add a variable expression to a CODESYS Trace object and diagram (e.g. 'MOTION_PRG.PressRecipe.rTargetForce').",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            variable_name = new { type = "string", description = "IEC variable expression to trace (e.g. 'MOTION_PRG.PressRecipe.rTargetForce', 'MOTION_PRG.rDispPos')" },
                            trace_name = new { type = "string", description = "Name of the Trace object in the project (defaults to 'Trace')" }
                        },
                        required = new[] { "variable_name" }
                    }
                },
                new
                {
                    name = "get_trace_info",
                    description = "Get variable list, trigger settings, and recording configuration from a CODESYS Trace object.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            trace_name = new { type = "string", description = "Name of the Trace object in the project (defaults to 'Trace')" }
                        }
                    }
                },
                new
                {
                    name = "batch_write_variables",
                    description = "Write multiple PLC variables in a single scan cycle atomically, with optional readback verification.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            variables = new { type = "object", description = "Key-value map of variable expressions to target values (e.g. {'PLC_PRG.PressRecipe.rTargetForce': '5500.0', 'PLC_PRG.PressRecipe.rFastSpeed': '45.0'})" },
                            verify = new { type = "boolean", description = "Whether to read back and verify each variable (defaults to true)" },
                            force = new { type = "boolean", description = "Whether to force instead of write (defaults to false)" }
                        },
                        required = new[] { "variables" }
                    }
                },
                new
                {
                    name = "write_struct",
                    description = "Write a complete JSON struct or recipe object into a PLC STRUCT instance atomically in a single cycle.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            struct_name = new { type = "string", description = "Base variable path of the struct instance (e.g. 'PLC_PRG.PressRecipe')" },
                            values = new { type = "object", description = "Object containing struct members and sub-members to write" },
                            verify = new { type = "boolean", description = "Whether to read back and verify written members (defaults to true)" },
                            force = new { type = "boolean", description = "Whether to force instead of write (defaults to false)" }
                        },
                        required = new[] { "struct_name", "values" }
                    }
                },
                new
                {
                    name = "read_struct",
                    description = "Recursively read a PLC STRUCT, nested DUT, or ARRAY snapshot into structured nested JSON in batched round-trips, with configurable depth/element/array caps and truncation metadata.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            struct_name = new { type = "string", description = "Base variable path of the struct or array instance (e.g. 'PRG_UnitTestRunner.stSummary' or 'PLC_PRG.PressRecipe')" },
                            members = new { type = "array", items = new { type = "string" }, description = "Optional explicit list of top-level member names to include. If omitted, members are automatically discovered from the compiler LanguageModel or project DUT definitions." },
                            recursive = new { type = "boolean", description = "When true (default), recursively expand nested STRUCT and ARRAY members into nested JSON. When false, read only top-level members." },
                            max_depth = new { type = "integer", description = "Maximum recursion depth for nested structs/arrays (default 6, clamped to 1..16)." },
                            max_elements = new { type = "integer", description = "Maximum total leaf scalar variables read across the snapshot (default 500, clamped to 1..2000)." },
                            max_array_length = new { type = "integer", description = "Maximum elements expanded per array dimension (default 64, clamped to 1..1000)." }
                        },
                        required = new[] { "struct_name" }
                    }
                },
                new
                {
                    name = "read_array",
                    description = "Batch read a slice of elements from a PLC array variable efficiently.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            variable_name = new { type = "string", description = "Name of the array variable (e.g. 'PLC_PRG.aPositionBuffer')" },
                            start_index = new { type = "integer", description = "Starting 0-based index (defaults to 0)" },
                            count = new { type = "integer", description = "Number of elements to read (defaults to 50, max 1000)" }
                        },
                        required = new[] { "variable_name" }
                    }
                },
                new
                {
                    name = "get_ui_indicator_status",
                    description = "Query the current visual status, color, host CODESYS IDE version/profile, and diagnostic details of the CODESYS IDE status bar indicator.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new { }
                    }
                },
                new
                {
                    name = "capture_ide_screenshot",
                    description = "Capture a PNG screenshot of the running CODESYS IDE main window itself (via Win32 PrintWindow on the UI thread, never capturing external desktop windows) for Before/After visual verification.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            output_path = new { type = "string", description = "Optional destination .png file path (defaults to %TEMP%\\codesys_ide_YYYYMMDD_HHmmss.png)" },
                            max_width = new { type = "integer", description = "Optional maximum output width in pixels for proportional downscaling (0 keeps native resolution)" }
                        }
                    }
                },
                new
                {
                    name = "control_trace",
                    description = "Control and configure a CODESYS Trace object: query state ('status'), update trigger/recording configuration ('configure'), download config to PLC ('download', optionally updating trigger settings first), start recording ('start'), stop recording ('stop'), or re-arm trigger ('reset_trigger').",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            trace_name = new { type = "string", description = "Trace object name in the project (defaults to 'Trace')" },
                            action = new { type = "string", description = "Trace action: 'status', 'configure', 'download', 'start', 'stop', or 'reset_trigger'" },
                            trigger_enabled = new { type = "boolean", description = "Optional: enable or disable hardware/runtime trigger (auto-enabled when trigger_variable is set unless explicitly false)" },
                            trigger_variable = new { type = "string", description = "Optional: IEC variable expression for trigger (e.g. 'MOTION_PRG.bDispDone' or 'MOTION_PRG.rDispForce'); pass empty string to clear" },
                            trigger_edge = new { type = "string", description = "Optional: trigger edge ('positive', 'negative', 'both', or 'undefined')" },
                            trigger_level = new { type = "string", description = "Optional: trigger threshold/level (e.g. '4500' for analog variables; omit for boolean edge triggers)" },
                            post_trigger_samples = new { type = "integer", description = "Optional: number of samples to record after the trigger fires before stopping (e.g. 50)" },
                            record_condition = new { type = "string", description = "Optional: IEC boolean recording condition expression (e.g. 'MOTION_PRG.bDispBusy'); pass empty string to clear" },
                            every_n_cycles = new { type = "integer", description = "Optional: record one sample every N task cycles (must be >= 1)" },
                            task_name = new { type = "string", description = "Optional: IEC task name to bind Trace sampling to (e.g. 'Task')" },
                            auto_start = new { type = "boolean", description = "Optional: enable or disable automatic Trace restart" }
                        },
                        required = new[] { "action" }
                    }
                },
                new
                {
                    name = "analyze_trace",
                    description = "Analyze exported CODESYS Trace file (.trace XML or .csv) or export an active project Trace to extract channel statistics, signal transitions, condition matches, and optional downsampled JSON waveform series.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            file_path = new { type = "string", description = "Path to exported .trace (XML) or .csv file on disk (optional if trace_name is provided for live export)" },
                            trace_name = new { type = "string", description = "Optional CODESYS Trace object name (e.g. 'Trace') to export from the open editor when file_path is omitted or not yet on disk" },
                            filter_condition = new { type = "string", description = "Optional condition expression to search in trace (e.g. 'rDispForce >= 5000' or 'bHmiStop == 1')" },
                            deadband = new { type = "number", description = "Deadband threshold for continuous analog value change detection (defaults to 0.01)" },
                            include_series = new { type = "boolean", description = "When true, includes JSON timestamps and per-channel waveform value arrays in the response (default: false)" },
                            start_ms = new { type = "number", description = "Optional inclusive window start timestamp in milliseconds" },
                            end_ms = new { type = "number", description = "Optional inclusive window end timestamp in milliseconds" },
                            max_points = new { type = "integer", description = "Optional maximum number of waveform points to return when include_series is true (0 returns all points; >0 applies peak-preserving downsampling)" }
                        }
                    }
                },
                new
                {
                    name = "setup_plc_logger",
                    description = "Deploy zero-dependency In-PLC Ring-Buffer Logger (ST_McpLogEntry, FB_McpLogger, GVL_McpLogger) into active project for cycle-accurate debugging.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            buffer_size = new { type = "integer", description = "Ring buffer slot capacity (defaults to 64)" },
                            auto_inject_pou = new { type = "string", description = "Optional POU name to inject GVL_McpLogger.McpLogger.TickCycle() call into implementation" }
                        }
                    }
                },
                new
                {
                    name = "read_plc_logs",
                    description = "Read and parse cycle-accurate structured logs recorded by the PLC runtime, with optional tag filtering and buffer clearing.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            tag_filter = new { type = "string", description = "Optional tag filter (e.g. 'STATE', 'ERROR', 'PRESS')" },
                            last_n = new { type = "integer", description = "Maximum number of most recent log entries to return (defaults to 32)" },
                            clear_after_read = new { type = "boolean", description = "Whether to reset the PLC log ring buffer after reading" },
            }
                    }
                },
new
                {
                    name = "setup_device_logger",
                    description = "Ensure CmpLog library is referenced and deploy standard FC_LogMsg function into active project for native CODESYS event logging.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new { }
                    }
                },
                new
                {
                    name = "inject_code_log",
                    description = "Inject an FC_LogMsg code logging call before or after a target pattern line in a POU implementation.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            pou_name = new { type = "string", description = "Target POU name (e.g. 'MOTION_PRG')" },
                            target_pattern = new { type = "string", description = "Target code snippet or comment to locate line" },
                            log_message = new { type = "string", description = "Log message string to record" },
                            level = new { type = "integer", description = "Severity level: 1=Info, 2=Warning, 3=Error (defaults to 1)" },
                            insert_after = new { type = "boolean", description = "Whether to insert after the line (true, default) or before (false)" }
                        },
                        required = new[] { "pou_name", "target_pattern", "log_message" }
                    }
                },
                new
                {
                    name = "read_device_log",
                    description = "Read real-time PLC Device / System Event logs from CODESYS runtime (CmpLog/Logger) or parse an exported log XML file with optional severity, component, and keyword filtering.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            file_path = new { type = "string", description = "Optional path to an exported log XML file (e.g. 'C:\\path\\to\\log.xml'). If omitted, attempts to read online logs directly from active PLC." },
                            severity = new { type = "string", description = "Optional severity filter (e.g. 'information', 'warning', 'error', 'exception')" },
                            keyword = new { type = "string", description = "Optional keyword to match in message text or component" },
                            component = new { type = "string", description = "Optional component filter (e.g. 'CM', 'CmpSupervisor', 'CmpApp')" },
                            max_entries = new { type = "integer", description = "Maximum number of recent entries to return (defaults to 50, 0 for all)" },
                            save_to_path = new { type = "string", description = "Optional output file path to save/export log entries as XML" }
                        }
                    }
                },
                new
                {
                    name = "list_codesys_instances",
                    description = "List all live CODESYS IDE instances and discover active codesys_mcp_pipe* named pipes on this machine (pid, pipeName, ideVersion, projectName, projectPath, uiMode, isLoggedIn, plcApplicationState, pipeReachable).",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new { }
                    }
                },
                new
                {
                    name = "switch_codesys_instance",
                    description = "Hot-switch the active CodesysMcpCli Stdio bridge connection to another running CODESYS IDE instance by pipe_name, pid, or project_contains.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            pipe_name = new { type = "string", description = "Target Named Pipe name (e.g. 'codesys_mcp_pipe_12345')." },
                            pid = new { type = "integer", description = "Target CODESYS process ID (resolved via instances.json)." },
                            project_contains = new { type = "string", description = "Case-insensitive substring matching projectName or projectPath in instances.json." }
                        }
                    }
                },
                new
                {
                    name = "list_visualizations",
                    description = "List all Visualization, VisualizationManager, WebVisu, TargetVisu, GlobalTextList, and GlobalImagePool objects in the active CODESYS project.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new { }
                    }
                },
                new
                {
                    name = "export_visu_xml",
                    description = "Export a CODESYS Visualization (or related Visu object) to native XML (.export) using IScriptObject2.export_native.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            visu_name = new { type = "string", description = "Visualization object name (e.g. 'Visualization')" },
                            output_path = new { type = "string", description = "Optional destination .export XML path (defaults to temp file)" },
                            recursive = new { type = "boolean", description = "Export child objects recursively (default: auto — true for VisualizationManager or objects with children, false for leaf objects)" }
                        },
                        required = new[] { "visu_name" }
                    }
                },
                new
                {
                    name = "inspect_visu_bindings",
                    description = "Inspect PLC variable bindings, static text labels, and Frame interfaceDeclaration inside a Visualization by exporting it via native XML or reading an existing exported XML file.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            visu_name = new { type = "string", description = "Visualization object name to export and inspect (optional if xml_path is provided)" },
                            xml_path = new { type = "string", description = "Path to an already exported native Visu XML file (works offline)" },
                            lint = new { type = "boolean", description = "When true, run static layout lint (out-of-bounds, overlaps, reserved zones) and return structured layoutLint report" },
                            canvas_width = new { type = "integer", description = "Optional lint canvas width override (defaults to XML SizeX or 1024)" },
                            canvas_height = new { type = "integer", description = "Optional lint canvas height override (defaults to XML SizeY or 680)" },
                            include_demo_watermark_zone = new { type = "boolean", description = "When true, include the top-right SoftPLC Demo mode watermark reserved zone (220x48)" },
                            reserved_zones = new { type = "array", description = "Optional list of reserved zone rectangles ({ name, x, y, width, height }) or 'softplc_demo_watermark'", items = new { type = "object" } }
                        }
                    }
                },
                new
                {
                    name = "import_visu_xml",
                    description = "Safely import a native CODESYS Visualization XML (.export) file back into the project using IScriptObject2.import_native (validates XML and resolves conflicts automatically without modal popups).",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            xml_path = new { type = "string", description = "Path to the native .export XML file to import" },
                            parent = new { type = "string", description = "Optional target container path/name (defaults to active Application)" },
                            overwrite = new { type = "boolean", description = "Automatically replace existing conflicting objects without popup (default: true)" }
                        },
                        required = new[] { "xml_path" }
                    }
                },
                new
                {
                    name = "create_visualization",
                    description = "Create a new native CODESYS Visualization screen declaratively using real native HMI controls (Button, Label, TextField, Lamp, Switches, BarDisplay, ProgressBar, Checkbox, Slider, Frame, shapes) via ScriptDriverVisualization & VisualElem APIs on CODESYS 3.5.20 and 3.5.22 (with automatic XML fallback). Supports parameterized Frames via interface_declaration and frame_reference_parameters, and .library POUs pool containers (e.g. parent='POUs/04_Visu').",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            visu_name = new { type = "string", description = "Name of the new Visualization object (e.g. 'VisuCounter')" },
                            width = new { type = "integer", description = "Canvas width in pixels (default: 800)" },
                            height = new { type = "integer", description = "Canvas height in pixels (default: 600)" },
                            parent = new { type = "string", description = "Optional target container name/path (defaults to active Application, or POUs root in a .library project; e.g. 'POUs/04_Visu')" },
                            overwrite = new { type = "boolean", description = "Overwrite existing Visualization with same name (default: true)" },
                            interface_declaration = new { type = "string", description = "Optional IEC Visualization Interface declaration (VAR_IN_OUT / VAR_INPUT ... END_VAR) for reusable parameterized Frames" },
                            lint = new { type = "boolean", description = "When true, run static layout lint (out-of-bounds, overlaps, reserved zones) and return structured layoutLint report" },
                            canvas_width = new { type = "integer", description = "Optional lint canvas width override (defaults to width parameter)" },
                            canvas_height = new { type = "integer", description = "Optional lint canvas height override (defaults to height parameter)" },
                            include_demo_watermark_zone = new { type = "boolean", description = "When true, include the top-right SoftPLC Demo mode watermark reserved zone (220x48)" },
                            reserved_zones = new { type = "array", description = "Optional list of reserved zone rectangles ({ name, x, y, width, height }) or 'softplc_demo_watermark'", items = new { type = "object" } },
                            controls = new
                            {
                                type = "array",
                                description = "List of native controls to place on the canvas",
                                items = new
                                {
                                    type = "object",
                                    properties = new
                                    {
                                        type = new { type = "string", description = "Native control type: 'button', 'toggle_button', 'label', 'textfield', 'display', 'lamp', 'push_switch', 'push_switch_led', 'rocker_switch', 'power_switch', 'rotary_switch', 'dip_switch', 'rectangle', 'rounded_rectangle', 'ellipse', 'line', 'polygon', 'polyline', 'bezier_curve', 'bar_display', 'progress_bar', 'checkbox', 'slider', 'meter', 'meter_90', 'meter_180', 'meter_360', 'potentiometer', 'potentiometer_360', 'spin_control', 'combo_box', 'combo_box_array', 'radio_button', 'frame', 'table', 'xy_chart', 'histogram', 'trend', 'runtime_trace', 'alarm_banner', 'alarm_table', or any raw 'VisuFb*' repository type name" },
                                        text = new { type = "string", description = "Display text or format string (e.g. 'Counter: %d', 'Start / Stop')" },
                                        variable = new { type = "string", description = "Bound IEC variable expression (e.g. 'PLC_PRG.diCounter', 'PLC_PRG.xStart')" },
                                        data_array = new { type = "string", description = "Bound IEC array variable for 'table', 'combo_box_array', or 'histogram' (e.g. 'PLC_PRG.aTableData')" },
                                        x_variable = new { type = "string", description = "Single-curve X data array variable for 'xy_chart' (e.g. 'PLC_PRG.aChartX')" },
                                        y_variable = new { type = "string", description = "Single-curve Y data array variable for 'xy_chart' (e.g. 'PLC_PRG.aChartY')" },
                                        curves = new { type = "array", description = "Optional multi-curve specs for 'xy_chart' ({name, x_variable, y_variable, axis, base_type, lower_bound, upper_bound})", items = new { type = "object" } },
                                        task_name = new { type = "string", description = "Optional IEC task name for 'runtime_trace' or 'trend' (auto-selects MainTask or first non-VISU_TASK if omitted)" },
                                        trace_variables = new { type = "array", items = new { type = "string" }, description = "Optional IEC variables to record in 'runtime_trace' or 'trend' (also accepts 'variable' shorthand)" },
                                        alarm_expression = new { type = "string", description = "Optional IEC boolean expression for a digital alarm in AlarmConfiguration when placing 'alarm_banner'/'alarm_table' (also accepts 'variable' shorthand)" },
                                        alarm_message = new { type = "string", description = "Optional alarm message text for the auto-created digital alarm entry" },
                                        action = new { type = "string", description = "Input action: 'toggle', 'tap', 'st_code', 'write_variable', 'change_visu', 'open_dialog', 'close_dialog', or 'none'" },
                                        st_code = new { type = "string", description = "ST code snippet executed on click when action='st_code' (e.g. 'PLC_PRG.diCounter := 0;')" },
                                        target_visu = new { type = "string", description = "Target Visualization/Dialog name for 'change_visu' (or 'previous'/'next'), 'open_dialog', and 'close_dialog'" },
                                        dialog_result = new { type = "string", description = "Optional dialog close result for 'close_dialog' (default: 'OK')" },
                                        dialog_modal = new { type = "boolean", description = "Open dialog modally for 'open_dialog' (default: true)" },
                                        dialog_centered = new { type = "boolean", description = "Center dialog for 'open_dialog' (default: true)" },
                                        frame_references = new { type = "array", items = new { type = "string" }, description = "Referenced Visualization names for 'frame' controls" },
                                        frame_reference_parameters = new { type = "object", description = "Optional map of referenced Frame name -> { paramName: iecExpression } bound via IScriptVisualFrameReference.set_parameter (e.g. {\"PlcUnit.Visu_PlcUnitPanel\": {\"stSummary\": \"PRG.stSummary\"}})" },
                                        toggle_color_variable = new { type = "string", description = "IEC BOOL expression bound to 'Color variables.Toggle color' (switches between Normal state and Alarm state colors)" },
                                        fill_color = new { type = "string", description = "Normal fill color ('rgb(r,g,b)', '#RRGGBB', '#AARRGGBB', '16#AARRGGBB', or PLC DWORD variable)" },
                                        frame_color = new { type = "string", description = "Normal frame color ('rgb(r,g,b)', '#RRGGBB', '16#AARRGGBB', or PLC DWORD variable)" },
                                        alarm_fill_color = new { type = "string", description = "Alarm/active fill color ('rgb(r,g,b)', '#RRGGBB', '16#AARRGGBB', or PLC DWORD variable)" },
                                        alarm_frame_color = new { type = "string", description = "Alarm/active frame color ('rgb(r,g,b)', '#RRGGBB', '16#AARRGGBB', or PLC DWORD variable)" },
                                        properties = new { type = "object", description = "Optional dictionary of native CODESYS set_property(path, value) overrides" },
                                        x = new { type = "integer", description = "Left position in px" },
                                        y = new { type = "integer", description = "Top position in px" },
                                        width = new { type = "integer", description = "Control width in px" },
                                        height = new { type = "integer", description = "Control height in px" },
                                        points = new { type = "array", description = "Optional vertex list [[x0,y0],[x1,y1],...] for line/polygon/polyline/bezier_curve", items = new { type = "array", items = new { type = "integer" } } },
                                        font_size = new { type = "integer", description = "Font size (default: 12)" }
                                    }
                                }
                            }
                        },
                        required = new[] { "visu_name" }
                    }
                },
                new
                {
                    name = "edit_visualization",
                    description = "Incrementally inspect or edit an existing native CODESYS Visualization without rebuilding the page. Omit 'operations' for a read-only element inventory (id, name, type, position, text). Pass 'operations' to add, update, or delete individual controls while preserving all untouched elements and manual layout. Supports replacing input actions cleanly via InputConfigurationImpl.SetInputActions.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            visu_name = new { type = "string", description = "Name of the existing Visualization object to inspect or edit" },
                            interface_declaration = new { type = "string", description = "Optional IEC Visualization Interface declaration (VAR_IN_OUT / VAR_INPUT ... END_VAR) to update on this Visualization" },
                            lint = new { type = "boolean", description = "When true, run static layout lint (out-of-bounds, overlaps, reserved zones) and return structured layoutLint report" },
                            canvas_width = new { type = "integer", description = "Optional lint canvas width override (defaults to 1024)" },
                            canvas_height = new { type = "integer", description = "Optional lint canvas height override (defaults to 680)" },
                            include_demo_watermark_zone = new { type = "boolean", description = "When true, include the top-right SoftPLC Demo mode watermark reserved zone (220x48)" },
                            reserved_zones = new { type = "array", description = "Optional list of reserved zone rectangles ({ name, x, y, width, height }) or 'softplc_demo_watermark'", items = new { type = "object" } },
                            operations = new
                            {
                                type = "array",
                                description = "Ordered list of incremental element operations (omit or pass [] for read-only inventory)",
                                items = new
                                {
                                    type = "object",
                                    properties = new
                                    {
                                        op = new { type = "string", description = "Operation: 'add', 'update', or 'delete'" },
                                        id = new { type = "integer", description = "Target element id (for update/delete; most reliable selector)" },
                                        name = new { type = "string", description = "Target element instance name (e.g. 'McpElem_3' or 'GenElemInst_1')" },
                                        index = new { type = "integer", description = "Target 0-based element index (fallback selector)" },
                                        type = new { type = "string", description = "Control type (for 'add'; friendly alias or raw 'VisuFb*' repository type name)" },
                                        text = new { type = "string", description = "Text or format string" },
                                        variable = new { type = "string", description = "Bound IEC variable expression" },
                                        data_array = new { type = "string", description = "Bound IEC array variable for 'table', 'combo_box_array', or 'histogram'" },
                                        x_variable = new { type = "string", description = "Single-curve X data array variable for 'xy_chart'" },
                                        y_variable = new { type = "string", description = "Single-curve Y data array variable for 'xy_chart'" },
                                        curves = new { type = "array", description = "Optional multi-curve specs for 'xy_chart' ({name, x_variable, y_variable, axis, base_type, lower_bound, upper_bound})", items = new { type = "object" } },
                                        task_name = new { type = "string", description = "Optional IEC task name for 'runtime_trace' or 'trend'" },
                                        trace_variables = new { type = "array", items = new { type = "string" }, description = "Optional IEC variables to record in 'runtime_trace' or 'trend'" },
                                        alarm_expression = new { type = "string", description = "Optional IEC boolean expression for a digital alarm in AlarmConfiguration" },
                                        alarm_message = new { type = "string", description = "Optional alarm message text" },
                                        action = new { type = "string", description = "Input action: 'toggle', 'tap', 'st_code', 'write_variable', 'change_visu', 'open_dialog', 'close_dialog', or 'none' (clears existing actions on update)" },
                                        st_code = new { type = "string", description = "ST code snippet for action='st_code' (replaces existing actions on update)" },
                                        target_visu = new { type = "string", description = "Target Visualization/Dialog name for 'change_visu' (or 'previous'/'next'), 'open_dialog', and 'close_dialog'" },
                                        dialog_result = new { type = "string", description = "Optional dialog close result for 'close_dialog' (default: 'OK')" },
                                        dialog_modal = new { type = "boolean", description = "Open dialog modally for 'open_dialog' (default: true)" },
                                        dialog_centered = new { type = "boolean", description = "Center dialog for 'open_dialog' (default: true)" },
                                        frame_references = new { type = "array", items = new { type = "string" }, description = "Referenced Visualization names for 'frame' controls" },
                                        frame_reference_parameters = new { type = "object", description = "Optional map of referenced Frame name -> { paramName: iecExpression } bound via IScriptVisualFrameReference.set_parameter" },
                                        toggle_color_variable = new { type = "string", description = "IEC BOOL expression bound to 'Color variables.Toggle color'" },
                                        fill_color = new { type = "string", description = "Normal fill color ('rgb(r,g,b)', '#RRGGBB', '16#AARRGGBB', or PLC DWORD)" },
                                        frame_color = new { type = "string", description = "Normal frame color" },
                                        alarm_fill_color = new { type = "string", description = "Alarm/active fill color" },
                                        alarm_frame_color = new { type = "string", description = "Alarm/active frame color" },
                                        properties = new { type = "object", description = "Optional native set_property(path, value) overrides" },
                                        x = new { type = "integer", description = "Left position in px" },
                                        y = new { type = "integer", description = "Top position in px" },
                                        width = new { type = "integer", description = "Control width in px" },
                                        height = new { type = "integer", description = "Control height in px" },
                                        points = new { type = "array", description = "Optional vertex list [[x0,y0],[x1,y1],...] for line/polygon/polyline/bezier_curve", items = new { type = "array", items = new { type = "integer" } } },
                                        font_size = new { type = "integer", description = "Font size" }
                                    },
                                    required = new[] { "op" }
                                }
                            }
                        },
                        required = new[] { "visu_name" }
                    }
                },
                new
                {
                    name = "configure_webvisu",
                    description = "Read or update WebVisu (or TargetVisu) client settings such as StartVisualization, HtmFileName, and LoginVisualization via IObjectManager without manual IDE edits. Omit all setter arguments for a read-only inspection (also exposed read-only via list_visualizations).",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            webvisu_name = new { type = "string", description = "Optional WebVisu or TargetVisu object name (defaults to the project's first WebVisu object)." },
                            start_visualization = new { type = "string", description = "Optional target Visualization name to set as StartVisu (start page)." },
                            htm_file_name = new { type = "string", description = "Optional HTM start file base name without extension (e.g. 'webvisu')." },
                            login_visualization = new { type = "string", description = "Optional LoginVisu visualization name (pass empty string '' to clear)." },
                            validate_target = new { type = "boolean", description = "Validate that start_visualization exists in the active project before committing (default: true)." }
                        }
                    }
                },
                new
                {
                    name = "capture_webvisu_screenshot",
                    description = "Optional read-only helper that captures a PNG screenshot of a live CODESYS WebVisu page via headless Microsoft Edge or Google Chrome CDP (zero external dependencies). Degrades gracefully with actionable hints when no Chromium browser is installed or the WebVisu endpoint is unreachable.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            url = new { type = "string", description = "Optional WebVisu URL (only http:// or https:// allowed; default: 'http://localhost:8080/webvisu.htm')." },
                            output_path = new { type = "string", description = "Optional destination .png path (defaults to %TEMP%\\codesys_webvisu_YYYYMMDD_HHmmss.png)." },
                            width = new { type = "integer", description = "Optional viewport width in px (320-3840, default: 1024)." },
                            height = new { type = "integer", description = "Optional viewport height in px (240-2160, default: 768)." },
                            timeout_ms = new { type = "integer", description = "Optional max wait time in ms for WebVisu canvas rendering (1000-60000, default: 15000)." },
                            settle_ms = new { type = "integer", description = "Optional extra settle time in ms after canvas becomes ready (0-10000, default: 500)." },
                            clip_root = new { type = "boolean", description = "Optional: clip screenshot to #cdsRoot / primary canvas (default: false)." },
                            browser_path = new { type = "string", description = "Optional explicit path to msedge.exe or chrome.exe (defaults to auto-detection via CODESYS_WEBVISU_BROWSER / CHROME_BIN / EDGE_BIN / standard paths / PATH)." }
                        }
                    }
                },
                new
                {
                    name = "interact_webvisu",
                    description = "Execute a sequence of WebVisu interactions via headless Edge/Chrome CDP with automatic #cdsRoot isotropic scaling: click by logical coordinates (click_logical), click by visualization element id/name/text (click_element), wait_ms, and screenshot.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            url = new { type = "string", description = "Optional WebVisu URL (default: 'http://localhost:8080/webvisu.htm')." },
                            visu_name = new { type = "string", description = "Optional default Visualization name used to resolve click_element selectors." },
                            logical_width = new { type = "integer", description = "Optional logical canvas width override (defaults to Visualization SizeX or 1024)." },
                            logical_height = new { type = "integer", description = "Optional logical canvas height override (defaults to Visualization SizeY or 680)." },
                            width = new { type = "integer", description = "Optional viewport width in px (320-3840, default: 1024)." },
                            height = new { type = "integer", description = "Optional viewport height in px (240-2160, default: 768)." },
                            timeout_ms = new { type = "integer", description = "Optional max wait time in ms for WebVisu canvas rendering (1000-60000, default: 15000)." },
                            settle_ms = new { type = "integer", description = "Optional extra settle time in ms after canvas becomes ready (0-10000, default: 500)." },
                            browser_path = new { type = "string", description = "Optional explicit path to msedge.exe or chrome.exe." },
                            actions = new
                            {
                                type = "array",
                                description = "Ordered pipeline of actions: click_logical ({x, y}), click_element ({element_id|element_name|element_text, visu_name?, xml_path?, offset_x?, offset_y?}), wait_ms ({ms}), screenshot ({output_path?, clip_root?}).",
                                items = new
                                {
                                    type = "object",
                                    properties = new
                                    {
                                        type = new { type = "string", description = "Action type: 'click_logical', 'click_element', 'wait_ms', or 'screenshot'." },
                                        x = new { type = "number", description = "Logical X coordinate for click_logical." },
                                        y = new { type = "number", description = "Logical Y coordinate for click_logical." },
                                        visu_name = new { type = "string", description = "Optional per-step Visualization name for click_element." },
                                        xml_path = new { type = "string", description = "Optional exported Visu XML path for offline element lookup." },
                                        element_id = new { type = "integer", description = "Target element id for click_element." },
                                        element_name = new { type = "string", description = "Target element instance name for click_element." },
                                        element_text = new { type = "string", description = "Target element label/button text for click_element." },
                                        offset_x = new { type = "number", description = "Optional X offset from element center in logical px." },
                                        offset_y = new { type = "number", description = "Optional Y offset from element center in logical px." },
                                        hold_ms = new { type = "integer", description = "Mouse press hold duration in ms (default: 80)." },
                                        button = new { type = "string", description = "Mouse button: 'left' (default), 'right', or 'middle'." },
                                        ms = new { type = "integer", description = "Wait duration in ms for wait_ms (0-30000, default: 300)." },
                                        output_path = new { type = "string", description = "Optional PNG output path for screenshot." },
                                        clip_root = new { type = "boolean", description = "Optional: clip screenshot to #cdsRoot." }
                                    },
                                    required = new[] { "type" }
                                }
                            }
                        },
                        required = new[] { "actions" }
                    }
                },
                new
                {
                    name = "get_task_configuration",
                    description = "Inspect the active application's Task Configuration (read-only), returning each task's kind, priority, cycle interval/unit, watchdog settings, core binding, and ordered POU calls.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            app_name = new { type = "string", description = "Optional application name (defaults to the active application)." },
                            task_name = new { type = "string", description = "Optional task name filter (case-insensitive)." }
                        }
                    }
                },
                new
                {
                    name = "configure_task",
                    description = "Safely update (or create) an IEC task in Task Configuration: update cycle interval/unit, priority (0-31), task kind, or attach/remove POU calls (idempotent add_pou). Refuses modifications while logged into a PLC.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            task_name = new { type = "string", description = "Target task name (e.g. 'MainTask')." },
                            app_name = new { type = "string", description = "Optional application name (defaults to the active application)." },
                            create_if_missing = new { type = "boolean", description = "Create the task if it does not exist (default: false)." },
                            interval = new { type = "string", description = "Optional cycle interval: e.g. '20ms', 't#50ms', '500us', '2s', or positive number paired with interval_unit." },
                            interval_unit = new { type = "string", description = "Optional interval unit: 'us', 'ms', or 's'.", @enum = new[] { "us", "ms", "s" } },
                            priority = new { type = "string", description = "Optional task priority integer string ('0' highest to '31' lowest)." },
                            kind = new { type = "string", description = "Optional task kind.", @enum = new[] { "Cyclic", "Freewheeling", "Event", "ExternalEvent", "Status", "ParentSynchron" } },
                            add_pou = new { type = "string", description = "Optional POU or dotted library call to attach (idempotent, e.g. 'PLC_PRG' or 'VisuElems.Visu_Prg')." },
                            pou_comment = new { type = "string", description = "Optional comment for add_pou." },
                            remove_pou = new { type = "string", description = "Optional attached POU name to remove from this task." },
                            validate_pou = new { type = "boolean", description = "Validate that non-dotted add_pou exists in the active project (default: true)." }
                        },
                        required = new[] { "task_name" }
                    }
                },
                new
                {
                    name = "list_libraries",
                    description = "List referenced libraries in the active application's or project-level (POUs) Library Manager (read-only), including placeholders, default/effective resolutions, namespaces, managed library versions, and system library flags.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            app_name = new { type = "string", description = "Optional application name (defaults to the active application)." },
                            scope = new { type = "string", description = "Optional Library Manager target scope: 'auto' (default; Application first, then project/POUs), 'application', or 'project'.", @enum = new[] { "auto", "application", "project" } },
                            recursive = new { type = "boolean", description = "Include transitive library dependencies (default: false)." },
                            include_system = new { type = "boolean", description = "Include system libraries (default: true)." },
                            filter = new { type = "string", description = "Optional case-insensitive substring filter over library name, namespace, placeholder, resolution, title, or company." }
                        }
                    }
                },
                new
                {
                    name = "create_library_project",
                    description = "Create a new CODESYS .library project (without a Device node) and optionally initialize its Project Information metadata (company, title, version, default_namespace, author, description, released).",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            path = new { type = "string", description = "Destination file path ('.library' extension appended automatically if omitted)." },
                            company = new { type = "string", description = "Optional company name for Project Information." },
                            title = new { type = "string", description = "Optional library title (defaults to filename stem)." },
                            version = new { type = "string", description = "Optional library version (e.g. '1.0.0.0' or '1.2.3')." },
                            default_namespace = new { type = "string", description = "Optional IEC 61131-3 default namespace identifier." },
                            author = new { type = "string", description = "Optional author string." },
                            description = new { type = "string", description = "Optional library description." },
                            released = new { type = "boolean", description = "Optional released flag." },
                            properties = new { type = "object", description = "Optional custom Project Information Properties map (e.g. {\"DocFormat\": \"reStructuredText\", \"Placeholder\": \"MyLib\", \"CompiledLibraryCompatibilityVersion\": \"3.5.20.0\", \"IsEndUserLibrary\": true}). Supports plain string/bool/number values, typed {\"type\": \"string|bool|int|version\", \"value\": ...} descriptors, and null to remove a key." },
                            template = new { type = "string", description = "Library template: 'empty' (default) or 'standard' (CODESYS_Template.library).", @enum = new[] { "empty", "standard" } },
                            close_existing = new { type = "boolean", description = "Close the currently open project/library first (default: true)." }
                        },
                        required = new[] { "path" }
                    }
                },
                new
                {
                    name = "set_project_info",
                    description = "Update Project Information metadata (company, title, version, default_namespace, author, description, released) on the active project or .library file.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            company = new { type = "string", description = "Optional company name." },
                            title = new { type = "string", description = "Optional project/library title." },
                            version = new { type = "string", description = "Optional version string (e.g. '1.0.0.0' or '1.2.3')." },
                            default_namespace = new { type = "string", description = "Optional IEC 61131-3 default namespace identifier." },
                            author = new { type = "string", description = "Optional author string." },
                            description = new { type = "string", description = "Optional description string." },
                            released = new { type = "boolean", description = "Optional released flag." },
                            properties = new { type = "object", description = "Optional custom Project Information Properties map (e.g. {\"DocFormat\": \"reStructuredText\", \"Placeholder\": \"MyLib\", \"CompiledLibraryCompatibilityVersion\": \"3.5.20.0\", \"IsEndUserLibrary\": true}). Supports plain string/bool/number values, typed {\"type\": \"string|bool|int|version\", \"value\": ...} descriptors, and null to remove a key." }
                        }
                    }
                },
                new
                {
                    name = "check_all_pool_objects",
                    description = "Run IScriptProject5.check_all_pool_objects() to compile/validate all POUs, DUTs, GVLs, and interfaces in the POUs pool (especially for .library projects that have no Application) and return compiler message counts and diagnostics.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            min_severity = new { type = "string", description = "Minimum message severity to include: 'Error', 'Warning' (default), or 'Information'.", @enum = new[] { "Error", "Warning", "Information" } }
                        }
                    }
                },
                new
                {
                    name = "save_compiled_library",
                    description = "Optionally run check_all_pool_objects() and save the active .library, then export a .compiled-library via IScriptProject5.save_as_compiled_library(). Requires company, title, and version metadata to be set.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            output_path = new { type = "string", description = "Optional destination .compiled-library path (defaults to the active library's path with .compiled-library extension)." },
                            check_before_export = new { type = "boolean", description = "Run check_all_pool_objects() and abort if errors exist (default: true)." },
                            save_source_library = new { type = "boolean", description = "Save the source .library before exporting (default: true)." }
                        }
                    }
                },
                new
                {
                    name = "install_library",
                    description = "Install a .library or .compiled-library into a local CODESYS Library Repository (priority: editable 'User' -> first editable -> 'System' fallback). Optionally installs prebuilt LibDoc HTML (folder or .lmd archive) via libdoc_path into C:\\ProgramData\\CODESYS\\LibDoc\\<Company>\\<Title>\\<Version>\\Default\\. When file_path is omitted and a .library project is open, automatically checks pool objects, exports .compiled-library (when compiled=true), and installs it in one step.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            file_path = new { type = "string", description = "Optional explicit path to an existing .library or .compiled-library file." },
                            repository = new { type = "string", description = "Optional target repository name or root folder (defaults to editable 'User', then first editable repo, then 'System')." },
                            overwrite = new { type = "boolean", description = "Overwrite an existing library with the same identity/version (default: true)." },
                            compiled = new { type = "boolean", description = "When file_path is omitted, export and install a .compiled-library instead of source .library (default: true)." },
                            check_before_export = new { type = "boolean", description = "When exporting from the open .library, run check_all_pool_objects() first and abort on errors (default: true)." },
                            libdoc_path = new { type = "string", description = "Optional path to a prebuilt LibDoc HTML folder (containing manifest.json / index.html, or culture subfolders such as Default/manifest.json) or a .lmd ZIP archive (e.g. doc.lmd) to install into the CODESYS LibDoc repository alongside the library." }
                        }
                    }
                },
                new
                {
                    name = "uninstall_library",
                    description = "Uninstall a managed library from a local CODESYS Library Repository (searches 'User' -> editable -> 'System' by default). Fails closed if multiple matches exist without disambiguating version/company/repository.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            name = new { type = "string", description = "Library display name, title, or default namespace to uninstall." },
                            version = new { type = "string", description = "Optional exact version filter (e.g. '1.0.0.0' or '*')." },
                            company = new { type = "string", description = "Optional company filter." },
                            repository = new { type = "string", description = "Optional repository name or root folder filter." }
                        },
                        required = new[] { "name" }
                    }
                },
                new
                {
                    name = "add_library",
                    description = "Idempotently add a managed library or placeholder reference to the active Application's or project-level (POUs) Library Manager. Refuses Application-scope edits while logged into a PLC.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            name = new { type = "string", description = "Library title, display name, default namespace, or placeholder name." },
                            version = new { type = "string", description = "Optional version filter (e.g. '1.0.0.0' or '*')." },
                            company = new { type = "string", description = "Optional company filter." },
                            as_placeholder = new { type = "boolean", description = "Add as a placeholder reference instead of a direct managed library (default: false)." },
                            default_resolution = new { type = "string", description = "Optional default resolution string when as_placeholder=true." },
                            scope = new { type = "string", description = "Target Library Manager scope: 'auto' (default), 'application', or 'project'.", @enum = new[] { "auto", "application", "project" } },
                            app_name = new { type = "string", description = "Optional application name when targeting an application Library Manager." }
                        },
                        required = new[] { "name" }
                    }
                },
                new
                {
                    name = "remove_library",
                    description = "Remove a library or placeholder reference from the active Application's or project-level (POUs) Library Manager. Refuses Application-scope edits while logged into a PLC.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            name = new { type = "string", description = "Library reference name, title, namespace, or placeholder name to remove." },
                            scope = new { type = "string", description = "Target Library Manager scope: 'auto' (default), 'application', or 'project'.", @enum = new[] { "auto", "application", "project" } },
                            app_name = new { type = "string", description = "Optional application name when targeting an application Library Manager." }
                        },
                        required = new[] { "name" }
                    }
                },
                new
                {
                    name = "configure_softmotion",
                    description = "Inspect, enable, or disable SoftMotion on a PLC device node (supports both SP22 ScriptSoftMotionPLCSettingsProvider and SP20 SoftMotionPLCSettings/CH fallback). Enabling attaches 'SoftMotion General Axis Pool' and SM3_Basic. Refuses enable/disable while logged into a PLC.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            action = new { type = "string", description = "Action to perform: 'status' (default, read-only), 'enable', or 'disable'.", @enum = new[] { "status", "enable", "disable" } },
                            device_name = new { type = "string", description = "Target root PLC device name (default: 'Device')." }
                        }
                    }
                },
                new
                {
                    name = "manage_softplc",
                    description = "Inspect, start, stop, or restart the local CODESYS Control Win V3 SoftPLC in standard user mode (CODESYSControlService.exe -d, no UAC/admin required) to recover from 2-hour demo timer expiration. Reports Windows Service mode clearly if elevation is required.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            action = new { type = "string", description = "Action to perform: 'status' (default, read-only), 'start', 'stop', or 'restart'.", @enum = new[] { "status", "start", "stop", "restart" } },
                            version = new { type = "string", description = "Target CODESYS SoftPLC version: 'auto' (default, matches active IDE), '3.5.22', or '3.5.20'." },
                            exe_path = new { type = "string", description = "Optional explicit path override to CODESYSControlService.exe." },
                            wait_ready_ms = new { type = "integer", description = "Readiness wait timeout in milliseconds (default: 8000, clamped to 1000..30000)." }
                        }
                    }
                },
                new
                {
                    name = "add_device",
                    description = "Add a child device node under a parent device (e.g. parent='SoftMotion General Axis Pool', name='Axis_Pin1', type=1024, id='FFFF 0001'). Auto-resolves the latest installed version when version is omitted or '*'. Idempotent when overwrite=false and matching device already exists. Refuses edits while logged into a PLC.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            parent = new { type = "string", description = "Parent device name or slash-separated path (e.g. 'SoftMotion General Axis Pool' or 'Device/SoftMotion General Axis Pool')." },
                            name = new { type = "string", description = "Name of the new child device node (e.g. 'Axis_Pin1')." },
                            type = new { type = "integer", description = "CODESYS device type integer (e.g. 1024 for SoftMotion virtual drive)." },
                            id = new { type = "string", description = "CODESYS device ID string (e.g. 'FFFF 0001' for SM_Drive_Virtual)." },
                            version = new { type = "string", description = "Optional device description version (e.g. '4.18.0.0'). Omit or pass '*' to auto-select the latest installed version." },
                            module = new { type = "string", description = "Optional module identification string." },
                            overwrite = new { type = "boolean", description = "Replace an existing child device with the same name (default: false)." }
                        },
                        required = new[] { "parent", "name", "type", "id" }
                    }
                },
                new
                {
                    name = "remove_device",
                    description = "Remove a child device node from the Device Tree (prefers remove(), falls back to unplug()). Refuses to remove the root PLC device unless confirm_root=true. Refuses edits while logged into a PLC.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            name = new { type = "string", description = "Device node name or slash-separated path to remove." },
                            confirm_root = new { type = "boolean", description = "Explicitly allow removing the root PLC device (default: false)." }
                        },
                        required = new[] { "name" }
                    }
                },
                new
                {
                    name = "get_device_parameters",
                    description = "Read device parameters from a Device Tree node, optionally flattening nested compound IScriptDataElement sub-elements (such as SM_Drive_Virtual's AXIS_REF.iMovementType, AXIS_REF.bSWLimitEnable, AXIS_REF.fSWLimitPositive).",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            device_name = new { type = "string", description = "Device node name or slash-separated path (e.g. 'Device' or 'Axis_Pin1')." },
                            filter = new { type = "string", description = "Optional case-insensitive substring filter matched against path, name, identifier, visible name, section, or ID." },
                            include_sub_elements = new { type = "boolean", description = "Include nested sub-elements of compound parameters (default: true)." }
                        },
                        required = new[] { "device_name" }
                    }
                },
                new
                {
                    name = "set_device_parameters",
                    description = "Set one or more device or compound sub-element parameter values (keys support qualified path like 'AXIS_REF.fSWLimitPositive', numeric top-level ID, or unique leaf name). Validates all keys before writing and reads back updated values. Refuses edits while logged into a PLC.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            device_name = new { type = "string", description = "Device node name or slash-separated path (e.g. 'Axis_Pin1')." },
                            parameters = new { type = "object", description = "Non-empty object mapping parameter path/name/ID to desired value (string, number, or boolean)." }
                        },
                        required = new[] { "device_name", "parameters" }
                    }
                },
                new
                {
                    name = "compare_project_summary",
                    description = "Compare the active CODESYS project against the rolling baseline snapshot (<project_dir>/.cds_mcp/snapshots/baseline.project) or an explicit .project file using native ScriptProject.compare_to. Returns structured object-level differences (added, deleted, content_changed, folder_changed, properties_changed, renamed) across POUs, Visu, Device tree, Task config, and Libraries.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            baseline_path = new { type = "string", description = "Optional explicit path to a baseline .project file. Defaults to <project_dir>/.cds_mcp/snapshots/baseline.project (auto-seeded from disk on first call if missing)." },
                            ignore_whitespace = new { type = "boolean", description = "Ignore whitespace differences (default: false)." },
                            ignore_comments = new { type = "boolean", description = "Ignore comment differences (default: false)." },
                            ignore_properties = new { type = "boolean", description = "Ignore object property differences (default: false)." }
                        }
                    }
                },
                new
                {
                    name = "compare_project_in_ide",
                    description = "Open or close CODESYS IDE's built-in side-by-side Project Compare & Merge editor comparing the active project against the rolling baseline snapshot or an explicit .project file. Skips launching the UI view cleanly if projects are identical to avoid modal dialogs. Note: CODESYS locks project edits while the Compare view is open — call action='close' before editing POUs.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            action = new { type = "string", description = "Action to perform: 'open' (default) to launch the native compare view, or 'close' to close any open native Project Compare view(s).", @enum = new[] { "open", "close" } },
                            baseline_path = new { type = "string", description = "Optional explicit path to a baseline .project file. Defaults to <project_dir>/.cds_mcp/snapshots/baseline.project (auto-seeded from disk on first call if missing)." },
                            ignore_whitespace = new { type = "boolean", description = "Ignore whitespace differences (default: false)." },
                            ignore_comments = new { type = "boolean", description = "Ignore comment differences (default: false)." },
                            ignore_properties = new { type = "boolean", description = "Ignore object property differences (default: false)." }
                        }
                    }
                },
                new
                {
                    name = "get_project_changes",
                    description = "Read-only project-wide change tracker merging unsaved live ST editor buffers (SynEdControl.Buffer), current .st sources, and deterministic _meta/*.json snapshots (tasks, libraries, devices, visu) against the .cds_mcp/src Git repository HEAD (or a custom base_ref / commit range). Returns category summary and line-level unified diffs for both manual IDE edits and MCP edits with zero disk writes.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            scope = new { type = "string", description = "Comparison scope: 'working_tree' (default, live project vs HEAD), 'since_last_save' (alias for live vs HEAD), or 'commit' (git diff base_ref..HEAD).", @enum = new[] { "working_tree", "since_last_save", "commit" } },
                            base_ref = new { type = "string", description = "Optional git ref/commit hash (defaults to 'HEAD' for working_tree/since_last_save, or 'HEAD~1' for commit)." },
                            include_diff = new { type = "boolean", description = "Include line-level unified diffs (default: true)." },
                            max_diff_lines = new { type = "integer", description = "Maximum cumulative unified diff lines returned before truncation (default: 400, clamped to 20..5000)." }
                        }
                    }
                },
                new
                {
                    name = "get_device_gateway",
                    description = "Inspect the target device's active gateway/communication path (via get_device_communication_settings), all configured CODESYS gateways, and cached (or live scanned when scan_network=true) devices.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            device_name = new { type = "string", description = "Optional PLC device object name (defaults to root 'Device')" },
                            scan_network = new { type = "boolean", description = "Perform a live perform_network_scan() on matching gateway(s) (~10s). Defaults to false (uses cached scan results)." },
                            gateway = new { type = "string", description = "Optional gateway name or GUID filter when scan_network=true" }
                        }
                    }
                },
                new
                {
                    name = "set_device_gateway",
                    description = "Bind a PLC device's active gateway and communication path by IP address (default '127.0.0.1'), logical address, or scanned device name. Automatically creates local Gateway-1 (localhost:1217) if no gateways exist.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            device_name = new { type = "string", description = "Optional PLC device object name (defaults to root 'Device')" },
                            gateway = new { type = "string", description = "Optional gateway name or GUID (defaults to 'Gateway-1', or first configured gateway)" },
                            ip_address = new { type = "string", description = "Target PLC IP address or hostname (default '127.0.0.1' if no target selector is passed)" },
                            port = new { type = "integer", description = "Optional TCP port for ip_address (1-65535; CODESYS default is 11740)" },
                            address = new { type = "string", description = "Optional CODESYS logical device address (e.g. '000F') from get_device_gateway(scan_network=true)" },
                            target_device_name = new { type = "string", description = "Optional scanned device name (e.g. 'WIN11') from get_device_gateway(scan_network=true)" },
                            create_gateway_if_missing = new { type = "boolean", description = "Create local Gateway-1 (localhost:1217) if no gateways are configured (default: true)" },
                            save = new { type = "boolean", description = "Save the active project after updating the gateway path (default: false)" }
                        }
                    }
                },
                new
                {
                    name = "save_project_archive",
                    description = "Export the active CODESYS project to a self-contained .projectarchive (bundling .project + referenced libraries, device descriptions, profiles, etc.) via IScriptProject8.save_archive with zero modal dialogs.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            output_path = new { type = "string", description = "Destination .projectarchive file path (extension appended automatically if omitted)" },
                            comment = new { type = "string", description = "Optional archive comment metadata" },
                            additional_files = new { type = "array", items = new { type = "string" }, description = "Optional extra file paths to bundle into the archive" },
                            include_categories = new { type = "array", items = new { type = "string" }, description = "Optional category keys/names/GUIDs (or 'all', 'default', 'none'). Omit to use CODESYS default-selected categories." },
                            exclude_categories = new { type = "array", items = new { type = "string" }, description = "Optional category keys/names/GUIDs to exclude from the selection" },
                            save_before_archive = new { type = "boolean", description = "Save the active project before exporting the archive (default: false)" }
                        },
                        required = new[] { "output_path" }
                    }
                },
                new
                {
                    name = "extract_project_archive",
                    description = "Extract a .projectarchive file into target_dir and optionally open the extracted project. By default extracts the root .project and non-GUID additional files directly in seconds (skipping slow re-installation of already-installed bundled libraries/devices). Pass install_bundled_items=true on a clean machine to invoke CODESYS IScriptProjects.open_archive.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            archive_path = new { type = "string", description = "Source .projectarchive file path" },
                            target_dir = new { type = "string", description = "Destination directory (or explicit .project file path) for extraction" },
                            overwrite = new { type = "boolean", description = "Overwrite existing files in target_dir (default: true)" },
                            close_existing = new { type = "boolean", description = "Close currently open project before opening extracted project (default: true)" },
                            open_project = new { type = "boolean", description = "Open the extracted .project after fast extraction (default: true)" },
                            install_bundled_items = new { type = "boolean", description = "Install bundled libraries/devices into global CODESYS repositories via IScriptProjects.open_archive (default: false; can take several minutes for large archives)" },
                            password = new { type = "string", description = "Optional encryption password for protected archives (used when install_bundled_items=true)" }
                        },
                        required = new[] { "archive_path", "target_dir" }
                    }
                },
                new
                {
                    name = "manage_library_download_servers",
                    description = "Manage CODESYS Library Download servers (Tools -> Options -> Libraries -> Library Download). Supports action='list' (read-only), 'add', 'remove', 'enable', and 'disable'.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            action = new { type = "string", description = "Action: 'list' (default), 'add', 'remove', 'enable', or 'disable'", @enum = new[] { "list", "add", "remove", "enable", "disable" } },
                            url = new { type = "string", description = "HTTP/HTTPS server URL (required for add/remove/enable/disable)" }
                        }
                    }
                },
                new
                {
                    name = "download_missing_libraries",
                    description = "Headlessly detect and download/install missing libraries referenced by the active CODESYS project using configured Library Download servers (no modal dialog). Pass dry_run=true to only inspect missing libraries.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            scope = new { type = "string", description = "Scope to scan: 'all' (default), 'project', or 'application'", @enum = new[] { "all", "project", "application" } },
                            dry_run = new { type = "boolean", description = "If true, report missing libraries without downloading or installing them (default: false)" },
                            application_name = new { type = "string", description = "Optional target Application name when scope is 'all' or 'application'" }
                        }
                    }
                },
                new
                {
                    name = "reload_plugin",
                    description = "Hot-reload CodesysMcp.dll in-process via Assembly.Load(byte[]) without restarting CODESYS IDE. Gracefully stops the current pipe server, loads the newly built DLL, and restarts on the same pipe.",
                    inputSchema = new
                    {
                        type = "object",
                        properties = new
                        {
                            dll_path = new { type = "string", description = "Optional explicit path to CodesysMcp.dll (defaults to the canonical bin\\Release\\CodesysMcp.dll recorded at startup)" },
                            delay_ms = new { type = "integer", description = "Optional delay in ms before swapping the pipe server so the JSON-RPC response flushes cleanly (default: 150, range: 50-2000)" }
                        }
                    }
                }
            };
        }
    }
}
