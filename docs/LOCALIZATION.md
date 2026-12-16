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

### 官网

- 中英文页面有结构同步检查，但 GASW 新功能文案需要继续补齐英文与日文（如需要）

## 自动化审计

`node tools/audit-l10n.mjs` 会输出：Android 五语言 `strings.xml` key 对齐情况、去除注释后的 Kotlin 硬编码中文统计、PC 控制台中文残留扫描。

当前基线（2026-12-16）：

- Android 五语言各 234 个 key，缺键 0
- Kotlin 去注释后硬编码中文 **493 处**
- 主要集中：`SettingsScreen.kt` 198、`AddDeviceScreen.kt` 103、`DetailScreen.kt` 83、`CapabilitiesItems.kt` 29、`RootScreen.kt` 22
- PC 控制台 `index.html` / `app.js` / `i18n.js` 仍有中文残留，需纳入 0.5 清理

## 0.5 本地化目标

1. **Android 零硬编码**：用户可见文案全部进入 `strings.xml`，五个语言资源等量、无缺键
2. **PC 控制台完整本地化**：`zh-CN / zh-TW / zh-HK / en / ja`，含托盘、通知、错误、能力卡片、内嵌 WebView 页面
3. **安装器与中继提示**：安装向导、升级提示、中继错误码全部走本地化
4. **动态切换**：切换语言后立即生效或明确提示重启；日期、数字、单位、温度统一格式
5. **布局适配**：英文 / 日文长文本不溢出、不截断；Android 大字体与窄屏检查
6. **回归检查**：`tools/` 增加本地化审计脚本，检查缺键、硬编码、中英混排
7. **翻译质量**：统一术语（能力、场景、快捷启动、静默音量、中继、设备绑定）并保留品牌名不翻译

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
