# GASW 0.2

> **GASW 0.2 正式版。** 手机能力页已独立，主音量与 90°C 显卡告警上线。

GASW（Ga1ahad and Scientific Witchery，加拉哈德1号与科学性巫术）是独立于 Excαlibur 的桌面侧调度器。0.2 是能力注册表与手机能力独立界面的正式版，核心方向是 **能力为主**：先把动作登记成可发现、可调用、可审计的能力，再往上做场景与自动化。

> **版本号策略**：**0.1 是基线正式版；0.2 是当前正式版**；0.5 是功能完整版；**1.0 是手机 ↔ 电脑双向互通的大版本**（电脑可以查询手机数据）。

## 这一版有什么

- 手机端「能力」从设备详情 tab 独立为单独界面
- 主音量 `volume.set`（Core Audio）
- 设备热插拔：网络 / 存储 / USB PnP 事件
- GPU 告警只看核心温度，超过 90°C 才提醒
- 能力审计持久化、GASW / OLED 主题、Gitee 在线更新
- 安装程序品牌重制、全语言资源补齐

### 能力注册表（0.2 第一块）

- 能力模型：`id`、名称、参数 schema、状态、风险级别、目标版本
- 已可用：`media.transport`、`fan.manual`、`fan.auto`、`device.rename`
- 规划中：`volume.set`、`focus.dnd`、`process.launch`（目标 1.0），`display.brightness`（后续按设备检测）
- Windows 控制台新增「能力」页：查看、调用、最近 20 条调用审计
- HTTP：`GET /api/capabilities`、`POST /api/capabilities/invoke`
- CLI：`GASW.Agent.exe --capabilities`
- Android 详情页新增「能力」tab：通过 WebSocket `capabilities` / `invoke` 帧读取同一份注册表，不在手机里硬编码列表
- 网络吞吐硬件检测：枚举网口 MAC / 速率 / 虚拟标记；新网口插入并联网后自动成为优先网口

### 继承自 Excαlibur 1.2

- AIDA64 / HWiNFO / 原生三源传感器
- 实时控制台、局域网 PIN、扫码配对、中继、SMTC 媒体控制、风扇曲线
- Android 桌面小组件、自定义背景
- 新手引导无音乐、安装包无音轨

### 0.5 / 1.0 范围

- **0.5（功能完整版）**：能力 / 场景 / 自动化闭环，手机端默认自动接入能力注册表。
- **1.0（双向互通大版本）**：主音量、免打扰、启动进程、Android 快捷设置磁贴，加上电脑查询手机数据（电量、通知、媒体等）与双向能力/事件总线。

## 下载

| 文件 | 大小 | SHA-256 |
| --- | --- | --- |
| `GASW-Setup-0.2.exe` | 82.9 MB | `BFE1E6345E5FDD60572116EC26861FE1500AA7E5D3EAD998188315D932B50567` |
| `GASW-android-0.2.apk` | 29.6 MB | `03ADDACC669E216B0DE10A7AD6456417AFEF12DD1BC5428EDCD6B0B6620ABD98` |

安装前请先核对 SHA-256。

## 已知边界

- Windows 安装器未做代码签名，SmartScreen 可能提示「未知发布者」
- Android 为 debug 签名，不能覆盖安装其他签名的 GASW
- 在线更新检查走 Gitee Release；下载与安装由用户确认
- 能力调用审计目前只在进程内保留最近 20 条，持久化在后续批次
- 体积/屏幕亮度等能力尚未接入，注册表会明确显示 `planned`，不会静默执行

## 相关链接

- 官网预览：https://www.liuzifeng.top/Ga1ahad-and-Scientific-Witchery/
- 仓库：https://gitee.com/liuzifeng114514/Ga1ahad-and-Scientific-Witchery
- 能力文档：`docs/CAPABILITIES.md`
- 路线图：`ROADMAP.md`

