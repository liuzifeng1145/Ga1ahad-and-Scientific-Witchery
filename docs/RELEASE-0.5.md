# GASW 0.5 更新日志（官网下载 / Gitee latest）

**Ga1ahad and Scientific Witchery 0.5 · 功能完整版**

自 0.5 起，软件名称对用户统一使用全名 **Ga1ahad and Scientific Witchery**（不再用缩写 GASW）；技术标识（进程名、包名、配置目录、URL）保留兼容。

## 下载

| 平台 | 文件 | 大小 | SHA-256 |
| --- | --- | --- | --- |
| Windows 官网标准版 | `GASW-Setup.exe`（0.5） | 83.04 MB | `70D6E940F942EE8A3BB0B56BC008ECC825057184C68901D8AE46D5DF811292FC` |
| Android | `GASW-android.apk`（0.5 / versionCode 9） | 29.73 MB | `CEF5C9C1F32C90ADB9F6BEF0C114D18BD4D81C0DF9834B180E0FD1444A942C2F` |

WinUI 3 / Microsoft Store 版（MSIX）待 Partner Center 身份确定后单独发布。

## 0.5 重点

- 历史页 Web 与 WinUI 完全同步：1h / 6h / 24h；硬件占用率（CPU / GPU 负载 + 内存占用率，颜色 + 文字图例 + 备注）；CPU / GPU 温度独立曲线；网络吞吐独立成栏；外部设备监测（只显示当前接入的外部存储 / USB / 蓝牙 / 手柄）；5 秒刷新、Y 轴刻度、时间轴、面积渐变、温度/网络自动量程、平滑曲线
- 三端五语言本地化：Android 五语言各 317 键、硬编码中文 0、繁中简体残留 0；Web 控制台 433 条 + 71 条动态规则，EN 非数据中文 0；WinUI 270 条 × 5 语言 + 63 条 Agent 文案，EN/JA 无中文应用文本；语言切换即时生效
- WinUI 3 原生客户端完整功能版：Mica / Acrylic、自定义背景图、自定义强调色色号、背景图专用面板不透明度；媒体卡片播放/暂停状态本地化；MSIX 打包启动修复
- Agent / Relay：历史序列分离 tempCpu / tempGpu / memPct，新增 externalDevices（仅当前接入）；Relay 历史环同步，测试 95/95 通过
- 全名品牌：应用名、安装器、托盘、服务显示名、Web 控制台、Android、官网当前品牌统一为 Ga1ahad and Scientific Witchery
