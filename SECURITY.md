# Security Policy

## Supported Versions

Only the latest minor release receives security updates and fixes.

| Version | Supported |
| ------- | --------- |
| 1.12.x (latest 1.x) | :white_check_mark: |
| < 1.12 | :x: |

## Reporting a Vulnerability

**Please do not report security vulnerabilities through public GitHub issues, pull requests, or discussions.**

This repository has **GitHub Private Vulnerability Reporting** enabled. Submit reports privately at:

- https://github.com/Zhgong/codesys-mcp-plugin/security/advisories/new

To help us triage and resolve the issue quickly, please include:

- Plugin version (`CodesysMcp.dll` / `CodesysMcpCli.exe` / `VERSION`)
- Host CODESYS version and profile (e.g., `3.5.20.50`, `3.5.22.20`)
- Steps to reproduce or a minimal proof of concept
- Expected vs. actual behavior and potential impact

### Response Timeline

- **Initial acknowledgement**: within **72 hours**
- **Status update & triage**: within **7 days**
- **Coordinated disclosure**: we will coordinate a fix and release before any public advisory is published.

## Security Architecture & Hardening

### Local-Only Transport
- The server communicates exclusively over a **local Windows Named Pipe** (`\\.\pipe\codesys_mcp_pipe`, or per-PID `codesys_mcp_pipe_<PID>`).
- Zero TCP or HTTP listening ports are opened.

### Credential Hygiene
- Device credentials (`CODESYS_DEVICE_USER` and `CODESYS_DEVICE_PASSWORD`) are injected directly into the CODESYS online layer (`online.set_default_credentials`) and are never logged to disk or committed to source control.
- Avoid storing real credentials in repository files, shared scripts, or plaintext screenshots.

### Optional Read-Only Mode (`CODESYS_MCP_READONLY=1`)
For production audits, shared engineering workstations, or read-only agent inspections, you can enable the opt-in read-only guard before launching CODESYS:

```cmd
set CODESYS_MCP_READONLY=1
start_codesys_ide_with_mcp.bat
```

Or in PowerShell:

```powershell
$env:CODESYS_MCP_READONLY = "1"
.\start_codesys_ide_with_mcp.bat
```

When enabled in the **`CODESYS.exe` process environment**:
- Accepted truthy values (case-insensitive): `1`, `true`, `yes`, `on`.
- Only tools annotated with `readOnlyHint=true` are permitted (`get_project_info`, `get_project_tree`, `read_pou`, `search_code`, `read_variables`, `get_online_status`, `get_compiler_messages`, etc.).
- All mutating tools (POU edits/deletes, compilation, project open/save/close, PLC login/control/writes, visualization edits, plugin hot-reload, and hidden internal commands) are **blocked fail-closed** with a structured `read_only_mode` error and actionable `hints`.
- `read_plc_logs` is allowed for inspection, but calls passing `clear_after_read=true` are blocked because clearing resets the PLC ring buffer.
- `initialize` (`serverInfo.readOnlyMode`), `get_project_info` (`readOnlyMode`), and the IDE startup banner (`[READ-ONLY]`) explicitly advertise active read-only status.

> **Important:** Set `CODESYS_MCP_READONLY` in the **`CODESYS.exe` process environment** (system/user environment variable or launch script), not only in the AI client's `CodesysMcpCli.exe` `env` block, so that every client connected to that Named Pipe is protected.
