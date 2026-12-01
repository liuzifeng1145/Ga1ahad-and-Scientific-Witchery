<div align="center">

<img src="docs/images/social-preview.png" width="100%" alt="Excαlibur">

# Excαlibur

**跨平台硬件监控 · 使用 DeepSeek Harness 制作**

[![Release](https://img.shields.io/badge/Release-v1.1.0-8B5CF6?style=flat-square)](https://github.com/dasabi114514/Excalibur/releases/tag/v1.1.0)
[![Windows](https://img.shields.io/badge/Windows-10%20%2F%2011-0078D6?style=flat-square&logo=windows&logoColor=white)](#-下载)
[![Android](https://img.shields.io/badge/Android-8.0%2B-3DDC84?style=flat-square&logo=android&logoColor=white)](#-下载)
[![Language](https://img.shields.io/badge/语言-5-22D3EE?style=flat-square)](#多语言)
[![AI](https://img.shields.io/badge/AI%20代码-100%25-F59E0B?style=flat-square)](#关于这个软件)
[![License](https://img.shields.io/badge/License-MIT-22C55E?style=flat-square)](LICENSE)

**把机器的每一次心跳，看清楚。**

> 名字来自 [Mili](https://space.bilibili.com/23340150) 的《Excαlibur》——拔剑之前，先把机器的每一次心跳看清楚。

> [!NOTE]
> ### 关于名字里的 α
>
> 这里的 **α 不是字母 a**，是希腊字母 **阿尔法 / Alpha**（U+03B1）。
>
> 正确写法是 `Excαlibur`，不是 `Excalibur`。
> 所以它在资源管理器里可能显示成 `Excαlibur`，命令行里建议用 `%LOCALAPPDATA%\Programs\Excαlibur` 的引号形式；安装目录本身用的是 ASCII 名 `Excαlibur` 的等价写法以避免路径问题。

[下载](#-下载) · [功能](#-为什么是-excαlibur) · [截图](#-界面) · [更新计划](#-更新计划) · [作者](#-作者)

</div>

---

## ✨ 为什么是 Excαlibur

<div align="center">

| 🧩 一个窗口，全机状态 | 🎯 数据只信真源 | 🌍 出门在外也能看 |
| :--- | :--- | :--- |
| CPU、GPU、内存、磁盘、网络、风扇、功耗、进程——不只是数字，是有层次的读数 | 原生解析 AIDA64 / HWiNFO 共享内存；都没有时自动退回内置引擎 | 局域网直连、配对码、设备 ID + 密码，4G/5G 都能连 |
| **🪟 像正经软件** | **⚡ 磁盘杀手检测** | **🤖 全自动** |
| 独立窗口 + 托盘常驻，不是网页换皮；关掉窗口继续采集 | 活动时间与剩余空间**分开看**，占用 ≥90% 直接标红 | 内置中继与隧道运行时，装完即上线，重启自恢复 |

</div>

---

## 📦 下载

> [!IMPORTANT]
> **GitHub 暂时不可用**（账号申诉中）——下载与更新以 **蓝奏云** 为主。
> 项目官网：<https://www.liuzifeng.top>（Netlify 托管，独立主机）
> 源码镜像：<https://gitee.com/liuzifeng114514/Excalibur>

<div align="center">

| 平台 | 下载 | 说明 |
| :---: | :--- | :--- |
| 🪟 Windows | **[蓝奏云 · b00q1tkuoh](https://wwbuh.lanzoul.com/b00q1tkuoh)** | 安装包 + 便携版（密码 `9t88`） |
| 📱 Android | 同上（同一个分享页） | `Excalibur-android-1.1.0-release.apk` |
| 💾 源码 | [Gitee 镜像](https://gitee.com/liuzifeng114514/Excalibur) | 完整提交历史 |

</div>


## 🖼 界面

### 桌面控制台

<p align="center">
  <img src="docs/images/desktop-overview.png" width="880" alt="桌面控制台 · 概览">
</p>

<table align="center">
  <tr>
    <td align="center"><img src="docs/images/view-sensors.png" width="420" alt="传感器"></td>
    <td align="center"><img src="docs/images/view-history.png" width="420" alt="历史"></td>
  </tr>
  <tr>
    <td align="center"><sub>传感器 · 678 项实时读数</sub></td>
    <td align="center"><sub>历史 · 1 小时 / 24 小时曲线</sub></td>
  </tr>
  <tr>
    <td align="center"><img src="docs/images/view-processes.png" width="420" alt="进程"></td>
    <td align="center"><img src="docs/images/view-sources.png" width="420" alt="数据源"></td>
  </tr>
  <tr>
    <td align="center"><sub>进程 · CPU / 内存占用排序</sub></td>
    <td align="center"><sub>数据源 · AIDA64 / HWiNFO / 内置 + 配对码</sub></td>
  </tr>
  <tr>
    <td align="center" colspan="2"><img src="docs/images/view-settings.png" width="880" alt="设置"></td>
  </tr>
  <tr>
    <td align="center" colspan="2"><sub>设置 · 主题 / 采样间隔 / 语言 / 数据源优先级 / 开机自启</sub></td>
  </tr>
</table>

### 手机端

<table align="center">
  <tr>
    <td align="center"><img src="docs/images/mobile-overview.png" width="210" alt="概览"></td>
    <td align="center"><img src="docs/images/mobile-sensors.png" width="210" alt="传感器"></td>
    <td align="center"><img src="docs/images/mobile-history.png" width="210" alt="历史"></td>
    <td align="center"><img src="docs/images/mobile-settings.png" width="210" alt="设置"></td>
  </tr>
  <tr>
    <td align="center"><sub>概览</sub></td>
    <td align="center"><sub>传感器</sub></td>
    <td align="center"><sub>历史</sub></td>
    <td align="center"><sub>设置</sub></td>
  </tr>
</table>

## 🔍 功能

### Windows 主端

- **三源合一**：AIDA64 → HWiNFO64 → 内置引擎（WMI · PDH · NVML），可手动指定优先级
- **中文版友好**：HWiNFO 中文标签自动识别（GBK / UTF-16 / UTF-8 择优解码）
- **磁盘活动时间**独立成卡：`PercentDiskTime` 占用率 + 实时读写速率，≥90% 红色告警
- **存储空间**独立成卡：已用 / 总量 / 可用，不与活动时间混淆
- **全站 IEC 单位**（GiB / TiB），和 Windows 属性显示一致
- **采样间隔可调** 200–10000 ms（实时生效）；历史固定 1 Hz
- **内置中继 + Cloudflare 隧道**：装完自动启动，开机自启，重启自恢复
- 深色 / 浅色主题

### Android 接收端

- 局域网直连（4 位 PIN）/ 配对码 / **设备 ID + 访问密码**
- 同一套 iOS 风格界面，五语言即时切换
- 自适应图标、隐私说明、release 签名

### 多语言

简体中文 · English · 繁體中文（台灣）· 繁體中文（香港）· 日本語

---

## 🚀 快速开始

1. 装 Windows 端 → 打开 Excαlibur（窗口即控制台，关掉缩到托盘）
2. **同一 Wi-Fi**：控制台「数据源」页有 PIN 与 `ws://…` 地址 → 手机端「局域网直连」填入
3. **在外网**：控制台「云端中继」创建本地账户 → 生成配对码 / 设设备密码 → 手机端「远程访问」输入
4. 想要温度 / 风扇 / 电压 / 功耗的细项，装 AIDA64 或 HWiNFO 并开启共享内存（[详细步骤](#-数据源可选但强烈建议)）

---

## 🔌 数据源（可选，但强烈建议）

| 软件 | 获取 | 必须打开的开关 |
| :--- | :--- | :--- |
| **AIDA64 Extreme**（30 天试用） | [官网](https://www.aida64.com/downloads) | `文件 → 设置 → 外部应用程序 → 启用共享内存 · 允许写入共享内存` |
| **HWiNFO64**（免费） | [官网](https://www.hwinfo.com/download/) | `设置 → 共享内存支持` |

两者都需要**保持传感器页面/窗口开着**，否则读数会变成 `stale`。

不装也能用：内置引擎会给出 CPU 占用、内存、磁盘、网络、GPU 负载/温度/功耗/风扇。

---

## 🧱 架构

```
Android (Compose)  ←ws/https→  Windows Agent (net48)
                                  ├─ AIDA64 共享内存
                                  ├─ HWiNFO 共享内存
                                  └─ 内置引擎（WMI · PDH · NVML）
                                        ↑
                              中继 relay（Node，零依赖，可自托管）
```

- 中继**可选**，且由**你自己部署**；官方不运营任何公共服务器
- 不采集文件、剪贴板、摄像头、位置、账号密码，也没有任何统计 / 广告 SDK

---

## 🗺 更新计划

**1.2 开发中**：安卓桌面小组件 · 安装器健壮性 · OTA 升级（蓝奏云数据源）


| 优先级 | 内容 | 状态 |
| :---: | :--- | :--- |
| 🔥 | **安卓磁盘卡片** | 近期更新 |
| 🕒 | **安装前语言选择** | 中期更新 |
| 📱 | **鸿蒙版** | 孩子们，等我能买到华为再说 😂 |
| 🔲 | **折叠屏适配** | 孩子们，等我能买到折叠屏再说 😂 |

> 完整清单见 [ROADMAP.md](ROADMAP.md)。有想加的功能欢迎开 [Issue](https://github.com/dasabi114514/Excalibur/issues)，说不定下个版本就有。

## ❤️ 支持作者（完全可选）

Excαlibur **永久免费、无付费墙、无功能限制**，采用 MIT 许可，代码全部开源。

如果你觉得它好用，愿意请我喝杯咖啡，可以扫下面的码——**这只是对作者的支持，与软件本身互不冲突**：不会解锁任何功能，不赞助也完全不影响使用。

<table align="center">
  <tr>
    <td align="center"><img src="docs/images/sponsor/wechat.png" width="220" alt="微信支付"></td>
    <td align="center"><img src="docs/images/sponsor/alipay.png" width="220" alt="支付宝"></td>
  </tr>
  <tr>
    <td align="center"><b>微信支付</b></td>
    <td align="center"><b>支付宝</b></td>
  </tr>
</table>

<p align="center"><sub>长按或扫码；金额随意，一分也是心意 ☕</sub></p>

<div align="center">

| 其他渠道 | 地址 |
| :---: | :--- |
| 📺 哔哩哔哩 | <https://space.bilibili.com/1039201913> |
| 🎮 小黑盒 | <https://www.xiaoheihe.cn/app/user/profile/61224411> |

</div>

## 📄 许可证

本项目采用 **MIT License** —— 你可以自由使用、修改、分发，甚至商用，只需保留版权声明与许可证原文。

欢迎基于它做你的 mod 版；如果愿意把改进提回来，非常欢迎开 Pull Request。
详见 [LICENSE](LICENSE)。随包第三方组件（Node.js / cloudflared 等）的许可见 [THIRD-PARTY.md](THIRD-PARTY.md)；贡献指南见 [CONTRIBUTING.md](CONTRIBUTING.md)。

## 👤 作者

**我宣布个事叫我mc玩家** —— B 站 / 小黑盒 同名账号。

<div align="center">

| 平台 | 主页 |
| :---: | :--- |
| 📺 哔哩哔哩 | <https://space.bilibili.com/1039201913> |
| 🎮 小黑盒 | <https://www.xiaoheihe.cn/app/user/profile/61224411> |
| 🐛 问题反馈 | [Issues](https://github.com/dasabi114514/Excalibur/issues) |

</div>

<details>
<summary><b>展开查看个人主页截图（网页版 + APP）</b></summary>

<br>

**哔哩哔哩**

<img src="docs/images/authors/bilibili-app.png" width="860" alt="哔哩哔哩个人主页">

**小黑盒**

<img src="docs/images/authors/heihe-app.png" width="860" alt="小黑盒个人主页">

</details>

---

<div align="center">

### 关于这个软件

我做出这个软件起因也是灵机一动，然后就认真了。

之后我就搞了对标 Usage 的监控软件，那就是 Excαlibur。我取这个名字也是因为喜欢 Mili（<https://space.bilibili.com/23340150>）的曲子《Excαlibur》才取的名字。

界面参考的是 iOS「用量 / Usage」那种观感——数据要准，界面要静，不要像个仪表盘大杂烩。

**AI 代码含量 100%**，由 DeepSeek Harness 从零实现并通过真机验证。

<br>

致敬 Mili（<https://space.bilibili.com/23340150>）《Excαlibur》

<sub>传感器生态：AIDA64（FinalWire）· HWiNFO64（Martin Malík）· 隧道：Cloudflare Tunnel</sub>

</div>
