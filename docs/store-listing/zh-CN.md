# Microsoft Store 列表文案 · 简体中文（zh-CN）

> 适用：Microsoft Store · `Ga1ahad and Scientific Witchery` 0.5.0（WinUI 3 原生版）
> 使用方式：把各段正文直接粘贴到 Partner Center 对应字段；`产品功能` 每条单独添加（最多 20 条）。

## 产品名称
Ga1ahad and Scientific Witchery

## 简短描述（如页面有该字段，≤270 字）
把电脑当房间：实时硬件占用率、CPU/GPU 独立温度、网络吞吐、外部设备监测与历史记录，支持快捷启动、媒体控制与手机远程查看。WinUI 3 原生界面，数据默认只留在本机。

## 说明（Description）
Ga1ahad and Scientific Witchery 是一台电脑的桌面侧调度器：把硬件观测、能力调用、快捷启动与自动化，组织成类似「智能家居」的房间体验。本版本为 WinUI 3 原生版，面向 Windows 11 优化，界面使用 Fluent / Mica 视觉语言，数据默认只留在你的电脑上。

实时观测
概览页集中显示 CPU / GPU 负载、内存占用率、CPU 与 GPU 温度、网络吞吐、风扇与磁盘等读数；传感器页提供完整传感器列表；进程页显示进程占用并识别正在运行的游戏。支持 AIDA64 / HWiNFO64（可选）与内置原生数据源，未安装第三方工具也能工作。

历史记录
历史页默认显示最近 30 分钟，另有 1 小时、6 小时、24 小时与「开机以来」。时间轴使用所选范围的相对尺度（如 -30m / -20m / -10m / 现在），不显示现实钟点；时间窗口按开机时长裁剪，开机不足 1 小时不会假装满窗口。曲线以 5 秒采样绘制：CPU、GPU 温度各自独立成线；内存占用率并入负载栏；网络下载 / 上传独立统计；外部设备监测只显示当前接入的存储、USB、蓝牙与手柄。历史记录落盘，重启不丢。

能力与快捷启动
把常用操作收进「能力」：启动在本机配置的应用、媒体播放 / 暂停与切歌、查看设备与场景状态。快捷启动项可自由添加、删除，并同步到手机能力页。

外观
支持浅色、深色与跟随系统；Mica / Acrylic 半透明表面；自定义强调色（含 #RRGGBB 色号）；自定义背景图与仅背景图模式下生效的面板不透明度。

多语言
简体中文、繁體中文（台灣 / 香港）、English、日本語；启动后按语言设置即时切换。

手机互联
搭配 Android 客户端，可在手机上查看同一台电脑的实时数据与能力。数据链路由你选择：本机、局域网，或你自己部署的中继；官方不运营公共服务器。

隐私
没有统计、没有广告、没有崩溃上报 SDK，也不需要注册账号。硬件读数、进程名、设备信息等只在本机处理；只有你主动配置自建中继后，数据才会经你指定的中继转发到你的手机。隐私政策：https://gitee.com/liuzifeng114514/Ga1ahad-and-Scientific-Witchery/blob/master/docs/PRIVACY.md

系统建议
推荐 Windows 11；最低支持 Windows 10 版本 1809（build 17763）x64。Windows 10 用户也可使用官网的 WebView2 标准版。WinUI 3 原生版的 Store MSIX 已内置 Agent 运行组件，首次启动会自动释放并启动 Agent，无需单独安装；如本机已装标准版则共用；客户端通过 127.0.0.1:8902 连接。

## 此版本的新增功能（What's new）
0.5.0 · WinUI 3 原生版首次上架 Microsoft Store。

- 全新 WinUI 3 原生界面：Fluent / Mica / Acrylic、左侧导航、自定义强调色（含色号）、背景图与面板不透明度。
- 历史页：默认最近 30 分钟，另有 1 小时 / 6 小时 / 24 小时 / 开机以来；相对时间轴；CPU、GPU 温度独立曲线；内存占用率并入负载；独立网络统计；外部设备监测（仅当前接入）；5 秒采样；历史落盘，重启不丢。
- 五语言完整本地化：简体中文、繁體中文（台灣 / 香港）、English、日本語。
- 软件名称统一使用全名 Ga1ahad and Scientific Witchery。
- 完整的传感器、进程、数据源、能力、快捷启动与媒体控制。

## 产品功能（200 字以内，直接粘贴）

```text
实时显示 CPU/GPU 负载、独立温度、内存占用率、网络吞吐、风扇与磁盘；完整传感器与进程；历史支持最近 30 分钟、1/6/24 小时与开机以来，5 秒采样、相对时间轴、重启不丢；外部设备监测、快捷启动、媒体控制；WinUI 3 原生界面、五语言、无广告无账号，数据默认只在本机。
```

> 字数（含标点）：142 / 200

## 备用完整列表（若页面允许逐条添加）
1. 实时显示 CPU / GPU 负载、内存占用率、温度、网络、风扇与磁盘读数
2. 历史记录：最近 30 分钟 / 1 小时 / 6 小时 / 24 小时 / 开机以来，5 秒采样
3. CPU 与 GPU 温度独立曲线，不合并、不平均
4. 内存占用率并入负载栏，颜色与文字图例清晰区分
5. 网络下载 / 上传独立统计
6. 外部设备监测：仅显示当前接入的存储、USB、蓝牙与手柄
7. 历史数据落盘，重启不丢失
8. 完整传感器列表与进程占用、游戏识别
9. 支持 AIDA64 / HWiNFO64（可选）与内置原生数据源
10. 快捷启动：添加 / 删除本机应用并同步到手机
11. 媒体控制：播放 / 暂停、上一首 / 下一首
12. 外观：浅色 / 深色 / 跟随系统、Mica / Acrylic、自定义强调色与背景图
13. 五种语言：简体中文、繁體中文（台灣 / 香港）、English、日本語
14. 搭配 Android 客户端，支持本机 / 局域网 / 自建中继
15. 无广告、无统计、无账号，数据默认只留在本机

## 隐私政策 URL
https://gitee.com/liuzifeng114514/Ga1ahad-and-Scientific-Witchery/blob/master/docs/PRIVACY.md

## 支持 URL
https://site.liuzifeng.top/Ga1ahad-and-Scientific-Witchery/

## 系统要求
- 操作系统：Windows 10 版本 1809（build 17763）或更高，x64；推荐 Windows 11
- 运行时：包内已包含 .NET 8 运行时；Windows App Runtime 2.7.2 由 Store 提供
- 其他：MSIX 完整版已内置 Agent（首次启动自动释放并启动；已装标准版则共用）；WinUI 3 客户端通过 127.0.0.1:8902 连接
- 可选：AIDA64 / HWiNFO64 共享内存（用于更多传感器读数）；自建中继（远程访问）

## 年龄分级建议
所有人 / 3+。无暴力、无成人内容、无赌博、无用户生成内容、无广告、无内购；可选联网仅为你自己的设备 / 自建中继，无公共社交功能。

## 类别建议
主类别：开发人员工具（Developer tools）→ 子类别：实用工具（Utilities）
辅助类别（可选）：实用程序 + 工具（Utilities + tools）；若次要类别强制子类别，优先留空，必须选时选「备份 + 管理（Backup + manage）」。
理由：官方 Utilities + tools 的子类别只有 Backup + manage / File managers，都不贴切；Developer tools 下的 Utilities 子类别更贴合系统监控/进程/诊断工具，Store 同类应用 Radiograph、Smart System Monitor 也归在 Developer tools。

## 搜索词建议（官方限制：每条 ≤30 字符，最多 7 条，合计最多 21 个不同单词）
hardware monitor / system monitor / temperature monitor / CPU monitor / GPU monitor / process manager / remote monitor
