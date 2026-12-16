# Ga1ahad and Scientific Witchery 0.5 · 功能完整版

自 0.5 起，软件名称统一使用全名 **Ga1ahad and Scientific Witchery**（技术标识保留）。

## 下载

| 平台 | 文件 | 大小 | SHA-256 |
| --- | --- | --- | --- |
| Windows 10 推荐 · WebView2 标准版 | `GASW-Setup-0.5.exe`（0.5） | 83.04 MB | `CAA5CE70B5ED3F68D049CA65BDFADAFA1040B54DBAB69EBB9571C59FBB9C7245` |
| Android | `GASW-android-0.5.apk`（0.5 / versionCode 9） | 29.73 MB | `30048290ECBCED8DDDDC12065248DAAD75B6D325C52E02720C948274D84A6256` |
| Windows 11 推荐 · WinUI 3 原生版 | MSIX（Microsoft Store） | 暂未开放 | 已提交商店审核，上架后开放 |

## 0.5 重点

- 历史页：默认「最近 30 分钟」，另有 1 小时 / 6 小时 / 24 小时 / 开机以来；X 轴为所选范围的相对时间尺度（-30m / -20m / -10m / 现在），不显示现实钟点；窗口按开机时长裁剪，不足 1 小时不假装满窗口
- 历史落盘：Agent 重启不丢；修复启动瞬间内存 0% 假样本；5 秒采样，满 1 小时 721 点
- 曲线恢复 0.3/0.4 原版平滑样式（Catmull-Rom + 面积渐变 + 固定 0–100 纵轴）；新增 CPU/GPU 独立温度、内存占用率进负载栏、独立网络吞吐、外部设备监测（仅当前接入）
- 三端五语言：Android 317 键 × 5、Web 433 条 + 71 规则、WinUI 270 条 + 63 条 Agent 文案；EN/JA 无中文应用文本，繁中简体残留 0
- WinUI 3 原生版：真实 Store 产品身份、.NET 自包含 MSIX、本机安装启动验证通过；商店审核中，暂未开放
- 系统支持：Windows 11 推荐 WinUI 3（暂未开放）；Windows 10 推荐 WebView2 标准版；Windows 7 兼容版不纳入 0.5，计划随 1.0 推出（WebView2 方案，后续虚拟机验证兼容性）
- Android 外观界面模式：原「XP」位置改为「WinUI 3」，作为真正的第二套 UI 模式启用（选中立即切换完整 WinUI 3 风格界面：Fluent 表面、WinUI 强调色、NavigationView 导航、卡片/控件重排；标准 UI 保持原样）
- 全名品牌：应用名、安装器、托盘、服务显示名、Web 控制台、Android、WinUI、官网统一为 Ga1ahad and Scientific Witchery
