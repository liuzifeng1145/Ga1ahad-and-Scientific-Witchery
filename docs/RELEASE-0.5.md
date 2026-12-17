# Ga1ahad and Scientific Witchery 0.5 · 功能完整版

自 0.5 起，软件名称统一使用全名 **Ga1ahad and Scientific Witchery**（技术标识保留）。

## 下载

| 平台 | 文件 | 大小 | SHA-256 |
| --- | --- | --- | --- |
| Windows 10 推荐 · WebView2 标准版 | `GASW-Setup-0.5.exe`（0.5） | 83.15 MB | `23670A411EA9AF5AD6EEB777C7DCF24DF85E179237EED54E6C29E09041FAE03F` |
| Windows 11 推荐 · WinUI 3 原生版（主下载：GitHub 完整离线包，自带 Agent，断网可装，管理员运行） | `GASW-WinUI3-Setup-0.5-Offline.exe`（0.5） | 143.1 MB | `8BE8C60078DAC92287C75D9B60201E16CEB7DF1586FAB78FA0BFD77F61DC65EE` |
| Windows 11 · WinUI 3 轻量包（Gitee 大陆备用，自动下载 Agent） | `GASW-WinUI3-Setup-0.5.exe`（0.5） | 88.2 MB | `847FA43661A99759EB98E25BE8FC77920681046BBD17C63528473CDFD976EE46` |
| WinUI 3 按需 Agent 运行组件 | `GASW-AgentRuntime-0.5.zip`（0.5） | 54.9 MB | `E4418AE389A8F626BCA199D1DED7E08F40A66699C9ECAC4BB6CA1AEDA3287B2D` |
| Android | `GASW-android-0.5.apk`（0.5 / versionCode 9） | 29.73 MB | `1B7BCE0DA1CA804174FB3DDD5FD37677DAE8A2357935FD918739B2B87290447F` |
| Microsoft Store / MSIX（**完整版，内置 Agent**；已上架 Microsoft Store） | `GASW.WinUI-0.5.0.0-x64-store-unsigned.msix` | 114.59 MB | `BA601C429FEF876B3386DD36AE83532DB503BF4116CE1F0FB09DE4CB781C6018` |

## 0.5 重点

- 历史页：默认「最近 30 分钟」，另有 1 小时 / 6 小时 / 24 小时 / 开机以来；X 轴为所选范围的相对时间尺度（-30m / -20m / -10m / 现在），不显示现实钟点；窗口按开机时长裁剪，不足 1 小时不假装满窗口
- 历史落盘：Agent 重启不丢；修复启动瞬间内存 0% 假样本；5 秒采样，满 1 小时 721 点
- 曲线恢复 0.3/0.4 原版平滑样式（Catmull-Rom + 面积渐变 + 固定 0–100 纵轴）；新增 CPU/GPU 独立温度、内存占用率进负载栏、独立网络吞吐、外部设备监测（仅当前接入）
- 三端五语言：Android 317 键 × 5、Web 433 条 + 71 规则、WinUI 270 条 + 63 条 Agent 文案；EN/JA 无中文应用文本，繁中简体残留 0
- 两个 Windows 安装器（WebView2 标准版 / WinUI 3 原生版）默认以管理员身份运行（UAC 提权）
- 开机后台自启（不弹窗）：Agent、中继与 Cloudflare 隧道以隐藏方式随登录启动；WinUI 3 界面不会在登录时自动弹出（WinUI 3 应用自身的后台/托盘自启列入 1.0 计划）
- Store 完整版 MSIX（114.55 MB）内置 Agent 运行组件（`Assets/agent.zip`）：首次启动自动释放到 `%LOCALAPPDATA%\Programs\GASW` 并启动 Agent，无需单独安装；已装标准版则共用；本地已在无 Agent 干净状态实测安装/释放/启动/取数成功；未签名包由 Store 重签；旧 59.62 MB 候选包已被替换
- WinUI 3 原生版主下载改为 GitHub 完整离线包（143.1 MB，自带 Agent，断网可装）；Gitee 单附件上限 100 MB，因此 >100 MB 只放 GitHub；Gitee 保留 88.2 MB 轻量包（自动下载 Agent）作大陆备用
- 能力注册表常态化修复：Agent 连接中继后主动推送能力表，中继缓存并立即响应手机请求；中继 tick 限流到 1 秒降低延迟；Android 自动重试并保留上次能力表
- WinUI 3 原生版独立安装包：`GASW-WinUI3-Setup-0.5.exe`（约 88 MB，自带 WinUI 3 Fluent 安装界面、独立目录与卸载器；不安装 WebView2 版，Agent 缺失时自动下载 `GASW-AgentRuntime-0.5.zip` 约 55 MB；卸载只删 WinUI3、保留 Agent/数据/WebView2 版）；Microsoft Store / MSIX 仍Microsoft Store 已上架
- WinUI 3 原生版：真实 Store 产品身份、.NET 自包含 MSIX、本机安装启动验证通过；Microsoft Store 已上架
- 系统支持：Windows 11 推荐 WinUI 3（Microsoft Store 已上架）；Windows 10 推荐 WebView2 标准版；Windows 7 兼容版不纳入 0.5，计划随 1.0 推出（WebView2 方案，后续虚拟机验证兼容性）
- Android 外观界面模式：原「XP」位置改为「WinUI 3」，作为真正的第二套 UI 模式启用（选中立即切换完整 WinUI 3 风格界面：Fluent 表面、WinUI 强调色、NavigationView 导航、卡片/控件重排；标准 UI 保持原样）
- Android 历史页与 PC 统一：默认 30 分钟，另有 1 小时 / 6 小时 / 24 小时 / 开机以来；按机器 uptime 裁剪窗口，5 秒步长
- 全名品牌：应用名、安装器、托盘、服务显示名、Web 控制台、Android、WinUI、官网统一为 Ga1ahad and Scientific Witchery
