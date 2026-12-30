# CODESYS 原生 C# Stdio MCP 插件 (`codesys-mcp-plugin`)

[English](README.md) | **中文**

---

本项目通过 **C# / .NET 原生进程内程序集 (`CodesysMcp.dll`)** 与轻量级 **Stdio 命令行桥接器 (`CodesysMcpCli.exe`)**，为 **CODESYS V3.5** 提供高性能的模型上下文协议（**MCP - Model Context Protocol**）服务。

支持各类 AI 辅助编程客户端（如 **Claude Desktop**、**Cursor**、**Windsurf**、**Antigravity** 等）直接检查、编辑、编译和管理 CODESYS PLC 工程，具备 **零网络端口**、**零防火墙配置** 以及 **零磁盘文件轮询** 的特点。

---

## 🚀 核心架构与技术优势

```mermaid
flowchart LR
    subgraph Client["AI 客户端 (Stdio)"]
        AI["Claude Desktop / Cursor"]
    end

    subgraph Bridge["轻量 CLI 桥接代理 (全双工)"]
        CLI["CodesysMcpCli.exe\n(stdin/stdout, 心跳检测与\n断线自动重连)"]
    end

    subgraph CODESYS["CODESYS 进程内部 (纯内存直调)"]
        Pipe["Windows 命名管道\n\\\\.\\pipe\\codesys_mcp_pipe"]
        Core["CodesysMcp.dll\n(进程内 C# MCP 服务端)"]
        UI["UI 线程派发与实时编辑器缓冲区\n(SynchronizationContext)"]
        Engine["CODESYS ScriptEngine &\n单向 .st 镜像 (.cds_mcp/src)"]
        
        Pipe --> Core
        Core --> UI
        UI --> Engine
    end

    AI <-->|Stdio JSON-RPC 2.0| CLI
    CLI <-->|全双工高性能命名管道流| Pipe
```

1. **纯 Stdio 与高可用全双工命名管道（零网络端口）**：
   - 通过 `CodesysMcpCli.exe` 将标准输入输出 (`stdin`/`stdout`) 与本地 Windows 命名管道 (`\\.\pipe\codesys_mcp_pipe`) 全双工直连；支持 `PendingRequestIds` 在途响应排空（防止单次 CLI 调用在 `stdin` EOF 时提前退出）、15 秒空闲心跳探活及 `CODESYS.exe` 重启自动重连。
   - 无需开放任何 HTTP/TCP 端口，不触发防火墙警报，杜绝端口冲突与网络暴露风险。
2. **真正的进程内性能与 IDE 实时未保存缓冲区感知**：
   - 直接在 CODESYS 进程内存中读取 ScriptEngine 对象及当前打开的 ST/宣言区编辑器内存缓冲区（`SynEdControl.Buffer` 与 `SwitchableDeclarationEditor.DeclarationEditor`）。
   - `read_pou`、`search_code`、`get_diff`、`preview_diff` 及 `.st` 镜像同步均可即时读取 IDE 中尚未保存的实时输入，无需手动按 `Ctrl+S` 或切换窗口焦点。
3. **实时单向 `.st` 源码镜像与保存自动 Git 提交（`CODESYS -> .cds_mcp/src`）**：
   - 自动将工程中的 POU、GVL、DUT、Method、Property、Action 镜像导出至 `<project_dir>\.cds_mcp\src`（附带 IEC 注释头与 SHA-256 差异防抖），并在 `save_project` 或 IDE `Ctrl+S` 保存时自动在后台执行 `git commit`。
4. **CODESYS IDE (GUI) 线程安全支持**：
   - 通过捕获 `SynchronizationContext.Current`，将后台命名管道收到的指令安全派发至 CODESYS UI 主线程执行，绝不引发界面卡死或并发崩溃。
5. **无需 3S 商业数字签名**：
   - 针对 CODESYS 官方 `.package` 原生插件强制校验商业签名的限制，采用 CLR 运行时原生加载方案，开箱即用。

---

## 📁 目录结构

```text
codesys-mcp-plugin/
├── bin/Release/
│   ├── CodesysMcp.dll                   # 注入 CODESYS 进程内部的 C# 核心服务程序集
│   └── CodesysMcpCli.exe                # 全双工 Stdio 协议桥接器（含心跳探活与断线自动重连）
├── CodesysMcp/                          # C# 进程内插件源码（Partial Class 模块化结构）
│   ├── CodesysContext.cs                # CODESYS 上下文与 UI 主线程安全调度 (SynchronizationContext)
│   ├── CodesysOperations.cs             # 工程/对象树 API、会话快照与基线追踪
│   ├── CodesysOperations.Pou.cs         # POU 增删改、文件夹、接口、方法与属性管理
│   ├── CodesysOperations.ProjectConfig.cs # Task Configuration 与 Library Manager 检查/管理
│   ├── CodesysOperations.Library.cs     # Library 全生命周期（建库、元数据、仓库与引用管理）
│   ├── CodesysOperations.Device.cs      # 设备树与 SoftMotion 自动化（参数读写、轴增删、设备库解析）
│   ├── CodesysOperations.Compiler.cs    # 工程编译控制与 IDE 多通道消息读取
│   ├── CodesysOperations.SearchAndDiff.cs # 融合实时缓冲区的全局搜索、Diff 生成、预览与回滚
│   ├── CodesysOperations.Mirror.cs      # 自适应 IDE -> .st 轮询镜像与保存自动 Git 提交钩子
│   ├── CodesysOperations.Visu.Core.cs   # Visu DTO、XML 导入导出、绑定解析与通用反射辅助
│   ├── CodesysOperations.Visu.Controls.cs # 57 控件映射目录、顶点几何、Frame 与 XYChart 配置
│   ├── CodesysOperations.Visu.Managers.cs # Alarm/Trend 管理器、伴生 TextList 与 WebVisu 启动页配置
│   ├── CodesysOperations.Visu.Edit.cs   # 原生 Visu 创建/增量编辑与预防性诊断分析器
│   ├── WebVisuScreenshotHelper.cs       # 纯 C# 零依赖无头 Edge/Chrome CDP 截图引擎
│   ├── McpServer.cs                     # Windows 多实例命名管道全双工 JSON-RPC 2.0 服务端引擎
│   ├── McpServer.Schemas.cs             # 全部 88 项已注册 MCP 工具 Schema 定义与参数校验
│   ├── CodesysEditorBufferHelper.cs     # IDE 未保存 ST/宣言区编辑框内存缓冲区反射读取器
│   ├── SourceMirrorHelper.cs            # 单向 .st 序列化器、SHA-256 差异防抖与 Git 集成
│   ├── CodesysOnlineHelper.cs           # PLC 在线登录、运行控制与拓扑巡检
│   ├── CodesysOnlineHelper.Gateway.cs   # 设备网关与活动通信路径查询/配置
│   ├── CodesysOnlineHelper.Variables.cs # 变量读写、失效句柄自动驱逐与强制控制
│   ├── CodesysOnlineHelper.Batch.cs     # 原子批量写入、DUT 结构体与数组读写
│   ├── PlcTraceAndLoggerHelper.cs       # Trace 启停、信号触发配置与 CSV/XML 波形分析
│   ├── PlcTraceAndLoggerHelper.Logger.cs# PLC 环形黑匣子日志与在线 CmpLog 设备日志读取
│   ├── CodesysIdeUiHelper.cs            # IDE 状态栏指示灯、诊断卡片及主窗口截图工具
│   ├── DeviceLogonWatchdog.cs           # Win32 原生模态登录与确认弹窗看门狗守护
│   └── ServerBootstrap.cs               # 供 IronPython 调用的静态启动与热重载交接入口
├── CodesysMcpCli/
│   └── Program.cs                       # 全双工 stdin/stdout 管道转发与 EOF 在途响应排空引擎
├── CodesysMcpTests/                     # C# 核心单元测试与真实 DLL 契约测试集（233 项测试）
├── tests/
│   ├── test_cli_protocol.py             # 基于 Mock 命名管道的 CLI 协议、心跳与重连集成测试
│   ├── test_codesys_e2e.py              # CODESYS 实时工程闭环 E2E 测试集
│   └── test_live_ide_editor_sync.py     # Win32 后台按键注入 + 实时缓冲区 + 全量 E2E 联合测试
├── codesys_mcp_session.py               # CODESYS 启动挂载脚本（自动识别 GUI IDE 与 --noUI 模式）
├── start_codesys_ide_with_mcp.bat       # 一键启动脚本（委托调用 run_codesys_mcp.ps1 自动探测版本）
├── run_codesys_mcp.ps1                  # 自动探测多版本 PowerShell 启动器（支持 -Version、-AdditionalFolder、-ListVersions、-CreateDesktopShortcut、-NoUI）
├── launch_mcp.py                        # 后台无头模式守护启动脚本（带命名管道就绪探测）
├── build.ps1                            # Roslyn 一键编译脚本
├── run_tests.ps1                        # 一键编译 + C# 单元测试 + Python 协议测试运行器
├── package_release.ps1                  # 一键 Release 发行包压缩脚本
└── test_cli_stdio.py                    # 纯 Stdio 链路快速冒烟演示脚本
```

---

## 🖥️ 如何安装与挂载到 CODESYS IDE 里面？

你可以通过 **3 种方式** 将其挂载运行在 CODESYS IDE 中：

### 方式一：一键启动带插件的 CODESYS IDE（推荐，最省心）
直接双击运行本目录下的 [`start_codesys_ide_with_mcp.bat`](start_codesys_ide_with_mcp.bat)，它会自动调用 [`run_codesys_mcp.ps1`](run_codesys_mcp.ps1) 扫描本机已安装的 CODESYS 版本与 Profile。

> **适配版本说明：** 当前仅针对 **CODESYS V3.5 SP20 (`3.5.20.x`)** 与 **V3.5 SP22 (`3.5.22.x`)** 完成了完整适配与测试。其他 `3.5.x` 版本支持自动探测并尽最大努力兼容（启动时会提示未验证）；未指定 `-Version` 时默认优先选择最新已验证版本（`3.5.22` > `3.5.20`）。

常用启动命令：
```powershell
# 查看本机探测到的所有 CODESYS 版本、Profile 与适配状态
.\run_codesys_mcp.ps1 -ListVersions

# 指定版本启动（支持精确版本 '3.5.20.50'、前缀 '3.5.20' 或简写 'SP20'）
.\run_codesys_mcp.ps1 -Version 3.5.22
.\run_codesys_mcp.ps1 -Version 3.5.20

# 生成桌面 .bat 快捷启动脚本（无 UTF-8 BOM，标准 start "" 语法）
.\run_codesys_mcp.ps1 -Version 3.5.22 -CreateDesktopShortcut

# 可选：显式指定 APInstaller AdditionalFolders 沙盒（短目录名或完整路径）
# （默认自动探测 AdditionalFolders\Default；经典安装自动省略 --additionalfolder）
.\run_codesys_mcp.ps1 -Version 3.5.22 -AdditionalFolder CustomSandbox
```

也可直接修改桌面 CODESYS 快捷方式“目标(Target)”为：
```cmd
"C:\Program Files\CODESYS 3.5.22.20\CODESYS\Common\CODESYS.exe" --profile="CODESYS V3.5 SP22 Patch 2" --runscript="C:\path\to\codesys-mcp-plugin\codesys_mcp_session.py"
```
- **运行效果**：CODESYS IDE 正常打开图形界面，启动时在后台加载 `CodesysMcp.dll` 并激活 `\\.\pipe\codesys_mcp_pipe` 管道，随后前台脚本自动退出。
- IDE 底部消息栏会输出：
  `[CODESYS MCP] Native Stdio/Pipe MCP Server started on \\.\pipe\codesys_mcp_pipe`
- 完全不阻塞你在 IDE 中的任何正常开发操作，AI 可随时读写代码。

### 方式二：在已打开的 CODESYS IDE 中手动加载
如果你已经打开了 CODESYS IDE 正在编写工程，无需重启 IDE：
1. 在 CODESYS 顶部菜单栏点击 **`Tools` (工具) -> `Scripting` (脚本) -> `Execute Script File...` (执行脚本文件...)**。
2. 选择 `C:\path\to\codesys-mcp-plugin\codesys_mcp_session.py`。
3. 后台命名管道立即激活，AI 客户端即可实时读写你当前在 IDE 中打开的工程。

### 方式三：固定到 CODESYS IDE 顶部工具栏 / 脚本目录（做成 IDE 按钮）
如果你想在 CODESYS IDE 界面里拥有一个专属启动按钮：
1. 打开 CODESYS IDE，点击菜单 **`Tools` (工具) -> `Customize...` (自定义...)**。
2. 切换到 **`Toolbars` (工具栏)** 或 **`Menu` (菜单)** 选项卡，启用 **`Scripting` (脚本)** 工具栏，或者添加 **`Execute Script File`** 命令按钮并指向 `codesys_mcp_session.py`。
3. 之后在 IDE 工具栏点一下图标即可启动 MCP 服务。

---

## 🔌 配置 AI 客户端（纯 Stdio 模式，无需任何 HTTP Server）

无论你使用的是 **Claude Desktop**、**Cursor**、**Windsurf** 还是其他 MCP 客户端，全部统一通过 **Stdio** 调用 `CodesysMcpCli.exe`，无需开启任何端口。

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

## 🔐 设备在线鉴权与无人值守安全机制

CODESYS Control（如 SoftPLC `CODESYS Control Win V3 x64`）通常启用了设备用户权限管理。在未鉴权状态下连接时，底层会触发 Win32 模态登录弹窗（`#32770`），导致自动化测试与 AI 客户端在无界面或无人值守时挂起卡死。

本插件内置了 **三重防御安全机制**，彻底根除模态弹窗死锁，实现零干预、秒级静默登录：

### 1. 默认凭据与零干预秒级登录
* **默认账号与凭据**：默认管理员用户名为 **`admin`**，密码为 **`<PASSWORD>`**（通过环境变量 `CODESYS_DEVICE_PASSWORD` 或 `plc_login` 参数配置）。
* **源头握手鉴权**：在调用 `plc_login` 时，插件自动在通信底层执行 `online.set_default_credentials(user, pass)`，从源头抑制模态登录对话框弹出，连接耗时通常控制在 2 秒以内。

### 2. 自定义设备凭据的三种配置方式（按优先级排序）

1. **方式一：MCP 工具显式传参（最高优先级）**
   AI 客户端在调用 `plc_login` 时可直接传入指定的用户名和密码：
   ```json
   {
     "name": "plc_login",
     "arguments": {
       "application": "Application",
       "username": "your_user",
       "password": "<PASSWORD>"
     }
   }
   ```
2. **方式二：AI 客户端配置中注入环境变量（推荐，最省心）**
   在 `claude_desktop_config.json` 或各客户端的 MCP 设置中配置 `env`：
   * `CODESYS_DEVICE_USER`: 目标设备用户名
   * `CODESYS_DEVICE_PASSWORD`: 目标设备密码
3. **方式三：操作系统全局/用户环境变量**
   在 Windows 系统环境变量或启动脚本中配置 `CODESYS_DEVICE_USER` 与 `CODESYS_DEVICE_PASSWORD`。

### 3. 原生 Win32 看门狗守护（Watchdog）
* 插件内置后台 `DeviceLogonWatchdog`，在登录执行期间主动监测主 UI 线程的所有模态弹窗。
* 若遭遇未预期的设备登录对话框，看门狗会尝试自动填充凭据并确认；若匹配失败则在 1 秒内自动发送 `IDCANCEL` 取消弹窗并向客户端报告错误，**彻底杜绝 UI 线程死锁 30 秒超时**。
* 针对认证失败（覆盖英/中/德多语言的无效用户验证、密码错误/过期与强制用户管理），`plc_login` 会立即快速失败并跳过 UI 原生 `rawApp.Login(false)` 兜底，返回不含密码明文的结构化 `[AuthHint]` 与 `[ModalDialogs]` 提示，并启动限时 1.5 秒的失败后异步弹窗巡检以安全关闭残留错误框。

关于漏洞上报渠道与只读审计加固，请参阅 [SECURITY.md](SECURITY.md)。

---

## ⚙️ 常用环境变量与高级配置

| 环境变量 | 默认值 | 说明 |
| :--- | :--- | :--- |
| `CODESYS_DEVICE_USER` | `admin` | SoftPLC / 目标设备默认登录用户名 |
| `CODESYS_DEVICE_PASSWORD` | `<PASSWORD>` | SoftPLC / 目标设备登录密码 |
| `CODESYS_MCP_LOG_FILE` | `~/.codesys-mcp-plugin/session_debug.log` | 插件运行时统一会话日志路径（支持自动多代滚动防护） |
| `CODESYS_MCP_LOG_MAX_MB` | `10` | 单个日志文件触发轮转的大小上限（MB，范围 `1–100`） |
| `CODESYS_MCP_LOG_MAX_FILES` | `3` | 保留的历史归档份数（`.1`–`.N`，范围 `1–20`） |
| `CODESYS_MCP_PIPE` | `codesys_mcp_pipe` | Windows 命名管道名称；冲突或设为 `auto` 时自动回退为 `codesys_mcp_pipe_<PID>` |
| `CODESYS_MCP_INSTANCES_FILE` | `~/.codesys-mcp-plugin/instances.json` | 多实例活跃注册表路径（供 `--list-instances`、`list_codesys_instances` 与 `switch_codesys_instance` 使用） |
| `CODESYS_MCP_PROJECT` | 无 | 启动 CODESYS 时默认自动加载打开的 `.project` 绝对路径 |
| `CODESYS_MCP_MIRROR_DIR` | `<project_dir>\.cds_mcp\src` | 单向 `.st` 源码镜像导出目标目录（`CODESYS -> .st`） |
| `CODESYS_MCP_READONLY` | `0`（关闭） | 在 `CODESYS.exe` 进程环境中设为 `1`/`true`/`yes`/`on` 时启用只读模式，拦截所有非 `readOnlyHint=true` 工具（以及带 `clear_after_read=true` 的 `read_plc_logs`） |

---

## 🛠️ 支持的 MCP 工具列表（共 78 项）

### 1. 工程管理与导航
| 工具名称 | 参数说明 | 功能描述 |
| :--- | :--- | :--- |
| `open_project` | `path: string` | 打开指定的 `.project` 或 `.library` 文件 |
| `create_project` | `path: string`, `device_preset?: string`, `device_type?: int`, `device_id?: string`, `device_version?: string`, `close_existing?: bool` | 基于 `Standard.project` 模板新建工程并原地切换根 PLC 设备（默认 `control_win_x64` / `CODESYS Control Win V3 x64`） |
| `create_library_project` | `path: string`, `company?: string`, `title?: string`, `version?: string`, `default_namespace?: string`, `author?: string`, `description?: string`, `released?: bool`, `template?: string`, `close_existing?: bool` | 新建无 `Device` 节点的 `.library` 库工程（支持 `empty` / `standard` 模板），自动创建 `Project Information` 与 `Library Manager` |
| `set_project_info` | `company?: string`, `title?: string`, `version?: string`, `default_namespace?: string`, `author?: string`, `description?: string`, `released?: bool` | 更新并校验当前工程或 `.library` 的 `Project Information` 元数据（缺失时自动创建节点） |
| `close_project` | 无 | 关闭当前打开的工程 |
| `save_project` | 无 | 保存当前打开的工程，并自动触发 `.st` 镜像 Git 提交 |
| `get_project_info` | 无 | 获取当前工程名称、路径、`isLibrary`、`projectMetadata`、修改状态 (`isDirty`)、活动应用、宿主 CODESYS IDE 版本信息 (`ideVersion`、`ideProfile`、`uiMode`) 及 `.st` 镜像状态 |
| `get_project_tree` | `full?: bool` | 递归获取工程对象树（设备、应用、POU、GVL、任务结构） |
| `create_folder` | `name: string`, `parent?: string` | 在当前应用、子文件夹或项目级 POUs 池（`POUs` / `POUs/<Folder>`）下创建组织目录文件夹 |
| `move_pou` | `name?: string`, `names?: string[]`, `target_folder?: string`, `create_folder_if_missing?: bool`, `index?: int` | 单个或批量移动 POU/对象至当前应用或项目级 POUs 池（`POUs` / `POUs/<Folder>`）的目标文件夹（含环路/根节点保护与 `.st` 镜像同步） |
| `rename_pou` | `name: string`, `new_name: string` | 重命名 POU/对象（含 IEC 标识符校验与 `.st` 镜像同步） |
| `create_interface` | `name: string`, `folder?: string` | 创建 IEC 接口对象 (`ITF`) |
| `create_method` | `pou: string`, `name: string`, `return_type?: string` | 为指定的 POU / FB 创建方法 (`METHOD`) |
| `create_property` | `pou: string`, `name: string`, `type?: string` | 为指定的 POU / FB 创建属性 (`PROPERTY`) |
| `create_boot_application` | `app_name?: string`, `mode?: string`, `output_path?: string` | 在当前已登录 PLC 上生成启动引导应用（默认 `mode='online'`），或离线导出启动工程文件（`mode='offline'`） |
| `get_task_configuration` | `app_name?: string`, `task_name?: string` | 只读检查当前应用的 Task Configuration（类型、优先级、周期/单位、Watchdog、绑核与有序 POU 调用列表） |
| `configure_task` | `task_name: string`, `app_name?: string`, `create_if_missing?: bool`, `interval?: string`, `interval_unit?: string`, `priority?: string`, `kind?: string`, `add_pou?: string`, `pou_comment?: string`, `remove_pou?: string`, `validate_pou?: bool` | 安全新建或修改 IEC 任务（周期、优先级 `0–31`、任务类型、幂等 `add_pou`、带 `IObjectManager` 兜底校验的 `remove_pou`）；在线登录态拒绝修改 |
| `list_libraries` | `app_name?: string`, `scope?: string`, `recursive?: bool`, `include_system?: bool`, `filter?: string` | 只读列出 Application 或项目级（`POUs`）Library Manager 引用（占位符、有效解析版本、命名空间、托管库版本与递归传递依赖） |
| `check_all_pool_objects` | `min_severity?: string` | 调用 `IScriptProject5.check_all_pool_objects()` 编译/校验对象池中全部 POU、DUT、GVL 与接口并返回诊断信息 |
| `save_compiled_library` | `output_path?: string`, `check_before_export?: bool`, `save_source_library?: bool` | 校验元数据、可选先检查对象池并保存源 `.library`，再导出 `.compiled-library` |
| `install_library` | `file_path?: string`, `repository?: string`, `overwrite?: bool`, `compiled?: bool`, `check_before_export?: bool` | 安装 `.library` / `.compiled-library` 至本地库仓库（优先级：可写 `User` → 首个可写 → `System`）；省略 `file_path` 时可在当前 `.library` 上一步完成检查/导出/安装 |
| `uninstall_library` | `name: string`, `version?: string`, `company?: string`, `repository?: string` | 从本地库仓库（`User` → 可写 → `System`）卸载托管库；多匹配未消歧时 fail-closed |
| `add_library` | `name: string`, `version?: string`, `company?: string`, `as_placeholder?: bool`, `default_resolution?: string`, `scope?: string`, `app_name?: string` | 向 Application 或项目级（`POUs`）Library Manager 幂等添加托管库或占位符引用；Application 作用域在线登录态拒绝修改 |
| `remove_library` | `name: string`, `scope?: string`, `app_name?: string` | 按名称、标题、命名空间或占位符名从 Application 或项目级（`POUs`）Library Manager 移除引用 |

### 2. 代码读写、搜索、镜像与快照回滚
| 工具名称 | 参数说明 | 功能描述 |
| :--- | :--- | :--- |
| `read_pou` | `name: string` | 读取指定 POU 的声明区 (`VAR...END_VAR`) 和实现区 (`ST` 代码)，自动融合 IDE 未保存实时编辑缓冲区 |
| `write_pou` | `name`, `declaration`, `implementation`, `type` | 创建新 POU 或更新已有 POU 的声明区和实现区代码 |
| `edit_pou` | `name`, `target`, `replacement`, `section?` / `edits?` | 局部精准搜索/替换修改 POU（无需重传全文），自动融合 IDE 实时未保存缓冲区并返回 Unified Diff |
| `delete_pou` | `name: string` | 从工程中安全删除指定的 POU 对象 |
| `search_code` | `query: string`, `is_regex?: bool`, `scope?: string` | 全局搜索普通文本或正则表达式（包含 IDE 未保存实时缓冲区），精准返回 1-based 行号及上下文 |
| `get_diff` | `name?: string`, `section?: string` | 生成当前会话中对 POU 改动的标准 Unified Diff 对比报告（包含 IDE 手工未保存修改） |
| `preview_diff` | `name: string`, `declaration?: string`, `implementation?: string` | 基于实时编辑器缓冲区与基线快照预估写入后的 Diff 差异，而不实际修改工程 |
| `rollback_pou` | `name: string` | 一键将 POU 安全回滚至会话基线快照（新增 POU 则安全删除） |
| `sync_sources_to_disk` | `mirror_dir?: string`, `persist_for_session?: bool`, `root_node?: string`, `watch?: bool`, `disable?: bool` | 将工程 POU、DUT、GVL 与方法增量镜像导出为 `.st` 文件（单向 `CODESYS -> .st`，保存时自动 Git 提交） |

### 3. 编译诊断与 IDE 消息感知
| 工具名称 | 参数说明 | 功能描述 |
| :--- | :--- | :--- |
| `compile_project` | `clean?: bool`, `rebuild?: bool` | 编译当前工程并直接返回所有编译报错、警告明细 |
| `get_compiler_messages` | 无 | 读取当前编译器的错误和警告列表 |
| `get_message_categories` | 无 | 获取 CODESYS IDE 注册的消息分类通道（如 Build, Scripting 等） |
| `get_ide_messages` | `category?: string`, `max_count?: int` | 跨通道检索 IDE 消息日志 |

### 4. PLC 在线连接与运行控制
| 工具名称 | 参数说明 | 功能描述 |
| :--- | :--- | :--- |
| `plc_login` | `application?: string`, `username?: string`, `password?: string` | 在线连接 SoftPLC/设备（支持自动鉴权与防弹窗看门狗） |
| `plc_logout` | `application?: string` | 断开 PLC 在线连接 |
| `plc_control` | `command: string` (`start` / `stop` / `reset_cold` / `reset_warm` / `reset_origin`) | 控制 PLC 运行状态（启动、停止、复位） |
| `get_online_status` | `application?: string` | 查询 PLC 在线连接状态、应用运行状态与操作状态 |
| `inspect_online` | `application?: string` | 深度巡检在线环境与设备拓扑 |
| `get_device_gateway` | `device_name?: string`, `scan_network?: bool`, `gateway?: string` | 只读查询目标设备当前网关/通信路径、已配置网关列表及缓存（或实时扫描）设备 |
| `set_device_gateway` | `device_name?: string`, `gateway?: string`, `ip_address?: string`, `port?: int`, `address?: string`, `target_device_name?: string`, `create_gateway_if_missing?: bool`, `save?: bool` | 绑定目标设备的活动网关与通信路径（默认本地 `Gateway-1` / `127.0.0.1`），无网关时自动创建 |

### 5. 变量实时读写、批量写入与复合结构
| 工具名称 | 参数说明 | 功能描述 |
| :--- | :--- | :--- |
| `read_variables` | `names: string[]`, `application?: string` | 读取标量变量当前在线数值与质量状态 |
| `write_variable` | `name: string`, `value: string`, `force?: bool` | 写入单个变量数值（支持 IEC 枚举符号名自动解析）或执行在线强制 (Force) |
| `pulse_variable` | `name: string`, `pulse_ms?: int`, `pre_clear?: bool` | 向 PLC 变量发送瞬时脉冲（`置位 -> 保持 -> 复位`）并校验回读 |
| `wait_for_variable` | `name: string`, `target_value: string`, `operator?`, `timeout_ms?` | 在进程内高频轮询变量直到满足条件或超时返回，避免多次客户端往返 |
| `batch_write_variables` | `variables: object` | 原子性批量写入多个变量 |
| `unforce_variables` | `names: string[]` | 解除变量的在线强制状态 |
| `read_struct` | `name: string`, `application?: string` | 读取复杂结构体 (DUT) 的所有成员字段与在线数值 |
| `write_struct` | `name: string`, `values: object` | 批量向结构体各成员赋值 |
| `read_array` | `name: string`, `start_index?: int`, `count?: int` | 读取数组区间内的元素在线数值 |

### 6. 实时 Trace 示波器
| 工具名称 | 参数说明 | 功能描述 |
| :--- | :--- | :--- |
| `add_trace_variable` | `variable_name: string`, `trace_name?: string` | 向 Trace 示波器与图表添加采样监测变量 |
| `get_trace_info` | `trace_name?: string` | 获取 Trace 变量列表、触发器配置与采样设置 |
| `control_trace` | `action: string`, `trace_name?: string`, `trigger_enabled?`, `trigger_variable?`, `trigger_edge?`, `trigger_level?`, `post_trigger_samples?`, `record_condition?`, `every_n_cycles?`, `task_name?`, `auto_start?` | 控制 Trace 运行（`status`/`configure`/`download` 无弹窗强制覆盖/`start`/`stop`/`reset_trigger`）并配置硬件信号触发 |
| `analyze_trace` | `file_path?: string`, `trace_name?: string`, `filter_condition?: string`, `deadband?: number`, `include_series?: bool`, `start_ms?: number`, `end_ms?: number`, `max_points?: int` | 自动覆盖导出最新 `.trace` XML 或解析 `.csv` 数据（通道极值与峰值时间戳、跳变捕捉、条件检索与保峰降采样曲线） |

### 7. 日志系统集成
| 工具名称 | 参数说明 | 功能描述 |
| :--- | :--- | :--- |
| `setup_plc_logger` | `application?: string`, `buffer_size?: int` | 初始化 PLC 运行时内存环形日志记录器 |
| `read_plc_logs` | `application?: string`, `max_entries?: int` | 读取 PLC 运行日志条目 |
| `setup_device_logger` | `device?: string` | 挂载目标设备硬件诊断日志 |
| `read_device_log` | `device?: string`, `max_entries?: int` | 读取设备系统级硬件/固件日志 |
| `inject_code_log` | `pou: string`, `line: int`, `message: string` | 在指定代码位置安全注入调试跟踪日志 |

### 8. IDE 状态栏、诊断卡与视觉验收
| 工具名称 | 参数说明 | 功能描述 |
| :--- | :--- | :--- |
| `get_ui_indicator_status` | 无 | 获取 CODESYS 状态栏指示灯、宿主 IDE 版本与配置 (`ideVersion`、`ideProfile`、`uiMode`)、心跳、请求总数与诊断卡状态 |
| `capture_ide_screenshot` | `output_path?: string`, `max_width?: int` | 通过 Win32 `PrintWindow` 截取 CODESYS IDE 主窗口 PNG 图片用于视觉验收 |

### 9. 多实例 CODESYS 管理
| 工具名称 | 参数说明 | 功能描述 |
| :--- | :--- | :--- |
| `list_codesys_instances` | 无 | 列出本机所有在线注册的 CODESYS IDE 实例（`pid`、`pipeName`、`ideVersion`、`projectName`、`projectPath`、`uiMode`） |
| `switch_codesys_instance` | `pipe_name?: string`, `pid?: int`, `project_contains?: string` | 热切换当前 `CodesysMcpCli` 连接至另一个运行中的 CODESYS IDE 实例，无需重启 |
| `reload_plugin` | `dll_path?: string` | 进程内零重启热更新 `CodesysMcp.dll`（字节流加载、延迟断开管道、`reloadGeneration` 计数） |

### 10. 可视化 (Visu) 检查与生成
| 工具名称 | 参数说明 | 功能描述 |
| :--- | :--- | :--- |
| `list_visualizations` | 无 | 列出工程中的 `Visualization`、`VisualizationManager`、`WebVisu`（含 `startVisualization` / `htmFileName`）、`TargetVisu`（含 `startVisualization`）、`GlobalTextList` 与 `GlobalImagePool` 对象 |
| `export_visu_xml` | `visu_name: string`, `output_path?: string`, `recursive?: bool` | 原生导出 Visu 为 `.export` XML（对含子节点的容器默认自动 `recursive=true`，防止子节点丢失） |
| `inspect_visu_bindings` | `visu_name?: string`, `xml_path?: string` | 解析原生 Visu XML 中的 PLC 变量绑定（`ToggleVariable`、`TextVariable`、`Member_*`）、静态文本与 Frame `interfaceDeclaration`（支持离线 `xml_path`） |
| `import_visu_xml` | `xml_path: string`, `parent?: string`, `overwrite?: bool` | 零弹窗导入原生 Visu `.export` XML 文件（内置冲突自动解决处理器） |
| `create_visualization` | `visu_name: string`, `width?: int`, `height?: int`, `controls?: object[]`, `parent?: string`, `overwrite?: bool`, `interface_declaration?: string` | 基于 `GenericVisualElem` 通用引擎声明式创建原生 `Visualization` 画面（支持真实 `Button`、`Lamp`、`Textfield`、各类 `Switch`、`BarDisplay`、`ProgressBar`、`Checkbox`、`Slider`、`Meter`、`Potentiometer`、`SpinControl`、`ComboBox`、`ComboBoxArray`, `RadioButton`、`Frame`、`Table`、`Histogram`、`XYChart`、`Trend`、`RuntimeTrace`、`AlarmBanner`、`AlarmTable`），支持参数化 Frame（`interface_declaration` + `frame_references` + `frame_reference_parameters`）与 `.library` `POUs/` 池路径，自动装配工程级管理器对象（`AlarmConfiguration` + `AlarmGroup` + 伴生 `TextList` 消息文本独立提交 + `TrendRecordingManager`/`TrendRecordingObject` + `ElementPacketBundle`），支持 `data_array` / `x_variable` / `y_variable` / `curves` / `task_name` / `trace_variables` / `alarm_expression` / `alarm_message` 数据绑定、多页/弹窗动作（`change_visu`、`open_dialog`、`close_dialog`）、`Colors`/`Color variables` 自动分流，并针对重复 `State variables.Invisible`、空 `VisuFbGroup`、未配置 `VisuFbWebBrowser` 输出非阻断预防性 `warnings`/`hints` |
| `edit_visualization` | `visu_name: string`, `interface_declaration?: string`, `operations?: object[]` | 增量盘点（不传 `operations` 与 `interface_declaration` 为只读清单）、更新 `interface_declaration` 或局部编辑（`add`/`update`/`delete`，含 `frame_reference_parameters`）已有 Visu 画面中的单个控件，保留其余控件与手工排版，支持通过 `InputConfigurationImpl.SetInputActions` 清空替换输入动作，并实机回读输出预防性 `warnings`/`hints` |
| `configure_webvisu` | `webvisu_name?: string`, `start_visualization?: string`, `htm_file_name?: string`, `login_visualization?: string`, `validate_target?: bool` | 通过 `IObjectManager` 读取或更新 `WebVisu` / `TargetVisu` 配置（`StartVisu`、`HtmFileName`、`LoginVisu`），默认校验目标画面并回读确认；在 PLC 在线登录态下自动提示重下载 |
| `capture_webvisu_screenshot` | `url?: string`, `output_path?: string`, `width?: int`, `height?: int`, `timeout_ms?: int`, `settle_ms?: int`, `clip_root?: bool`, `browser_path?: string` | 可选只读工具：通过无头 Edge/Chrome CDP 零依赖截取实时 WebVisu PNG 图片，无浏览器或端口不可达时优雅降级并返回 `hints` |

### 11. 设备树与 SoftMotion 自动化
| 工具名称 | 参数说明 | 功能描述 |
| :--- | :--- | :--- |
| `configure_softmotion` | `action?: string`, `device_name?: string` | 查询/启用/禁用 PLC 设备上的 SoftMotion（`status` 默认只读、`enable`、`disable`），SP22 走 `ScriptSoftMotionPLCSettingsProvider`、SP20 自动回退 `SoftMotionPLCSettings`/`CH`，过滤编译前 `int.MaxValue` 哨兵值并在在线态拦截修改 |
| `add_device` | `parent: string`, `name: string`, `type: int`, `id: string`, `version?: string`, `module?: string`, `overwrite?: bool` | 在父节点下新增子设备（如 `SoftMotion General Axis Pool` → `SM_Drive_Virtual`，`type=1024`，`id="FFFF 0001"`），省略 `version` 或传 `"*"` 时自动解析已安装最新版本，`overwrite=false` 时幂等，在线态拦截修改 |
| `remove_device` | `name: string`, `confirm_root?: bool` | 移除子设备节点（优先 `remove()`，插槽兜底 `unplug()`），默认拒绝删除根 PLC 设备（需 `confirm_root=true`），在线态拦截修改 |
| `get_device_parameters` | `device_name: string`, `filter?: string`, `include_sub_elements?: bool` | 只读枚举设备自身 `device_parameters` 与所有 `connectors[*].host_parameters`（覆盖 `SM_Drive_Virtual` 位于 connector 0 的 `AXIS_REF` 参数）及嵌套复合子元素 |
| `set_device_parameters` | `device_name: string`, `parameters: object` | 两阶段 fail-fast 批量写入设备参数，支持限定路径、`<SectionPrefix>.<ParamName>`（如 `AXIS_REF.fSWLimitPositive`）、顶层数字 ID 及唯一叶子名，校验 `offline_access_rights` 并回读确认，在线态拦截修改 |

---

## 🧪 编译与自测命令

### 源码编译
使用系统内置 Roslyn 编译器直接编译 `CodesysMcp.dll` 和 `CodesysMcpCli.exe`：
```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

### 运行自动化单元测试与集成测试
一键运行全量测试集（C# 核心单元测试 + 可选 Python 协议集成测试）：
```powershell
powershell -ExecutionPolicy Bypass -File run_tests.ps1
```

---

## 📊 E2E 版本兼容性与可靠性矩阵 (v1.19.0)

### 当前基线 (v1.19.0)
- **核心更新**：新增无头 `.projectarchive` 归档打包与解包（`save_project_archive` #85、`extract_project_archive` #86，`#69`）、工程 `.~u` 锁预检与活跃 `codesys_mcp_pipe*` 管道发现（`#64`）、自定义 `Project Information -> Properties`（`DocFormat="reStructuredText"`、`Placeholder`，`#70`），以及库下载服务器管理与缺失库无弹窗下载（`manage_library_download_servers` #87、`download_missing_libraries` #88，`#63`）。
- **已注册工具**：共 **88** 个（**32** 个只读，另 `configure_softmotion`、`manage_softplc`、`manage_library_download_servers`、`download_missing_libraries` 支持条件只读模式）。
- **测试基线**：**322 项 C# 单元与隔离双 `AppDomain`（`3.5.20.50` / `3.5.22.20`）真 DLL 契约测试 + 24 项 Python 测试 PASS**。
- **历史变更**：完整发版记录（`v1.9.0`–`v1.19.0`）请参阅 [CHANGELOG.md](CHANGELOG.md)。

| 功能模块 | 工具数 | `3.5.20.50` (`CODESYS V3.5 SP20 Patch 5`) | `3.5.22.20` (`CODESYS V3.5 SP22 Patch 2`) |
| :--- | :---: | :---: | :---: |
| 1. 工程、任务与库生命周期管理 | 22 | PASS (契约 + 离线/IDE*) | PASS (22/22, 100%) |
| 2. 代码读写、组织、搜索、对比与镜像 | 18 | PASS (契约 + 离线/IDE*) | PASS (18/18, 100%) |
| 3. 编译诊断与 IDE 消息 | 4 | PASS (4/4, 100%) | PASS (4/4, 100%) |
| 4. 设备树与 SoftMotion 自动化 | 5 | PASS (双 AppDomain 契约*) | PASS (5/5, 100%) |
| 5. PLC 在线连接、控制与 SoftPLC | 8 | PASS (契约 + 单元*) | PASS (8/8, 100%) |
| 6. 变量 I/O、脉冲等待与复杂类型 | 9 | SKIP (SP20 SoftPLC 未激活*) | PASS (9/9, 100%) |
| 7. 实时 Trace 示波器 | 4 | PASS (4/4, 100%) | PASS (4/4, 100%) |
| 8. 日志系统与遥测诊断 | 5 | PASS (离线/IDE*) | PASS (5/5, 100%) |
| 9. Visu (HMI/WebVisu)、IDE 状态栏、多实例与热更新 | 13 | PASS (契约 + 离线/IDE*) | PASS (13/13, 100%) |
| **总计** | **88** | **PASS (契约 + 离线/IDE*)** | **PASS (88/88, 100%)** |

> `*` 已在 `CODESYS 3.5.22.20` + `CODESYS Control Win V3 x64` SoftPLC 在线环境完成端到端实测（零弹窗）；`CODESYS 3.5.20.50` 持续通过隔离双 `AppDomain` 真 DLL 契约测试与离线/IDE 套件验证。

### 运行手动 Stdio 演示脚本
在 CODESYS 运行状态下（无论是 IDE 模式还是后台无头模式），运行自动化测试：
```powershell
python test_cli_stdio.py
```

### 生成 Release 发行压缩包
一键在 `dist/` 目录下生成可供分发的发布压缩包：
```powershell
powershell -ExecutionPolicy Bypass -File package_release.ps1
```

---

## 📄 开源许可

基于 [MIT + NO CLAUDE License (MITNC-1.0)](LICENSE) 协议。
