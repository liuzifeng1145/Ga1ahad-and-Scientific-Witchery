# GASW 0.3

> **GASW 0.3 正式版。** 快捷启动、后台启动、SMTC 媒体控制、Cloudflare 命名隧道中继。

GASW 是独立于 Excαlibur 的桌面调度器。0.3 的重点是把 PC 端真正日常可用的入口补齐：

## 这一版有什么

- **快捷启动**：PC 控制台和手机能力页都能一键打开 QQ、微信、Steam、Chrome、Edge、资源管理器。
  - Windows 端新增 `process.launch` 能力（ready），只接受已登记别名，不是任意命令执行。
  - 手机能力页新增对应按钮，仍然通过中继统一走能力注册表。
- **后台启动**：正式把开机自启固定为后台驻留模式。
  - HKCU Run 注册 `GASW.Agent.exe --minimized`。
  - 新增 `--background` 别名，与 `--minimized` 同义。
  - 登录 Windows 后不弹窗，只驻留托盘。
- **媒体控制走 SMTC**：Agent 启动时自动拉起 `smtc-bridge.ps1`，`media.transport` 通过 Windows SMTC 控制真实媒体会话。
- **中继彻底 Cloudflare 化**：正式弃用本地 quick tunnel / trycloudflare 临时地址；生产入口固定为 `https://relay.liuzifeng.top` 命名隧道，并加入 relay watchdog 自动恢复。
- **覆盖升级保留数据**：Windows 安装器保留 `config.json`、设备绑定、`relay-data`、日志、背景图。
- 版本号：Windows 0.3 / Android 0.3（versionCode 5）。

## 下载

| 文件 | 大小 | SHA-256 |
| --- | --- | --- |
| `GASW-Setup-0.3.exe` | 87.0 MB | `B36DD1C945ABEB6583CAD7B4579B7044B3D71CB826CB79C9737B15E573DC89B3` |
| `GASW-android-0.3.apk` | 29.7 MB | `FF846154FE612A5E44404EC41EDB5A63DA083E9AF8D4D5BECCEE25EB00030C93` |

安装前请先核对 SHA-256。

## 已知边界

- Windows 安装器未做代码签名，SmartScreen 可能提示「未知发布者」。
- Android 与 0.2 使用同一 debug 签名，可覆盖升级；不要卸载，卸载会丢本地数据。
- 在线更新检查走 Gitee Release；下载与安装由用户确认。
- `display.brightness`、`focus.dnd` 仍为后续版本；0.3 不把未实现能力伪装成可用。

## 相关链接

- 官网：https://www.liuzifeng.top/Ga1ahad-and-Scientific-Witchery/
- 仓库：https://gitee.com/liuzifeng114514/Ga1ahad-and-Scientific-Witchery
- 中继：`docs/RELAY.md`
