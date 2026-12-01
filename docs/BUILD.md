# GASW 构建与产物校验

本文档覆盖 Windows、Android、安装器与官网四条构建链路，以及 0.1.0-alpha 的产物校验方法。

## 工具链

| 目标 | 需要 | 说明 |
| --- | --- | --- |
| Windows agent | Windows 10/11、.NET Framework 4.8、Roslyn csc、WebView2 SDK | `csc.exe` 与 WebView2 DLL 位于 `.tools/` |
| 安装器 | 同上 + 内嵌 runtime（node / cloudflared） | payload 由 `tools/build-installer.ps1` 组装 |
| Android | JDK 21、Android SDK 34、Gradle 8.9 | `apps/android/build.ps1` 会自动探测 |
| 官网 | Node.js（仅预览）、ffmpeg（仅 BGM） | 站点本身零依赖 |

本仓库不提交 `.tools/`（体积原因）。开发机上它与 Excαlibur 共用一份只读工具链：

```powershell
# 仅本机便利：把共享工具链挂到 GASW/.tools（git 忽略）
New-Item -ItemType Junction -Path .\.tools `
  -Target <path-to-shared-toolchain>
```

`tools/bootstrap.ps1` 可重新下载 Roslyn / WebView2 / runtime 等组件。

> PowerShell 脚本若包含中文，必须保存为 UTF-8 **带 BOM**；Windows PowerShell 5.1
> 会把无 BOM 的 UTF-8 当作 ANSI，导致解析错误。

## Windows agent

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\apps\windows-agent\build.ps1
# 产物：apps/windows-agent/dist/GASW.Agent.exe + web/ + WebView2 DLL
```

自检：

```powershell
$env:GASW_DATA_DIR = "$PWD\.build\agent-data"   # 避免污染 %LOCALAPPDATA%
.\apps\windows-agent\dist\GASW.Agent.exe --selftest
.\apps\windows-agent\dist\GASW.Agent.exe --dump
```

`--selftest` 会打印 device、数据源状态、传感器数量、WebView2 版本；`--dump` 输出一份
snapshot + tick JSON，用于确认传感器 ID（`gasw:*`）与协议字段。

## 安装器

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\build-installer.ps1 -Version 0.1.0-alpha
# 产物：dist/GASW-Setup-0.1.0-alpha.exe
```

安装器会把 `apps/windows-agent/dist`、`.tools/runtime-stage`、README、协议文档与
`apps/android/build-output/GASW-release.apk`（缺省回退 debug）打进内嵌 `payload.zip`。

构建脚本会在打包前断言 payload 中**不存在** `onboarding.*` 音轨。

## Android

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\apps\android\build.ps1 -Test
# 产物：apps/android/build-output/GASW-debug.apk
```

- `-Test` 同时跑 JVM 单元测试（Endpoint / Protocol / RingMath）。
- 0.1.0-alpha 使用 debug 签名；发布前替换为长期 release keystore（见 `docs/DECISIONS.md`）。
- 包标识：`top.liuzifeng.gasw`，versionCode 1，versionName `0.1.0-alpha`。

## 官网

```powershell
node tools/serve-site.mjs 8901
# 中文 http://127.0.0.1:8901/
# 英文 http://127.0.0.1:8901/en/
```

BGM 由本地 NCM 生成（不随仓库分发）：

```powershell
pwsh tools/convert-bgm.ps1 -InputNcm "D:\CloudMusic\VipSongsDownload\Mili - Ga1ahad and Scientific Witchery.ncm"
# 默认 OGG；-Format mp3 / wav 可切换
```

歌词由 `tools/build-lyrics.mjs` 从 LRC 生成静态列表：

```powershell
node tools/build-lyrics.mjs "D:\CloudMusic\VipSongsDownload\Mili - Ga1ahad and Scientific Witchery.lrc"
```

## 产物校验

```powershell
# 基线安装包未被改动（SHA-256 对照）
pwsh tools/verify-baseline.ps1

# 安装器 payload + APK 元数据 + 品牌残留
pwsh tools/verify-build.ps1
node tools/brand-audit.mjs
```

`verify-build.ps1` 会：

1. 用 `Assembly.Load(byte[])` 读取安装器的 `payload.zip`（避免从网络路径加载的 CAS 限制）；
2. 断言 `GASW.Agent.exe`、`web/index.html` 存在且包含 GASW 品牌；
3. 断言 payload 内没有 `onboarding.*`；
4. 用 `aapt2 dump badging` 检查 APK 的 `package`、`application-label`、`versionName`；
5. 打印 PASS / FAIL 并以退出码表示结果。

## 常见问题

- **`Unexpected token ')'` 解析错误**：PowerShell 5.1 读取了无 BOM 的 UTF-8 中文脚本。给脚本加 BOM。
- **安装器 54.9 MB 而不是 82.9 MB**：APK 尚未构建，payload 未包含 `android/GASW-android.apk`。
- **Android 构建报 `SDK not found`**：确认 `.tools/android-sdk/platforms/android-34` 存在，或设置 `ANDROID_HOME`。
- **CDP 截图空白 / 布局未揭示**：静态页的 `.reveal` 依赖 `html.js`；脚本执行后再截图，或先给所有 `.reveal` 加 `.in`。
