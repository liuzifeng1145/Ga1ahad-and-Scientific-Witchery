# GASW WinUI 3 原生客户端（0.5）

0.5 的 PC 端是 **两套 UI 方案**，不是换皮：

- **UI A · 官网标准版**：现有 WebView2 控制台（`apps/windows-agent/web`），官网主下载，功能完整。
- **UI B · Microsoft Store 版**：本目录的 WinUI 3 原生客户端，Fluent 控件 + Mica 背景，面向 MSIX / 商店分发。

两套 UI 共用同一个 `GASW.Agent`、能力注册表、中继、配置与设备绑定；并行维护，不互相替换。

**功能定位：WinUI 3 与 WebView2 都是完整功能版**。WinUI 不是精简版/陪跑版；能力、传感器、快捷启动、媒体、设置、中继、后台运行等与 WebView2 版对齐，只在 Fluent/Mica 交互与视觉细节上不同。

## 当前状态（2026-12-16）

- WinUI 3 / Windows App SDK 2.7.2 工程已可编译运行
- 已实现：自定义标题栏、Mica、NavigationView；概览、传感器、进程、历史、数据源、能力、快捷启动、设置
- 概览按 Web 对齐：设备总览、四指标、媒体、快捷启动、处理器/显卡（含 mini 趋势）、功耗、内存（含 DIMM）、网络、磁盘活动时间、存储空间、风扇与供电
- 设置按 Web 对齐：外观、WinUI 毛玻璃/背景、采样（含精确值）、静默、8 点风扇曲线/手动/自动/预设、告警阈值、检查更新、设备名、数据源、自启、中继状态、关于；控制台字体与界面语言切换暂未接入 WinUI
- 传感器搜索；进程 CPU/内存排行；历史趋势图；数据源/配对 PIN/中继状态；能力按参数动态生成调用表单；快捷启动增删与启动；设置含设备名、采样、数据源、静默音量、自启、中继状态
- 连接本机 Agent：自动读取 `%LOCALAPPDATA%\GASW\config.json` 的 `httpPort`（当前机器是 8902），不再写死 8901
- 已用真实 Agent 数据验证：设备名、CPU/GPU/内存/温度、媒体、快捷启动
- MSIX 打包链路已跑通：`AppPackages\Gasw.WinUI_0.5.0.0_x64_Test\Gasw.WinUI_0.5.0.0_x64.msix`（57.5 MB，未签名测试包）
- 尚未提交 Microsoft Store；Publisher 为占位 `CN=GASW`，需换成 Partner Center 的 Publisher

## 与 Web 控制台的区别

| | WebView2 标准版 | WinUI 3 原生版 |
| --- | --- | --- |
| 视觉 | Aether Glass，自定义深色主题 / 透明主题 / 背景图 | 系统 Fluent + Mica + 系统强调色，不自带 Web 皮肤 |
| 导航 | 自绘侧栏 | `NavigationView` |
| 主题 | 控制台主题分段 + 透明主题 | 跟随系统 / 浅色 / 深色（WinUI `ElementTheme`） |
| 分发 | 官网 `latest/GASW-Setup.exe` | Microsoft Store（MSIX） |
| 定位 | 全功能主下载 | 原生体验、商店渠道、系统集成 |

## 构建

需要 .NET 8 SDK（仓库内便携 SDK 位于 `.tools\dotnet`）与 NuGet 网络：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File apps\windows-winui\build.ps1
```

输出：

```text
apps\windows-winui\bin\x64\Debug\net8.0-windows10.0.19041.0\win-x64\GASW.WinUI.exe
```

当前使用 `WindowsPackageType=None` 做免打包开发运行；`WindowsAppSDKSelfContained=true` 自带 Windows App SDK 运行时。

## 架构

```text
WinUI 3 Shell (this project)
   ├─ OverviewPage       → GET /api/state, /api/quicklaunch
   ├─ CapabilitiesPage   → GET /api/capabilities, POST /api/capabilities/invoke
   ├─ QuickLaunchPage    → process.launch
   └─ SettingsPage       → 主题 / 双版本说明 / Agent 连接
                │
        GASW.Agent (127.0.0.1:8901)  ← 共用
                │
        Cloudflare Relay / Android
```

WinUI 不直接改配置，只通过 Agent API 读写；避免两套 UI 各自维护一份状态。

## Microsoft Store 准备

已产出未签名测试 MSIX。正式上架前：

- 在 Partner Center 创建应用 / 保留名称，拿到 Publisher（`CN=...`）
- 把 `Package.appxmanifest` 的 `Identity Publisher` 换成真实 Publisher，`Identity Name` 换成商店保留的 Package/Identity Name
- 用商店要求的证书签名（或让 Partner Center 用上传的包重新签名），准备商店图标与 4:3 截图
- 用 `dotnet build ... -p:WindowsPackageType=MSIX -p:GenerateAppxPackageOnBuild=true` 出包后上传 `.msix` / `.msixbundle`

后续打包路线：

1. 增加 `Package.appxmanifest`（Package identity、显示名、图标、`runFullTrust` 能力）
2. 切换 `WindowsPackageType=MSIX`，生成 MSIX / MSIX Bundle
3. 准备 44/50/150/310 等商店图标与 4:3 宣传图
4. 在 Partner Center 创建应用、填写隐私策略与商店描述
5. 用 Store 签名/受信任证书打包并提交认证

商店版（WinUI 3）与官网版（WebView2）使用不同分发通道；商店版不要尝试静默安装官网版，反之亦然。

## 下一步

- 监听/推送与连接状态提示（InfoBar / 断线重连）
- 透明 / Mica 材质设置与快捷键
- 本机化：中文 / English / 日本語
- MSIX 打包与商店清单


## MSIX 打包已修复（0.5 最终包）

两个根因（均已修复并实测安装 + 启动成功）：

1. **EntryPoint 错误**：`Package.appxmanifest` 里写死了 `EntryPoint="Gasw.WinUI.App"`。WinUI 3 single-project MSIX 必须使用 `EntryPoint="$targetentrypoint$"`（构建时解析为 `Windows.FullTrustApplication`）；写死 App 类名会被 TWinUI 当作 COM ActivateExtension，`Application.Start` 抛 `0x8001010E RPC_E_WRONG_THREAD`，表现为安装成功但打开无窗口。
2. **DeploymentManager 自动初始化**：WindowsAppSDK 2.7.2 对 packaged app 默认 `WindowsAppSdkDeploymentManagerInitialize=true`；在未安装 Main/Singleton 运行时的机器上初始化失败会静默 `Environment.Exit`（无 Application Error / .NET 事件）。GASW 不使用 Main/Singleton，故设置 `<WindowsAppSdkDeploymentManagerInitialize>false</WindowsAppSdkDeploymentManagerInitialize>`。

另外 MSIX 构建自动切 framework-dependent：

```xml
<PropertyGroup Condition="'$(WindowsPackageType)' == 'MSIX'">
  <WindowsAppSDKSelfContained>false</WindowsAppSDKSelfContained>
</PropertyGroup>
```

（packaged self-contained 没有 activatableClass entries，会报 `0x80040154`；不要走这条路。）

构建：

```powershell
dotnet build apps\windows-winui\Gasw.WinUI.csproj -c Release -p:Platform=x64 ^
  -p:WindowsPackageType=MSIX -p:GenerateAppxPackageOnBuild=true
```

产物：`apps/windows-winui/AppPackages/Gasw.WinUI_0.5.0.0_x64_Test/Gasw.WinUI_0.5.0.0_x64.msix`（27.44 MB，已签名）。本机 `Add-AppxPackage` → Status Ok → AppsFolder 启动 → 窗口正常并连接 Agent 8902。

**商店提审前**：`Package.appxmanifest` 的 `Identity Name="Gasw.WinUI"` / `Publisher="CN=GASW"` 与开发自签证书只能用于本地测试；必须换成 Partner Center 保留名称后的真实 Identity 与 Publisher 证书重新打包/签名（否则商店会因身份/签名不匹配拒绝）。当前最终包：`C:\Users\liuzi\Downloads\GASW-0.5-final\GASW.WinUI-0.5.0.0-x64-signed.msix`。


## 0.5 最终 Store 候选包

- 文件：`C:\Users\liuzi\Downloads\GASW-0.5-final\GASW.WinUI-0.5.0.0-x64-store-candidate.msix`（59.63 MB，SHA-256 `999E33772E1EC704FE5A0C5FCB132057EB8EC37BC8A124A1C42ACAAFB2F7A947`）
- 构建参数：`-p:WindowsPackageType=MSIX -p:SelfContained=true -p:GenerateAppxPackageOnBuild=true`（.NET 8 自包含进包；WindowsAppSDK 仍 framework-dependent；MSIX 条件下自动 `WindowsAppSDKSelfContained=false`）
- 为什么 `SelfContained=true`：framework-dependent .NET 包在干净机器无 .NET 8 时会启动失败；Store 不替应用安装 .NET。候选包已含 coreclr/hostfxr，并实测安装 + 启动成功。
- 仍需替换 Identity/Publisher 后才能提审（详见最终 README）；CN=GASW 开发证书签名不可直接上传。
- 未完成：干净 Win11 虚拟机 / WACK / VCLibs 依赖验证。

## 0.5 完整版 Store MSIX（内置 Agent，替换旧 59.62 MB 候选包）

- 文件：`GASW.WinUI-0.5.0.0-x64-store-unsigned.msix`
- 大小：114.55 MB（120,118,803 字节）
- SHA-256：`57A0572B636371A07C8F32FB5BBC0E3933A521CDA764609F650D6843E5076959`
- 身份：`55692B6F.Ga1ahadandScientificWitchery` / `CN=6D3B89F9-1937-406E-9E72-0F86F8756975` / 0.5.0.0（未签名，Store 重签）
- 变更：包内新增 `Assets/agent.zip`（54.9 MB，Agent 运行组件），总包 59.62 → 114.55 MB；WinUI 客户端首次启动时若本机无 Agent，会自动释放到 `%LOCALAPPDATA%\Programs\GASW` 并启动 Agent；若已装标准版则直接共用；无需用户另行安装安装器
- 本地验证（干净状态：无 `GASW.Agent.exe`、无 Agent 进程）：`Add-AppxPackage` 安装 Status Ok → 启动后自动释放 Agent + 启动进程 + `/api/ping` 200 + WinUI 窗口正常并持续读取数据；本地测试签名包 SHA-256 `327080751DF1D91DE30FD83A8BC4570FC16F00B75EC976B14452B5DB469C5CDD`
- 构建：`dotnet build apps\windows-winui\Gasw.WinUI.csproj -c Release -p:Platform=x64 -p:WindowsPackageType=MSIX -p:SelfContained=true -p:GenerateAppxPackageOnBuild=true`；Unsigned：追加 `-p:AppxPackageSigningEnabled=false`；测试签名：默认启用（证书 thumbprint `6DE408C930422EEA71332B904A04807338CCE6F1`）
- 上传 Store 时使用 **未签名包**（`...-store-unsigned.msix`）；`...-local-test-signed.msix` 仅用于本机验证
