# GASW · Windows 主端

Windows 上常驻的采集与广播进程。零运行时依赖：.NET Framework 4.8（Windows 10/11 自带）+ 一个 exe + 一个 `web/` 目录。

> 0.1.0-alpha 是 GASW 的独立重改版：包名、数据目录与传感器 ID 均已与 Excαlibur 分离；
> 新手引导不再包含音乐；不启用自动更新。当前仍以观测与连接能力为主，能力/场景调度在
> 后续版本接入。

## 运行

默认就是桌面应用：一个 WebView2 窗口显示控制台，关闭窗口即缩到托盘继续采样。

```powershell
# 桌面窗口 + 托盘（推荐）
.\GASW.Agent.exe

# 只留托盘，不弹窗口（开机自启用的就是这个）
.\GASW.Agent.exe --minimized

# 调试：保留控制台窗口
.\GASW.Agent.exe --console

# 只跑服务、不出窗口（服务化 / CI）
.\GASW.Agent.exe --headless

# 打印一份 snapshot + tick JSON 后退出
.\GASW.Agent.exe --dump

# 打印数据源与传感器清单
.\GASW.Agent.exe --selftest
```

窗口里就是本地控制台，同一份页面也能用浏览器打开 `http://127.0.0.1:8899/`；同一局域网内手机访问 `http://<内网IP>:8899/` 需要托盘/控制台显示的 4 位 PIN。

窗口实现见 `src/Ui/MainWindow.cs`（WebView2 + 原生窗口 chrome + 深色标题栏），托盘与生命周期在 `src/Ui/DesktopShell.cs`。WebView2 缺失时会自动改用默认浏览器，并给出安装引导。

## 数据源优先级

| 顺序 | 数据源 | 读取方式 | 说明 |
| --- | --- | --- | --- |
| 1 | AIDA64 Extreme | 共享内存 `AIDA64_SensorValues`（XML 片段）、注册表 `HKCU\Software\FinalWire\AIDA64\SensorValues` | 需要在 AIDA64 中开启「外部应用程序 → 启用共享内存」 |
| 2 | HWiNFO64 | 共享内存 `Global\HWiNFO_SENS_SM2`（头驱动的结构解析） | 需要开启 Sensors → Shared Memory Support，并保持传感器窗口 |
| 3 | GASW Native | WMI + PDH + NVML + 注册表 | 始终可用：CPU 占用/频率、内存、磁盘、网络、GPU 负载/温度/功耗/风扇、进程 |

规则：**只有处于 Live 状态的数据源才会参与指标计算**；`stale`（例如 AIDA64 已退出、只剩过期注册表值）与 `absent` 只用于 UI 提示，不会污染实时读数。指标按「CPU 温度 → CPU 占用 → GPU 温度 …」逐字段回落。

## 端口与安全

* 监听 `0.0.0.0:8899`（`config.json` 可改 `httpPort`）。
* 回环地址无需认证；局域网访问一律校验 4 位 PIN（10 分钟轮换）。
* 中继链路使用设备令牌（32 字节随机，服务端只存 sha256）与 WSS。
* 配置与日志位于 `%LOCALAPPDATA%\GASW\`：`config.json`、`agent.log`。可用 `GASW_DATA_DIR` 覆盖为便携模式。
* `GASW_TLS_INSECURE=1` 仅用于自签证书调试。

## 构建

```powershell
# 首次：下载 Roslyn 编译器到 ../../.tools（也可直接用 Windows 自带的 csc）
.\build.ps1            # 产物：dist\GASW.Agent.exe + web + WebView2 运行时 DLL
.\build.ps1 -Debug     # 带调试符号
```

依赖 `WebView2` SDK 的两个托管 DLL（`Microsoft.Web.WebView2.Core.dll` / `.WinForms.dll`）与 `WebView2Loader.dll`，构建脚本会从 `.tools\webview2` 复制到输出目录；`tools\bootstrap.ps1` 可以自动下载。

编译器为 `Microsoft.Net.Compilers.Toolset`（Roslyn 4.11，csc.exe），目标框架 .NET Framework 4.8；引用直接取自 `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319`，因此不需要 Visual Studio 或 .NET SDK。

## 代码结构

```
src/
  Core/        Json（自研序列化）、Config、History（24h 环形缓冲）、Util/Log
  Sensors/     Model、SensorHub（合并/回落/告警）、Aida64Provider、HwinfoProvider、NativeProvider
  Net/         WebSockets（服务端+客户端）、HttpServer（静态资源 + JSON API + /ws）、RelayClient
  Ui/          Tray（NotifyIcon + 菜单 + 开机自启）
  Program.cs   入口：托盘 / headless / dump / selftest
web/           iOS 风格控制台（无构建步骤：index.html + style.css + app.js）
```

## HTTP API

| 方法 | 路径 | 说明 |
| --- | --- | --- |
| GET | `/` | 控制台 |
| GET | `/api/state` | `{hello, snapshot, tick}` 一次性快照 |
| GET | `/api/history?seconds=&step=` | 历史序列（`cpu/gpu/mem/temp/netDown/netUp`） |
| GET | `/api/pair` | `{pin, endpoints[], device}` |
| POST | `/api/command` | `{action:"rename"|"setThreshold"|"refreshSensors"}` |
| GET | `/api/relay/status` | 中继状态、账户、待授权代码 |
| POST | `/api/relay/config` | `{url}` |
| POST | `/api/relay/login` | 开始设备代码登录 |
| POST | `/api/relay/poll` | 轮询授权结果（成功后自动 claim 设备并连接） |
| POST | `/api/relay/disconnect` | 断开并清除设备令牌 |
| GET | `/api/source/launch?app=aida64|hwinfo` | 启动对应软件以便开启共享内存 |
| WS | `/ws?pin=` | 实时推送（见 `packages/protocol/PROTOCOL.md`） |
