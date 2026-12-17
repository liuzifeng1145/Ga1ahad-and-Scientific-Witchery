# Microsoft Store 提交资料（Ga1ahad and Scientific Witchery 0.5 · WinUI 3 原生版）

> 产品：`Ga1ahad and Scientific Witchery` · Store ID `9P1T2NSWT59S` ·
> Package/Identity/Name `55692B6F.Ga1ahadandScientificWitchery` ·
> Publisher `CN=6D3B89F9-1937-406E-9E72-0F86F8756975` ·
> PublisherDisplayName `我宣布个事叫我mc玩家`。

## 1. 包

- **新版完整包（待重新上传/校验）**：`GASW.WinUI-0.5.0.0-x64-store-unsigned.msix`（**114.55 MB**，SHA-256 `57A0572B636371A07C8F32FB5BBC0E3933A521CDA764609F650D6843E5076959`；真实产品身份，.NET 8 自包含；内置 Agent 运行组件 `Assets/agent.zip`，首次启动自动释放到 `%LOCALAPPDATA%\Programs\GASW` 并启动 Agent；未签名由 Store 重签）。
- 旧包（59.62 MB，不含 Agent）已废弃，被上述完整包替换。
- 本机验证：`GASW.WinUI-0.5.0.0-x64-local-test-signed.msix`（同身份同内容，用匹配 Publisher 的本地证书签名；安装 Status Ok、PFN `55692B6F.Ga1ahadandScientificWitchery_wgj5evnyh8ewy`、窗口标题全名、连接本机 Agent 8902）。
- 系统要求：`TargetDeviceFamily Windows.Desktop MinVersion 10.0.17763.0`（Windows 10 1809 及以上，Windows 11 推荐）。
- 能力：`runFullTrust`（桌面应用标准受限能力；提交说明见下）。

**runFullTrust 说明（可直接粘贴）：**
> 本应用是 Windows 桌面硬件监控与本地自动化工具：读取本机 CPU/GPU/内存/温度/网络/外部设备读数并在界面显示；启动用户在应用内配置的本地应用快捷项；通过本机回环地址（127.0.0.1）连接用户自行运行的 Agent。不收集、不上传任何数据；不含遥测、广告或崩溃上报。

## 2. 商店列表（中文）

- **产品名称**：Ga1ahad and Scientific Witchery
- **简短描述（≤270 字）**：把电脑当房间：实时硬件占用率、CPU/GPU 独立温度、网络吞吐、外部设备监测与历史记录，支持手机远程查看、快捷启动与媒体控制。WinUI 3 原生界面，本机数据不出电脑。
- **完整描述**：

  Ga1ahad and Scientific Witchery 是一台电脑的桌面侧调度器，把硬件观测、能力调用、场景与自动化组织成「智能家居」式的房间体验。

  **主要功能**
  - 概览：CPU / GPU 负载、内存占用率、温度、网络与风扇等实时读数
  - 历史：默认最近 30 分钟，另有 1 小时 / 6 小时 / 24 小时 / 开机以来；时间轴按所选范围相对显示（-30m / -20m / -10m / 现在）；CPU、GPU 温度独立曲线；内存占用率并入负载；网络独立统计；外部设备监测（仅当前接入的存储 / USB / 蓝牙 / 手柄）；5 秒采样；历史落盘，重启不丢
  - 传感器与进程：完整传感器列表、进程占用与游戏识别
  - 数据源：AIDA64 / HWiNFO64（可选）+ 内置原生数据源
  - 能力与快捷启动：启动在本机配置的应用，媒体播放/暂停与切歌
  - 外观：浅色 / 深色 / 跟随系统，Mica / Acrylic、自定义强调色（含色号）、背景图与面板不透明度
  - 多语言：简体中文、繁體中文（台灣 / 香港）、English、日本語
  - 手机互联：Android 客户端可通过你自建的中继查看与控制；中继由你自己部署

  **隐私**
  - 官方不运营任何公共服务器，不收集你的数据；数据默认只在本机
  - 只有你主动配置自建中继后，数据才会经你指定的中继转发到你的手机
  - 无统计、无广告、无崩溃上报 SDK

  **系统建议**
  - Windows 11：推荐本 WinUI 3 原生版
  - Windows 10：可使用官网 WebView2 标准版（本包最低支持 Windows 10 1809）
  - Windows 7：兼容版不纳入 0.5，计划随 1.0 推出

- **功能列表（Features，最多 20 条）**：实时硬件监控；CPU/GPU 独立温度曲线；历史记录（30 分钟 / 1 小时 / 6 小时 / 24 小时 / 开机以来）；外部设备监测；网络吞吐独立统计；进程与游戏识别；快捷启动；媒体控制；多语言（中/繁/英/日）；Mica/Acrylic 与自定义强调色；自定义背景图与不透明度；本机 Agent + 自建中继。
- **类别**：实用工具 / 系统监控（Utilities & tools）或 开发者工具（按商店可选类目选择更贴近者）
- **隐私政策 URL**：`https://gitee.com/liuzifeng114514/Ga1ahad-and-Scientific-Witchery/blob/master/docs/PRIVACY.md`
- **支持 URL**：`https://gitee.com/liuzifeng114514/Ga1ahad-and-Scientific-Witchery`（或官网 `https://site.liuzifeng.top/Ga1ahad-and-Scientific-Witchery/`）
- **年龄分级**：无暴力、无成人内容、无赌博、无用户生成内容、无广告、无内购；可选联网为自建中继/局域网；建议「所有人 / 3+」。若问卷询问「用户可否在线互动」，说明仅用户自己的设备之间通过自建中继连接，无公共社交功能。
- **系统要求**：Windows 10 版本 1809（build 17763）及以上，x64；推荐 Windows 11。需要 .NET 8（包内已自包含）；MSIX 完整版已内置 Agent 运行组件，首次启动自动释放并启动，无需单独安装；若本机已装标准版则共用现有 Agent；客户端通过 `127.0.0.1:8902` 连接。
- **What's new（0.5）**：WinUI 3 原生版首发；历史页全新（最近 30 分钟默认、相对时间轴、CPU/GPU 独立温度、内存占用率、独立网络、外部设备监测；历史落盘）；五语言；全名品牌 Ga1ahad and Scientific Witchery；自定义强调色/背景图/不透明度。

## 3. 商店列表（English）

- **Short description (≤270 chars)**: Your PC as a room: live CPU/GPU load, separate CPU/GPU temperatures, memory usage, network throughput, external device monitor and history, plus phone remote view, quick launch and media controls. WinUI 3 native UI; data stays on your PC.
- **Description**: Ga1ahad and Scientific Witchery is a desktop orchestrator for one machine: live hardware readings, capabilities, quick launch and phone remote view. Features: live overview (CPU/GPU load, memory, temperatures, fans), History (default last 30 minutes; 1h/6h/24h/since boot; relative time scale; separate CPU/GPU temperature curves; memory usage in the load chart; independent network throughput; connected external devices only; 5-second sampling; persisted across restarts), full sensor list and processes, AIDA64/HWiNFO64 + built-in native sources, quick launch and media controls, light/dark/system with Mica/Acrylic, custom accent colour, background image and panel opacity, five languages, and an Android client via your self-hosted relay. No public servers, no telemetry, no ads; data stays local unless you configure your own relay.
- **Privacy policy**: same URL above.
- **Age rating**: Everyone / 3+ (no objectionable content, no ads, no IAP, no public social features).

## 4. 图标与截图

- 图标已导出到 `C:\Users\liuzi\Downloads\GASW-0.5-store\icons\`：`icon-300x300.png`（商店列表 300×300）、`StoreLogo.png`、`Square150x150Logo.png`、`Square44x44Logo.png`、`Square310x310Logo.png`、`Wide310x150Logo.png`、`AppIcon.ico`。
- Store 截图建议尺寸（4:3）：`1920×1440` 或 `1600×1200`；至少 1 张，建议 4–6 张：概览、历史（30 分钟相对时间轴）、外观/设置、能力/快捷启动、数据源、传感器。可由当前运行中的 WinUI 3 原生界面截取。
