# GASW

**Ga1ahad and Scientific Witchery** · **加拉哈德1号与科学性巫术**

> 仓库：[gitee.com/liuzifeng114514/Ga1ahad-and-Scientific-Witchery](https://gitee.com/liuzifeng114514/Ga1ahad-and-Scientific-Witchery)
> 官网：[www.liuzifeng.top/Ga1ahad-and-Scientific-Witchery](https://www.liuzifeng.top/Ga1ahad-and-Scientific-Witchery/)
> 更新日志：[www.liuzifeng.top/changelog](https://www.liuzifeng.top/changelog/)
> 当前版本：**0.4**

<div align="center">
  <img src="docs/assets/banner.png" alt="GASW · Ga1ahad and Scientific Witchery" width="100%">
</div>

GASW 是一个 **桌面侧调度器**：把 Windows 主机当成智能家居里的一个「房间」，把媒体、音量、屏幕、风扇、免打扰、进程这些动作抽象成 **能力**，再用 **场景** 与 **自动化** 把它们串起来。主机仍然是电脑，手机是遥控器，中继是总线。

- **PC 端**：Windows 常驻托盘控制台 + Agent
- **手机端**：Android 能力页 / 快捷启动 / 媒体控制
- **中继**：Cloudflare 命名隧道，固定入口 `https://relay.liuzifeng.top`

---

## 下载 0.4

| 文件 | 链接 |
| --- | --- |
| Windows 安装器 | [GASW-Setup.exe](https://gitee.com/liuzifeng114514/Ga1ahad-and-Scientific-Witchery/releases/download/latest/GASW-Setup.exe) |
| Android APK | [GASW-android.apk](https://gitee.com/liuzifeng114514/Ga1ahad-and-Scientific-Witchery/releases/download/latest/GASW-android.apk) |
| 0.4 宣传片 | [GASW-0.4-promo.mp4](https://gitee.com/liuzifeng114514/Ga1ahad-and-Scientific-Witchery/releases/download/v0.4/GASW-0.4-promo.mp4) |
| 0.4 Release | [v0.4](https://gitee.com/liuzifeng114514/Ga1ahad-and-Scientific-Witchery/releases/tag/v0.4) |

SHA-256：

```text
GASW-Setup-0.4.exe     B50E97763CB11329DA65557B222F5E470407C5E7D4D2B6E733BC107BDDDBEE34
GASW-android-0.4.apk   5C37A3E5BA3D6C02F5DC31D6EF3E19CA5D5770C9090274DABB50524772003FE2
GASW-0.4-promo.mp4     610409147B54E6BDD2ED497C4C8DE177D82E51335C9E6B58A82BEDEED1A76000
```

> Windows 安装器未代码签名，部分杀毒软件（尤其 360）可能误报。添加信任目录 `%LOCALAPPDATA%\Programs\GASW` 即可，详见 [docs/ANTIVIRUS-WHITELIST.md](docs/ANTIVIRUS-WHITELIST.md)。

---

## 0.4 更新内容

- **控制台字体彻底解除 12 MB 限制**：前端、后端与 HTTP 请求体三层限制全部移除；实测 13 MB 字体上传成功
- HTTP 请求体读取上限从 1 MB 提升到 1 GB，大字体可以正常进入
- 包含 0.3.2 的快捷启动持久化修复
- Android 升级到 **0.4 / versionCode 8**
- 60 秒动画宣传片：7 幕、镜头推近、动态字幕、粒子层、扫光特效与多种转场

## 功能总览

- **能力注册表**：`media.transport`、`process.launch`、`quiet.hours`、`fan.manual`、`fan.auto`、`volume.set`、`device.rename`
- **快捷启动**：默认空列表，PC 添加/删除任意程序，手机能力页动态同步
- **媒体控制**：Windows SMTC，播放 / 暂停 / 上一首 / 下一首
- **后台启动**：开机自启后只驻留托盘
- **静默音量**：可选夜间 50% 上限，支持内置后台或 Windows 计划任务
- **Cloudflare 中继**：命名隧道 + 开机自启 + watchdog 自愈
- **完整设备参数**：CPU / GPU / 内存 / 磁盘 / 网络 / 功耗
- **自定义外观**：GASW / OLED / 浅色 / 跟随系统 / XP 主题、本地字体、背景图
- **手机端**：能力页、快捷启动、媒体合并、桌面小组件
- **覆盖升级**：Windows 安装器保留配置、设备绑定和日志

---

## 版本历史

### 0.4 — 2026-12-14

- 控制台字体限制解除（PC）
- 快捷启动持久化（继承 0.3.2）
- Android 0.4 / versionCode 8
- 60 秒动画宣传片

### 0.3.2 — 2026-12-10

- 修复快捷启动配置在 Agent 重启后丢失
- `Config.Save()` 持久化 `quickLaunch`、静默音量、字体与背景字段
- PC 中继登录卡恢复即时显示

### 0.3.1 — 2026-12-08

- 可选静默 50% 音量：内置后台 / Windows 计划任务两种通道
- 快捷启动完全自定义
- 主页右上角能力入口修正
- 悄悄更新，未放官网更新日志

### 0.3 — 2026-12-08

- 快捷启动、后台启动、SMTC 媒体控制
- 中继统一走 Cloudflare 命名隧道，弃用本地 quick tunnel
- 主页右上角能力入口；设备完整参数
- 能力页、XP 主题、媒体控制合并、小组件刷新修复
- 官网更新日志与稳定无版本号下载链接

### 0.2 — 2026-12-03

- 能力注册表、手机独立能力界面、主音量、设备热插拔
- 90°C 显卡告警、覆盖升级保留数据、Gitee 在线更新

### 0.1 — 2026-12-01

- 独立品牌 / 包名 / 安装器 / APK
- 完成从 Excαlibur 到 GASW 的第一次重改

---

## 架构

```text
Windows Agent ── WebSocket ── Cloudflare 命名隧道 ── Android App
  │                                                   │
  ├─ 能力注册表 / 传感器 / SMTC / 音量 / 风扇          └─ 能力页 / 快捷启动 / 媒体
  ├─ 本地控制台（WebView2）
  └─ 配置：%LOCALAPPDATA%\GASW\config.json
```

- 中继：`apps/relay`，生产端口 `8790`，固定入口 `https://relay.liuzifeng.top`
- Android 包名：`top.liuzifeng.gasw`
- 数据：`%LOCALAPPDATA%\GASW`（配置、设备绑定、历史、快捷启动）

---

## 截图

<p align="center">
  <img src="docs/assets/desktop-overview.png" width="940" alt="GASW 桌面控制台">
</p>

<p align="center"><sub>桌面控制台 · 实时读数 · 三源传感器 · 中继在线状态</sub></p>

<p align="center">
  <img src="docs/assets/desktop-capabilities.png" width="940" alt="GASW 能力注册表">
</p>

<p align="center"><sub>能力注册表 · 参数 / 风险 / 目标版本 / 调用审计</sub></p>

---

## 相关链接

- [0.4 Release](https://gitee.com/liuzifeng114514/Ga1ahad-and-Scientific-Witchery/releases/tag/v0.4)
- [官网](https://www.liuzifeng.top/Ga1ahad-and-Scientific-Witchery/)
- [更新日志](https://www.liuzifeng.top/changelog/)
- [能力文档](docs/CAPABILITIES.md) · [中继部署](docs/RELAY.md) · [升级说明](docs/UPGRADE.md)
- [0.4 说明](docs/RELEASE-0.4.md) · [3.2 说明](docs/RELEASE-0.3.2.md)

> 名称取自 Mili 第二张专辑《Miracle Milk》(2016) 的同名曲；GASW 与 Mili 无隶属关系，封面与歌词版权归原权利人所有。
