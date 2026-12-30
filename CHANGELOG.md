# Changelog

All notable changes to the `codesys-mcp-plugin` (CODESYS Native C# Stdio MCP Server) project will be documented in this file.

## [1.20.1] - 2026-12-30

### Added
- **Prebuilt LibDoc HTML / `doc.lmd` Installation (`CodesysOperations.Library.LibDoc.cs`, #71)**:
  - Added optional `libdoc_path` parameter to **`install_library`** accepting either a prebuilt LibDoc HTML folder (`manifest.json` / `index.html` / `*.html`, or culture subfolders such as `Default\manifest.json`) or a `.lmd`/`.zip` archive (e.g. `doc.lmd`).
  - Auto-detects single-culture (`<Version>\Default\`) vs multi-culture (`<Version>\Default\`, `<Version>\en\`, ...) layouts, resolves LibDoc root via `_3S.CoDeSys.LibManObject.DocumentationProvider.RepositoryLocation` (fallback `C:\ProgramData\CODESYS\LibDoc`), enforces Zip Slip path-traversal protection and `overwrite` semantics via atomic sibling staging swap, and preserves 100% backward compatibility when omitted (`libDoc: null`).
  - Backed by 8 unit & isolated dual-`AppDomain` (`3.5.20.50` / `3.5.22.20`) real-DLL contract tests (`CodesysMcpTests/LibDocInstallTests.cs`).

Total registered MCP tools: **89** (32 read-only, plus conditional read-only on `configure_softmotion`, `manage_softplc`, `manage_library_download_servers`, and `download_missing_libraries`). Automated test suite: **347 C# + 25 Python PASS**.

## [1.20.0] - 2026-12-30

### Added
- **Environment Credential Fallback for `plc_login` (`CodesysMcpCli/Program.cs`, `CodesysOnlineHelper.cs`, #68)**:
  - `CodesysMcpCli` forwards `CODESYS_DEVICE_USER` / `CODESYS_DEVICE_PASSWORD` from the client process environment into outgoing `plc_login` calls when omitted (explicit arguments always override; credentials are never logged).
  - Updated `ResolveDeviceCredentials` for per-field env fallback (explicit `username` + omitted `password` falls back to `CODESYS_DEVICE_PASSWORD`, and vice versa; explicit `""` password overrides env).
- **Recursive Struct & Array Snapshot Read (`CodesysOnlineHelper.ReadStruct.cs`, #66)**:
  - Upgraded **`read_struct`** with a 3-tier schema resolver: (1) official CODESYS Compiler LanguageModel (`compiler_lm`, explicit-interface reflection + `UserdefType.GetSignature` / `IScope.FindSignature` fallback), (2) project DUT declaration AST (`dut_ast`, `STRUCT [EXTENDS ...]`, nested DUTs, 1D/multi-D `ARRAY`, constant bounds, cycle detection), and (3) `direct_tuple` / `explicit_members` fallback.
  - Added `recursive` (default `true`), `max_depth` (`1..16`, default `6`), `max_elements` (`1..2000`, default `500`), `max_array_length` (`1..1000`, default `64`), chunked batch reads (`256` leaves per `read_values` call), and truncation metadata (`truncated`, `truncationReasons`, `truncatedPaths`, `leafCount`, `elapsedMs`, `schemaSource`).
  - Backed by unit tests and isolated dual-`AppDomain` (`3.5.20.50` / `3.5.22.20`) real-DLL contract test (`CodesysMcpTests/ReadStructRecursiveTests.cs`).
- **Static Visualization Layout Lint (`CodesysOperations.Visu.Lint.cs`, #67)**:
  - Added optional `lint=true`, `canvas_width`, `canvas_height`, `include_demo_watermark_zone`, and `reserved_zones` to **`inspect_visu_bindings`**, **`create_visualization`**, and **`edit_visualization`**.
  - Reports structured `layoutLint` warnings for `out_of_bounds`, `overlaps` (excluding intentional container/background frames and zero-area lines), and `reserved_zones` (including the top-right `220x48` `softplc_demo_watermark` preset).
- **Built-in WebVisu CDP Automation (`WebVisuInteractionHelper.cs`, Tool #89, #65)**:
  - Added **`interact_webvisu`** (Tool #89, `DestructiveTools` / blocked in Read-Only Mode) executing ordered pipelines (`click_logical`, `click_element` by `element_id` / `element_name` / `element_text`, `wait_ms`, `screenshot`) via headless Edge/Chrome CDP with automatic `#cdsRoot` isotropic scaling (exact aspect, letterbox, and pillarbox viewports).

Total registered MCP tools: **89** (32 read-only, plus conditional read-only on `configure_softmotion`, `manage_softplc`, `manage_library_download_servers`, and `download_missing_libraries`). Automated test suite: **339 C# + 25 Python PASS**.

## [1.19.0] - 2026-12-30

### Added
- **Headless Project Archive Packaging (`CodesysOperations.Archive.cs`, Tools #85–#86, #69)**:
  - Added **`save_project_archive`** (Tool #85): uses official `IScriptProject8.save_archive` with `IScriptDriverProjects2.ArchiveCategories` (`ScriptProjectArchiveCategories` fallback) and supports `include_categories`, `exclude_categories`, `comment`, `additional_files`, and `save_before_archive`.
  - Added **`extract_project_archive`** (Tool #86): defaults to fast ZIP extraction (`install_bundled_items=false`, skips `{guid}/...` repository payloads, includes ZIP path-traversal guard) followed by `Projects.open(...)`. Opt-in `install_bundled_items=true` invokes `IScriptProjects.open_archive` for clean machines.
  - Backed by unit tests and isolated dual-`AppDomain` (`3.5.20.50` / `3.5.22.20`) real-DLL contract test (`CodesysMcpTests/ProjectArchiveTests.cs`).
- **Project File Lock Pre-check & Active MCP Pipe Discovery (`ProjectLockHelper.cs`, `InstanceRegistry.cs`, `CodesysMcpCli`, #64)**:
  - Added non-intrusive `.~u` lock file parsing, same-instance re-open guard (idempotent return instead of self-lock modal dialog), `InstanceRegistry` cross-check, and OS file lock sharing-violation detection in **`open_project`** (with optional `ignore_lock=false`). Dead-PID stale locks are allowed automatically.
  - Enhanced **`list_codesys_instances`** and CLI (`--list-instances` / `--discover-pipes`) with live `\\.\pipe\codesys_mcp_pipe*` OS pipe enumeration, `pipeReachable`, `discoveredFromPipeScan`, `isLoggedIn`, and `plcApplicationState`.
- **Custom Project Information Properties (`CodesysOperations.Library.cs`, #70)**:
  - Added optional `properties` object parameter to **`create_library_project`** and **`set_project_info`** backed by official `IScriptProjectInfoObject.values` (`IDictionary<string, object>`), supporting plain `string`/`bool`/`int`, `null` removal, typed `{"type": "string|bool|int|version", "value": ...}` descriptors, and automatic `System.Version` parsing for `CompiledLibraryCompatibilityVersion` / `Version` (e.g. `DocFormat="reStructuredText"`, `Placeholder`, `IsEndUserLibrary`).
  - Exposed custom properties in **`get_project_info`** (`projectMetadata.properties`).
- **Library Download Servers & Missing Library Download (`CodesysOperations.LibraryDownload.cs`, Tools #87–#88, #63)**:
  - Added **`manage_library_download_servers`** (Tool #87): manages `LibraryDownloadOptionsHelper` (`list`, `add`, `remove`, `enable`, `disable`); `action="list"` is allowed in Read-Only Mode.
  - Added **`download_missing_libraries`** (Tool #88): unwraps `ScriptLibManObject.GetReadable()`, detects missing libraries via `LibManObject.CollectUnavailableLibraries()`, and invokes `LibraryDownloadManager.Download(ILibraryDownloadItem[], IProgressCallback)` headlessly via a dynamic `RealProxy` progress callback (`dry_run=true` allowed in Read-Only Mode).
  - Backed by unit tests and isolated dual-`AppDomain` (`3.5.20.50` / `3.5.22.20`) real-DLL contract test (`CodesysMcpTests/LibraryDownloadTests.cs`).

Total registered MCP tools: **88** (32 read-only, plus conditional read-only on `configure_softmotion`, `manage_softplc`, `manage_library_download_servers`, and `download_missing_libraries`). Automated test suite: **322 C# + 24 Python PASS**.

## [1.18.0] - 2026-12-29

### Added
- **Device Gateway & Active Communication Path Automation (`CodesysOnlineHelper.Gateway.cs`, Tools #83–#84, #62)**:
  - Added read-only **`get_device_gateway(device_name?, scan_network=false, gateway?)`** (Tool #83): inspects `currentPath` via `get_device_communication_settings()`, lists configured CODESYS gateways, returns cached scan results by default (`scan_network=true` runs live `perform_network_scan()`), and validates that `gatewayGuid` matches a locally configured gateway (catching stale template GUIDs from `Standard.project`).
  - Added idempotent write **`set_device_gateway(device_name?, gateway?, ip_address="127.0.0.1", port?, address?, target_device_name?, create_gateway_if_missing=true, save=false)`** (Tool #84): binds a device's active communication path by IP address, logical address, or scanned device name, automatically creating local `Gateway-1` (`localhost:1217`) if missing.
  - Added optional `configure_local_gateway` to **`create_project`** (defaults to `true` for `control_win_x64` and `control_win_x86` presets, best-effort non-fatal auto-binding before `proj.save()`).
  - Added `IsGatewayNotConfiguredMessage` fast-fail (EN/ZH/DE) and actionable `[GatewayHint]` in **`plc_login`**.
  - Added unit tests and isolated dual-`AppDomain` (`3.5.20.50` / `3.5.22.20`) real-DLL contract test (`TestCodesysGatewayAndDeviceCommContractIfInstalled`).

### Fixed
- **Visualization Native Creation Primary-Thread Timeout & Fallback Diagnostics (`CodesysOperations.Visu.Edit.cs`, `CodesysOperations.Visu.Core.cs`, #61)**:
  - Scaled `RunOnPrimaryThread` timeout via `ComputeVisuOperationTimeoutMs(itemCount)` (`60s + 1.5s/item`, clamped `[60s, 300s]`) and raised `ExportVisuXml` / `ImportVisuXml` timeouts from `30s` to `120s`.
  - Skipped XML fallback on `TimeoutException` to prevent concurrent UI-thread writes or misleading `.library` `POUs` container errors, and preserved the original `nativeFallbackReason` when XML fallback fails.

Total registered MCP tools: **84** (32 read-only, plus conditional read-only `status` on `configure_softmotion` and `manage_softplc`). Automated test suite: **303 C# + 24 Python PASS**.

## [1.17.0] - 2026-12-27

### Added
- **Native CODESYS Project Compare Integration (`CodesysOperations.ProjectCompare.cs`, Tools #80–#81, #59)**:
  - Maintained a rolling baseline snapshot at `<project_dir>\.cds_mcp\snapshots\baseline.project` updated atomically on `create_project`, `open_project`, and `save_project` (lazy auto-seeded from disk on first compare call if missing).
  - Added read-only **`compare_project_summary`** (Tool #80): invokes native `ScriptProject.compare_to` against a temp copy of the baseline to return structured object-level diffs (`added`, `deleted`, `content_changed`, `folder_changed`, `access_rights_changed`, `properties_changed`, `renamed`) without locking `baseline.project`.
  - Added **`compare_project_in_ide(action="open"|"close")`** (Tool #81): launches native CODESYS `ProjectCompareCommand` (`{2ACA1CFD-C5B0-420f-904E-96EE3754D8F4}`, `FILE` batch mode) on a staged copy of baseline, skips cleanly when projects are equal to avoid modal dialogs, and closes open `ProjectCompare` views via `IFrame.GetViews()` / `IFrame.CloseView(IView)` so edits can resume cleanly.
  - Added unit tests and isolated dual-`AppDomain` (`3.5.20.50` / `3.5.22.20`) real-DLL contract verification (`CodesysMcpTests/ProjectCompareTests.cs`).
- **Project-Wide Git Change Tracking & Deterministic Metadata Mirror (`ProjectMetadataHelper.cs`, `CodesysOperations.ProjectChanges.cs`, Tool #82, #60)**:
  - Extended the existing `.cds_mcp/src/` single Git mirror with deterministic, LF-normalized, sorted-key JSON snapshots under `_meta/` (`tasks.json`, `libraries.json`, `devices.json`, `visu/<Name>.json`) with content-diff guards and stale `.json` pruning (never touching `.st` files).
  - Added pure read-only **`get_project_changes(scope="working_tree"|"since_last_save"|"commit", base_ref=null, include_diff=true, max_diff_lines=400)`** (Tool #82): merges unsaved live ST editor buffers (`SynEdControl.Buffer`), current `.st` sources, and live `_meta/*.json` against Git `HEAD` (or `base_ref`) with zero disk writes.
  - Added unit and temp-Git-repo integration tests (`CodesysMcpTests/ProjectChangesTests.cs`).

Total registered MCP tools: **82** (31 read-only, plus conditional read-only `status` on `configure_softmotion` and `manage_softplc`). Automated test suite: **297 C# + 24 Python PASS**.

## [1.16.0] - 2026-12-27

### Added
- **Local SoftPLC Lifecycle Tool (`SoftPlcManager.cs`, Tool #79, #58)**:
  - Added `manage_softplc(action="status"|"start"|"stop"|"restart", version="auto"|"3.5.22"|"3.5.20", exe_path=null, wait_ready_ms=8000)` to inspect and restart local user-mode `CODESYS Control Win V3` (`CODESYSControlService.exe -d`, no UAC/admin required) after 2-hour demo expiration.
  - Allowed `manage_softplc(action="status")` in Read-Only Mode (`start`/`stop`/`restart` remain blocked).
  - Marshaled online logout onto CODESYS's STA UI thread via `CodesysOnlineHelper.PlcLogout()` before stopping the process to prevent cross-thread WinForms `DragDrop` errors.
  - Added locale-independent `sc.exe query` state parsing (`STATE`/`状态`/`ZUSTAND`) and `[SoftPlcHint]` in `plc_login` disconnect errors (`No connection to the device`).
  - Added `CodesysMcpTests/SoftPlcManagerTests.cs` and updated tool count assertions to **79**.

### Fixed
- **`plc_login` IDE Auth Cache Poisoning (`CodesysOnlineHelper.cs`, `DeviceLogonWatchdog.cs`, #57)**:
  - Stopped calling `online.set_default_credentials("admin", "")` when credentials come from `Source="Default"` (preserving existing IDE `CurrentProjectSession` credentials).
  - Added `ClearScriptOnlineCredentials` (`clear_all_credentials()` + dispose/null `_onlineManagerSubscription`) executed in `PlcLogin` `finally` and `ClearSession()` so manual IDE **Online -> Login** is never intercepted after MCP login attempts.
  - Added `cancelLogonWithoutCredentials` mode in `DeviceLogonWatchdog` and matched `Device User Login` (SP22), `User Login`, `设备用户登录`, and `Gerätebenutzer` dialog titles alongside `Device User Logon`.
  - Added unit tests and isolated dual-`AppDomain` (`3.5.20.50` / `3.5.22.20`) real-DLL contract verification (`TestScriptOnlineCredentialsContractIfInstalled`).

### Changed
- **README E2E Compatibility & Reliability Matrix Redesign (`README.md`, `README_zh.md`, #56)**:
  - Replaced the long multi-release prose wall with a scannable `v1.16.0` Current Baseline summary linking to `CHANGELOG.md`, and reconciled the category matrix from stale `59` tools to all **79** registered MCP tools.

Total registered MCP tools: **79** (29 read-only, plus conditional read-only `status` on `configure_softmotion` and `manage_softplc`). Automated test suite: **284 C# + 24 Python PASS**.

## [1.15.2] - 2026-12-27

### Added
- **Visu Numeric CLR Coercion, Safe `Scale.*` Ordering & Native Subfolder Creation (`CodesysOperations.Visu.*.cs`, #55)**:
  - **Numeric CLR Coercion (`TrySetVisuProperty` / `CoerceVisuPropertyValue`)**: Reads the target property's runtime CLR type via `get_property(path)` before writing numeric values and converts using `CultureInfo.InvariantCulture` (falling back to `System.Single` for `Scale.Main scale`, `Scale.Subscale`, `Scale.Scale start`, and `Scale.Scale end`). String expressions are passed through untouched.
  - **Safe `Scale.*` Property Ordering (`OrderVisuProperties`)**: Applied in both `AddVisuControlElement` and `EditVisualization(update)` so `Scale.Scale start` / `Scale.Scale end` are written first, followed by `Scale.Main scale` before `Scale.Subscale` (automatically flipping to `Subscale` before `Main scale` when lowering `Main scale` below the current `Subscale`), preventing CODESYS modal validation dialogs and `Specified cast is not valid` language-model errors.
  - **First-Time Subfolder Native Creation (`TryCreateVisualizationNative`)**: When a target folder does not expose `IScriptVisualObjectContainer`, walks up `IScriptObject.parent` to create the Visualization on the nearest container ancestor (or active `Application`) and moves it into the target folder via `IScriptObject.move`.
  - Added `TestCoerceVisuPropertyValue` and `TestOrderVisuProperties` unit tests in `CodesysMcpTests/VisuHelperTests.cs`.

Total registered MCP tools: **78** (29 read-only). Automated test suite: **275 C# + 24 Python PASS**.

## [1.15.1] - 2026-12-26

### Added
- **Parameterized Library Visualization Frames & `.library` `POUs` Pool Support (`CodesysOperations.Visu.*.cs`, #54)**:
  - **`interface_declaration` (`create_visualization`, `edit_visualization`)**: Writes normalized IEC Visualization Interface declarations (`VAR_IN_OUT` / `VAR_INPUT ... END_VAR`) into `IVisualObject.Interface` (`ITextDocument.Text`), ensures `FrameInterfaceConfiguration` exists via `IVisualObject9.CreateFrameInterfaceConfiguration()`, and invokes `UpdateLanguageModel()`.
  - **`frame_reference_parameters` (`create_visualization`, `edit_visualization`)**: Binds parameters on `VisuFbFrame` controls via `IScriptVisualFrameReference.set_parameter(param, value)` while keeping existing `frame_references: [...]` callers 100% backward-compatible. Supports case-insensitive exact match, library-qualified suffix fallback (e.g., `PlcUnit.Visu_PlcUnitPanel` -> `Visu_PlcUnitPanel`), and warnings on unmatched keys.
  - **`interfaceDeclaration` Read-Back**: `inspect_visu_bindings`, `create_visualization`, and `edit_visualization` return `interfaceDeclaration` (via `TextBlobForSerialisation` XML extraction or `GetReadable().Interface.Text`).
  - **`.library` `POUs` Pool Safety**: `TryCreateVisualizationNative` and `ImportVisuXml` fall back to `CodesysContext.PrimaryProjectExtended` when no `Application` node exists; `BuildNativeVisuXml` emits `TextBlobForSerialisation` and `POUs/` pool paths.
  - Added unit tests and isolated per-install `AppDomain` real-DLL contract verification (`TestVisuFrameAndInterfaceRealDllContractIfInstalled`) covering both `CODESYS 3.5.20.50` (`SDV=4.7.0.0`, `VO=4.7.0.0`) and `CODESYS 3.5.22.20` (`SDV=4.9.1.0`, `VO=4.9.1.0`).

Total registered MCP tools: **78** (29 read-only). Automated test suite: **273 C# + 24 Python PASS**.

## [1.15.0] - 2026-12-26

### Added
- **Device Tree & SoftMotion Automation MCP Tools (`CodesysOperations.Device.cs`, Tools #74–#78, #53)**:
  - **`configure_softmotion`**: Inspects, enables, or disables SoftMotion on a PLC device node (`action="status" | "enable" | "disable"`, `device_name?: "Device"`). Uses `ScriptSoftMotionPLCSettingsProvider` on CODESYS V3.5 SP22+ with automatic fallback to `SoftMotionPLCSettings` + `CH` on V3.5 SP20; filters `int.MaxValue` uncompiled SoftMotion metrics sentinels; allows `action="status"` in read-only mode and enforces offline guards on `enable`/`disable`.
  - **`add_device`**: Adds a child device under a parent node (e.g. `SoftMotion General Axis Pool` → `SM_Drive_Virtual`, `type=1024, id="FFFF 0001"`). Auto-resolves the latest installed device description version via `CodesysContext.ResolveDeviceRepository()` when `version` is omitted or `"*"`, stays idempotent when `overwrite=false`, and enforces offline guards.
  - **`remove_device`**: Removes a child device node (prefers `IScriptObject.remove()`, falls back to `IScriptDeviceObject.unplug()` for slot devices), protects the root PLC device unless `confirm_root=true`, and enforces offline guards.
  - **`get_device_parameters`**: Read-only parameter inspection enumerating **both** `IScriptDeviceObject3.device_parameters` and `IScriptDeviceConnector.host_parameters` (covering `SM_Drive_Virtual`'s `AXIS_REF` parameters on connector 0) plus nested `IScriptCompoundDataElement` sub-elements, with case-insensitive substring filtering.
  - **`set_device_parameters`**: Fail-fast two-phase parameter updates supporting qualified compound paths, `<SectionPrefix>.<ParamName>` (e.g. `AXIS_REF.fSWLimitPositive` matching `AXIS_REF: Standard`), top-level numeric parameter IDs, and unique leaf names, enforcing `offline_access_rights` with read-back verification and online-state guards.
  - Added `DeviceAndSoftMotionTests` unit tests and isolated per-install `AppDomain` real-DLL contract verification across `CODESYS 3.5.20.50` (`DeviceObjectDrv=4.1.0.0`, `SoftMotionDrv=4.17.0.0`) and `CODESYS 3.5.22.20` (`DeviceObjectDrv=4.2.0.0`, `SoftMotionDrv=4.20.2.0`).

### Fixed
- **Stale Message GUID Guard (`CodesysOperations.Compiler.cs`)**: Wrapped `scriptMsg.@object` and `scriptMsg.position_text` reads inside `try/catch` in `CollectCompilerMessages` so stale object GUIDs left in CODESYS message storage across project switches do not abort compiler diagnostic collection.

Total registered MCP tools: **78** (29 read-only). Automated test suite: **269 C# + 24 Python PASS**.

## [1.14.1] - 2026-12-26

### Added
- **APInstaller `AdditionalFolders` Profile Discovery & `--additionalfolder` Support (`run_codesys_mcp.ps1`, #52)**:
  - Added `Get-ProfileCandidatesFromDir` and `Resolve-DefaultAdditionalFolder` to auto-detect `CODESYS\AdditionalFolders\Default\Profiles` (and single or deterministic fallback custom `AdditionalFolders\*` subdirectories) while omitting `--additionalfolder` on classic `CODESYS\Profiles`-only installations.
  - Updated `Get-DefaultProfileForInstall` to scan `<AdditionalFolder>\Profiles` first, falling back to `CODESYS\Profiles` and version-string inference.
  - Added explicit `-AdditionalFolder` parameter (accepting a short folder name under `CODESYS\AdditionalFolders\<name>` or a full/relative directory path, failing closed with `exit 1` if missing) with automatic default profile re-resolution when `-Profile` is not specified.
  - Emits `--additionalfolder="<path>"` consistently across `-DryRun`, `-CreateDesktopShortcut` (BOM-free `.bat`), and `Start-Process`, matching official CODESYS V3.5 SP20/SP22 Start Menu shortcuts.
  - Added 5 unit tests in `tests/test_run_codesys_mcp.py` (8 -> 13 tests); verified exact `-DryRun` parity on `CODESYS 3.5.20.50` & `3.5.22.20` and a headless `3.5.20.50 --noUI` smoke launch.

Total registered MCP tools: **73** (28 read-only). Automated test suite: **264 C# + 24 Python PASS**.

## [1.14.0] - 2026-12-25

### Added
- **Full CODESYS Library Lifecycle MCP Tools (`CodesysOperations.Library.cs`, Tools #66–#73, #51)**:
  - **`create_library_project`**: Creates a new `.library` project without a `Device` node (`template="empty" | "standard"`), initializes `Project Information` metadata (`company`, `title`, `version`, `default_namespace`, `author`, `description`, `released`), and auto-provisions both `Project Information` and `Library Manager` even on empty templates.
  - **`set_project_info`**: Updates and validates `Project Information` metadata (2–4 segment `version` normalization and IEC 61131-3 `default_namespace` validation), auto-creating the `Project Information` node when missing.
  - **`check_all_pool_objects`**: Runs `IScriptProject5.check_all_pool_objects()` to compile/validate all POUs, DUTs, GVLs, and interfaces in the library pool and returns `CompileResult`.
  - **`save_compiled_library`**: Validates metadata completeness, optionally checks all pool objects (aborting on errors), saves the source `.library`, and exports a `.compiled-library` via `IScriptProject5.save_as_compiled_library()`.
  - **`install_library`**: Installs a `.library` or `.compiled-library` into a local repository (priority: editable `User` → first editable → `System` fallback); when `file_path` is omitted on an open `.library`, performs check → export `.compiled-library` → install in one step.
  - **`uninstall_library`**: Uninstalls a managed library from local repositories (`User` → editable → `System`), failing closed on ambiguous matches without `version`/`company`/`repository` disambiguation.
  - **`add_library` & `remove_library`**: Idempotently add (managed library or placeholder) and remove references on either Application or project-level (`POUs`) `Library Manager` (`scope="auto" | "application" | "project"`), with auto-creation of `Library Manager` on add and online-state guards on `application` scope.
- **Zero-Restart Hot-Reload `ILibManager` Resolution & Metadata Enrichment**:
  - Added three-tier `CodesysContext.ResolveLibraryManager()` (`AppDomain` cache → dynamic `ScriptDriverLibManObject.LibManager(IScriptExecutor)` → `APEnvironment.ManagedLibraryMgr` adapter) so repository operations work immediately after `reload_plugin` without restarting CODESYS.
  - Updated `codesys_mcp_session.py` to inject `librarymanager` into `AppDomain` and allow `.library` files in startup auto-open arguments; enriched `get_project_info` (`isLibrary`, `projectMetadata`) and `list_libraries` (`scope="auto" | "application" | "project"`).

### Fixed
- **`.library` Compatibility Fixes (`CODESYS 3.5.22.20` Real-DLL Verified)**:
  - Added `SafeGetActiveApplication(proj)` across `CodesysOperations.cs`, `CodesysOperations.ProjectConfig.cs`, and `CodesysOperations.Visu.Managers.cs` to avoid `ScriptObjects need a non-empty Guid!` exceptions thrown by `ScriptProject.get_active_application()` on `.library` projects.
  - Added `IsLibraryProject(proj)` (`proj.library || path ends with .library/.compiled-library`), since `IProject.Library` returns `false` on opened `.library` files (including `CODESYS_Template.library`) in CODESYS 3.5.22.20.
  - Fixed mixed-separator splitting in `FindObjectByName` (e.g. `Core/FB_Foo.Method`), `PrimaryProjectExtended` fallback in `WritePou`/`CreateInterface`, and direct object readback in `CreateMethod`; added clear `compile_project` guidance redirecting `.library` projects to `check_all_pool_objects()`.

Total registered MCP tools: **73** (28 read-only). Automated test suite: **264 C# + 19 Python PASS**.

## [1.13.3] - 2026-12-25

### Added
- **Project-Level POUs Pool Support (`POUs` / `POUs/<Folder>`, #50)**:
  - Added `IsPouPoolRootPath`, `NormalizeApplicationSubPath`, `FindDirectChild`, `FindObjectInPouPool`, and `CreateFolderUnderContainer` in `CodesysOperations.Pou.cs` and integrated `POUs/...` resolution into `FindObjectByName` (`CodesysOperations.cs`).
  - Updated `create_folder`, `move_pou`, `write_pou`, `create_interface`, and `EnsureFolderPath` to target the real CODESYS project-level POUs view (`IScriptProject6.create_folder` for top-level POUs folders, `IScriptObject3.create_folder` for nested subfolders, `IScriptObject.move(IExtendedObject<IScriptProject>, int)` for moves to `POUs` root, and `IScriptIecLanguageObjectContainer` on `PrimaryProjectExtended`).
  - Normalized leading `Application/` prefixes in `EnsureFolderPath` so `Application/<Folder>` resolves cleanly instead of creating nested `Application/Application/<Folder>`, protected `"POUs"`, `"Taskkonfiguration"`, `"Visualization Manager"`, and `"Project Settings"` from accidental moves/renames, cleared in-memory `.st` mirror hashes on cross-tree moves (`DeleteMirrorPathIfExists`), updated MCP schemas, and added unit + dual-version `3.5.20.50` / `3.5.22.20` real-DLL contract tests (`TestPouPoolScriptProjectContractIfInstalled`).

Total registered MCP tools: **65** (28 read-only). Automated test suite: **257 C# + 19 Python PASS**.

## [1.13.2] - 2026-12-25

### Fixed
- **`plc_login` Authentication Fast-Fail & Modal Freeze Prevention (`CodesysOnlineHelper.cs`, `DeviceLogonWatchdog.cs`, #49)**:
  - Added multilingual (`en` / `zh-CHS` / `de`) authentication failure detection (`IsAuthenticationFailureMessage`, verified against real `OnlineManager.plugin.dll` resources across CODESYS `3.5.20.50` & `3.5.22.20`) so `plc_login` fast-fails and skips session rebuild / UI-native `rawApp.Login(false)` fallback on credential errors, returning structured `[AuthHint]` guidance without leaking password values.
  - Extended `DeviceLogonWatchdog` modal inspection (`IsInspectableModalDialog`) to cover `#32770`, `Device User Logon`, and exact `"CODESYS"` WinForms dialogs, added safe post-failure modal inspection/dismissal (`InspectAndDismissLoginErrorDialogs`, cancelling `Device User Logon` / multi-button fatal login errors and acknowledging single-button alerts), and added a bounded cancellable 1.5s post-failure background sweep (`StartPostFailureErrorSweep`) to catch asynchronously posted error dialogs while appending `[ModalDialogs]` to the MCP error response.

Total registered MCP tools: **65** (28 read-only). Automated test suite: **254 C# + 19 Python PASS**.

## [1.13.1] - 2026-12-25

### Fixed
- **Public Repository Source Tree Build Cleanup**: Removed the stale `CodesysMcp/CodesysOperations.Visu.cs` left over in the public repository after the `#45` modular Visu split so building from public source compiles cleanly with `0` errors.
- **Release Sync Cleanup & Compile Gate (`sync_to_public.ps1`, `check_public_gate.ps1`)**: Cleared tracked files from the base branch (`git rm -rf --quiet .`) before checking out `development` during squash sync so removed/renamed files propagate cleanly, and removed `-SkipBuild` from Gate 3/3 in `check_public_gate.ps1` (restoring clean tracked `bin/Release` state in `finally`) so release builds are genuinely compiled before pushing.
- **CI-Gated Public Release & `master` Merge Pipeline**: Upgraded `sync_to_public.ps1` to require passing Private GitHub Actions CI before syncing and merge into `public/master` via Pull Request (`release-sync -> master`) only after Public CI (`Public Repository Leak Check` + `Build & Test (Windows)`) passes; upgraded `publish_release.ps1` to verify `public/master` `VERSION` and green CI before creating a Public GitHub Release (with GitHub Branch Protection enabled on `public/master`).
- **Windows CI Short-Path Test Normalization (`tests/test_run_codesys_mcp.py`)**: Normalized temporary directory paths via `GetLongPathNameW` (with `os.path.realpath` fallback) to eliminate Windows 8.3 short-path (`RUNNER~1` vs `runneradmin`) assertion failures on GitHub Actions `windows-latest`.

Total registered MCP tools: **65** (28 read-only). Automated test suite: **247 C# + 19 Python PASS**.

## [1.13.0] - 2026-12-25

### Added
- **Online Boot Application on Active PLC (`create_boot_application`, #47)**:
  - Upgraded `create_boot_application` to default to `mode="online"` writing the boot project directly to the currently logged-in PLC via `IScriptOnlineApplication.create_boot_application()` (with native `IOnlineApplication3.CreateBootProject()` fallback under `DeviceLogonWatchdog`), while retaining `mode="offline"` file export (with optional `output_path`).
  - Returns structured `BootApplicationResult` (`applicationName`, `applicationState`, `isLoggedIn`, `invocationPath`, `outputPath`) and actionable `hints` when disconnected, missing a downloaded application, or missing an active project.
  - Added `TryExtractScriptObjectName` (unwrapping `IExtendedObject<IScriptObject>.BaseObject.get_name()`), tool aliases (`create_boot_project`, `save_boot_application`, `boot_application`), dual-version `3.5.20.50`/`3.5.22.20` real-DLL contract test, and live `CODESYS 3.5.22.20` SoftPLC verification (`Application.app` / `Application.crc`).
- **Optional Headless WebVisu Screenshot MCP Tool (`capture_webvisu_screenshot`, Tool #62, #44)**:
  - Added pure C# zero-dependency CDP screenshot engine (`CodesysMcp/WebVisuScreenshotHelper.cs`, `.NET 4.8` `ClientWebSocket` + `HttpWebRequest`, running off the CODESYS UI thread).
  - Registered as read-only (`readOnlyHint=true`, allowed under `CODESYS_MCP_READONLY=1`) with `http://`/`https://` URL validation, auto-detection of Edge/Chrome (`CODESYS_WEBVISU_BROWSER`, `CHROME_BIN`, `EDGE_BIN`, standard paths, `PATH`), 2.5s HTTP reachability pre-check, `#cdsRoot canvas[id^="cdsCanvas"]` readiness guard, guaranteed process/temp-profile cleanup, graceful degradation with actionable `hints`, and live `CODESYS 3.5.22.20` SoftPLC WebVisu verification.
- **Task Configuration & Library Manager Inspection & Management (`get_task_configuration`, `configure_task`, `list_libraries`, Tools #63–#65, #48)**:
  - Added `CodesysMcp/CodesysOperations.ProjectConfig.cs` with zero new compile-time dependencies (pure reflection over `IScriptTaskConfigObject`, `IScriptTaskObject`, `IScriptPouObjectCollection`, and `IScriptLibManObject2`, avoiding `CS0012` on `TaskConfig.dll` `KindOfTask`).
  - Added read-only `get_task_configuration` (localized node support such as `Taskkonfiguration`) and `list_libraries` (reads `IScriptLibManObject2.references` with recursive `get_dependencies()` dedup, `include_system`, `filter`, and `get_libraries(bool)` string fallback).
  - Added safe write `configure_task` (`create_if_missing`, cycle interval/unit parsing, priority `0..31`, task kind, idempotent `add_pou`, and `remove_pou` with writeable `IObjectManager` `TaskObject.POUs` fallback bypassing CODESYS `ScriptPouObjectList.remove` reference-equality bug); refuses edits while logged into a PLC.
  - Added dual-version `3.5.20.50`/`3.5.22.20` real-DLL contract tests and live `CODESYS 3.5.22.20` IDE E2E verification (save/close/reopen persistence and `0` compile errors before and after revert).

Total registered MCP tools: **65** (28 read-only). Automated test suite: **247 C# + 19 Python PASS** (dual-version `3.5.20.50` / `3.5.22.20` real-DLL contract tests included).

## [1.12.0] - 2026-12-25

### Added
- **Security Policy & Opt-In Read-Only Mode (`CODESYS_MCP_READONLY=1`, #41)**:
  - Added `SECURITY.md` (supported versions, private vulnerability reporting link, Named Pipe security, credential hygiene, and read-only guard usage) and included it in release archives.
  - Implemented fail-closed read-only mode in `McpServer` (`1`/`true`/`yes`/`on`): permits only `readOnlyHint=true` tools, blocks all mutating/hidden tools and `read_plc_logs(clear_after_read=true)` with structured `read_only_mode` errors + actionable `hints`, and advertises active state in `initialize.serverInfo.readOnlyMode`, `get_project_info.readOnlyMode`, and the IDE startup banner (`[READ-ONLY]`).
- **WebVisu Start-Page Configuration & Preventive Visu Diagnostics (`configure_webvisu`, Tool #61, #42)**:
  - Added `configure_webvisu` to read or update `WebVisu` / `TargetVisu` settings (`StartVisu`, `HtmFileName`, `LoginVisu`) via `IObjectManager` with strict `try/finally` write-lock release, target-page validation (`validate_target=true`), readback verification, and online re-download hints when logged into a PLC.
  - Enriched read-only `list_visualizations` (`readOnlyHint=true`) with `startVisualization` and `htmFileName` so read-only sessions can inspect the active start page.
  - Added non-blocking preventive `warnings` and `hints` in `create_visualization` and `edit_visualization` (both offline specs and live element reads) for: (a) duplicate `State variables.Invisible` across multiple controls (`[duplicate-invisible]`), (b) empty `VisuFbGroup` (`[empty-group]`, excluding `VisuFbGroupBox`), and (c) unconfigured `VisuFbWebBrowser` (`[unconfigured-webbrowser]`).
  - Live-verified end-to-end on `CODESYS 3.5.22.20` + `CODESYS Control Win V3 x64` SoftPLC (`webvisu.cfg.json` switching `VisuCounter` ↔ `VisuControlsShowcase`, headless WebVisu rendering, online re-download hint, and `0` compile errors).
- **Auto-Detecting Launcher & Desktop Shortcut Generator (#43)**:
  - Upgraded `run_codesys_mcp.ps1` (PowerShell 5.1 compatible) to auto-detect installed CODESYS versions and `.profile.xml` profiles instead of hardcoding `3.5.20.50`, distinguishing officially adapted & tested versions (`3.5.20` / `3.5.22`, **Verified**) from **Untested** `3.5.x` installs.
  - Added `-ListVersions`, `-Version` (exact/prefix/`SP20`), `-Profile`, `-DryRun`, and `-CreateDesktopShortcut` (generates BOM-free CRLF `.bat` launcher using `start ""`). Delegated `start_codesys_ide_with_mcp.bat` to `run_codesys_mcp.ps1 %*`.

### Changed
- **Modular Visu Refactor (#45)**:
  - Split `CodesysOperations.Visu.cs` (4,674 lines) with zero behavior change into 4 cohesive partial files: `CodesysOperations.Visu.Core.cs`, `CodesysOperations.Visu.Controls.cs`, `CodesysOperations.Visu.Managers.cs`, and `CodesysOperations.Visu.Edit.cs`, and synced `CodesysMcp.csproj`.

Total registered MCP tools: **61**. Automated test suite: **233 C# + 19 Python PASS** (dual-version `3.5.20.50` / `3.5.22.20` real-DLL contract tests included).

## [1.9.0] - 2026-12-22

### Added
- **Expanded Native Visu Controls, Frame Nesting & Multi-Page Navigation (#29)**:
  - Added friendly mappings via the universal `GenericVisualElem` engine for `meter`, `meter_90`, `meter_180`, `meter_360`, `potentiometer`, `potentiometer_360`, `spin_control`, `combo_box` / `combo_box_integer`, `combo_box_array`, `radio_button` / `radio_buttons`, `frame`, `table`, and `trend`.
  - Added `frame_references` support on `frame` controls via `IScriptVisualObject.create_frame_reference` and `IScriptVisualElement.set_frame_references`.
  - Added multi-page & dialog input actions to both `create_visualization` and `edit_visualization`: `change_visu` / `change_shown_visualization` (target screen or `"previous"`/`"next"`), `open_dialog`, and `close_dialog`.
  - Extended dual-version Real-DLL contract test (`3.5.20.50` & `3.5.22.20`) and live-verified all Wave 1 controls + `frame` + `change_visu` on `CODESYS 3.5.22.20` with zero warnings and zero compile errors (`table`/`trend` instantiate cleanly; require data-array / Trend-recording config in IDE to compile; `close_dialog` requires target marked as Dialog).

Total registered MCP tools: **60**. Automated test suite: **201 C# + 11 Python PASS**.

## [1.8.0] - 2026-12-22

### Added
- **Incremental Visualization Editing (`edit_visualization`, Tool #60, #30)**:
  - Read-only element inventory (`id`, `name`, `type`, `x`, `y`, `width`, `height`, `text`) when `operations` is omitted.
  - Atomic fail-fast pre-validation and incremental `add` / `update` / `delete` on existing Visualizations without full page rebuild, preserving untouched controls and manual layout.
  - Clean input-action replacement/clearing on `update` via `InputConfigurationImpl.SetInputActions(IInputEvent, IEnumerable<IInputAction>)` (verified on both `3.5.20.50` and `3.5.22.20` real DLLs).
- **Modal Dialog Diagnostics & Zero-Popup `CreateProject` / `OpenProject` (#31)**:
  - Surfaces blocking Win32 `#32770` modal dialogs in `RunOnPrimaryThread` timeout exceptions and `session_debug.log`.
  - Adds optional `confirmTextFilter` on `DeviceLogonWatchdog`, skips redundant `devExt.update` in `CreateProject` when device ID/version already match, and auto-confirms storage-format upgrade prompts in `OpenProject`.
- **Dual-Version E2E Reliability Matrix Refresh (#27)**:
  - Verified `CODESYS 3.5.22.20` at **59/59 PASS (0 SKIP, 0 FAIL)** with SoftPLC online and `CODESYS 3.5.20.50` at **44/44 Offline/IDE PASS (0 FAIL)** plus dual-version Real-DLL contract coverage.

Total registered MCP tools: **60**. Automated test suite: **201 C# + 11 Python PASS**.

## [1.7.0] - 2026-12-21

### Added
- **Zero-Restart In-Process Hot-Reload (`reload_plugin`, Tool #59, #26)**:
  - Reloads `CodesysMcp.dll` in-process without restarting the CODESYS IDE via delayed pipe teardown, byte-stream `Assembly.Load(byte[])`, and primary-UI-thread re-bootstrap.
  - Records source DLL path in `AppDomain` (`CodesysMcp_SourceDllPath`) and tracks `reloadGeneration` across consecutive reloads (guards empty `Assembly.Location` for byte-loaded assemblies).
- **Universal Native Visu Control Engine (#25)**:
  - Upgraded repository element instantiation in `create_visualization` to `GenericVisualElem` + `VisualElemInitDataWithRepository`, unlocking all 57 native CODESYS repository controls identically on both **CODESYS 3.5.20.50** (`v4.7.0.0`) and **CODESYS 3.5.22.20** (`v4.9.1.0`).
  - Added `label` -> `VisuFbLabel` mapping and collision-free `McpElem_` element naming.
  - Live E2E verified across 14 native control types with zero warnings and zero compile errors (`errorCount: 0, warningCount: 0`), and extended `TestScriptDriverVisualizationContractIfInstalled` for dual-version Real-DLL contract coverage.
- **First-Class Visu Colors & Auto-Routing**:
  - Added `toggle_color_variable`, `fill_color`, `frame_color`, `alarm_fill_color`, and `alarm_frame_color` supporting `rgb(...)`, `rgba(...)`, `#RRGGBB`, `16#AARRGGBB`, and PLC `DWORD` expressions.
  - Static RGB/Hex literals automatically route to `Colors.*` (`System.Drawing.Color`) for offline WYSIWYG preview (falling back to `Color variables.*`), while PLC expressions route to `Color variables.*`.

Total registered MCP tools: **59**. Automated test suite: **194 C# + 11 Python PASS**.

## [1.6.1] - 2026-12-20

### Added
- **Native CODESYS HMI Controls in `create_visualization`**:
  - Upgraded `create_visualization` from `Rectangle`-only XML stubs to real native CODESYS controls via runtime dynamic reflection of `ScriptDriverVisualization` and `VisualElemCreatorFactory` (no version-pinned references, works identically on both **CODESYS 3.5.20.50** `v4.7.0.0` and **CODESYS 3.5.22.20** `v4.9.1.0`, with automatic XML fallback):
    - `button` / `toggle_button` (`VisuFbElemButton`) with `action` (`toggle`, `tap`, `st_code`, `write_variable`, `none`) and `st_code` support.
    - `lamp` (`VisuFbElemLamp`), `push_switch`, `push_switch_led`, `rocker_switch`, `power_switch`, `rotary_switch`, `dip_switch`.
    - `label` / `textfield` / `display` (`VisuFbElemTextfield`), `bar_display`, `progress_bar`, `checkbox`, `slider`.
    - `rectangle`, `rounded_rectangle`, `ellipse`, plus `properties` dictionary overrides passed directly to `set_property(path, value)`.
- **ST Input Action Binding Extraction (`inspect_visu_bindings`)**:
  - Parses native `<Single Name="STSnippet" Type="string">` input action expressions on Buttons and extracts qualified IEC variable references.
- **Dual-Version Real-DLL Contract Test**:
  - Added `TestScriptDriverVisualizationContractIfInstalled` verifying `ScriptDriverVisualization.plugin.dll` and `VisualElem.plugin.dll` contracts on both `CODESYS 3.5.20.50` and `CODESYS 3.5.22.20`.

### Fixed
- **In-Place Visualization Overwrite**:
  - Overwriting an existing Visualization in `create_visualization` now reuses the existing `IScriptVisualObject` and clears `visual_element_list`, preventing `The object GUID '...' is not valid.` errors and preserving `WebVisu`/`TargetVisu` links.
- **Repository Element Wrapping & Internal Action Factory**:
  - Fixed `CreateRepositoryElement` to invoke `VisualElemCreatorFactory.CreateInstance` as an instance method and call `Wrap(rawElem)` after `AddElement` (which returns `void`), eliminating duplicate fallback `Rectangle` elements.
  - Fixed `ScriptInputActionFactory` instantiation using `Activator.CreateInstance(type, nonPublic: true)` for its internal constructor.
  - Updated XML fallback binding detection to recognize `button` and `textfield` types.

Total registered MCP tools: **58**. Automated test suite: **190 C# + 11 Python PASS**.

## [1.6.0] - 2026-12-20

### Added
- **Project Creation (`create_project`)**:
  - Creates a new project from the host IDE's `Standard.project` template and updates the root PLC device in-place (matched by Device TypeGuid `225bfe47-7336-4dbc-9419-4105a7c831fa`, renaming `PLCWinNT` to `Device`) with presets `control_win_x64` (`4096` / `0000 0004`) and `control_win_x86` (`4096` / `0000 0002`).
- **Visualization (Visu) Inspection & Authoring Suite (#24)**:
  - `list_visualizations`: Lists `Visualization` (including `f18bec89-9fef-401d-9953-2f11739a6808`), `VisualizationManager`, `WebVisu`, `TargetVisu`, `GlobalTextList`, and `GlobalImagePool`.
  - `export_visu_xml`: Native `.export` XML export with automatic container protection (`recursive=true` by default for `VisualizationManager` or nodes with children, plus explicit warning when `recursive=false` would drop children).
  - `inspect_visu_bindings`: Parses both `<v n="...">` / `<Single Name="...">` formats and native CODESYS `VisualElementList` entries (`ToggleVariable`, `TextVariable`, qualified `Member_*` bindings, and static texts).
  - `import_visu_xml`: Zero-popup native XML import via `McpNativeImportHandler : INativeImportHandler` (`overwrite=true/false`).
  - `create_visualization`: Declaratively builds native UTF-8 (no BOM) CODESYS `Visualization` XML with `label`, `display`, and `toggle_button` controls and imports it without modal dialogs.
- **Multi-Instance CODESYS Support (#23)**:
  - Automatic collision-free pipe naming (`codesys_mcp_pipe` -> `codesys_mcp_pipe_<PID>`), cross-process mutex-guarded `~/.codesys-mcp-plugin/instances.json` registry with dead-PID pruning, `CodesysMcpCli.exe --list-instances`, and MCP tools `list_codesys_instances` + `switch_codesys_instance` (live pipe hot-swap).
- **POU Folder Organization (#22)**:
  - Added `move_pou` (single/batch, `target_folder`, `create_folder_if_missing`, `index`) and `rename_pou` using native `IScriptObject.move` / `rename` with IEC identifier validation, protected root guards, cyclic move guards, and `.st` mirror sync.
- **Configurable Session Log Rotation (#21)**:
  - Multi-generation rollover controlled by `CODESYS_MCP_LOG_MAX_MB` (default `10`, range `1–100`) and `CODESYS_MCP_LOG_MAX_FILES` (default `3`, range `1–20`), with `.1`..`.N` shifting, pruning, and legacy `.old` cleanup.

### Fixed
- **CODESYS 3.5.22.20 `get_ide_messages` Hang & IDE Runtime Logging (#20)**:
  - Switched `GetIdeMessages` to `ISystem3.get_message_objects(Guid, Severity)` to prevent infinite hang on `CODESYS 3.5.22.20`.
  - Fixed `Severity` `UInt32` `Enum.IsDefined` bug via `ResolveSeverity(int)` and routed runtime logs to `SystemInstances.MessageStorageOrNull` (`Script Messages`).

Total registered MCP tools: **58**. Automated test suite: **187 C# + 11 Python PASS**.

## [1.5.1] - 2026-11-26

### Added
- **Host CODESYS IDE Version Introspection (`initialize`, `get_project_info`, `get_ui_indicator_status`)**:
  - Added `ideVersion`, `ideProfile`, `ideExePath`, `uiMode`, and `mcpServerVersion` metadata across MCP handshake and status/project inspection endpoints.
- **Automated 48-Tool E2E Compatibility & Reliability Matrix (`tests/run_e2e_reliability_matrix.py`)**:
  - Queries the host CODESYS IDE version/profile and verifies all 48 registered MCP tools across 8 functional categories on an isolated project copy, generating `tests/reports/e2e_reliability_matrix.md` and `tests/reports/e2e_reliability_history.json` (verified **48/48 PASS, 100%** on `CODESYS 3.5.20.50`).

### Fixed
- **Localized `#32770` Modal Confirmation (`DeviceLogonWatchdog`)**:
  - Enumerates child `Static` and `Button` controls via `EnumChildWindows`, logs dialog captions/buttons for diagnostics, and matches localized mnemonic captions (e.g. `是(&Y)`, `确定(&O)`, `&Yes`, `IDYES=6`).
- **Online Batch Verification & Cold-Start Timeouts (`CodesysOnlineHelper`)**:
  - Raised `BatchVerifyMaxRetries` from `3` to `8` (400ms readback window covering a full 200ms CODESYS monitoring cycle) and increased `OpenProject` / `PlcLogin` primary-thread timeouts to `120000ms` for cold-start SoftMotion projects.

## [1.5.0] - 2026-11-24

### Added
- **Targeted POU Editing (`edit_pou`)**:
  - Search/replace block editing with line-ending normalization (`\r\n`/`\n`), trailing-whitespace fallback, ambiguity guard (reporting conflicting line numbers), live IDE buffer preservation (`SynEdControl.Buffer`), and Unified Diff output.
- **High-Frequency Online Primitives (`pulse_variable`, `wait_for_variable`)**:
  - `pulse_variable`: Single-call momentary pulse (`pre_clear`, `active_value`, `pulse_ms`, `inactive_value`, readback verification).
  - `wait_for_variable`: In-process high-frequency variable polling with comparison operators (`==`, `!=`, `>`, `>=`, `<`, `<=`, `contains`) and timeout control.
- **Automatic IEC Enum Symbol Resolution (`CodesysOnlineHelper`)**:
  - `write_variable`, `batch_write_variables`, `write_struct`, and `ValuesMatch` now automatically parse Enumeration DUT declarations and resolve qualified (`EnumType.Member`) or unqualified (`Member`) enum names to runtime integers.
- **`plc_login` Self-Healing & Auto-Start (`ensure_running`, `auto_recover_exception`)**:
  - Optional automatic recovery from PLC Exception state via full Download and automatic `start()` transition to `RUN`.

## [1.4.1] - 2026-11-21

### Fixed
- **Multi-Instance Named Pipe Listener Pool (`McpServer`)**:
  - Upgraded `PipeListenLoop` to run `DefaultListenerConcurrency = 3` concurrent listener threads, eliminating the 1–5 ms `ENOENT` (`FileNotFoundError`) window between sequential one-shot client connections.
- **Live Trace Export Overwrite (`PlcTraceAndLoggerHelper.AnalyzeTraceFile`)**:
  - When `trace_name` is supplied while a CODESYS project is open, `analyze_trace` now always exports fresh online Trace data (deleting any stale file at `file_path` first) instead of silently re-reading a previous run's file.

### Added
- **Peak Timestamp Telemetry (`TraceChannelStats`)**:
  - Exposed `minTimestampMs` and `maxTimestampMs` on `TraceChannelStats` in `analyze_trace` results so callers can pinpoint peak force/stroke timing without pulling full `include_series` arrays.
- **Engineering Wiki Updates (`wiki/03`, `wiki/04`)**:
  - Documented hardware-triggered Trace automation, 3-layer silent overwrite, `MC_MoveVelocity` dual-FB alternating closed-loop control, `TIME()` scan delta timing, multi-instance Named Pipe concurrency, and SoftMotion 30-minute trial runtime reset practices.

## [1.4.0] - 2026-11-20

### Added
- **Trace Execution Control & Hardware/Runtime Signal Triggering (`control_trace`, `get_trace_info`)**:
  - Added `control_trace` MCP tool supporting `status`, `configure`, `download`, `start`, `stop`, and `reset_trigger`.
  - Added full hardware/runtime trigger & recording configuration via `ScriptTraceObject` reflection: `trigger_enabled`, `trigger_variable`, `trigger_edge` (`positive`/`negative`/`both`/`undefined`), `trigger_level`, `post_trigger_samples`, `record_condition`, `every_n_cycles`, `task_name`, and `auto_start`, plus readback in `get_trace_info`.
  - Implemented 3-layer forced overwrite on `download` (`TraceManager.DeletePacket` pre-cleanup, `ISystem.prompt_answers["Strings.OverwriteExistingOnlineTrace"]`, and `DeviceLogonWatchdog` `#32770` modal prompt auto-confirmation) so re-downloading an existing online Trace never blocks the UI thread.
- **IDE Main Window Screenshot Capture (`capture_ide_screenshot`)**:
  - Added `capture_ide_screenshot(output_path?, max_width?)` using Win32 `PrintWindow(PW_RENDERFULLCONTENT)` strictly on the CODESYS IDE main form for automated visual acceptance.
- **Direct Trace Waveform Export & Peak-Preserving Downsampling (`analyze_trace`)** (#8):
  - Added live `trace_name` export via `ScriptTraceEditorObject.save()`, time-window filtering (`start_ms`/`end_ms`), and Min-Max peak-preserving downsampling (`include_series`, `max_points`).
- **Native Batch Variable Reading (`read_variables`)** (#10):
  - Switched `read_variables` to `OnlineApplication.read_values(string[])` single-roundtrip batch reads and added DUT member caching for `read_struct`.

### Fixed
- **Stale `_onlineVarRefs` Handle Auto-Eviction (`CodesysOnlineHelper`)**:
  - Automatically releases and evicts stale `IOnlineVarRef` handles on `plc_login`, `plc_control("reset")`, and `"无效的变量引用"` / `"Invalid variable reference"` errors with transparent retry.
- **Online `read_device_log` Reflection & UI-Thread Deadlock (`PlcTraceAndLoggerHelper.Logger`)**:
  - Replaced `dynamic` calls on internal `ScriptOnline`/`ScriptOnlineDevice` with reflection and added WinForms message-pump waiting (`Application.DoEvents()`) around `BeginGetLoggerNames`/`BeginGetLoggerEntries`.
- **Cross-Assembly Hot-Reload & PLC Logger Alignment (`ServerBootstrap`, `PlcTraceAndLoggerHelper`)** (#16, #17):
  - Added `AppDomain` stop-action handoff in `ServerBootstrap` so `hot_reload_dll` cleanly stops prior pipe listeners, deterministic Roslyn builds, and aligned `FB_McpLogger` (`TickCycle`/`WriteLog`).

## [1.3.0] - 2026-11-15

### Added
- **Real-Time One-Way `.st` Source Mirror (`CODESYS → .cds_mcp/src`) & Auto-Git on Save** (#12):
  - Added `sync_sources_to_disk` with IEC-comment YAML metadata headers (`name`, `type`, `path`), SHA-256 Content-Diff Guard (skip unchanged writes), orphan `.st` cleanup, and O(1) write-through hooks on `write_pou`, `delete_pou`, `rollback_pou`, `create_*`, and `save_project`.
  - Auto-enabled one-way `.st` mirroring at startup and project open/switch, defaulting to `<project_dir>\.cds_mcp\src` with automatic `git init` and background `git commit` on `save_project` or manual IDE `Ctrl+S` saves.
  - Added adaptive IDE polling (`OnIdeSyncTimerTick`) with deletion/rename tracking and IDE status strip mirror status indicator & quick controls.
- **Live Unsaved IDE Editor Buffer Unification (`CodesysEditorBufferHelper`, `CodesysOperations`)** (#15):
  - Unified `read_pou`, `search_code`, `get_diff`, `preview_diff`, and `.st` mirror sync (`OnIdeSyncTimerTick`) with live unsaved CODESYS ST editor buffers (`_3S.CoDeSys.TextEditor.SynEdControl.Buffer` & `_3S.CoDeSys.SwitchableDeclarationEditor.DeclarationEditor`).
  - Added non-empty content guard to prevent uninitialized/unloaded UI editor panes from overwriting valid persisted POU code.
  - Captured initial project baselines (`_projectBaselines`) on mirror attach/save so `get_diff` accurately diffs manual unsaved IDE keystrokes before `write_pou` or `Ctrl+S`.
- **CLI Pipe Reliability, In-Flight EOF Drain & Auto-Reconnect (`CodesysMcpCli`)** (#9, #14):
  - Added in-flight request ID tracking (`PendingRequestIds`) and a 15s EOF drain window so one-shot piped CLI calls never exit before receiving their JSON-RPC response.
  - Added automatic Named Pipe reconnection when `CODESYS.exe` restarts and 15s idle heartbeat probes.

### Changed
- **Core Architecture & Schema Cleanup (`McpServer`, `CodesysOperations`)** (#13):
  - Split `McpServer` (`McpServer.cs`, `McpServer.Schemas.cs`) and `CodesysOperations` (`CodesysOperations.cs`, `CodesysOperations.Pou.cs`, `CodesysOperations.Compiler.cs`, `CodesysOperations.SearchAndDiff.cs`, `CodesysOperations.Mirror.cs`) into focused `partial class` files and added `.gitattributes` line-ending normalization.
  - Removed deprecated `sync_disk_to_project` from `tools/list` (`43` active MCP tools) while keeping graceful `tools/call` no-op compatibility.

## [1.2.5] - 2026-11-12

### Fixed
- **MCP Protocol & CLI Full-Duplex Bridge (`CodesysMcpCli` & `McpServer`)**:
  - Replaced the synchronous 1-in-1-out Named Pipe loop in `CodesysMcpCli` with a full-duplex asynchronous bridge (`PipeOptions.Asynchronous`, concurrent `stdin -> pipe` and `pipe -> stdout` pumps), eliminating handshake deadlocks on JSON-RPC 2.0 notifications (such as `notifications/initialized` and `notifications/cancelled` in OpenCode).
  - Updated `McpServer.ProcessJsonRpc` to strictly comply with JSON-RPC 2.0 §4.1 by returning `null` (no response) for any notification without an `"id"`, preventing `-32601 Method not found` responses from desynchronizing the pipe.

## [1.2.4] - 2026-11-08

### Added
- **Device Authentication & Headless Logon Safety**:
  - Implemented 3-layer protection against SoftPLC / device modal login dialogs (`#32770`).
  - Layer 1: Proactive default credentials (`admin`/`<PASSWORD>`) injected via `online.set_default_credentials` in IronPython bootstrap and C# `CodesysOnlineHelper.PlcLogin`.
  - Layer 2: Support for `username`/`password` parameters in `plc_login` and `CODESYS_DEVICE_USER`/`CODESYS_DEVICE_PASSWORD` environment variables.
  - Layer 3: Native Win32 background watchdog (`DeviceLogonWatchdog`) scanning primary UI thread to auto-fill or dismiss unexpected modal dialogs within 1 second, preventing UI deadlocks.

## [1.2.3] - 2026-11-07

### Added
- **Unified Session Log Synchronization**:
  - Mirrored all C# in-process MCP request, tool execution, PLC operation, and error logs directly to `~/.codesys-mcp-plugin/session_debug.log` with 10MB auto-rollover protection.
- **Diagnostics Card UX**:
  - Fixed Close button on "CODESYS MCP Server Diagnostics" card form and bound `Escape` key shortcut.

## [1.2.2] - 2026-11-06

### Added
- **IDE Message Categories & Multi-channel Sensing**:
  - Added `get_message_categories` to discover registered message categories in CODESYS IDE (Build, Scripting, etc.).
  - Added `get_ide_messages` for category-specific message filtering.

## [1.2.0] - 2026-11-05

### Added
- **Online PLC Control & Variable Suite**:
  - Added tools for online operations: `plc_login`, `plc_logout`, `plc_control`, `get_online_status`, `inspect_online`.
  - Added variable read/write tools: `read_variables`, `write_variable`, `batch_write_variables`, `unforce_variables`, `read_struct`, `write_struct`, `read_array`.
  - Added real-time trace support: `add_trace_variable`, `get_trace_info`, `analyze_trace`.
  - Added diagnostics and logging tools: `setup_plc_logger`, `read_plc_logs`, `setup_device_logger`, `read_device_log`, `inject_code_log`.
  - Added permanent IDE status indicator and diagnostics card (`get_ui_indicator_status`).

---

## [1.1.0] - 2026-10-27

### Added
- **Interactive CODESYS IDE Support**:
  - Added UI thread `SynchronizationContext` marshaling in `CodesysContext.RunOnPrimaryThread` so background Named Pipe requests execute thread-safely on the main CODESYS IDE UI thread.
  - Added `start_codesys_ide_with_mcp.bat` and updated `codesys_mcp_session.py` (`system.ui_present` detection) so launching in GUI IDE mode does not block the IDE foreground.
- **Version Management**:
  - Added `VERSION` file, automated version syncing in `build.ps1`, `--version` CLI flag on `CodesysMcpCli.exe`, and dynamic assembly version reporting in MCP `initialize` (`serverInfo.version`).

### Fixed
- **POU Resolution Priority (`FindObjectByName`)**:
  - When a POU name (e.g., `MOTION_PRG`) matches both a Task Configuration call reference and the actual POU object, `FindObjectByName` now prioritizes the object containing textual declaration or implementation (`IScriptTextualObjectMarker`).
- **Strongly-Typed ScriptEngine Extension Resolution (`GetExtension<TExt>`)**:
  - Resolved `IScriptTextualObjectMarker`, `IScriptObjectWithTextualDeclaration`, `IScriptObjectWithTextualImplementation`, `IScriptIecLanguageObjectContainer`, and `IScriptApplication` directly from `IExtendedObject<T>.Extensions`.

---

## [1.0.0] - 2026-10-22

### Added
- Initial standalone release of `codesys-plugin`.
- In-process C# MCP Server (`CodesysMcp.dll`) communicating over Windows Named Pipe (`\\.\pipe\codesys_mcp_pipe`).
- Pure Stdio bridge executable (`CodesysMcpCli.exe`) with unbuffered byte-level line streaming (`ReadLineFromPipe` / `WriteLineToPipe`).
- 10 core MCP tools: `open_project`, `close_project`, `save_project`, `get_project_info`, `get_project_tree`, `read_pou`, `write_pou`, `delete_pou`, `compile_project`, `get_compiler_messages`.
