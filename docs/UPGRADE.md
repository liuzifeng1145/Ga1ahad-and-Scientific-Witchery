# GASW 升级与数据保留

从 **0.3** 开始，升级统一采用“覆盖程序、保留数据”的策略。

## Windows 安装器

- 检测到安装目录已有 `GASW.Agent.exe` 时进入升级模式，不会要求先卸载。
- 覆盖程序文件、运行时和文档。
- 保留用户数据：
  - `%LOCALAPPDATA%\GASW`：配置、语言、设备绑定、JWT、日志
  - 安装目录下的 `data/`、`logs/`
  - `runtime/relay-data/`：relay 账号与设备绑定
- 安装器界面会提示“检测到已有安装，将覆盖程序文件并保留用户数据”。
- 卸载仍然保留 `%LOCALAPPDATA%\GASW`。

构建升级安装器：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\build-installer.ps1 -Version 0.3 -SkipAgent
```

## Android

- `0.2` 与 `0.3` 使用同一调试签名证书（SHA-256）：
  `c08c8c063ca34567f569d2f22ac35944bfff9dda249f58b3bf6e490ca532d190`
- `0.3` 的 `versionCode=5`，高于 `0.2` 的 `4`，可直接覆盖安装。
- 直接安装新 APK 即可，**不要先卸载旧版**。
- 保留的数据：
  - 已保存的服务器 / 云账号 / JWT
  - 语言、主题、单位等 SharedPreferences
  - 自定义背景图（应用私有 `files/background`）
  - 桌面小组件快照
- 若安装的是不同签名包（例如未来正式 release key），Android 会拒绝覆盖，必须先卸载；正式发布前不得更换签名。

覆盖安装命令（已连接设备时）：

```powershell
adb install -r .\GASW-0.3-upgrade.apk
```
