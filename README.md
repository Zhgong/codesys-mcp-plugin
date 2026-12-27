# CODESYS Native C# Stdio MCP Plugin (`codesys-mcp-plugin`)

**English** | [中文](README_zh.md)

---

A high-performance, in-process **Model Context Protocol (MCP)** server for **CODESYS V3.5**, powered by native **C# / .NET** (`CodesysMcp.dll`) and a lightweight **Stdio bridge** (`CodesysMcpCli.exe`).

Enables AI coding assistants (such as **Claude Desktop**, **Cursor**, **Windsurf**, and **Antigravity**) to inspect, edit, compile, and manage CODESYS PLC projects directly with **zero HTTP ports**, **zero network configuration**, and **zero disk file polling**.

---

## 🚀 Key Advantages

```mermaid
flowchart LR
    subgraph Client["AI Client (Stdio)"]
        AI["Claude Desktop / Cursor"]
    end

    subgraph Bridge["Lightweight CLI Proxy (Full-Duplex)"]
        CLI["CodesysMcpCli.exe\n(stdin/stdout, Heartbeat &\nAuto-Reconnect)"]
    end

    subgraph CODESYS["CODESYS Process (In-Memory)"]
        Pipe["Named Pipe\n\\\\.\\pipe\\codesys_mcp_pipe"]
        Core["CodesysMcp.dll\n(In-Process C# MCP Server)"]
        UI["UI Thread Dispatch & Editor Buffers\n(SynchronizationContext)"]
        Engine["CODESYS ScriptEngine &\nOne-Way .st Mirror (.cds_mcp/src)"]
        
        Pipe --> Core
        Core --> UI
        UI --> Engine
    end

    AI <-->|Stdio JSON-RPC 2.0| CLI
    CLI <-->|Full-Duplex Named Pipe| Pipe
```

1. **Pure Stdio & Full-Duplex Pipe Resilience (Zero Network Ports)**:
   - Communicates `stdin`/`stdout` through `CodesysMcpCli.exe` to a local Windows Named Pipe (`\\.\pipe\codesys_mcp_pipe`) with full-duplex async pumps, `PendingRequestIds` EOF draining (never exits prematurely on one-shot CLI calls), 15s idle heartbeat probes, and automatic reconnection if `CODESYS.exe` restarts.
   - No firewall alerts, no port collisions, and no token/IP exposure.
2. **True In-Process Performance & Live IDE Editor Buffer Awareness**:
   - Directly queries ScriptEngine objects and open CODESYS ST editor memory buffers (`SynEdControl.Buffer` & `SwitchableDeclarationEditor.DeclarationEditor`).
   - `read_pou`, `search_code`, `get_diff`, `preview_diff`, and `.st` mirror sync immediately reflect unsaved live edits typed in the IDE without needing `Ctrl+S` or focus switches.
3. **Real-Time One-Way `.st` Source Mirror & Auto-Git (`CODESYS -> .cds_mcp/src`)**:
   - Automatically exports project POUs, GVLs, DUTs, Methods, Properties, and Actions to `<project_dir>\.cds_mcp\src` with YAML metadata headers (`name`, `type`, `path`), SHA-256 content-diff guards, and background `git commit` on `save_project` or manual IDE `Ctrl+S`.
4. **CODESYS IDE (GUI) & Thread Safety**:
   - Integrates with the CODESYS IDE UI message loop via `SynchronizationContext.Send()`.
   - Modifying POUs or triggering builds from background threads will never crash or freeze the IDE interface.
5. **No 3S Digital Signature Required**:
   - Bypasses strict third-party `.package` certificate requirements by using CLR native assembly loading inside CODESYS ScriptEngine.

---

## 📁 Repository Layout

```text
codesys-mcp-plugin/
├── bin/Release/
│   ├── CodesysMcp.dll                   # In-process C# MCP server loaded by CODESYS CLR
│   └── CodesysMcpCli.exe                # Full-duplex Stdio bridge with heartbeat & auto-reconnect
├── CodesysMcp/                          # C# native plugin source code (partial class architecture)
│   ├── CodesysContext.cs                # CODESYS context & UI thread synchronization
│   ├── CodesysOperations.cs             # Project/tree APIs, snapshots, & baseline tracking
│   ├── CodesysOperations.Pou.cs         # POU CRUD, folders, interfaces, methods & properties
│   ├── CodesysOperations.ProjectConfig.cs # Task Configuration & Library Manager inspection/management
│   ├── CodesysOperations.Library.cs     # Library lifecycle (.library creation, metadata, repo & refs)
│   ├── CodesysOperations.Device.cs      # Device Tree & SoftMotion automation (params, axes, repo)
│   ├── CodesysOperations.Compiler.cs    # Compilation & IDE message channel queries
│   ├── CodesysOperations.SearchAndDiff.cs # Live-buffer search, diff generation, preview & rollback
│   ├── CodesysOperations.Mirror.cs      # Adaptive IDE-to-.st mirror polling & Git commit hooks
│   ├── CodesysOperations.Visu.Core.cs   # Visu DTOs, XML import/export, binding inspection & helpers
│   ├── CodesysOperations.Visu.Controls.cs # 57-control native mapping, geometry, frame & XYChart config
│   ├── CodesysOperations.Visu.Managers.cs # Alarm/Trend managers, companion TextList & WebVisu config
│   ├── CodesysOperations.Visu.Edit.cs   # Native Visu create/edit & preventive diagnostics analyzer
│   ├── WebVisuScreenshotHelper.cs       # Pure C# zero-dependency headless Edge/Chrome CDP screenshot
│   ├── McpServer.cs                     # Multi-instance Named Pipe JSON-RPC 2.0 protocol engine
│   ├── McpServer.Schemas.cs             # Registered MCP tool definitions (78 tools) & dispatch schemas
│   ├── CodesysEditorBufferHelper.cs     # Reflection reader for live unsaved ST/declaration editor buffers
│   ├── SourceMirrorHelper.cs            # One-way .st serializer, SHA-256 diff guard & Git integration
│   ├── CodesysOnlineHelper.cs           # Online PLC login, control & topology inspection
│   ├── CodesysOnlineHelper.Variables.cs # Variable read/write, stale handle eviction & forcing
│   ├── CodesysOnlineHelper.Batch.cs     # Batch atomic writes, DUT struct & array helpers
│   ├── PlcTraceAndLoggerHelper.cs       # Trace control, hardware triggers & CSV/XML waveform analyzer
│   ├── PlcTraceAndLoggerHelper.Logger.cs# Ring-buffer PLC logger & online CmpLog device log reader
│   ├── CodesysIdeUiHelper.cs            # IDE status strip badge, diagnostics card & window screenshot
│   ├── DeviceLogonWatchdog.cs           # Native Win32 modal logon & prompt auto-confirm watchdog
│   └── ServerBootstrap.cs               # Entry point & cross-assembly hot-reload handoff
├── CodesysMcpCli/
│   └── Program.cs                       # Full-duplex stdin/stdout pipe forwarder & EOF drain engine
├── CodesysMcpTests/                     # C# unit & real-DLL contract test suite (233 tests)
├── tests/
│   ├── test_cli_protocol.py             # Mock Named Pipe CLI protocol, heartbeat & reconnect tests
│   ├── test_codesys_e2e.py              # Live CODESYS MCP E2E integration suite
│   └── test_live_ide_editor_sync.py     # Background Win32 GUI keystroke + live buffer + E2E runner
├── codesys_mcp_session.py               # Session bootstrapper (auto-detects GUI IDE vs --noUI mode)
├── start_codesys_ide_with_mcp.bat       # 1-Click launcher delegating to run_codesys_mcp.ps1
├── run_codesys_mcp.ps1                  # Auto-detecting launcher (-Version, -AdditionalFolder, -ListVersions, -CreateDesktopShortcut, -NoUI)
├── launch_mcp.py                        # Python daemon launcher for headless environments
├── build.ps1                            # Automated Roslyn C# build script
├── run_tests.ps1                        # Automated build, C# unit tests & Python protocol test runner
├── package_release.ps1                  # 1-Click release packaging script
└── test_cli_stdio.py                    # Stdio MCP smoke demonstration script
```

---

## 🖥️ Installation & IDE Usage

You have **three seamless ways** to attach the MCP server to the CODESYS IDE:

### Method 1: Launch CODESYS IDE with MCP Attached (Recommended)
Double-click [`start_codesys_ide_with_mcp.bat`](start_codesys_ide_with_mcp.bat), which delegates to [`run_codesys_mcp.ps1`](run_codesys_mcp.ps1) to auto-detect installed CODESYS versions and profiles on your machine.

> **Supported Versions:** Officially adapted & tested CODESYS host versions are **V3.5 SP20 (`3.5.20.x`)** and **V3.5 SP22 (`3.5.22.x`)**. Other `3.5.x` installations are auto-detected on a best-effort basis with a warning; when `-Version` is omitted, the launcher prefers the newest verified version (`3.5.22` > `3.5.20`).

Common launcher commands:
```powershell
# List all detected CODESYS installations, profiles, and support status
.\run_codesys_mcp.ps1 -ListVersions

# Launch a specific version (accepts exact '3.5.20.50', prefix '3.5.20', or shorthand 'SP20')
.\run_codesys_mcp.ps1 -Version 3.5.22
.\run_codesys_mcp.ps1 -Version 3.5.20

# Generate a ready-to-use desktop .bat launcher (BOM-free, start "" syntax)
.\run_codesys_mcp.ps1 -Version 3.5.22 -CreateDesktopShortcut

# Optional: override APInstaller AdditionalFolders sandbox (short name or full path)
# (AdditionalFolders\Default is auto-detected; classic installs omit --additionalfolder)
.\run_codesys_mcp.ps1 -Version 3.5.22 -AdditionalFolder CustomSandbox
```

Or edit your existing CODESYS desktop shortcut Target directly to:
```cmd
"C:\Program Files\CODESYS 3.5.22.20\CODESYS\Common\CODESYS.exe" --profile="CODESYS V3.5 SP22 Patch 2" --runscript="C:\path\to\codesys-mcp-plugin\codesys_mcp_session.py"
```
- **What happens**: CODESYS IDE starts normally with full graphical UI. During startup, `CodesysMcp.dll` is loaded into memory, activates `\\.\pipe\codesys_mcp_pipe`, and finishes foreground script execution immediately.
- The IDE message view will display:
  `[CODESYS MCP] Native Stdio/Pipe MCP Server started on \\.\pipe\codesys_mcp_pipe`
- You can work in the IDE as usual while AI tools read and edit code in real-time.

### Method 2: Load into an Already Running CODESYS IDE
If you already have a CODESYS project open:
1. In the CODESYS top menu, select **`Tools` -> `Scripting` -> `Execute Script File...`**.
2. Select `C:\path\to\codesys-mcp-plugin\codesys_mcp_session.py`.
3. The server is immediately active in the background.

### Method 3: Add a Custom Button to CODESYS Toolbar
1. In CODESYS, open **`Tools` -> `Customize...`**.
2. Go to the **`Toolbars`** or **`Menu`** tab.
3. Enable the **`Scripting`** toolbar or add a custom command pointing to `codesys_mcp_session.py`.

---

## 🔌 Client Configuration (Claude Desktop / Cursor / Windsurf)

Add the following to your MCP client configuration (e.g., `claude_desktop_config.json` or `.cursor/mcp.json`). You can optionally specify environment variables for device authentication:

```json
{
  "mcpServers": {
    "codesys": {
      "command": "C:\\path\\to\\codesys-mcp-plugin\\bin\\Release\\CodesysMcpCli.exe",
      "args": [],
      "env": {
        "CODESYS_DEVICE_USER": "admin",
        "CODESYS_DEVICE_PASSWORD": "<PASSWORD>"
      }
    }
  }
}
```

---

## 🔐 Device Authentication & Headless Logon Safety

CODESYS Control runtimes (e.g., SoftPLC `CODESYS Control Win V3 x64`) typically enforce device user management. Unauthenticated login attempts trigger an interactive Win32 modal dialog (`#32770`), causing automated test harnesses or AI agents to hang indefinitely.

This plugin incorporates a **three-tier safety architecture** providing silent, sub-2s automated logins with zero deadlocks:

### 1. Default Credentials & Zero-Interaction Login
* **Default Credentials**: Default administrator username is **`admin`** and password **`<PASSWORD>`** (configured via `CODESYS_DEVICE_PASSWORD` or `plc_login` tool arguments).
* **Protocol-Level Handshake**: When `plc_login` is invoked, the plugin injects credentials via `online.set_default_credentials(user, pass)` at the communication layer before dispatching the login request. This suppresses modal logon dialogs at the source.

### 2. Custom Credential Configuration (Three Precedence Levels)

1. **Tier 1: Explicit MCP Tool Arguments (Highest Precedence)**
   AI clients or test runners can pass credentials directly into `plc_login`:
   ```json
   {
     "name": "plc_login",
     "arguments": {
       "application": "Application",
       "username": "custom_user",
       "password": "<PASSWORD>"
     }
   }
   ```
2. **Tier 2: Environment Variables in MCP Client Config (Recommended)**
   Set environment variables within your client MCP configuration file:
   * `CODESYS_DEVICE_USER`: Device username
   * `CODESYS_DEVICE_PASSWORD`: Device password
3. **Tier 3: System Environment Variables**
   Set `CODESYS_DEVICE_USER` and `CODESYS_DEVICE_PASSWORD` in the operating system environment.

### 3. Native Win32 Watchdog (`DeviceLogonWatchdog`)
* The plugin runs a background `DeviceLogonWatchdog` scanning the primary UI thread message loop during login execution.
* If an unexpected Win32 modal dialog appears, the watchdog auto-fills credentials; if unhandled, it dispatches `IDCANCEL` within 1 second, **completely eliminating 30-second UI freezes and thread deadlocks**.
* On authentication failures (`Invalid user authentication`, wrong/expired password, or enforced user management in `en`/`zh-CHS`/`de`), `plc_login` fast-fails without falling back to UI-native `rawApp.Login(false)`, returns structured `[AuthHint]` + `[ModalDialogs]` guidance without ever leaking password values, and runs a bounded 1.5s post-failure sweep to safely dismiss lingering or asynchronously posted error dialogs.

For vulnerability reporting and read-only production hardening, see [SECURITY.md](SECURITY.md).

---

## ⚙️ Environment Variables & Configuration

| Variable | Default | Description |
| :--- | :--- | :--- |
| `CODESYS_DEVICE_USER` | `admin` | Default username for SoftPLC / target device authentication |
| `CODESYS_DEVICE_PASSWORD` | `<PASSWORD>` | Password for SoftPLC / target device authentication |
| `CODESYS_MCP_LOG_FILE` | `~/.codesys-mcp-plugin/session_debug.log` | Unified runtime log path (with automatic multi-generation rollover) |
| `CODESYS_MCP_LOG_MAX_MB` | `10` | Max size per log file in MB before rotating (clamped `1–100`) |
| `CODESYS_MCP_LOG_MAX_FILES` | `3` | Number of rotated archive files retained (`.1`–`.N`, clamped `1–20`) |
| `CODESYS_MCP_PIPE` | `codesys_mcp_pipe` | Windows Named Pipe identifier (`\\.\pipe\codesys_mcp_pipe`); auto-falls back to `codesys_mcp_pipe_<PID>` on collision or `auto` |
| `CODESYS_MCP_INSTANCES_FILE` | `~/.codesys-mcp-plugin/instances.json` | Active multi-instance registry path (used by `--list-instances`, `list_codesys_instances`, and `switch_codesys_instance`) |
| `CODESYS_MCP_PROJECT` | None | Absolute path to a `.project` file to open automatically on startup |
| `CODESYS_MCP_MIRROR_DIR` | `<project_dir>\.cds_mcp\src` | Custom target directory for one-way `.st` source mirroring (`CODESYS -> .st`) |
| `CODESYS_MCP_READONLY` | `0` (disabled) | Set to `1`/`true`/`yes`/`on` in the `CODESYS.exe` process environment to block all mutating tools (anything without `readOnlyHint=true`, plus `read_plc_logs` with `clear_after_read=true`) |

---

## 🛠️ Supported MCP Tools (78 Tools)

### 1. Project Management & Navigation
| Tool Name | Arguments | Description |
| :--- | :--- | :--- |
| `open_project` | `path: string` | Opens an existing `.project` or `.library` file in CODESYS. |
| `create_project` | `path: string`, `device_preset?: string`, `device_type?: int`, `device_id?: string`, `device_version?: string`, `close_existing?: bool` | Creates a new project from `Standard.project` and updates the root PLC device (default: `control_win_x64` / `CODESYS Control Win V3 x64`). |
| `create_library_project` | `path: string`, `company?: string`, `title?: string`, `version?: string`, `default_namespace?: string`, `author?: string`, `description?: string`, `released?: bool`, `template?: string`, `close_existing?: bool` | Creates a new `.library` project without a `Device` node (`empty` or `standard` template), auto-provisioning `Project Information` and `Library Manager`. |
| `set_project_info` | `company?: string`, `title?: string`, `version?: string`, `default_namespace?: string`, `author?: string`, `description?: string`, `released?: bool` | Updates and validates `Project Information` metadata on the active project or `.library` (auto-creating the node if missing). |
| `close_project` | None | Closes the currently active project. |
| `save_project` | None | Saves all modifications in the current project and commits `.st` mirror changes to Git. |
| `get_project_info` | None | Returns active project name, file path, `isLibrary`, `projectMetadata`, dirty status (`isDirty`), active application, host IDE metadata (`ideVersion`, `ideProfile`, `uiMode`), and `.st` mirror status. |
| `get_project_tree` | `full?: bool` | Recursively retrieves the project tree (devices, apps, POUs, GVLs, tasks). |
| `create_folder` | `name: string`, `parent?: string` | Creates an organizational folder under the active application, a subfolder, or the project-level POUs pool (`POUs` / `POUs/<Folder>`). |
| `move_pou` | `name?: string`, `names?: string[]`, `target_folder?: string`, `create_folder_if_missing?: bool`, `index?: int` | Moves one or more POUs/objects into a target folder under the active application or the project-level POUs pool (`POUs` / `POUs/<Folder>`), with cyclic/root guards and `.st` mirror sync. |
| `rename_pou` | `name: string`, `new_name: string` | Renames a POU/object with IEC identifier validation and `.st` mirror sync. |
| `create_interface` | `name: string`, `folder?: string` | Creates a new IEC interface (`ITF`). |
| `create_method` | `pou: string`, `name: string`, `return_type?: string` | Creates a new method (`METHOD`) under a POU or FB. |
| `create_property` | `pou: string`, `name: string`, `type?: string` | Creates a new property (`PROPERTY`) under a POU or FB. |
| `create_boot_application` | `app_name?: string`, `mode?: string`, `output_path?: string` | Creates a boot application on the active logged-in PLC (`mode='online'`, default) or exports offline boot project files to disk (`mode='offline'`). |
| `get_task_configuration` | `app_name?: string`, `task_name?: string` | Inspects the active application's Task Configuration (read-only: kind, priority, interval/unit, watchdog, core binding, ordered POU calls). |
| `configure_task` | `task_name: string`, `app_name?: string`, `create_if_missing?: bool`, `interval?: string`, `interval_unit?: string`, `priority?: string`, `kind?: string`, `add_pou?: string`, `pou_comment?: string`, `remove_pou?: string`, `validate_pou?: bool` | Safely creates or updates an IEC task (interval, priority `0–31`, kind, idempotent `add_pou`, verified `remove_pou` via `IObjectManager` fallback); blocked while logged into a PLC. |
| `list_libraries` | `app_name?: string`, `scope?: string`, `recursive?: bool`, `include_system?: bool`, `filter?: string` | Lists Library Manager references on Application or project-level (`POUs`) scope (read-only: placeholders, effective resolutions, namespaces, managed versions, recursive dependencies). |
| `check_all_pool_objects` | `min_severity?: string` | Runs `IScriptProject5.check_all_pool_objects()` to validate all POUs, DUTs, GVLs, and interfaces in the library/POUs pool and returns compiler diagnostics. |
| `save_compiled_library` | `output_path?: string`, `check_before_export?: bool`, `save_source_library?: bool` | Validates metadata, optionally checks pool objects, saves the source `.library`, and exports a `.compiled-library`. |
| `install_library` | `file_path?: string`, `repository?: string`, `overwrite?: bool`, `compiled?: bool`, `check_before_export?: bool` | Installs a `.library` or `.compiled-library` into a local repository (priority: editable `User` → first editable → `System`); supports one-shot check/export/install when `file_path` is omitted. |
| `uninstall_library` | `name: string`, `version?: string`, `company?: string`, `repository?: string` | Uninstalls a managed library from a local repository (`User` → editable → `System`), failing closed on ambiguous matches. |
| `add_library` | `name: string`, `version?: string`, `company?: string`, `as_placeholder?: bool`, `default_resolution?: string`, `scope?: string`, `app_name?: string` | Idempotently adds a managed library or placeholder reference to Application or project-level (`POUs`) Library Manager; blocked on Application scope while logged into a PLC. |
| `remove_library` | `name: string`, `scope?: string`, `app_name?: string` | Removes a library or placeholder reference by name, title, namespace, or placeholder name from Application or project-level (`POUs`) Library Manager. |

### 2. Code Editing, Search, Mirror & Snapshot Rollback
| Tool Name | Arguments | Description |
| :--- | :--- | :--- |
| `read_pou` | `name: string` | Reads the declaration (`VAR...END_VAR`) and implementation (`ST`) of a POU, including live unsaved IDE editor buffers. |
| `write_pou` | `name`, `declaration`, `implementation`, `type` | Creates or updates a POU (`Program`, `FunctionBlock`, or `Function`). |
| `edit_pou` | `name`, `target`, `replacement`, `section?` / `edits?` | Performs targeted search/replace block edits without rewriting the entire POU, preserving live IDE buffers and returning a Unified Diff. |
| `delete_pou` | `name: string` | Deletes a POU or object from the project. |
| `search_code` | `query: string`, `is_regex?: bool`, `scope?: string` | Searches plain text or regex across all POUs, GVLs, and DUTs (including live unsaved IDE buffers) with line numbers and context. |
| `get_diff` | `name?: string`, `section?: string` | Generates standard Unified Diff showing modifications made during the current session (including manual unsaved IDE edits). |
| `preview_diff` | `name: string`, `declaration?: string`, `implementation?: string` | Previews changes as a unified diff against live editor buffers and session baselines before applying writes. |
| `rollback_pou` | `name: string` | Safely rolls back a POU to its session baseline snapshot, or deletes it if newly created. |
| `sync_sources_to_disk` | `mirror_dir?: string`, `persist_for_session?: bool`, `root_node?: string`, `watch?: bool`, `disable?: bool` | Incrementally mirrors POUs, DUTs, GVLs, and methods to readable `.st` files (one-way `CODESYS -> .st` with auto-git on save). |

### 3. Compilation & IDE Message Sensing
| Tool Name | Arguments | Description |
| :--- | :--- | :--- |
| `compile_project` | `clean?: bool`, `rebuild?: bool` | Triggers project compilation and returns structured error/warning messages. |
| `get_compiler_messages` | None | Retrieves compiler errors and warnings without triggering a rebuild. |
| `get_message_categories` | None | Lists all registered message categories in the CODESYS IDE (e.g., Build, Scripting). |
| `get_ide_messages` | `category?: string`, `max_count?: int` | Retrieves IDE messages across specific channels. |

### 4. Online Connection & PLC Control
| Tool Name | Arguments | Description |
| :--- | :--- | :--- |
| `plc_login` | `application?: string`, `username?: string`, `password?: string` | Connects to SoftPLC / device with auto-authentication and watchdog defense. |
| `plc_logout` | `application?: string` | Disconnects online session from the PLC. |
| `plc_control` | `command: string` (`start` / `stop` / `reset_cold` / `reset_warm` / `reset_origin`) | Controls PLC execution state. |
| `get_online_status` | `application?: string` | Queries online connection state, application state, and operating state. |
| `inspect_online` | `application?: string` | Inspects online environment details and topology. |

### 5. Variable I/O, Batch Writes, Structs & Arrays
| Tool Name | Arguments | Description |
| :--- | :--- | :--- |
| `read_variables` | `names: string[]`, `application?: string` | Reads current online values and quality for scalar variables. |
| `write_variable` | `name: string`, `value: string`, `force?: bool` | Writes variable values (with automatic IEC enum symbol resolution) or forces values online. |
| `pulse_variable` | `name: string`, `pulse_ms?: int`, `pre_clear?: bool` | Sends a momentary pulse (`active_value -> wait -> inactive_value`) with readback verification. |
| `wait_for_variable` | `name: string`, `target_value: string`, `operator?`, `timeout_ms?` | Polls a PLC variable in-process until the condition matches or times out. |
| `batch_write_variables` | `variables: object` | Atomically writes multiple variables in a single batch. |
| `unforce_variables` | `names: string[]` | Unforces active variable overrides. |
| `read_struct` | `name: string`, `application?: string` | Reads all field members and live values of a complex DUT struct. |
| `write_struct` | `name: string`, `values: object` | Sets multiple member fields within a struct. |
| `read_array` | `name: string`, `start_index?: int`, `count?: int` | Reads slice of array elements. |

### 6. Real-time Trace Engine
| Tool Name | Arguments | Description |
| :--- | :--- | :--- |
| `add_trace_variable` | `variable_name: string`, `trace_name?: string` | Adds a variable to the active trace configuration and diagram. |
| `get_trace_info` | `trace_name?: string` | Retrieves trace variable list, trigger settings, and recording configuration. |
| `control_trace` | `action: string`, `trace_name?: string`, `trigger_enabled?`, `trigger_variable?`, `trigger_edge?`, `trigger_level?`, `post_trigger_samples?`, `record_condition?`, `every_n_cycles?`, `task_name?`, `auto_start?` | Controls Trace execution (`status`, `configure`, `download` with force-overwrite, `start`, `stop`, `reset_trigger`) and configures hardware/runtime triggers. |
| `analyze_trace` | `file_path?: string`, `trace_name?: string`, `filter_condition?: string`, `deadband?: number`, `include_series?: bool`, `start_ms?: number`, `end_ms?: number`, `max_points?: int` | Exports fresh `.trace` XML or parses `.csv` data (channel min/max & peak timestamps, transitions, condition matches, and peak-preserving downsampled series). |

### 7. Logging & Diagnostics
| Tool Name | Arguments | Description |
| :--- | :--- | :--- |
| `setup_plc_logger` | `application?: string`, `buffer_size?: int` | Configures in-memory cyclic PLC runtime logger. |
| `read_plc_logs` | `application?: string`, `max_entries?: int` | Reads runtime log records from PLC memory. |
| `setup_device_logger` | `device?: string` | Attaches diagnostic logger to target device. |
| `read_device_log` | `device?: string`, `max_entries?: int` | Retrieves hardware and firmware diagnostic logs. |
| `inject_code_log` | `pou: string`, `line: int`, `message: string` | Injects non-intrusive trace logs into source code. |

### 8. IDE UI Indicator, Diagnostics & Visual Verification
| Tool Name | Arguments | Description |
| :--- | :--- | :--- |
| `get_ui_indicator_status` | None | Returns CODESYS status strip indicator status, host IDE version/profile (`ideVersion`, `ideProfile`, `uiMode`), heartbeat, total requests, and diagnostics card state. |
| `capture_ide_screenshot` | `output_path?: string`, `max_width?: int` | Captures a PNG screenshot of the CODESYS IDE main window via Win32 `PrintWindow` for visual verification. |

### 9. Multi-Instance CODESYS Management
| Tool Name | Arguments | Description |
| :--- | :--- | :--- |
| `list_codesys_instances` | None | Lists all live CODESYS IDE instances registered on this machine (`pid`, `pipeName`, `ideVersion`, `projectName`, `projectPath`, `uiMode`). |
| `switch_codesys_instance` | `pipe_name?: string`, `pid?: int`, `project_contains?: string` | Hot-swaps the active `CodesysMcpCli` Stdio bridge to another running CODESYS IDE instance without restarting. |
| `reload_plugin` | `dll_path?: string` | Hot-reloads `CodesysMcp.dll` in-process without restarting the CODESYS IDE (byte-stream load, delayed pipe teardown, `reloadGeneration` counter). |

### 10. Visualization (Visu) Inspection & Authoring
| Tool Name | Arguments | Description |
| :--- | :--- | :--- |
| `list_visualizations` | None | Lists all `Visualization`, `VisualizationManager`, `WebVisu` (incl. `startVisualization` / `htmFileName`), `TargetVisu` (incl. `startVisualization`), `GlobalTextList`, and `GlobalImagePool` objects. |
| `export_visu_xml` | `visu_name: string`, `output_path?: string`, `recursive?: bool` | Exports a Visu object to native `.export` XML (defaults to `recursive=true` for containers with children to prevent child drop). |
| `inspect_visu_bindings` | `visu_name?: string`, `xml_path?: string` | Parses PLC variable bindings (`ToggleVariable`, `TextVariable`, `Member_*`), static texts, and Frame `interfaceDeclaration` from native Visu XML (supports offline `xml_path`). |
| `import_visu_xml` | `xml_path: string`, `parent?: string`, `overwrite?: bool` | Imports a native Visu `.export` XML file with automatic conflict resolution and zero modal popups. |
| `create_visualization` | `visu_name: string`, `width?: int`, `height?: int`, `controls?: object[]`, `parent?: string`, `overwrite?: bool`, `interface_declaration?: string` | Declaratively creates a native `Visualization` with real CODESYS HMI controls (`Button`, `Lamp`, `Textfield`, `Switch`, `BarDisplay`, `ProgressBar`, `Checkbox`, `Slider`, `Meter`, `Potentiometer`, `SpinControl`, `ComboBox`, `ComboBoxArray`, `RadioButton`, `Frame`, `Table`, `Histogram`, `XYChart`, `Trend`, `RuntimeTrace`, `AlarmBanner`, `AlarmTable`), parameterized Frames (`interface_declaration` + `frame_references` + `frame_reference_parameters`), `.library` `POUs/` pool containers, automatic project-level manager provisioning (`AlarmConfiguration` + `AlarmGroup` + companion `TextList` message text commit + `TrendRecordingManager`/`TrendRecordingObject` + `ElementPacketBundle`), `data_array` / `x_variable` / `y_variable` / `curves` / `task_name` / `trace_variables` / `alarm_expression` / `alarm_message` bindings, multi-page/dialog actions (`change_visu`, `open_dialog`, `close_dialog`), `Colors`/`Color variables` auto-routing, and non-blocking preventive `warnings`/`hints` for duplicate `State variables.Invisible`, empty `VisuFbGroup`, and unconfigured `VisuFbWebBrowser`. |
| `edit_visualization` | `visu_name: string`, `interface_declaration?: string`, `operations?: object[]` | Incrementally inspects (read-only when `operations` and `interface_declaration` are omitted), updates `interface_declaration`, or edits (`add`/`update`/`delete`, including `frame_reference_parameters`) individual controls in an existing Visualization without full page rebuild, replacing input actions cleanly via `InputConfigurationImpl.SetInputActions`, and reporting live non-blocking preventive `warnings`/`hints`. |
| `configure_webvisu` | `webvisu_name?: string`, `start_visualization?: string`, `htm_file_name?: string`, `login_visualization?: string`, `validate_target?: bool` | Reads or updates `WebVisu` / `TargetVisu` client settings (`StartVisu`, `HtmFileName`, `LoginVisu`) via `IObjectManager` with target validation, readback verification, and online re-download hints when logged into a PLC. |
| `capture_webvisu_screenshot` | `url?: string`, `output_path?: string`, `width?: int`, `height?: int`, `timeout_ms?: int`, `settle_ms?: int`, `clip_root?: bool`, `browser_path?: string` | Optional read-only helper capturing a live WebVisu PNG screenshot via headless Edge/Chrome CDP (zero external dependencies) with graceful degradation and actionable `hints`. |

### 11. Device Tree & SoftMotion Automation
| Tool Name | Arguments | Description |
| :--- | :--- | :--- |
| `configure_softmotion` | `action?: string`, `device_name?: string` | Inspects, enables, or disables SoftMotion on a PLC device (`status` default/read-only, `enable`, `disable`) with SP22 `ScriptSoftMotionPLCSettingsProvider` + SP20 `SoftMotionPLCSettings`/`CH` fallback, metrics sentinel filtering, and offline guards on mutations. |
| `add_device` | `parent: string`, `name: string`, `type: int`, `id: string`, `version?: string`, `module?: string`, `overwrite?: bool` | Adds a child device (e.g. `SoftMotion General Axis Pool` → `SM_Drive_Virtual`, `type=1024`, `id="FFFF 0001"`), auto-resolving the latest installed version when `version` is omitted/`"*"`, idempotent when `overwrite=false`, offline guarded. |
| `remove_device` | `name: string`, `confirm_root?: bool` | Removes a child device (`remove()` with `unplug()` slot fallback), protecting the root PLC device unless `confirm_root=true`, offline guarded. |
| `get_device_parameters` | `device_name: string`, `filter?: string`, `include_sub_elements?: bool` | Read-only inspection of both `device_parameters` and `connectors[*].host_parameters` (including `SM_Drive_Virtual`'s `AXIS_REF` parameters on connector 0) plus nested compound sub-elements. |
| `set_device_parameters` | `device_name: string`, `parameters: object` | Fail-fast two-phase parameter updates supporting qualified paths, `<SectionPrefix>.<ParamName>` (e.g. `AXIS_REF.fSWLimitPositive`), top-level numeric IDs, and unique leaf names, enforcing `offline_access_rights` with read-back verification and offline guards. |

---

## 🧪 Building & Verification

### Build from Source
Compile both `CodesysMcp.dll` and `CodesysMcpCli.exe` with the system Roslyn compiler:
```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

### Run Automated Unit & Integration Tests
Run the entire test suite (C# Core Unit Tests + optional Python Protocol Tests):
```powershell
powershell -ExecutionPolicy Bypass -File run_tests.ps1
```

---

## 📊 E2E Compatibility & Reliability Matrix (v1.15.2)

In **v1.15.2**, we added **Visu numeric CLR type coercion, safe `Scale.*` property ordering & first-time subfolder native creation** (`#55`): `TrySetVisuProperty` now coerces numeric inputs via `CoerceVisuPropertyValue` using `get_property(path)` runtime type (falling back to `System.Single` for `Scale.Main scale`, `Scale.Subscale`, `Scale.Scale start`, and `Scale.Scale end` while leaving string expressions untouched), `OrderVisuProperties` applies `Scale.Scale start`/`Scale.Scale end` then `Scale.Main scale` before `Scale.Subscale` (auto-flipping when lowering `Main scale` below current `Subscale`) to prevent CODESYS modal dialogs and `Specified cast is not valid` errors, and `TryCreateVisualizationNative` walks up `IScriptObject.parent` to create Visualizations on the nearest container ancestor and move them into target subfolders via `IScriptObject.move`. Live-verified on `CODESYS 3.5.22.20` (`meter_180` + `bar_display` exported XML confirmed all 4 `Scale.*` members persisted as `Type="float"` with `0` warnings and `0` popups) and covered by **275 C# unit & isolated dual-`AppDomain` (`3.5.20.50` / `3.5.22.20`) real-DLL contract tests + 24 Python tests** across **78 registered MCP tools (29 read-only)**. Previously in **v1.15.1**, we added **Parameterized Library Visualization Frame & `.library` `POUs` Pool support** (`#54`): `interface_declaration` on `create_visualization`/`edit_visualization` (`IVisualObject.Interface`, `IVisualObject9.CreateFrameInterfaceConfiguration()`, `UpdateLanguageModel()`), `frame_reference_parameters` on `VisuFbFrame` controls (`IScriptVisualFrameReference.set_parameter(param, value)` with library-qualified suffix fallback and unmatched-key warnings), `interfaceDeclaration` read-back across `inspect_visu_bindings`/`create_visualization`/`edit_visualization`, `BuildNativeVisuXml` (`TextBlobForSerialisation` & `POUs/` paths), and `PrimaryProjectExtended` container fallback for `.library` projects without an `Application` node. Live-verified on `CODESYS 3.5.22.20` (parameterized Frame binding + `POUs/04_Visu_Test54` create/edit/export/import/inspect cycle, both compiling with `0 errors, 0 warnings`) and covered by **273 C# unit & isolated dual-`AppDomain` (`3.5.20.50` / `3.5.22.20`) real-DLL contract tests + 24 Python tests** across **78 registered MCP tools (29 read-only)**. Previously in **v1.15.0**, we added **Device Tree & SoftMotion Automation MCP tools** (`#53`, Tools #74–#78: `configure_softmotion`, `add_device`, `remove_device`, `get_device_parameters`, `set_device_parameters`), supporting both `CODESYS V3.5 SP22` (`ScriptSoftMotionPLCSettingsProvider`) and `V3.5 SP20` (`SoftMotionPLCSettings` + `CH` fallback), auto-resolving latest installed device versions via `CodesysContext.ResolveDeviceRepository()`, enumerating **both** `device_parameters` and `connectors[*].host_parameters` (covering `SM_Drive_Virtual` `AXIS_REF` parameters on connector 0), fail-fast two-phase parameter updates with `<SectionPrefix>.<ParamName>` matching and read-back verification, uncompiled `int.MaxValue` metrics sentinel filtering, and stale message-GUID guards in `CodesysOperations.Compiler.cs`. Live-verified on `CODESYS 3.5.22.20` via `reload_plugin` hot-reload (online guards, `SoftMotion General Axis Pool` enablement, auto-version `4.18.0.0` `Axis_Pin1` add + idempotency, connector `SWLimit` read, read-only `bVirtual` rejection, `AXIS_REF.*` write/read-back, root-removal guard, and clean removal). Verified by **269 C# unit & isolated dual-`AppDomain` (`3.5.20.50` / `3.5.22.20`) real-DLL contract tests + 24 Python tests** across **78 registered MCP tools (29 read-only)**. Previously in **v1.14.1**, we added **APInstaller `AdditionalFolders` profile discovery & `--additionalfolder` support** in `run_codesys_mcp.ps1` (`#52`): auto-detecting `CODESYS\AdditionalFolders\Default\Profiles` (and custom/fallback `AdditionalFolders\*` subdirectories) while omitting `--additionalfolder` on classic installs, adding the explicit `-AdditionalFolder` override (short name or full path, failing closed if missing) with default profile re-resolution, and emitting `--additionalfolder` consistently in `-DryRun`, `-CreateDesktopShortcut` (BOM-free `.bat`), and `Start-Process`. Verified by 5 new launcher unit tests (`tests/test_run_codesys_mcp.py`, 13/13 OK), exact `-DryRun` parity against official Start Menu shortcuts on `CODESYS 3.5.20.50` & `3.5.22.20`, a headless `3.5.20.50 --noUI` smoke launch, and **264 C# + 24 Python PASS**. Previously in **v1.14.0**, we added the complete **CODESYS Library lifecycle MCP tool suite** (`#51`, Tools #66–#73: `create_library_project`, `set_project_info`, `check_all_pool_objects`, `save_compiled_library`, `install_library`, `uninstall_library`, `add_library`, `remove_library`), enriched `get_project_info` (`isLibrary`, `projectMetadata`) and `list_libraries` (`scope="auto" | "application" | "project"`), added zero-restart hot-reload `ILibManager` three-tier resolution (`AppDomain` → `ScriptDriverLibManObject.LibManager` → `APEnvironment.ManagedLibraryMgr` adapter) + `librarymanager` bootstrap injection, and fixed `.library` edge cases discovered on live `CODESYS 3.5.22.20` (`SafeGetActiveApplication`, `IsLibraryProject`, auto-creation of `Project Information` & `Library Manager`, mixed-separator `FindObjectByName`, and `System` repository fallback). Verified end-to-end on `CODESYS 3.5.22.20` via `reload_plugin` hot-reload (zero restarts, zero modal popups: create → metadata → DUT/Interface/FB/Method → pool check clean/error/fix → compiled export → one-shot install → consumer `add_library` idempotency + `list_libraries` + clean compile `0/0` + `remove_library` → `uninstall_library`). Verified by **264 C# unit & dual-version `3.5.20.50` / `3.5.22.20` real-DLL contract tests + 19 Python tests** across **73 registered MCP tools (28 read-only)**. Previously in **v1.13.3**, we added full **project-level POUs pool support** (`POUs` / `POUs/<Folder>`, `#50`) across `create_folder`, `move_pou`, `write_pou`, `create_interface`, `FindObjectByName`, and `EnsureFolderPath` (using `IScriptProject6.create_folder`, `IScriptObject.move(IExtendedObject<IScriptProject>, int)`, `Application/` prefix normalization, extended protected root guards, and `.st` mirror hash cleanup on cross-tree moves), live-verified on `CODESYS 3.5.22.20` (note: call `plc_logout` before moving objects into `Application` / `Application/<Folder>`). Verified by **257 C# unit & dual-version `3.5.20.50` / `3.5.22.20` real-DLL contract tests + 19 Python tests** across **65 registered MCP tools (28 read-only)**. Previously in **v1.13.2**, we hardened `plc_login` against authentication-failure modal freezes (`#49`): multilingual (`en`/`zh-CHS`/`de`) credential errors now fast-fail and skip session rebuild / UI-native `rawApp.Login(false)` fallback (returning structured `[AuthHint]` + `[ModalDialogs]` without leaking password values), and `DeviceLogonWatchdog` extends modal inspection to exact `"CODESYS"` WinForms dialogs with safe post-failure dismissal and a bounded 1.5s async sweep. Verified by **254 C# unit & dual-version `3.5.20.50` / `3.5.22.20` real-DLL contract tests + 19 Python tests** across **65 registered MCP tools (28 read-only)**. Previously in **v1.13.1**, we fixed the public source tree build by removing the stale `CodesysMcp/CodesysOperations.Visu.cs` left over after the `#45` modular Visu split, hardened `sync_to_public.ps1` (full file-deletion cleanup, Private CI pre-check, and PR-based merge gated by Public CI) and `check_public_gate.ps1` (full compile without `-SkipBuild`), added `public/master` CI & `VERSION` verification to `publish_release.ps1` alongside GitHub Branch Protection on `public/master`, and normalized Windows 8.3 short paths (`RUNNER~1` vs `runneradmin`) in `tests/test_run_codesys_mcp.py` for GitHub Actions `windows-latest`. Previously in **v1.13.0**, we completed **online boot application creation on active PLCs** (`create_boot_application`, `#47`, live-verified on `CODESYS 3.5.22.20` SoftPLC updating `Application.app`/`Application.crc`), **optional zero-dependency headless WebVisu screenshots** (`capture_webvisu_screenshot`, Tool #62, `#44`, read-only `.NET 4.8` `ClientWebSocket` CDP), and **Task Configuration & Library Manager inspection/management** (`get_task_configuration`, `configure_task`, `list_libraries`, Tools #63–#65, `#48`, with `IObjectManager` `remove_pou` fallback bypassing CODESYS `ScriptPouObjectList.remove` reference-equality bug, save/reopen persistence, and `0` compile errors). Previously in **v1.12.0**, we added **`SECURITY.md` & opt-in read-only mode** (`CODESYS_MCP_READONLY=1`, `#41`), **auto-detecting CODESYS launcher & desktop shortcut generator** (`run_codesys_mcp.ps1`, `#43`, officially tested on `3.5.20` & `3.5.22`), **modular Visu refactor** (`#45`: 4 cohesive `CodesysOperations.Visu.*.cs` partial files), and **`configure_webvisu` (Tool #61) + preventive Visu diagnostics** (`#42`). On `CODESYS 3.5.22.20` + `CODESYS Control Win V3 x64` SoftPLC, `configure_webvisu` was live-verified switching `StartVisu` (`VisuCounter` ↔ `VisuControlsShowcase`) with real `webvisu.cfg.json` updates, headless WebVisu rendering, online re-download hints, and `0` compile errors; all 3 preventive warnings (`[duplicate-invisible]`, `[empty-group]`, `[unconfigured-webbrowser]`) were verified on both `create_visualization` and live `edit_visualization` reads. Verified by **233 C# unit & dual-version `3.5.20.50` / `3.5.22.20` real-DLL contract tests + 19 Python tests**. Previously in **v1.11.1**, we completed **full 57/57 (100%) real-PLC variable binding & SoftPLC/WebVisu runtime verification** (`#40`) across all native CODESYS Visu controls: every `VisuFb*` control now has an explicit PLC-bound test spec passing create/edit/compile (`0 warnings`, `0 compile errors`), compiles simultaneously in a single project (`0 errors`), runs on `CODESYS Control Win V3 x64` SoftPLC (`RUN`, `isException=False`), and **55/57** render cleanly live in multi-page headless WebVisu inspection (with documented runtime caveats for empty `VisuFbGroup` requiring child elements and unconfigured `VisuFbWebBrowser` requiring a target URL). Builds on **v1.11.0**, where native CODESYS Visu support reached **57/57 (100%) READY** (`0 NEEDS_CONFIG`, `0 FAIL` on `CODESYS 3.5.22.20`) with declarative **manager-backed controls** (`#34`: `alarm_banner`/`VisuFbElemAlarmBanner`, `alarm_table`/`VisuFbElemAlarmTable`, `runtime_trace`/`VisuFbElemRuntimeTrace`, and `trend`/`VisuFbElemTrend`). When placed via `create_visualization` or `edit_visualization`, the plugin automatically provisions `AlarmConfiguration` + `AlarmGroup` (with `DigitalObservation.Expression`, `SetAlarmClass`, and separate companion `TextList` `IMetaObject` commit so alarm messages render live in WebVisu), configures `ElementPacketBundle` (`ITraceMgrPacket` with `TaskName`, `TraceMgrVariables`, and `PacketFlags = Completet | Autostart`), and creates/updates matching `TrendRecordingManager` / `TrendRecordingObject` entries outside `begin_modify/end_modify` while pairing every `GetObjectToModify` with `SetObject` commit. Release tooling (`sync_to_public.ps1`) also gains `-TargetBranch` (defaulting to `master`). Builds on **v1.10.3** (`#35`: `Table`/`ComboBoxArray`/`Histogram`/`XYChart`, `ResolveDefaultXyYAxisName`, online session/dialog resilience), **v1.10.2** (GitHub Releases update check), **v1.10.1** (actionable `hints`, 60/60 MCP `annotations`, LOD-0 `get_project_info`), **v1.10.0** (`initialize.instructions`, native vertex shapes, raw `VisuFb*` passthrough), and **v1.9.0** (`edit_visualization`, `reload_plugin`, dialog navigation, `Colors` auto-routing) tracked across **8 functional categories**.

| Functional Category | Tools | `3.5.20.50` (`CODESYS V3.5 SP20 Patch 5`) | `3.5.22.20` (`CODESYS V3.5 SP22 Patch 2`) |
| :--- | :---: | :---: | :---: |
| 1. Project Management & Navigation | 13 | PASS (12/13 offline; 1 online skip*) | PASS (13/13, 100%) |
| 2. Code Editing, Search & Mirror | 9 | PASS (9/9, 100%) | PASS (9/9, 100%) |
| 3. Compilation & IDE Messages | 4 | PASS (4/4, 100%) | PASS (4/4, 100%) |
| 4. Online Connection & PLC Control | 5 | PASS (1/5; 4 online skip*) | PASS (5/5, 100%) |
| 5. Variable I/O, Primitives & Structs | 9 | SKIP (0/9*) | PASS (9/9, 100%) |
| 6. Real-time Trace Engine | 4 | PASS (4/4, 100%) | PASS (4/4, 100%) |
| 7. Logging & Diagnostics | 5 | PASS (4/5 offline; 1 online skip*) | PASS (5/5, 100%) |
| 8. IDE UI Indicator, Multi-Instance, Visu & Hot-Reload | 10 | PASS (10/10, 100%) | PASS (10/10, 100%) |
| **Total** | **59** | **PASS (44/44 Offline/IDE, 0 failed*)** | **PASS (59/59, 100% — 0 skipped, 0 failed)** |

> Verified end-to-end on `CODESYS 3.5.22.20` with `CODESYS Control Win V3 x64` SoftPLC online (`59/59 PASS`). On `CODESYS 3.5.20.50`, all `44/44` Offline/IDE/Visu/Hot-Reload tools passed plus dual-version Real-DLL contract tests (`*`15 online SoftPLC tools were previously verified 15/15 PASS on SP20 SoftPLC and skipped in the SP22-host run because no SP20 SoftPLC gateway was active).

### Run Manual Stdio Demonstration
While CODESYS is running (either via IDE or headless), run the automated test:
```powershell
python test_cli_stdio.py
```

### Create Release Package
Generate a distributable zip archive in `dist/`:
```powershell
powershell -ExecutionPolicy Bypass -File package_release.ps1
```

---

## 📄 License

MIT + NO CLAUDE License (MITNC-1.0). See [LICENSE](LICENSE) for details.
