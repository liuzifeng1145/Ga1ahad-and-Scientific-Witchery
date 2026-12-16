# GASW 本地化大修复（0.5）

0.5 将把本地化作为主线之一，目标是 **所有用户可见文本都有翻译，且不再有硬编码和缺键回退**。

## 当前审计（2026-12-14）

### Android

- 资源文件覆盖语言：`zh-CN` / `zh-TW` / `zh-HK` / `en` / `ja`
- 每个语言 234 条 `strings.xml`
- Kotlin 源码中检测到约 907 处中文字符匹配（含注释），主要集中在：
  - `SettingsScreen.kt`：设置项、提示、弹窗
  - `AddDeviceScreen.kt`：添加设备 / 登录流程
  - `BandNotify.kt`：通知文案
  - `AppViewModel.kt`：错误提示、状态文案
  - `DetailScreen.kt`：设备详情与指标标签
  - `LiveWidget.kt` / `LiveWidgetProvider.kt`：桌面小组件
  - `CapabilitiesItems.kt`：能力卡片参数说明与快捷启动/静默音量按钮
  - `RootScreen.kt` / `App.kt` / `Store.kt`：空态、存储报错、设备类型标签

### PC 控制台

- `web/i18n.js` 提供多语言，但 `index.html`、`app.js` 中仍有大量中文回退和硬编码提示
- 安装器、托盘菜单、通知、错误弹窗还未完全走同一套语言资源
- 中继登录 / 配对 / 能力 / 队列状态等动态文本存在中文直出

### WinUI 3 原生客户端（0.5 新增）

- 0.5 的 WinUI 3 版此前全部为中文硬编码（8 个页面 + 标题栏 + 设置动态文案）
- 目标与 Web / Android 对齐：`zh-CN` / `zh-TW` / `zh-HK` / `en` / `ja` 五语言
- 语言选择放在「外观」中，与主题、Mica/Acrylic、背景图、强调色、不透明度同组；语言通过 Agent 设置 `lang` 持久化，与 Web / 手机端保持一致
- 动态生成的卡片标题、单位、状态、计数、弹窗提示都要走同一套本地化层，不能只翻 XAML 静态文案

### 官网

- 中英文页面有结构同步检查，但 GASW 新功能文案需要继续补齐英文与日文（如需要）

## 自动化审计

`node tools/audit-l10n.mjs` 会输出：Android 五语言 `strings.xml` key 对齐情况、去除注释后的 Kotlin 硬编码中文统计、PC 控制台中文残留扫描。

当前基线（2026-12-16，本地化改造前）：

- Android 五语言各 234 个 key，缺键 0
- Kotlin 去注释后硬编码中文 **493 处**
- 主要集中：`SettingsScreen.kt` 198、`AddDeviceScreen.kt` 103、`DetailScreen.kt` 83、`CapabilitiesItems.kt` 29、`RootScreen.kt` 22
- PC 控制台 `index.html` / `app.js` / `i18n.js` 仍有中文残留，需纳入 0.5 清理
- 2026-12-16 实测（EN / JA）：概览的数据点标签、风扇/供电、磁盘/存储、设置的风扇曲线、背景/字体、语言区与引导弹窗仍大量回退中文；本轮一并清理
- WinUI 3：0.5 新增客户端，8 页 + 标题栏全部中文硬编码；本轮新增本地化层与五语言

## 0.5 本地化目标

1. **Android 零硬编码**：用户可见文案全部进入 `strings.xml`，五个语言资源等量、无缺键
2. **PC 控制台完整本地化**：`zh-CN / zh-TW / zh-HK / en / ja`，含托盘、通知、错误、能力卡片、内嵌 WebView 页面
3. **安装器与中继提示**：安装向导、升级提示、中继错误码全部走本地化
4. **动态切换**：切换语言后立即生效或明确提示重启；日期、数字、单位、温度统一格式
5. **布局适配**：英文 / 日文长文本不溢出、不截断；Android 大字体与窄屏检查
6. **回归检查**：`tools/` 增加本地化审计脚本，检查缺键、硬编码、中英混排
7. **翻译质量**：统一术语（能力、场景、快捷启动、静默音量、中继、设备绑定）并保留品牌名不翻译

## 2026-12-16 三端并行改造记录

- Android：493 处硬编码中文 → 五语言资源，目标 0 硬编码
- Web 控制台：EN / JA 实测残留中文，逐项补 i18n 字典与动态模板，目标仅保留设备名 / 软件名 / 卷标 / 网卡名等数据
- WinUI 3：新增本地化层、五语言资源、语言切换；外观项（含毛玻璃/背景）统一收进「外观」
- 统一验收：切换语言后概览 + 设置无中文 UI 残留；数据（设备名、应用名、盘符卷标、网卡名、Windows 版本）不翻译

## 2026-12-16 本地化完成结果

### Android
- 五语言资源各 **317** 个 key，缺键 0
- 用户可见硬编码中文：**493 → 0**（审计 `hardcodedChinese: 0`）
- 繁中台 / 繁中港简体字残留：**0**（`audit-l10n.mjs` 新增 `zhHant` 检查：67 / 64 条修正）
- 复用语义修正：`action_sign_in`、`status_paused` 等
- 26 个单元测试通过，debug APK 重建（versionCode 9 / versionName 0.5，29.73 MB）

### Web 控制台
- 新增 `web/locales.js`：**433** 条消息 + **71** 条动态规则；`i18n.js` 改为引擎（精确匹配 → 规则 → 递归片段），覆盖 `characterData`、`alert/confirm`、`title`、`html lang`
- EN 验收：所有视图 + 4 步引导中非数据中文 **0** 行；JA / zh-TW / zh-HK 同步验收；zh-CN 回退正常
- 5 秒历史刷新、新历史图表的图例/备注/外部设备词条已补入 locales
- 真实数据不翻译：设备名、应用名、卷标、网卡名、Windows 版本、进程名、媒体标题

### WinUI 3
- 本地化层：`Services/Localization.cs` + `LocalizationStrings.cs`，共 **270** 条 UI 文案 × 5 语言；`AgentTexts.cs` **63** 条 Agent 文案 + 8 个状态（在线/过期/未检测/错误/连接中/等待登录/离线等）
- EN 验收：Overview / Sources / Capabilities / Sensors / Settings 无中文应用文本；JA 全日文；TW / HK 无简体残留
- 语言选择在「外观」，通过 Agent `lang` 同步；切换即时重建页面，不重置主题
- 仅剩系统控件语言（Windows 显示语言）与数据本身（设备名/应用名等）

## 术语表

| 中文 | English | 日本語 |
| --- | --- | --- |
| 能力 | Capability | ケイパビリティ |
| 场景 | Scene | シーン |
| 快捷启动 | Quick Launch | クイック起動 |
| 静默音量 | Quiet Hours | サイレント音量 |
| 中继 | Relay | リレー |
| 设备绑定 | Device binding | デバイス連携 |
| 快捷项 | Shortcut | ショートカット |

## 验收

```text
Android: 5 个语言资源 key 数一致，缺键 = 0，用户可见硬编码中文 = 0
PC: 5 个语言 key 数一致，缺键 = 0，硬编码中文回退 = 0
布局: 390 / 1440 宽度下 en / ja 无横向溢出、无截断
```
