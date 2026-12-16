# GASW

**Ga1ahad and Scientific Witchery** · **加拉哈德1号与科学性巫术**

> 仓库：[gitee.com/liuzifeng114514/Ga1ahad-and-Scientific-Witchery](https://gitee.com/liuzifeng114514/Ga1ahad-and-Scientific-Witchery)
>
> 官网（预览）：[www.liuzifeng.top/Ga1ahad-and-Scientific-Witchery](https://www.liuzifeng.top/Ga1ahad-and-Scientific-Witchery/)

> 用智能家居的调度思路，管这台电脑。能力是设备，场景是按钮，自动化是规则。

<div align="center">
  <img src="docs/assets/banner.png" alt="GASW · Ga1ahad and Scientific Witchery" width="100%">
</div>

GASW 是一个**桌面侧调度器**：把 Windows 主机当成智能家居里的一个「房间」，把媒体、音量、屏幕、风扇、免打扰、进程这些动作抽象成**能力**，再用**场景**与**自动化**把它们串起来。主机仍然是电脑，手机只是遥控器，中继是总线。

当前版本：**0.4**（0.5 开发中）（字体限制解除 + 快捷启动持久化 + 手机端 0.4）。

当前阶段：**0.4 开发版**。2026-12-01 起 Excαlibur 1.3 取消，GASW 成为唯一主线；0.3 已完成能力页、快捷启动、SMTC、后台启动与 Cloudflare 中继，0.4 继续打磨，详见 [docs/CAPABILITIES.md](docs/CAPABILITIES.md) 与 [docs/RELEASE-0.4.md](docs/RELEASE-0.4.md)。

### 下载 0.4

- Windows 安装器：[GASW-Setup.exe](https://gitee.com/liuzifeng114514/Ga1ahad-and-Scientific-Witchery/releases/download/latest/GASW-Setup.exe)
- Android APK：[GASW-android.apk](https://gitee.com/liuzifeng114514/Ga1ahad-and-Scientific-Witchery/releases/download/latest/GASW-android.apk)
- 0.4 Release：[v0.4](https://gitee.com/liuzifeng114514/Ga1ahad-and-Scientific-Witchery/releases/tag/v0.4)
- 0.4 宣传片：[GASW-0.4-promo.mp4](https://gitee.com/liuzifeng114514/Ga1ahad-and-Scientific-Witchery/releases/download/v0.4/GASW-0.4-promo.mp4)

> [!IMPORTANT]
> **版本号策略**：**0.1 是基线正式版；0.2 是历史正式版**（手机能力独立界面）；**0.3 / 0.3.1 / 0.3.2 是能力与稳定性迭代；0.4 是当前版本**；**0.5 是功能完整版**；**1.0 是真正的大版本**，主题是手机与电脑双向互通——电脑可以查询手机的数据。

> [!NOTE]
> ### 关于名字里的 Ga1ahad
>
> `Ga1ahad` 里的 **`1` 是数字 1**，不是字母 `l`；这是 Mili 曲名里的字形写法。
>
> 正式名称是 **Ga1ahad and Scientific Witchery**，中文名 **加拉哈德1号与科学性巫术**，缩写 **GASW**。
> 名称取自 [Mili](https://projectmili.com/) 第二张专辑 *Miracle Milk*（2016）的同名曲；GASW 与 Mili 无隶属关系，封面与词曲版权归原权利人所有。

## 缘起：它原本是 Excαlibur 的 2.0

GASW 最早并不是一个从零开始的新产品，而是 **Excαlibur 的 2.0 设想**：不再只做硬件观测，而是借用智能家居的「设备 / 能力 / 场景 / 自动化」范式，把电脑当成可以被编排的房间。

在 2026-11-29 的讨论里，这个设想被正式拆成独立软件：**要做的功能已经不同，所以它不再作为 Excαlibur 的 2.0 发布，而是独立产品 GASW**。原始讨论保存在 `session-4827397d-36c1-4677-ade8-6bf1b7beefa6`，结论记录在 [docs/DECISIONS.md](docs/DECISIONS.md) ADR-009。

这决定了 GASW 的做法是 **「继承式独立」**：

- **先复制**：把 Excαlibur 1.2 整体作为功能基线，监控、中继、配对、Android 端都不丢。
- **再重写**：在副本上重新组织为能力 → 场景 → 自动化；共用底层与思路，但产品身份、版本号、发布节奏完全独立。
- **正式版起点**：0.2 作为当时正式版发布；0.3 系列继续能力迭代，0.4 为当前版本；0.5 做功能完整版。

所以 GASW 不是 Excαlibur 的 1.x 续作，也不是「换个名字的 2.0」；它是一个从 Excαlibur 生长出来、但已经独立成形的产品。

## 0.4 当前版本

0.4 从控制台字体限制解除开始，同时包含 0.3 系列的全部能力与修复。

- **控制台字体解除限制**：前端 / 后端 / HTTP 请求体三层 12 MB / 1 MB 限制全部移除，实测 13 MB 字体可上传
- **Windows 双版本 + 两套 UI 方案（0.5 进行中）**：WinUI 3 原生客户端已可编译运行，完整页面（概览 / 传感器 / 进程 / 历史 / 数据源 / 能力 / 快捷启动 / 设置），详见 [docs/WINUI.md](docs/WINUI.md)；UI A 官网标准版（WebView2 控制台，主下载）+ UI B Microsoft Store 专用版（WinUI 3 原生界面 / MSIX）；共用 Agent / 能力 / 中继，并行维护、不替换，详见 [docs/WINDOWS-EDITIONS.md](docs/WINDOWS-EDITIONS.md)
- **WinUI 专属外观**：Mica / Acrylic 毛玻璃、自定义背景图、强调色、面板不透明度，统一收进「外观」；与 Web 版外观自定义分开调
- **手机端能力栏（0.5 计划）**：底部导航改为 设备 / 能力 / 设置，「能力」固定在「设备」与「设置」之间
- **本地化大修复（0.5 进行中）**：Web 控制台、Android、WinUI 3 三端统一五语言（zh-CN / zh-TW / zh-HK / en / ja），清理漏网硬编码；WinUI 语言选择在「外观」，共用 Agent `lang`，详见 [docs/LOCALIZATION.md](docs/LOCALIZATION.md)
- **历史页升级（0.5）**：时间轴统一 1h / 6h / 24h；硬件占用率（CPU/GPU 负载 + 内存占用率）与温度（CPU/GPU 独立曲线）、网络吞吐（独立）分栏；新增外部设备监测（只显示当前接入的存储 / USB / 蓝牙 / 手柄）
- **透明主题（0.5 计划）**：主题面板半透明化，与自定义背景图联动，PC 控制台与 Android 同步
- **快捷启动完全自定义**：默认空列表，PC 添加/删除任意程序，手机能力页动态同步
- **快捷启动持久化**：修复 Agent 重启后配置丢失，`quickLaunch` 写入 `config.json`
- **PC 中继登录卡**：恢复即时显示
- **媒体控制**：Windows SMTC
- **静默音量**：可选夜间 50%，支持内置后台 / Windows 计划任务
- **中继**：Cloudflare 命名隧道 + 开机自启 + watchdog 自愈；正式弃用本地 quick tunnel
- **后台启动**：开机自启后只驻留托盘
- **Android 0.4**：能力页、快捷启动、媒体合并、完整设备参数、XP 主题、小组件刷新
- **60 秒动画宣传片**：7 幕、镜头推近、动态字幕、粒子层、扫光与多种转场

### 0.3.x 历史

| 版本 | 日期 | 主要内容 |
| --- | --- | --- |
| **0.3.2** | 2026-12-10 | 修复快捷启动重启丢失；`Config.Save()` 持久化 quickLaunch / 静默 / 字体 / 背景；PC 中继登录卡恢复 |
| **0.3.1** | 2026-12-08 | 可选静默 50% 音量（内置后台 / Windows 计划任务）；快捷启动自定义；主页能力入口修正；悄悄更新 |
| **0.3** | 2026-12-08 | 快捷启动、后台启动、SMTC、Cloudflare 命名隧道；能力入口、完整参数、XP 主题、媒体合并、小组件修复 |

### 0.3 官网与下载

- 官网更新日志：https://www.liuzifeng.top/changelog/
- 稳定无版本号下载：`releases/download/latest/GASW-Setup.exe` / `GASW-android.apk`
- 路线图 0.3 标记完成；后续版本保持计划状态

## 0.2 历史版本：包含什么

- **独立身份**：新品牌、独立包标识（`top.liuzifeng.gasw`）、独立安装目录与注册表项，不再与 Excαlibur 共用数据。
- **可构建重改版**：Windows 安装器（Inno 风格自绘安装器，C# 编译）与 Android APK 均可从本仓库源码构建。
- **继承 1.2 的观测与连接能力**：AIDA64 / HWiNFO / 原生三源传感器、Web 控制台、局域网 PIN、中继、扫码配对、SMTC 媒体控制、风扇曲线、桌面小组件。
- **新手引导无音乐**：安装包与引导流程不包含任何音轨。
- **独立的视觉与文案**：深绿 / 古金 / 象牙白，新图标、新控制台标题、新关于页。
- **发布策略（0.2 当时）**：0.2 是当时正式版；0.5 是功能完整版。在线更新检查走 **Gitee Release**，APK 使用 debug 签名，Windows 安装器未做代码签名。

## 0.2 第一块：能力注册表

控制台侧栏新增 **「能力」**：每个能力显示 id、状态、参数、风险级别，并可直接调用媒体控制、风扇手动/自动。Windows Agent 同时提供：

```http
GET  /api/capabilities         发现 + 最近调用审计
POST /api/capabilities/invoke  按 id 调用，参数再次校验
```

```json
{ "id": "fan.manual", "params": { "percent": 55 } }
```

已可用：`media.transport`、`fan.manual`、`fan.auto`、`device.rename`；音量、免打扰、启动进程登记为 `planned`，目标版本 **1.0**；屏幕亮度按设备能力决定是否暴露。`GASW.Agent.exe --capabilities` 可在不开 GUI 的情况下导出注册表，供构建校验与后续 Android 动态渲染使用。

手机端详情页也新增了 **「能力」** tab：通过 WebSocket 的 `capabilities` / `invoke` 帧读取同一份注册表，动态渲染状态、参数和最近调用，不在手机里硬编码能力列表。

**1.0 能力主清单**：主音量、免打扰、启动进程；Android 快捷设置磁贴（快捷菜单）也在 1.0 范围内。

网络吞吐已做硬件级接口检测：枚举物理 / 虚拟网口与速率，**新网口插入并联网后自动成为优先网口**；没有新网口时按实时流量、默认网关、链路速度自动回落，手机端显示当前自动选择的网口。

主音量已作为 `volume.set` 能力接入 Core Audio，可在 Windows 控制台或手机能力页设置；GPU 温度告警使用核心温度而非热点，只有超过 90 °C 才提醒。

0.2 起能力调用审计写入 `%LOCALAPPDATA%\GASW\capability-audit.json`（最近 200 条），重启保留；`GET /api/capabilities/audit` 可导出最近 50 条与总数。

存储设备、网络网口和 USB PnP 设备的接入 / 移除都会进入设备事件流，手机端显示最近事件；网络侧优先使用新接入的物理网口。

外观新增两种主题：**GASW 品牌色（默认）** 与 **OLED 纯黑**，Windows 控制台与 Android 接收端同步支持。

品牌标识统一使用 `site/assets/img/mark.svg`（GASW 六边形 α 标记），官网、安装器 / 托盘、Android 自适应图标与 Gitee 宣传图共用；LOGO 中的 G 使用鸿蒙黑体轮廓，官网原有排版字体保持不变。

## 🖼 界面

### 桌面控制台 · 概览

<p align="center">
  <img src="docs/assets/desktop-overview.png" width="940" alt="GASW 桌面控制台 · 概览">
</p>

<p align="center"><sub>实时读数 · 三源传感器 · 中继在线状态 · 风扇 / 功耗 / 内存</sub></p>

### 能力注册表

<p align="center">
  <img src="docs/assets/desktop-capabilities.png" width="940" alt="GASW 能力注册表">
</p>

<p align="center"><sub>4 个可用 / 8 个已登记 · 参数、风险、目标版本与调用审计</sub></p>

### 官网 · 桌面与手机

<table align="center">
  <tr>
    <td align="center"><img src="docs/assets/site-hero.png" width="680" alt="GASW 官网桌面版"></td>
    <td align="center"><img src="docs/assets/site-mobile.png" width="220" alt="GASW 官网手机版"></td>
  </tr>
  <tr>
    <td align="center"><sub>官网桌面版 · 能力 / 场景 / 歌词 / 路线图</sub></td>
    <td align="center"><sub>官网手机版 · 单列自适应</sub></td>
  </tr>
</table>

> 截图来自当前 0.1 构建与官网；Windows 控制台为真实本机数据，手机端 App 与桌面共用同一份能力注册表。

## 它不是什么

- **不是又一个监控面板**。监控是「感知层」，保留但不作为产品定义；GASW 的组织方式是能力 → 场景 → 自动化。
- **不做 IoT 硬件**。不接灯带、插座、传感器；被调度的对象始终是这台电脑。
- **不是 Excαlibur 的 2.0 续作**。它原本是 2.0 的设想，但因为功能不同已经独立成产品；不共享版本号，也不继承 Excαlibur 的发布节奏。
- **不是公开 beta**。0.1 只用于内部测试；正式版完成前不对外发布。

## 快速开始

### 使用构建产物

```powershell
# Windows 安装器（当前 0.4）
dist\GASW-Setup-0.4.exe

# Android
apps\android\build-output\GASW-debug.apk
```

开发版安装器未签名，SmartScreen / 360 可能提示未知发布者；APK 为 debug 签名，与 0.2 起同签名，可覆盖升级。建议把 `%LOCALAPPDATA%\Programs\GASW` 加入杀毒软件信任区。

### 从源码构建

```powershell
# Windows agent
powershell -NoProfile -ExecutionPolicy Bypass -File .\apps\windows-agent\build.ps1

# 安装器（会先构建 agent）
powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\build-installer.ps1 -Version 0.4

# Android（需要 JDK 21 + Android SDK 34）
powershell -NoProfile -ExecutionPolicy Bypass -File .\apps\android\build.ps1 -Test

# 官网本地预览
node tools/serve-site.mjs 8910
```

完整工具链、产物校验与常见问题见 [docs/BUILD.md](docs/BUILD.md)。

## 仓库结构

```
apps/
  windows-agent/   C# / .NET Framework 4.8 采集端 + WebView2 控制台
  android/         Kotlin / Jetpack Compose 手机端
  relay/           零依赖 Node.js 中继（WebSocket 总线）
installer/         自绘 C# 安装器（payload.zip 内嵌）
packages/
  protocol/        GASW Protocol v1
  design/          设计系统
site/              中英双语官网（静态 HTML）
tools/             构建、打包、NCM 转音频、站点预览
baseline/          原始 Excαlibur 1.2 安装包（只读，git 忽略）
docs/              构建、重改说明、决策记录
```

## 验证

```powershell
# Android 单元测试 + 构建
.\apps\android\build.ps1 -Test

# Agent 自检（数据源 / WebView2 / 传感器清单）
.\apps\windows-agent\dist\GASW.Agent.exe --selftest

# 安装器 payload 中不应出现 onboarding 音轨
# 见 docs/BUILD.md「产物校验」

# 站点：中英双语、390/1440 宽度无横向溢出、BGM 可播放
node tools/serve-site.mjs 8910
```

## ❤️ 支持作者（完全可选）

GASW 的代码以 **MIT** 开源，当前 0.1 开发版不收费、没有付费墙、没有功能限制。如果它帮你省了时间，可以通过下面的方式支持作者——**这只是对作者的支持，不影响软件本身，也不解锁任何功能**。

<table align="center">
  <tr>
    <td align="center"><img src="docs/assets/sponsor/wechat.png" width="220" alt="微信支付"></td>
    <td align="center"><img src="docs/assets/sponsor/alipay.png" width="220" alt="支付宝"></td>
  </tr>
  <tr>
    <td align="center"><b>微信支付</b></td>
    <td align="center"><b>支付宝</b></td>
  </tr>
</table>

<p align="center"><sub>长按或扫码；金额随意，一分也是心意 ☕</sub></p>

<div align="center">

| 其他支持方式 | 地址 |
| :---: | :--- |
| ⭐ 给仓库点 Star | [Gitee](https://gitee.com/liuzifeng114514/Ga1ahad-and-Scientific-Witchery) |
| 📺 关注 B 站 | <https://space.bilibili.com/1039201913> |
| 🐛 提 Issue / 建议 | [GASW Issues](https://gitee.com/liuzifeng114514/Ga1ahad-and-Scientific-Witchery/issues) |

</div>

## 👤 作者

**我宣布个事叫我mc玩家** —— 独立开发者 / 数码爱好者 / B 站 UP 主，Excαlibur、GASW 与站内资料存档的作者。

<div align="center">

| 平台 | 主页 |
| :---: | :--- |
| 📺 哔哩哔哩 | <https://space.bilibili.com/1039201913> |
| 🎮 小黑盒 | <https://www.xiaoheihe.cn/app/user/profile/61224411> |
| 🧑‍💻 作者主页 | <https://gitee.com/liuzifeng114514/> |
| 🐛 问题反馈 | [GASW Issues](https://gitee.com/liuzifeng114514/Ga1ahad-and-Scientific-Witchery/issues) |

</div>

GASW 的命名来自 [Mili](https://projectmili.com/) 的《Ga1ahad and Scientific Witchery》；后续产品继续沿用「一首 Mili 曲子对应一个产品定位」的命名策略。

## 命名与版权

- 正式名称：**Ga1ahad and Scientific Witchery**，中文名 **加拉哈德1号与科学性巫术**，缩写 **GASW**。
- 名称取自 [Mili](https://projectmili.com/) 第二张专辑 *Miracle Milk*（2016）的同名曲；与 Mili 无隶属关系。
- GASW 是 **Excαlibur** 的独立重改分支，沿用 MIT 许可；上游版权与许可声明保留在 [LICENSE](LICENSE) 与 [NOTICE](NOTICE)。
- 官网 BGM 与封面版权归 Mili 及原权利人所有，仅用于个人作品展示，**不随软件安装包分发**。

## 文档

| 文档 | 内容 |
| --- | --- |
| [ROADMAP.md](ROADMAP.md) | 0.1 → 1.0 的能力/场景/自动化路线 |
| [docs/BUILD.md](docs/BUILD.md) | 完整构建、校验与工具链 |
| [docs/REBRAND.md](docs/REBRAND.md) | 从 Excαlibur 到 GASW 的逐项重命名表 |
| [docs/DECISIONS.md](docs/DECISIONS.md) | 项目启动阶段的关键决策（ADR） |
| [packages/protocol/PROTOCOL.md](packages/protocol/PROTOCOL.md) | Agent / Relay / App 通信协议 |
| [packages/design/DESIGN.md](packages/design/DESIGN.md) | 品牌、颜色、字体与组件规则 |
| [site/README.md](site/README.md) | 双语文官网、BGM 与封面流程 |

## 许可

MIT。见 [LICENSE](LICENSE)；第三方组件与素材见 [THIRD-PARTY.md](THIRD-PARTY.md)。
