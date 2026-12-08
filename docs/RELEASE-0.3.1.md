# GASW 0.3.1

> 0.3.1 是小更新，不是紧急修复包。重点是可选静默音量与自定义能力。

## 新增

- **静默音量（可选）**：`quiet.hours` 能力
  - 默认关闭，能力页可开关
  - 默认 00:00–06:00，主音量上限 50%
  - 通道可选：
    - `agent`：GASW Agent 内置后台
    - `task`：Windows 计划任务 `GASW Quiet Hours`，每分钟执行一次 `--quiet-check`
  - 静默时段结束只解除上限，不自动把音量拉回 100%
- 能力页新增静默音量操作卡片

## 版本

- Windows Agent / 安装器：0.3.1
- Android：0.3.1，versionCode 6
- QuietHours 独立工具：0.3.1（仅源码修改，未重新编译）

## 说明

0.3.1 仍在开发中，尚未导出安装包、未上传 Gitee。
