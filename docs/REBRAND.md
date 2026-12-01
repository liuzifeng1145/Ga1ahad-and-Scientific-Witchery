# 从 Excαlibur 到 GASW：重改映射

上游：`Excalibur` @ `90c5d34a42da74fa14060db167be90460ec2cd0b`（2026-12-01）
本仓库：独立初始化，不共享 git 历史；原始安装包保存在 `baseline/`（只读、git 忽略）。

## 1. 身份

| 项目 | Excαlibur 1.2 | GASW 0.1.0-alpha |
| --- | --- | --- |
| 产品名 | Excαlibur | **GASW** / Ga1ahad and Scientific Witchery / 加拉哈德1号与科学性巫术 |
| Windows 可执行文件 | `Excalibur.Agent.exe` | `GASW.Agent.exe` |
| 安装器 | `Excalibur-Setup-1.2.exe` | `GASW-Setup-0.1.0-alpha.exe` |
| 卸载/安装目录 | `%LOCALAPPDATA%\Programs\Excαlibur` | `%LOCALAPPDATA%\Programs\GASW` |
| 数据目录 | `%LOCALAPPDATA%\Excαlibur` | `%LOCALAPPDATA%\GASW` |
| 环境变量 | `EXCALIBUR_DATA_DIR` / `EXCALIBUR_TLS_INSECURE` | `GASW_DATA_DIR` / `GASW_TLS_INSECURE` |
| 安装日志 | `%TEMP%\excalibur-setup.log` | `%TEMP%\gasw-setup.log` |
| 卸载注册表项 | `...\Uninstall\Excαlibur` | `...\Uninstall\GASW` |
| 开机自启值 | `Excαlibur` | `GASW` |
| 安装器调度任务 | `ExcaliburAgent` | `GASWAgent` |

## 2. Android

| 项目 | Excαlibur 1.2 | GASW 0.1.0-alpha |
| --- | --- | --- |
| applicationId / namespace | `cn.excalibur.monitor` | `top.liuzifeng.gasw` |
| Java/Kotlin 包路径 | `cn/excalibur/monitor` | `top/liuzifeng/gasw` |
| 应用标签 | Excαlibur | GASW |
| 版本 | 1.2 (21) | 0.1.0-alpha (1) |
| 设计 token 前缀 | `Exc*`（`ExcCard` 等） | `Gasw*`（`GaswCard` 等） |
| 资源前缀 | `exc_*` | `gasw_*` |
| 主题 | `Theme.Excalibur` | `Theme.Gasw` |

## 3. 协议与运行时

| 项目 | 旧 | 新 |
| --- | --- | --- |
| 协议名 | Excαlibur Protocol v1 | GASW Protocol v1 |
| 传感器 ID | `exc:game.fps` / `exc:power.total` | `gasw:game.fps` / `gasw:power.total` |
| 配对 URI | `excalibur://pair` | `gasw://pair` |
| 局域网 PIN 头 | `x-excalibur-pin` | `x-gasw-pin` |
| 默认中继 | `relay.excalibur.app`（占位） | `relay.liuzifeng.top`（沿用原域名，Android/Windows 默认） |
| 中继名称 | `excalibur-relay` | `gasw-relay` |
| WebView/HTTP UA | `Excalibur-Agent/1.0` | `GASW-Agent/0.1` |

> 升级注意：包 ID、数据目录与传感器 ID 全部改变，因此 **GASW 不能读取 Excαlibur 的
> 配置、历史与手机配对**；两者可以并存安装。这是刻意的隔离，避免重改版污染旧数据。

## 4. 视觉

| 项目 | 旧 | 新 |
| --- | --- | --- |
| 品牌字标 | `Excαlibur`（α 作刀锋） | `GASW` + 六边炼金环 + G 字符 + 祖母绿节点 |
| 主色 | 紫 `#8B5CF6` / 青 `#22D3EE` | 祖母绿 `#5EEAD4` / 古金 `#E7C27A` |
| 背景 | `#08090C` / `#0E1015` | `#08110D` / `#0D1713` |
| 图标 | `excalibur.ico`、α 矢量 | `gasw.ico`、`G` 标记（`tools/make-icon.py`） |
| 引导标记 | `α` | `G` |

## 5. 功能取舍

| 项目 | 处理 |
| --- | --- |
| 新手引导音乐 | **移除**。payload 校验断言无 `onboarding.*`；Web UI 不再请求 `/api/media/onboarding` |
| 自动更新检查 | **关闭**。Web/Android 只回显当前开发版，不请求 GitHub / Gitee / 蓝奏云 |
| 监控、中继、配对、SMTC、风扇曲线、小组件 | 保留并继续以 GASW 名义工作 |
| 官网 | 新建 `site/`（中英双语），不沿用 Excαlibur 官网代码 |

## 6. 明确保留的上游引用

以下位置出现 `Excαlibur` 是**有意保留的署名**，不是遗漏：

- `LICENSE` / `NOTICE`（MIT 上游版权）；
- `THIRD-PARTY.md`（代码基线与命名来源）；
- 安装器与 agent 的 `AssemblyCopyright`（“源自 Excαlibur（MIT）”）；
- 官网底部“GASW 是 Excαlibur 的独立重改分支”；
- `tools/ncm/NcmDecrypt.cs` 的来源注释。

`tools/brand-audit.mjs` 只拦截**功能性旧标识**（包名、exe 名、环境变量、`exa-` 前缀、
旧音乐端点），不拦截上述署名。
